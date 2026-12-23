using System;
using PDTools.SaveFile.GT4;
using PDTools.Structures.PS2;
using Syroot.BinaryData.Memory;

namespace GT4SaveEditor.Garage;

// Owned by one modal dialog. Closing without Apply discards the detached car.
internal sealed class GarageEdit
{
    private readonly GT4Save save;
    private readonly int index;
    private readonly GarageRecord parked;
    internal CarGarage Car { get; }

    private GarageEdit(GT4Save save, int index, GarageRecord parked)
    {
        this.save = save;
        this.index = index;
        this.parked = parked;
        if (parked != null)
        {
            Car = parked.Unpack();
            return;
        }

        bool online = GT4Save.IsGT4Online(save.Type);
        Span<byte> buffer = stackalloc byte[0x500];
        var writer = new SpanWriter(buffer);
        save.GameData.Profile.Garage.CurrentCar.Pack(ref writer, online);
        var reader = new SpanReader(buffer[..writer.Position]);
        Car = new CarGarage();
        Car.Unpack(ref reader, online);
    }

    internal static string Status(GT4Save save, int index) => Inspect(save, index, out _);

    internal static GarageEdit Open(GT4Save save, int index, out string status)
    {
        status = Inspect(save, index, out var parked);
        return status is "Current" or "Ready" ? new GarageEdit(save, index, parked) : null;
    }

    private static string Inspect(GT4Save save, int index, out GarageRecord parked)
    {
        parked = null;
        var garage = save.GameData.Profile.Garage;
        if ((uint)index >= garage.Cars.Length || !garage.Cars[index].IsSlotTaken) return "Empty";
        if (garage.RidingCarIndex == index) return "Current";
        var slot = garage.Cars[index];
        if (!slot.GarageDataExists) return "No data";
        var file = save.GarageFile;
        if (file.UniqueID != garage.UniqueID || index >= file.Cars.Count) return "Mismatch";
        parked = GarageRecord.Read(file, index);
        if (parked == null) return "Invalid";
        return parked.CarCode == slot.CarCode.Code ? "Ready" : "Mismatch";
    }

    internal bool Apply()
    {
        var garage = save.GameData.Profile.Garage;
        if (parked == null)
        {
            garage.CurrentCar = Car;
            return true;
        }
        return Car.Sheets[0].CarCode.Code == garage.Cars[index].CarCode.Code &&
            parked.TryWrite(Car, save.GarageFile.Cars[index]);
    }
}
