// <copyright file="JsonIntegerParser.cs" company="Endjin Limited">
// Copyright (c) Endjin Limited. All rights reserved.
// </copyright>
// <licensing>
// Derived from code licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licensed this code under the MIT license.
// https://github.com/dotnet/runtime/blob/388a7c4814cb0d6e344621d017507b357902043a/LICENSE.TXT
// </licensing>
using System.Buffers;
using System.Numerics;
using System.Runtime.CompilerServices;

namespace Corvus.Text.Json.Internal;

/// <summary>
/// Parses the text of a JSON number as a .NET integer, whichever way the number is written.
/// </summary>
/// <remarks>
/// <para>
/// This is a fork of the integer parsing in <c>System.Buffers.Text.Utf8Parser</c>
/// (<c>Utf8Parser.Integer.Signed.D.cs</c> and <c>Utf8Parser.Integer.Unsigned.D.cs</c>). That parser stops at the first
/// character that is not a digit, so it does not read <c>312.0</c> or <c>3e2</c>. JSON Schema defines an integer as any
/// number with a zero fractional part, so those are the integers 312 and 300, and a value that is valid for an integer
/// type has to be readable as one.
/// </para>
/// <para>
/// It differs from the original as follows. The whole of the source must be consumed. A leading <c>+</c> is not
/// accepted, as JSON does not allow it. The types narrower than 64 bits are parsed as a <see cref="long"/> and then
/// checked for range. When the source is not a plain run of digits that fits, it is parsed again as a number with a
/// fractional part and an exponent, by exact arithmetic on its digits.
/// </para>
/// </remarks>
internal static class JsonIntegerParser
{
    /// <summary>
    /// The number of digits above which an integer with a fractional part or an exponent is not written out as a
    /// <see cref="BigInteger"/>. A few characters, such as <c>1e999999999</c>, can otherwise ask for any amount of memory.
    /// It is the limit that <c>BigNumber</c> puts on the length of the text it parses.
    /// </summary>
    private const int MaxExpandedDigits = 10_000;

    private const int Int64OverflowLength = 19;
    private const int UInt64OverflowLength = 20;

    /// <summary>
    /// Parses a JSON number as an <see cref="sbyte"/>.
    /// </summary>
    /// <param name="source">The UTF-8 text of the number.</param>
    /// <param name="value">The value, or zero if the number is not an integer in range.</param>
    /// <returns><see langword="true"/> if the number is an integer in the range of the type.</returns>
    public static bool TryParse(ReadOnlySpan<byte> source, out sbyte value)
    {
        if (TryParse(source, out long parsed) && parsed == (sbyte)parsed)
        {
            value = (sbyte)parsed;
            return true;
        }

        value = 0;
        return false;
    }

    /// <summary>
    /// Parses a JSON number as a <see cref="byte"/>.
    /// </summary>
    /// <param name="source">The UTF-8 text of the number.</param>
    /// <param name="value">The value, or zero if the number is not an integer in range.</param>
    /// <returns><see langword="true"/> if the number is an integer in the range of the type.</returns>
    public static bool TryParse(ReadOnlySpan<byte> source, out byte value)
    {
        if (TryParse(source, out long parsed) && parsed == (byte)parsed)
        {
            value = (byte)parsed;
            return true;
        }

        value = 0;
        return false;
    }

    /// <summary>
    /// Parses a JSON number as a <see cref="short"/>.
    /// </summary>
    /// <param name="source">The UTF-8 text of the number.</param>
    /// <param name="value">The value, or zero if the number is not an integer in range.</param>
    /// <returns><see langword="true"/> if the number is an integer in the range of the type.</returns>
    public static bool TryParse(ReadOnlySpan<byte> source, out short value)
    {
        if (TryParse(source, out long parsed) && parsed == (short)parsed)
        {
            value = (short)parsed;
            return true;
        }

        value = 0;
        return false;
    }

    /// <summary>
    /// Parses a JSON number as a <see cref="ushort"/>.
    /// </summary>
    /// <param name="source">The UTF-8 text of the number.</param>
    /// <param name="value">The value, or zero if the number is not an integer in range.</param>
    /// <returns><see langword="true"/> if the number is an integer in the range of the type.</returns>
    public static bool TryParse(ReadOnlySpan<byte> source, out ushort value)
    {
        if (TryParse(source, out long parsed) && parsed == (ushort)parsed)
        {
            value = (ushort)parsed;
            return true;
        }

        value = 0;
        return false;
    }

    /// <summary>
    /// Parses a JSON number as an <see cref="int"/>.
    /// </summary>
    /// <param name="source">The UTF-8 text of the number.</param>
    /// <param name="value">The value, or zero if the number is not an integer in range.</param>
    /// <returns><see langword="true"/> if the number is an integer in the range of the type.</returns>
    public static bool TryParse(ReadOnlySpan<byte> source, out int value)
    {
        if (TryParse(source, out long parsed) && parsed == (int)parsed)
        {
            value = (int)parsed;
            return true;
        }

        value = 0;
        return false;
    }

    /// <summary>
    /// Parses a JSON number as a <see cref="uint"/>.
    /// </summary>
    /// <param name="source">The UTF-8 text of the number.</param>
    /// <param name="value">The value, or zero if the number is not an integer in range.</param>
    /// <returns><see langword="true"/> if the number is an integer in the range of the type.</returns>
    public static bool TryParse(ReadOnlySpan<byte> source, out uint value)
    {
        if (TryParse(source, out long parsed) && parsed == (uint)parsed)
        {
            value = (uint)parsed;
            return true;
        }

        value = 0;
        return false;
    }

    /// <summary>
    /// Parses a JSON number as a <see cref="long"/>.
    /// </summary>
    /// <param name="source">The UTF-8 text of the number.</param>
    /// <param name="value">The value, or zero if the number is not an integer in range.</param>
    /// <returns><see langword="true"/> if the number is an integer in the range of the type.</returns>
    public static bool TryParse(ReadOnlySpan<byte> source, out long value)
    {
        long sign = 0; // 0 if the value is positive, -1 if the value is negative
        int idx = 0;

        if (!source.IsEmpty && source[0] == (byte)'-')
        {
            sign = -1;
            idx = 1;
        }

        // We use 'nuint' for the digits because it gives us a free early zero-extension to 64 bits when running on
        // a 64-bit platform.
        nuint digit;
        if ((uint)idx >= (uint)source.Length || (uint)(digit = (uint)source[idx] - '0') > 9)
        {
            value = 0;
            return false;
        }

        ulong parsedValue = digit;
        int overflowLength = Int64OverflowLength + idx; // +idx to account for any sign char we read
        idx++;

        if (source.Length < overflowLength)
        {
            // The source is too short for integer overflow to be an issue, so don't bother performing overflow checks.
            for (; (uint)idx < (uint)source.Length; idx++)
            {
                digit = (uint)source[idx] - '0';
                if ((uint)digit > 9)
                {
                    return TryParseDecimalForm(source, out value);
                }

                parsedValue = (parsedValue * 10) + digit;
            }
        }
        else
        {
            for (; (uint)idx < (uint)source.Length; idx++)
            {
                // The const below is the smallest unsigned x for which "x * 10 + 9"
                // might overflow long.MaxValue. If the current accumulator is below
                // this const, there's no risk of overflowing.
                const ulong OverflowRisk = 0x0CCC_CCCC_CCCC_CCCCul;

                digit = (uint)source[idx] - '0';

                // If the current accumulator is exactly equal to the const above,
                // then "accumulator * 10 + 7" is the highest we can go without overflowing
                // long.MaxValue. (If we know the value is negative, we can instead allow
                // +8, since the range of negative numbers is one higher than the range of
                // positive numbers.) This also implies that if the current accumulator
                // is higher than the const above, the digits as written do not fit, though a
                // negative exponent may yet bring them into range.
                //
                // The (digit + sign) trick below works because sign is 0 or -1,
                // so if sign is -1 then this actually checks that digit > 8.
                // n.b. signed arithmetic below because digit may be 0.
                if ((uint)digit > 9
                    || (parsedValue >= OverflowRisk && (parsedValue != OverflowRisk || (int)digit + (int)sign > 7)))
                {
                    return TryParseDecimalForm(source, out value);
                }

                parsedValue = (parsedValue * 10) + digit;
            }
        }

        // 'sign' is 0 for non-negative and -1 for negative. This allows us to perform
        // cheap arithmetic + bitwise operations to mimic a multiplication by 1 or -1
        // without incurring the cost of an actual multiplication operation.
        //
        // If sign = 0,  this becomes value = (parsedValue ^  0) -   0  = parsedValue
        // If sign = -1, this becomes value = (parsedValue ^ -1) - (-1) = ~parsedValue + 1 = -parsedValue
        value = unchecked(((long)parsedValue ^ sign) - sign);
        return true;
    }

    /// <summary>
    /// Parses a JSON number as a <see cref="ulong"/>.
    /// </summary>
    /// <param name="source">The UTF-8 text of the number.</param>
    /// <param name="value">The value, or zero if the number is not an integer in range.</param>
    /// <returns><see langword="true"/> if the number is an integer in the range of the type.</returns>
    public static bool TryParse(ReadOnlySpan<byte> source, out ulong value)
    {
        nuint digit;
        if (source.IsEmpty || (uint)(digit = (uint)source[0] - '0') > 9)
        {
            // The one number with a sign that is in range is negative zero.
            return TryParseDecimalForm(source, out value);
        }

        ulong parsedValue = digit;
        if (source.Length < UInt64OverflowLength)
        {
            // The source is too short for integer overflow to be an issue, so don't bother performing overflow checks.
            for (int idx = 1; (uint)idx < (uint)source.Length; idx++)
            {
                digit = (uint)source[idx] - '0';
                if ((uint)digit > 9)
                {
                    return TryParseDecimalForm(source, out value);
                }

                parsedValue = (parsedValue * 10) + digit;
            }
        }
        else
        {
            for (int idx = 1; (uint)idx < (uint)source.Length; idx++)
            {
                // The const below is the smallest unsigned x for which "x * 10 + 9"
                // might overflow ulong.MaxValue. If the current accumulator is below
                // this const, there's no risk of overflowing. If it is exactly equal to
                // the const, then "accumulator * 10 + 5" is the highest we can go.
                const ulong OverflowRisk = 0x1999_9999_9999_9999ul;

                digit = (uint)source[idx] - '0';
                if ((uint)digit > 9
                    || (parsedValue >= OverflowRisk && (parsedValue != OverflowRisk || (uint)digit > 5)))
                {
                    return TryParseDecimalForm(source, out value);
                }

                parsedValue = (parsedValue * 10) + digit;
            }
        }

        value = parsedValue;
        return true;
    }

#if NET
    /// <summary>
    /// Parses a JSON number as an <see cref="Int128"/>.
    /// </summary>
    /// <param name="source">The UTF-8 text of the number.</param>
    /// <param name="value">The value, or zero if the number is not an integer in range.</param>
    /// <returns><see langword="true"/> if the number is an integer in the range of the type.</returns>
    public static bool TryParse(ReadOnlySpan<byte> source, out Int128 value)
    {
        if (TryParse(source, out long small))
        {
            value = small;
            return true;
        }

        if (DecimalForm.TryCreate(source, out DecimalForm number)
            && number.TryGetMagnitude(out UInt128 magnitude)
            && magnitude <= (UInt128)Int128.MaxValue + (number.IsNegative ? 1U : 0U))
        {
            value = unchecked(number.IsNegative ? -(Int128)magnitude : (Int128)magnitude);
            return true;
        }

        value = default;
        return false;
    }

    /// <summary>
    /// Parses a JSON number as a <see cref="UInt128"/>.
    /// </summary>
    /// <param name="source">The UTF-8 text of the number.</param>
    /// <param name="value">The value, or zero if the number is not an integer in range.</param>
    /// <returns><see langword="true"/> if the number is an integer in the range of the type.</returns>
    public static bool TryParse(ReadOnlySpan<byte> source, out UInt128 value)
    {
        if (TryParse(source, out ulong small))
        {
            value = small;
            return true;
        }

        if (DecimalForm.TryCreate(source, out DecimalForm number)
            && !number.IsNegative
            && number.TryGetMagnitude(out value))
        {
            return true;
        }

        value = default;
        return false;
    }
#endif

    /// <summary>
    /// Parses a JSON number as a <see cref="BigInteger"/>.
    /// </summary>
    /// <param name="source">The UTF-8 text of the number.</param>
    /// <param name="value">The value, or zero if the number is not an integer.</param>
    /// <returns>
    /// <see langword="true"/> if the number is an integer, and either is written as plain digits or has no more than
    /// <see cref="MaxExpandedDigits"/> digits when written so.
    /// </returns>
    public static bool TryParse(ReadOnlySpan<byte> source, out BigInteger value)
    {
        if (TryParse(source, out long small))
        {
            value = small;
            return true;
        }

        if (source.IndexOfAny((byte)'.', (byte)'e', (byte)'E') < 0)
        {
            return BigInteger.TryParse(source, out value);
        }

        if (!DecimalForm.TryCreate(source, out DecimalForm number) || number.DigitCount > MaxExpandedDigits)
        {
            value = default;
            return false;
        }

        int length = (int)number.DigitCount + 1;
        byte[]? rented = null;
        Span<byte> buffer = length <= JsonConstants.StackallocByteThreshold
            ? stackalloc byte[JsonConstants.StackallocByteThreshold]
            : (rented = ArrayPool<byte>.Shared.Rent(length));

        try
        {
            buffer = buffer.Slice(0, length);
            buffer[0] = number.IsNegative ? (byte)'-' : (byte)'0';
            number.CopyDigits(buffer.Slice(1));
            return BigInteger.TryParse(buffer, out value);
        }
        finally
        {
            if (rented is byte[] b)
            {
                // We have to clear the array, as it may contain sensitive data
                buffer.Clear();
                ArrayPool<byte>.Shared.Return(b);
            }
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool TryParseDecimalForm(ReadOnlySpan<byte> source, out long value)
    {
        if (DecimalForm.TryCreate(source, out DecimalForm number)
            && number.TryGetMagnitude(out ulong magnitude)
            && magnitude <= (ulong)long.MaxValue + (number.IsNegative ? 1UL : 0UL))
        {
            value = unchecked(number.IsNegative ? -(long)magnitude : (long)magnitude);
            return true;
        }

        value = 0;
        return false;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool TryParseDecimalForm(ReadOnlySpan<byte> source, out ulong value)
    {
        if (DecimalForm.TryCreate(source, out DecimalForm number)
            && !number.IsNegative
            && number.TryGetMagnitude(out value))
        {
            return true;
        }

        value = 0;
        return false;
    }

    /// <summary>
    /// An integer held as the digits either side of a decimal point, and the number of digits it has once its exponent
    /// is applied. That many digits are taken from the two runs, followed by zeros when the runs have fewer.
    /// </summary>
    private readonly ref struct DecimalForm
    {
        // An exponent stops growing here. It is far beyond any length of digits, so a larger one gives the same answer.
        private const long MaxExponent = 1L << 40;

        private readonly ReadOnlySpan<byte> _integral;
        private readonly ReadOnlySpan<byte> _fractional;

        private DecimalForm(bool isNegative, ReadOnlySpan<byte> integral, ReadOnlySpan<byte> fractional, long digitCount)
        {
            IsNegative = isNegative;
            _integral = integral;
            _fractional = fractional;
            DigitCount = digitCount;
        }

        /// <summary>
        /// Gets a value indicating whether the integer is below zero. It is <see langword="false"/> for negative zero.
        /// </summary>
        public bool IsNegative { get; }

        /// <summary>
        /// Gets the number of digits in the integer, which is zero for the integer zero.
        /// </summary>
        public long DigitCount { get; }

        /// <summary>
        /// Reads a JSON number that is an integer.
        /// </summary>
        /// <param name="source">The UTF-8 text of the number.</param>
        /// <param name="number">The integer.</param>
        /// <returns><see langword="true"/> if the source is a number, and its value is an integer.</returns>
        public static bool TryCreate(ReadOnlySpan<byte> source, out DecimalForm number)
        {
            number = default;

            bool isNegative = !source.IsEmpty && source[0] == (byte)'-';
            if (isNegative)
            {
                source = source.Slice(1);
            }

            ReadOnlySpan<byte> integral = source.Slice(0, CountDigits(source));
            if (integral.IsEmpty)
            {
                return false;
            }

            source = source.Slice(integral.Length);
            ReadOnlySpan<byte> fractional = default;
            if (!source.IsEmpty && source[0] == (byte)'.')
            {
                source = source.Slice(1);
                fractional = source.Slice(0, CountDigits(source));
                if (fractional.IsEmpty)
                {
                    return false;
                }

                source = source.Slice(fractional.Length);
            }

            if (!TryReadExponent(source, out long exponent))
            {
                return false;
            }

            // Only the zeros at the start of the integral digits, then those at the start of the fractional digits, have
            // no part in the value. Taking one from the fractional digits moves the point.
            integral = integral.Slice(CountLeadingZeros(integral));
            if (integral.IsEmpty)
            {
                int zeros = CountLeadingZeros(fractional);
                fractional = fractional.Slice(zeros);
                exponent -= zeros;
            }

            fractional = TrimTrailingZeros(fractional);
            if (integral.IsEmpty && fractional.IsEmpty)
            {
                // Zero, whatever its sign and exponent. The default value is zero.
                return true;
            }

            // The digits before the point, once the exponent has moved it, are the integer. Any digit that is left
            // after the point has to be a zero.
            long digitCount = integral.Length + exponent;
            if (digitCount < integral.Length)
            {
                if (digitCount <= 0
                    || !fractional.IsEmpty
                    || TrimTrailingZeros(integral).Length > digitCount)
                {
                    return false;
                }
            }
            else if (digitCount - integral.Length < fractional.Length)
            {
                // The last fractional digit is not a zero.
                return false;
            }

            number = new DecimalForm(isNegative, integral, fractional, digitCount);
            return true;
        }

        /// <summary>
        /// Gets the integer without its sign.
        /// </summary>
        /// <param name="magnitude">The magnitude.</param>
        /// <returns><see langword="true"/> if it is in the range of a <see cref="ulong"/>.</returns>
        public bool TryGetMagnitude(out ulong magnitude)
        {
            magnitude = 0;
            if (DigitCount > UInt64OverflowLength)
            {
                return false;
            }

            for (int i = 0; i < (int)DigitCount; i++)
            {
                uint digit = GetDigit(i);
                if (magnitude > (ulong.MaxValue - digit) / 10)
                {
                    magnitude = 0;
                    return false;
                }

                magnitude = (magnitude * 10) + digit;
            }

            return true;
        }

#if NET
        /// <summary>
        /// Gets the integer without its sign.
        /// </summary>
        /// <param name="magnitude">The magnitude.</param>
        /// <returns><see langword="true"/> if it is in the range of a <see cref="UInt128"/>.</returns>
        public bool TryGetMagnitude(out UInt128 magnitude)
        {
            const int UInt128OverflowLength = 39;

            magnitude = 0;
            if (DigitCount > UInt128OverflowLength)
            {
                return false;
            }

            // Only the last of the digits can overflow.
            for (int i = 0; i < (int)DigitCount; i++)
            {
                uint digit = GetDigit(i);
                if (i == UInt128OverflowLength - 1 && magnitude > (UInt128.MaxValue - digit) / 10)
                {
                    magnitude = 0;
                    return false;
                }

                magnitude = (magnitude * 10) + digit;
            }

            return true;
        }
#endif

        /// <summary>
        /// Writes the digits of the integer.
        /// </summary>
        /// <param name="destination">Where to write them, which has a length of <see cref="DigitCount"/>.</param>
        public void CopyDigits(Span<byte> destination)
        {
            if (destination.Length <= _integral.Length)
            {
                _integral.Slice(0, destination.Length).CopyTo(destination);
                return;
            }

            _integral.CopyTo(destination);
            destination = destination.Slice(_integral.Length);
            _fractional.CopyTo(destination);
            destination.Slice(_fractional.Length).Fill((byte)'0');
        }

        private static int CountDigits(ReadOnlySpan<byte> source)
        {
            int length = 0;
            while ((uint)length < (uint)source.Length && (uint)(source[length] - '0') <= 9)
            {
                length++;
            }

            return length;
        }

        private static int CountLeadingZeros(ReadOnlySpan<byte> digits)
        {
            int length = 0;
            while ((uint)length < (uint)digits.Length && digits[length] == (byte)'0')
            {
                length++;
            }

            return length;
        }

        private static ReadOnlySpan<byte> TrimTrailingZeros(ReadOnlySpan<byte> digits)
        {
            int length = digits.Length;
            while (length > 0 && digits[length - 1] == (byte)'0')
            {
                length--;
            }

            return digits.Slice(0, length);
        }

        private static bool TryReadExponent(ReadOnlySpan<byte> source, out long exponent)
        {
            exponent = 0;
            if (source.IsEmpty)
            {
                return true;
            }

            if (source[0] is not ((byte)'e' or (byte)'E'))
            {
                return false;
            }

            source = source.Slice(1);
            bool isNegative = !source.IsEmpty && source[0] == (byte)'-';
            if (isNegative || (!source.IsEmpty && source[0] == (byte)'+'))
            {
                source = source.Slice(1);
            }

            if (source.IsEmpty || CountDigits(source) != source.Length)
            {
                return false;
            }

            foreach (byte digit in source)
            {
                exponent = Math.Min((exponent * 10) + (digit - '0'), MaxExponent);
            }

            if (isNegative)
            {
                exponent = -exponent;
            }

            return true;
        }

        private uint GetDigit(int index)
        {
            if (index < _integral.Length)
            {
                return (uint)(_integral[index] - '0');
            }

            index -= _integral.Length;
            return index < _fractional.Length ? (uint)(_fractional[index] - '0') : 0;
        }
    }
}