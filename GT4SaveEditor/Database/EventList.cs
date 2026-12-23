using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.IO;

using PDTools.Enums.PS2;
using PDTools.SaveFile.GT4;

namespace GT4SaveEditor.Database
{
    public class EventDatabase
    {
        public List<EventCategory> Categories { get; set; } = new();

        public void Load(string fileName)
        {
            var lines = File.ReadAllLines(fileName);
            foreach (var line in lines)
            {
                if (string.IsNullOrEmpty(line) || line.StartsWith("//"))
                    continue;

                string[] spl = line.Split('|');
                if (spl.Length <= 1)
                    continue;

                EventCategory category = new EventCategory();
                category.Name = spl[0];

                for (var i = 1; i < spl.Length; i++)
                {
                    if (!string.IsNullOrEmpty(spl[i]))
                        category.Events.Add(new GameEvent() { Label = spl[i] });
                }

                Categories.Add(category);
            }
        }

        public void LoadEventIndices(GT4SaveType type, GT4Database database)
        {
            string prefix = type switch
            {
                GT4SaveType.GT4_EU => "uk",
                GT4SaveType.GT4_US or GT4SaveType.GT4O_US => "us",
                GT4SaveType.GT4_JP or GT4SaveType.GT4O_JP => "jp",
                GT4SaveType.GT4_KR => "kr",
                _ => throw new ArgumentOutOfRangeException(nameof(type))
            };

            foreach (EventCategory category in Categories)
            {
                foreach (GameEvent @event in category.Events)
                {
                    string label = @event.GameMode == EventType.Event ? @event.Label : prefix + @event.Label;
                    var (rowId, courseId) = database.GetRaceRowIndexByLabel(label);
                    @event.DbIndex = rowId;
                    @event.CourseLabel = database.GetCourseLabelByID(courseId);
                }
            }
        }
    }

    public class EventCategory
    {
        public string Name { get; set; }

        public List<GameEvent> Events { get; set; } = new();

        public override string ToString()
        {
            return $"{Name} ({Events.Count} event(s))";
        }
    }

    public class GameEvent
    {
        public string CourseLabel { get; set; }
        public string Label { get; set; }
        public int DbIndex { get; set; }

        // The bundled RACE tables don't store RaceMode. The unprefixed event label
        // identifies both the display category and whether to add a regional prefix.
        public EventType GameMode => Label.AsSpan(0, 3) switch
        {
            "l0m" => EventType.Mission,
            "l0c" or "l0b" or "l0a" or "lib" or "lia" or "l0s" => EventType.License,
            _ => EventType.Event
        };

        public override string ToString() => $"{GameMode} ({CourseLabel})";
    }
}
