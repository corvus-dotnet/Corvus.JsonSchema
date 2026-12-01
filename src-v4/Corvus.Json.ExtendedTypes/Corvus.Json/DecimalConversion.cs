// <copyright file="DecimalConversion.cs" company="Endjin Limited">
// Copyright (c) Endjin Limited. All rights reserved.
// </copyright>

namespace Corvus.Json;

/// <summary>
/// Converts binary floating point values to <see cref="decimal"/>, with the same result on every runtime.
/// </summary>
/// <remarks>
/// The runtime's own conversion rounds to 15 significant digits for a <see cref="double"/>, and 7 for a
/// <see cref="float"/>, up to .NET 10. From .NET 11 it gives the exact value of the binary number, so that
/// 0.0001 becomes 0.0001000000000000000047921736, which is not a multiple of 0.0001. A JSON number is
/// decimal text, and the rounded value is the one that the text had, so we always round.
/// </remarks>
internal static class DecimalConversion
{
    // The powers of ten that scale a value to its significant digits. The rounding of the product is part of
    // the conversion, so these are the doubles nearest to each power.
    private static readonly double[] PowersOf10 =
    [
        1, 1e1, 1e2, 1e3, 1e4, 1e5, 1e6, 1e7, 1e8, 1e9, 1e10, 1e11, 1e12, 1e13, 1e14, 1e15, 1e16, 1e17, 1e18, 1e19,
        1e20, 1e21, 1e22, 1e23, 1e24, 1e25, 1e26, 1e27, 1e28,
    ];

    /// <summary>
    /// Converts a <see cref="double"/> to a <see cref="decimal"/>, rounded to 15 significant digits.
    /// </summary>
    /// <param name="value">The value to convert.</param>
    /// <returns>The converted value.</returns>
    /// <exception cref="OverflowException">The value is not a number, or is outside the range of <see cref="decimal"/>.</exception>
    public static decimal FromDouble(double value)
    {
        // The exponent for which the value is a fraction in [0.5, 1) multiplied by a power of two.
        int exponent = (int)((BitConverter.DoubleToInt64Bits(value) >> 52) & 0x7FF) - 1022;
        return Convert(value, exponent, 15);
    }

    /// <summary>
    /// Converts a <see cref="float"/> to a <see cref="decimal"/>, rounded to 7 significant digits.
    /// </summary>
    /// <param name="value">The value to convert.</param>
    /// <returns>The converted value.</returns>
    /// <exception cref="OverflowException">The value is not a number, or is outside the range of <see cref="decimal"/>.</exception>
    public static decimal FromSingle(float value)
    {
        // Every float is a double, with the same exponent unless the float is subnormal, and those are far too
        // small for a decimal.
        double widened = value;
        int exponent = (int)((BitConverter.DoubleToInt64Bits(widened) >> 52) & 0x7FF) - 1022;
        return Convert(widened, exponent, 7);
    }

    private static decimal Convert(double value, int exponent, int digits)
    {
        if (exponent < -94)
        {
            // Less than half of the smallest decimal.
            return 0;
        }

        if (exponent > 96)
        {
            throw new OverflowException();
        }

        bool isNegative = value < 0;
        double scaled = Math.Abs(value);
        double limit = PowersOf10[digits];

        // Scale to an integer with the required number of digits. 19728 / 65536 is log10(2).
        int power = digits - 1 - ((exponent * 19728) >> 16);

        if (power >= 0)
        {
            power = Math.Min(power, 28);
            scaled *= PowersOf10[power];
        }
        else if (power != -1 || scaled >= limit)
        {
            scaled /= PowersOf10[-power];
        }
        else
        {
            power = 0;
        }

        if (scaled < PowersOf10[digits - 1] && power < 28)
        {
            scaled *= 10;
            power++;
        }

        // Round half to even.
        long mantissa = (long)scaled;
        double remainder = scaled - mantissa;
        if (remainder > 0.5 || (remainder == 0.5 && (mantissa & 1) != 0))
        {
            mantissa++;
        }

        if (mantissa == 0)
        {
            return 0;
        }

        if (power < 0)
        {
            decimal result = mantissa;
            for (; power < 0; power++)
            {
                result *= 10;
            }

            return isNegative ? -result : result;
        }

        // Remove the trailing zeros.
        for (int zeros = Math.Min(power, digits - 1); zeros > 0 && mantissa % 10 == 0; zeros--)
        {
            mantissa /= 10;
            power--;
        }

        return new decimal((int)mantissa, (int)(mantissa >> 32), 0, isNegative, (byte)power);
    }
}