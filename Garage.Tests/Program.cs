using System.IO;
using System.Text;
using GT4SaveEditor.Garage;
using PDTools.SaveFile.GT4;
using PDTools.SaveFile.GT4.UserProfile;
using PDTools.Structures.PS2;
using static GT4SaveEditor.Garage.GarageRecord;

namespace GT4SaveEditor.Tests;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        var regions = SaveRegion.All.Values.ToArray();
        if (args.Length > 0)
        {
            foreach (var folder in args) Inspect(folder);
            return;
        }

        CheckArithmetic();
        CheckGuards();
        CheckCapacity();
        Check(regions.Length == 8, "Missing region");
        foreach (var region in regions) CheckSave(region);
#if WINDOWS
        DialogSmoke.Run();
#endif
    }

    internal static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }

    private static void CheckArithmetic()
    {
        // EE tests: ps2autotests convert.expected and GT3 Revisited test_ee_float.cpp.
        Check(EmotionEngine.FromUnsigned(0x3fbeb852) == 0x4e7efae1, "cvt.s.w");
        Check(EmotionEngine.FromUnsigned(uint.MaxValue) == 0x4f7fffff, "unsigned truncation");
        Check(EmotionEngine.Multiply(0x42867ef9, 0x44e2cab1) == 0x47ee4d29, "lost carry");
        Check(EmotionEngine.Multiply(0x3f800000, 0x3f7fffff) == 0x3f7ffffe, "left operand");
        Check(EmotionEngine.Multiply(0x3f7fffff, 0x3f800000) == 0x3f7fffff, "right operand");
        Check(EmotionEngine.Scale(0, 2, true) == 0 && EmotionEngine.Scale(uint.MaxValue, 10752, true) == 10751,
            "fraction endpoints");
        Console.WriteLine("EE conversion, multiplication and limits passed");
    }

    private static GT4Save Create(GT4SaveType type = GT4SaveType.GT4_US)
    {
        var save = new GT4Save { Type = type };
        var garage = save.GameData.Profile.Garage;
        garage.RidingCarIndex = -1;
        garage.UniqueID = save.GarageFile.UniqueID = 0x5a62871d;
        var file = save.GarageFile;
        file.IdentifyGarageCarSize(type);
        file.UseOldRandomUpdateCrypto = GT4Save.IsGT4Retail(type);
        for (int i = 0; i < GarageScratch.MAX_CARS; i++)
        {
            garage.Cars[i] = new GarageScratchUnit();
            file.Cars.Add(new byte[file.GarageCarSizeAligned]);
        }
        return save;
    }

    internal static CarGarage Car(int id)
    {
        var car = new CarGarage();
        for (int i = 0; i < 3; i++)
        {
            var sheet = car.Sheets[i] = new CarEquipments();
            sheet.CarCode.Code = id;
            sheet.Engine.Code = 100 + i;
            sheet.Unk_GT4OData[^1] = (byte)(80 + i);
        }
        car.Status.Odometer = 38912;
        car.UnkData[8] = 0x5a;
        return car;
    }

    private static void Park(GT4Save save, int index, Arithmetic mode)
    {
        var slot = save.GameData.Profile.Garage.Cars[index];
        slot.IsSlotTaken = slot.GarageDataExists = true;
        slot.CarCode.Code = index + 1;
        var file = save.GarageFile;
        var car = Car(index + 1);
        if (mode == Arithmetic.PDTools)
        {
            // Independent stock PDTools writer, including its nonzero clock word.
            file.PushCar(car, file.UniqueID, (uint)index);
            return;
        }
        Check(new GarageRecord(file, index, mode).TryWrite(car, file.Cars[index]), $"fixture {index}");
    }

    private static void CheckGuards()
    {
        var save = Create();
        var garage = save.GameData.Profile.Garage;
        var file = save.GarageFile;
        Park(save, 9, Arithmetic.PDTools);
        var original = file.Cars[9].ToArray();
        var edit = GarageEdit.Open(save, 9, out _);
        Check(edit.Car.Sheets[2].Engine.Code == 102, "PDTools writer interoperability");
        edit.Car.Sheets[2].Engine.Code = 7;
        Check(GarageEdit.Open(save, 9, out _).Car.Sheets[2].Engine.Code == 102, "parked cancel");
        Check(GarageEdit.Open(save, 9, out _).Apply() && file.Cars[9].Span.SequenceEqual(original), "no-op");
        edit.Car.Sheets[0].CarCode.Code++;
        Check(!edit.Apply() && file.Cars[9].Span.SequenceEqual(original), "reject car substitution");
        garage.Cars[9].CarCode.Code++;
        Check(GarageEdit.Open(save, 9, out _) == null, "wrong car");
        garage.Cars[9].CarCode.Code--;
        file.UniqueID++;
        Check(GarageEdit.Open(save, 9, out _) == null, "wrong garage");
        file.UniqueID--;
        garage.Cars[9].GarageDataExists = false;
        Check(GarageEdit.Status(save, 9) == "No data", "never driven");
        garage.Cars[9].GarageDataExists = true;
        Check(GarageEdit.Open(save, 8, out _) == null && GarageEdit.Open(save, 1000, out _) == null, "empty and bounds");
        file.Cars[9] = original.AsMemory(0, 100);
        Check(GarageEdit.Open(save, 9, out _) == null, "short slot");
        file.Cars[9] = new byte[original.Length];
        Check(GarageEdit.Open(save, 9, out _) == null && file.Cars[9].Span.IndexOfAnyExcept((byte)0) == -1,
            "bad checksum must not alter stored bytes");
        garage.RidingCarIndex = 9;
        garage.CurrentCar = Car(10);
        var current = GarageEdit.Open(save, 9, out _);
        current.Car.Status.Odometer = 25;
        Check(garage.CurrentCar.Status.Odometer == 38912, "current cancel");
        Check(current.Apply() && garage.CurrentCar.Status.Odometer == 25 && file.Cars[9].Span.IndexOfAnyExcept((byte)0) == -1,
            "current must not touch parked record");
        Console.WriteLine("Stock PDTools, cancellation, missing, mismatched, truncated and corrupt records passed");
    }

    private static void CheckCapacity()
    {
        var save = Create();
        for (int i = 0; i < 1000; i++) Park(save, i, (Arithmetic)(i % 3));
        for (int i = 0; i < 1000; i++)
            Check(GarageEdit.Status(save, i) == "Ready", $"full garage: {i}");
        Console.WriteLine("1,000 mixed-writer slots passed");
    }

    private static void CheckSave(SaveRegion region)
    {
        var dir = Directory.CreateTempSubdirectory().FullName;
        try
        {
            var template = Create(region.Type);
            var data = new byte[GT4GameData.GetExpectedGameDataSize(region.Type)];
            File.WriteAllBytes(Path.Combine(dir, region.GameDataName),
                GT4GameData.EncryptGameDataBuffer(data, GT4Save.IsGT4Retail(region.Type)));
            template.GarageFile.UniqueID = 0;
            template.GarageFile.Save(Path.Combine(dir, "garage"));
            var save = GT4Save.Load(dir);
            save.GameData.Profile.Garage.RidingCarIndex = -1;
            Park(save, 1, Arithmetic.Emulator);
            Park(save, 999, Arithmetic.Console);
            save.SaveToDirectory(dir);
            var before = File.ReadAllBytes(Path.Combine(dir, "garage"));
            save = GT4Save.Load(dir);
            var edit = GarageEdit.Open(save, 999, out _);
            for (int i = 0; i < 3; i++) edit.Car.Sheets[i].Engine.Code += i + 1;
            edit.Car.Status.Odometer++;
            Check(edit.Apply(), region.GameDataName);
            save.SaveToDirectory(dir);
            var after = File.ReadAllBytes(Path.Combine(dir, "garage"));
            int limit = GarageFile.GarageFileHeaderSize + 999 * save.GarageFile.GarageCarSizeAligned;
            Check(before.AsSpan(64, limit - 64).SequenceEqual(after.AsSpan(64, limit - 64)), "neighbor changed");
            save = GT4Save.Load(dir);
            var car = GarageEdit.Open(save, 999, out _).Car;
            Check(save.GameDataName == region.GameDataName && car.Status.Odometer == 38913 && car.UnkData[8] == 0x5a, "reload");
            for (int i = 0; i < 3; i++)
            {
                Check(car.Sheets[i].Engine.Code == 101 + 2 * i, $"sheet {i}");
                if (GT4Save.IsGT4Online(region.Type)) Check(car.Sheets[i].Unk_GT4OData[^1] == 80 + i, "Online extension");
            }
            Console.WriteLine($"{region.GameDataName}: edited slot 999, A/B/C and status reloaded; other slots unchanged");
        }
        finally { Directory.Delete(dir, recursive: true); }
    }

    private static void Inspect(string folder)
    {
        var save = GT4Save.Load(folder);
        var slots = save.GameData.Profile.Garage.Cars;
        var counts = Enumerable.Range(0, slots.Length).Where(i => slots[i].IsSlotTaken)
            .GroupBy(i => GarageEdit.Status(save, i)).Select(group => $"{group.Key}={group.Count()}");
        Console.WriteLine($"{save.GameDataName}: occupied={slots.Count(s => s.IsSlotTaken)} {string.Join(", ", counts)}");
    }
}
