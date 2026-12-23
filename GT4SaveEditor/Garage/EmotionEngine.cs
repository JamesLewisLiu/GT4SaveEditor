using System;
using System.Numerics;

namespace GT4SaveEditor.Garage;

// Only the EE operations needed for a nonnegative fractional draw times a slot bit count.
// Raw bit patterns avoid the host's float rounding, denormal and NaN conventions.
internal static class EmotionEngine
{
    private const uint HiddenBit = 1u << 23;

    internal static uint FromUnsigned(uint value)
    {
        if (value == 0) return 0;
        int exponent = BitOperations.Log2(value);
        uint significand = exponent > 23 ? value >> (exponent - 23) : value << (23 - exponent);
        return ((uint)(exponent + 127) << 23) | (significand & (HiddenBit - 1));
    }

    internal static int Scale(uint draw, int count, bool console)
    {
        if (draw == 0) return 0;
        // Scaling by 2^-32 changes only the exponent. Count is at most 0x540 * 8.
        uint fraction = FromUnsigned(draw) - (32u << 23);
        uint product = Multiply(fraction, FromUnsigned((uint)count), console);
        int exponent = (int)(product >> 23) - 127;
        if (exponent < 0) return 0;
        return (int)((product & (HiddenBit - 1)) | HiddenBit) >> (23 - exponent);
    }

    internal static uint Multiply(uint left, uint right, bool console = true)
    {
        uint sign = (left ^ right) & 0x80000000;
        int a = (int)(left >> 23) & 255;
        int b = (int)(right >> 23) & 255;
        if (a == 0 || b == 0) return sign;
        ulong x = (left & (HiddenBit - 1)) | HiddenBit;
        ulong y = (right & (HiddenBit - 1)) | HiddenBit;
        ulong product = x * y;
        int shift = 23 + (int)(product >> 47);
        // A lost carry from column 15 can only change the retained bits near a boundary.
        if (console && (product & ((1UL << shift) - 1)) < 0x10000)
            product = BoothProduct(x, y);

        int top = (int)(product >> 47);
        int exponent = a + b - 127 + top;
        if (exponent <= 0) return sign;
        if (exponent > 255) return sign | 0x7fffffff;
        return sign | ((uint)exponent << 23) | ((uint)(product >> (23 + top)) & (HiddenBit - 1));
    }

    // EE multiplier tree adapted from GT3 Revisited, src/base/ee_float.cpp (see THIRD-PARTY.txt).
    private static (ulong Sum, ulong Carry) Add(ulong a, ulong b, ulong c) =>
        (a ^ b ^ c, ((a & b) | (a & c) | (b & c)) << 1);

    private static (ulong Sum, ulong Carry) Compress(ulong a, ulong b, ulong c, ulong d)
    {
        var (sum, carry) = Add(b, c, d);
        return Add(sum, a, carry);
    }

    private static ulong BoothProduct(ulong x, ulong y)
    {
        Span<ulong> rows = stackalloc ulong[13];
        ulong correction = 0;
        for (int i = 0; i < rows.Length; i++)
        {
            int column = 2 * i;
            int bits = (int)((y << 1) >> column) & 7;
            int digit = (bits & 1) + ((bits >> 1) & 1) - ((bits >> 1) & 2);
            ulong value = x * (ulong)Math.Abs(digit);
            rows[i] = ((digit < 0 ? ~value : value) << column) | correction;
            correction = digit < 0 ? 1UL << column : 0;
        }

        var first = Compress(rows[0], rows[1], rows[2], rows[3]);
        var second = Compress(rows[4], rows[5], rows[6], rows[7]);
        var third = Compress(rows[8], rows[9], rows[10], rows[11]);
        var low = Compress(first.Sum, first.Carry, second.Sum, second.Carry);
        var high = Add(third.Sum, third.Carry, rows[12]);
        var last = Compress(low.Sum, low.Carry, high.Sum, high.Carry);
        const ulong mask = 0xFFFFFFFF0000UL;
        return ((last.Sum & mask) + (last.Carry & mask)) & mask;
    }
}
