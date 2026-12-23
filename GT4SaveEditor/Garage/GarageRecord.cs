using System;
using System.Buffers.Binary;
using System.Runtime.InteropServices;
using PDTools.Crypto;
using PDTools.Hashing;
using PDTools.SaveFile.GT4;
using PDTools.Structures.PS2;
using Syroot.BinaryData.Memory;

namespace GT4SaveEditor.Garage;

// A detached record. PDTools GarageFile.GetCar modifies the backing slot even on failure,
// and its PushCar clears the padding that the equipment serializer deliberately skips.
internal sealed class GarageRecord
{
    internal enum Arithmetic { Console, Emulator, PDTools }

    private readonly byte[] data;
    private readonly bool online;
    private readonly uint key;
    private readonly int index;
    private readonly bool oldFormat;
    private Arithmetic arithmetic;

    internal GarageRecord(GarageFile garage, int index, Arithmetic mode = Arithmetic.Console)
    {
        arithmetic = mode;
        this.index = index;
        key = garage.UniqueID;
        oldFormat = garage.UseOldRandomUpdateCrypto;
        online = garage.GarageCarSizeAligned == GarageFile.GarageCarSizeAligned_GT4O;
        data = new byte[garage.GarageCarSizeAligned];
    }

    // Three sheets plus the 0x50-byte status/trailer, rounded up to a 16-byte boundary.
    private int PayloadSize => 3 * (online ? 0x190 : 0x178) + 0x50;
    private uint Checksum(Span<byte> buffer) => CRC32.crc32_0x77073096(buffer[8..], (PayloadSize + 15) & ~15);

    internal static GarageRecord Read(GarageFile garage, int index)
    {
        var source = garage.Cars[index];
        if (source.Length != garage.GarageCarSizeAligned) return null;

        var record = new GarageRecord(garage, index);
        // Both sides must use the writer's arithmetic. Never accept an unchecked record.
        for (var mode = Arithmetic.Console; mode <= Arithmetic.PDTools; mode++)
        {
            record.arithmetic = mode;
            source.Span.CopyTo(record.data);
            if (record.Decode(record.data)) return record;
        }
        return null;
    }

    internal int CarCode => BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(8));
    internal CarGarage Unpack()
    {
        var reader = new SpanReader(data.AsSpan(8));
        var car = new CarGarage();
        car.Unpack(ref reader, online);
        return car;
    }

    internal bool TryWrite(CarGarage car, Memory<byte> destination)
    {
        // Preserve untouched bytes, including the original clock word and all sheet padding.
        byte[] candidate = (byte[])data.Clone();
        var writer = new SpanWriter(candidate.AsSpan(8));
        car.Pack(ref writer, online);
        if (writer.Position != PayloadSize) return false;
        if (candidate.AsSpan().SequenceEqual(data)) return true;

        BinaryPrimitives.WriteUInt32LittleEndian(candidate.AsSpan(4), Checksum(candidate));
        byte[] encoded = (byte[])candidate.Clone();
        TransformBody(encoded, writing: true);
        if (!Shuffle(encoded, writing: true)) return false;
        encoded.CopyTo(data, 0);
        if (!Decode(data) || !data.AsSpan().SequenceEqual(candidate)) return false;
        encoded.AsSpan().CopyTo(destination.Span);
        return true;
    }

    private bool Decode(byte[] buffer)
    {
        if (!Shuffle(buffer, writing: false)) return false;
        TransformBody(buffer, writing: false);
        return BinaryPrimitives.ReadUInt32LittleEndian(buffer.AsSpan(4)) == Checksum(buffer);
    }

    // Same per-car body format and profile key as PDTools GarageFile. Keep it separate
    // from the bit ordering so the read and write paths share the exact same layout.
    private void TransformBody(byte[] buffer, bool writing)
    {
        uint stamp = BinaryPrimitives.ReadUInt32LittleEndian(buffer);
        uint state = BinaryPrimitives.ReadUInt32LittleEndian(buffer.AsSpan(4));
        var random = new MTRandom(key ^ stamp);
        foreach (ref uint word in MemoryMarshal.Cast<byte, uint>(buffer.AsSpan(8)))
        {
            uint mask = (uint)random.getInt32();
            uint increment = (uint)SharedCrypto.RandomUpdateOld1(ref state, oldFormat);
            word = writing ? (word ^ mask) - increment : (word + increment) ^ mask;
        }
    }

    private bool Shuffle(Memory<byte> buffer, bool writing)
    {
        // MTRandom in the pinned PDTools revision has shared state. Do not run slots in parallel.
        var random = new MTRandom(key + (uint)index);
        int bits = buffer.Length * 8;
        Span<ushort> order = stackalloc ushort[writing ? 0 : bits];
        for (int i = bits - 1; i > 0; i--)
        {
            int j = arithmetic == Arithmetic.PDTools
                ? (int)((double)random.getFloat() * (i + 1))
                : EmotionEngine.Scale((uint)random.getInt32(), i + 1, arithmetic == Arithmetic.Console);
            if (j > i) return false;
            if (writing) SharedCrypto.swapbit(buffer, i, j);
            else order[i] = (ushort)j;
        }
        if (!writing)
            for (int i = 1; i < bits; i++) SharedCrypto.swapbit(buffer, i, order[i]);
        return true;
    }
}
