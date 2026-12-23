#if WINDOWS
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using GT4SaveEditor.Database;

namespace GT4SaveEditor.Tests;

internal static class DialogSmoke
{
    internal static void Run()
    {
        using var db = new GT4Database(Path.Combine(AppContext.BaseDirectory, "Resources/Databases/GT4_US2560.sqlite"));
        var car = Program.Car(db.GetAllCarCodes().First());
        var dialog = new CarGarageEditorWindow(car, db);
        dialog.ContentRendered += (_, _) =>
        {
            var tabs = Descendants(dialog).OfType<TabControl>().Single();
            for (int i = 0; i < 3; i++)
            {
                tabs.SelectedIndex = i;
                dialog.UpdateLayout();
                var engine = (FrameworkElement)dialog.FindName("EnginePart");
                var value = System.ComponentModel.DependencyPropertyDescriptor
                    .FromName("Value", engine.GetType(), engine.GetType()).DependencyProperty;
                Program.Check((int)engine.GetValue(value) == 100 + i, "Wrong sheet visible");
                engine.SetCurrentValue(value, 310 + i);
                engine.GetBindingExpression(value).UpdateSource();
            }
            var apply = Descendants(dialog).OfType<Button>().Single(b => Equals(b.Content, "Apply"));
            Program.Check(apply.IsVisible && apply.ActualWidth > 0, "Apply button not visible");
            apply.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        };
        Program.Check(dialog.ShowDialog() == true && car.Sheets.Select(s => s.Engine.Code).SequenceEqual([310, 311, 312]),
            "Dialog did not apply three independent edits");
        Console.WriteLine("Windows car editor rendered and applied edits on sheets A/B/C");
    }

    private static IEnumerable<DependencyObject> Descendants(DependencyObject parent)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            yield return child;
            foreach (var nested in Descendants(child)) yield return nested;
        }
    }
}
#endif
