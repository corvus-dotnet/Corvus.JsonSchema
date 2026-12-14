// <copyright file="StandardDateFormat.cs" company="Endjin Limited">
// Copyright (c) Endjin Limited. All rights reserved.
// </copyright>

using System.Text.Json;
using Corvus.Text.Json.Internal;
using NodaTime;
using NodaTime.Calendars;
using NodaTime.Text;

namespace Corvus.Json.Internal;

/// <summary>
/// Standard date format parsing and formatting.
/// </summary>
public static class StandardDateFormat
{
    // RFC 3339 numeric offsets have both hours and minutes ("+01:00"). The ExtendedIso patterns write the general
    // offset form, which leaves out zero minutes ("+01"); these are those patterns with an RFC 3339 offset.
    private static readonly OffsetDateTimePattern Rfc3339DateTimePattern =
        OffsetDateTimePattern.CreateWithInvariantCulture("uuuu'-'MM'-'dd'T'HH':'mm':'ss;FFFFFFFFFo<Z+HH:mm>");

    private static readonly OffsetTimePattern Rfc3339TimePattern =
        OffsetTimePattern.CreateWithInvariantCulture("HH':'mm':'ss;FFFFFFFFFo<Z+HH:mm>");

    /// <summary>
    /// Convert a date to a string for the <c>date</c> format.
    /// </summary>
    /// <param name="value">The value to format.</param>
    /// <returns>The ISO formatted date as a string.</returns>
    public static string FormatDate(in LocalDate value)
    {
        return LocalDatePattern.Iso.Format(value);
    }

    /// <summary>
    /// Convert a date time to a string for the <c>date-time</c> format.
    /// </summary>
    /// <param name="value">The value to format.</param>
    /// <returns>The ISO formatted date-time as a string.</returns>
    public static string FormatDateTime(in OffsetDateTime value)
    {
        return Rfc3339DateTimePattern.Format(value);
    }

    /// <summary>
    /// Convert a time to a string for the <c>time</c> format.
    /// </summary>
    /// <param name="value">The value to format.</param>
    /// <returns>The ISO formatted time as a string.</returns>
    public static string FormatTime(OffsetTime value)
    {
        return Rfc3339TimePattern.Format(value);
    }

    /// <summary>
    /// Convert a period to a string for the <c>duration</c> format.
    /// </summary>
    /// <param name="value">The value to format.</param>
    /// <returns>The ISO formatted duration as a string.</returns>
    public static string FormatPeriod(Period value)
    {
        return value.ToString();
    }

    /// <summary>
    /// Convert a period to a string for the <c>duration</c> format.
    /// </summary>
    /// <param name="value">The value to format.</param>
    /// <returns>The ISO formatted duration as a string.</returns>
    public static string FormatPeriod(NodaTime.Period value)
    {
        return PeriodPattern.NormalizingIso.Format(value);
    }

    /// <summary>
    /// Parse a date from a string for the <c>date</c> format.
    /// </summary>
    /// <param name="text">The string to parse.</param>
    /// <param name="state">The (unused) state.</param>
    /// <param name="value">The resulting date.</param>
    /// <returns><see langword="true"/> if the date could be parsed.</returns>
    public static bool DateParser(ReadOnlySpan<char> text, in object? state, out LocalDate value)
    {
        if (text.Length != 10)
        {
            value = default;
            return false;
        }

        if (!ParseDateCore(text, out int year, out int month, out int day))
        {
            value = default;
            return false;
        }

        value = new LocalDate(year, month, day);
        return true;
    }

    /// <summary>
    /// Parse a time from a string for the <c>time</c> format.
    /// </summary>
    /// <param name="text">The string to parse.</param>
    /// <param name="state">The (unused) state.</param>
    /// <param name="value">The resulting time.</param>
    /// <returns><see langword="true"/> if the time could be parsed.</returns>
    public static bool TimeParser(ReadOnlySpan<char> text, in object? state, out OffsetTime value)
    {
        if (text.Length < 9)
        {
            value = default;
            return false;
        }

        if (!ParseOffsetTimeCore(text, out int hours, out int minutes, out int seconds, out int milliseconds, out int microseconds, out int nanoseconds, out int offsetSeconds))
        {
            value = default;
            return false;
        }

        var localTime = new LocalTime(hours, minutes, seconds, milliseconds);

        if (microseconds != 0 || nanoseconds != 0)
        {
            localTime = localTime.PlusNanoseconds((microseconds * 1000) + nanoseconds);
        }

        value = new OffsetTime(
            localTime,
            Offset.FromSeconds(offsetSeconds));

        return true;
    }

    /// <summary>
    /// Parse a date time from a string for the <c>date-time</c> format.
    /// </summary>
    /// <param name="text">The string to parse.</param>
    /// <param name="state">The (unused) state.</param>
    /// <param name="value">The resulting date time.</param>
    /// <returns><see langword="true"/> if the date could be parsed.</returns>
    public static bool DateTimeParser(ReadOnlySpan<char> text, in object? state, out OffsetDateTime value)
    {
        if (text.Length < 19)
        {
            value = default;
            return false;
        }

        // We allow lower case T in the middle which is not strictly
        // permissible, but tested for by the standard json-schema test suite.
        if (text[10] != 'T' && text[10] != 't')
        {
            value = default;
            return false;
        }

        if (!ParseDateCore(text, out int year, out int month, out int day))
        {
            value = default;
            return false;
        }

        if (!ParseOffsetTimeCore(text[11..], out int hours, out int minutes, out int seconds, out int milliseconds, out int microseconds, out int nanoseconds, out int offsetSeconds))
        {
            value = default;
            return false;
        }

        value = new OffsetDateTime(
            new LocalDateTime(year, month, day, hours, minutes, seconds, milliseconds),
            Offset.FromSeconds(offsetSeconds));

        if (microseconds != 0 || nanoseconds != 0)
        {
            value = value.PlusNanoseconds((microseconds * 1000) + nanoseconds);
        }

        return true;
    }

    /// <summary>
    /// Gets a value indicating whether a value is a valid <c>date-time</c> whose second is <c>60</c> (a leap second).
    /// </summary>
    /// <typeparam name="T">The type of the value.</typeparam>
    /// <param name="value">The value.</param>
    /// <returns><see langword="true"/> if the value is a string that is a valid <c>date-time</c> with a leap
    /// second.</returns>
    public static bool HasDateTimeLeapSecond<T>(in T value)
        where T : struct, IJsonValue<T>
    {
        return value.ValueKind == JsonValueKind.String &&
            value.AsString.TryGetValue(MatchLeapSecondDateTime, default(object?), out bool _);
    }

    /// <summary>
    /// Gets a value indicating whether a value is a valid <c>time</c> whose second is <c>60</c> (a leap second).
    /// </summary>
    /// <typeparam name="T">The type of the value.</typeparam>
    /// <param name="value">The value.</param>
    /// <returns><see langword="true"/> if the value is a string that is a valid <c>time</c> with a leap
    /// second.</returns>
    public static bool HasTimeLeapSecond<T>(in T value)
        where T : struct, IJsonValue<T>
    {
        return value.ValueKind == JsonValueKind.String &&
            value.AsString.TryGetValue(MatchLeapSecondTime, default(object?), out bool _);
    }

    /// <summary>
    /// Reads a value as an <see cref="OffsetDateTime"/>, reading a leap second (a second of <c>60</c>) as the
    /// options say.
    /// </summary>
    /// <typeparam name="T">The type of the value.</typeparam>
    /// <param name="value">The value.</param>
    /// <param name="options">How to read a leap second.</param>
    /// <param name="result">The value as an <see cref="OffsetDateTime"/>.</param>
    /// <param name="isLeapSecond"><see langword="true"/> if the value is a valid <c>date-time</c> whose second is
    /// <c>60</c>, read as the options say; otherwise <see langword="false"/>.</param>
    /// <returns><see langword="true"/> if the value could be read as an <see cref="OffsetDateTime"/>.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="options"/> is not a
    /// <see cref="LeapSecondOptions"/> value.</exception>
    public static bool TryGetDateTimeWithLeapSecond<T>(in T value, LeapSecondOptions options, out OffsetDateTime result, out bool isLeapSecond)
        where T : struct, IJsonValue<T>
    {
        ValidateLeapSecondOptions(options);
        isLeapSecond = false;
        if (value.ValueKind != JsonValueKind.String)
        {
            result = default;
            return false;
        }

        JsonString text = value.AsString;
        if (text.TryGetValue(DateTimeParser, default(object?), out result))
        {
            return true;
        }

        if (text.TryGetValue(LeapSecondDateTimeParser, options, out result))
        {
            isLeapSecond = true;
            return true;
        }

        result = default;
        return false;
    }

    /// <summary>
    /// Reads a value as an <see cref="OffsetTime"/>, reading a leap second (a second of <c>60</c>) as the options
    /// say.
    /// </summary>
    /// <typeparam name="T">The type of the value.</typeparam>
    /// <param name="value">The value.</param>
    /// <param name="options">How to read a leap second.</param>
    /// <param name="result">The value as an <see cref="OffsetTime"/>.</param>
    /// <param name="isLeapSecond"><see langword="true"/> if the value is a valid <c>time</c> whose second is
    /// <c>60</c>, read as the options say; otherwise <see langword="false"/>.</param>
    /// <returns><see langword="true"/> if the value could be read as an <see cref="OffsetTime"/>.</returns>
    /// <remarks>
    /// A time has no day, so under <see cref="LeapSecondOptions.NextDay"/> <c>23:59:60Z</c> reads as
    /// <c>00:00:00Z</c>.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="options"/> is not a
    /// <see cref="LeapSecondOptions"/> value.</exception>
    public static bool TryGetTimeWithLeapSecond<T>(in T value, LeapSecondOptions options, out OffsetTime result, out bool isLeapSecond)
        where T : struct, IJsonValue<T>
    {
        ValidateLeapSecondOptions(options);
        isLeapSecond = false;
        if (value.ValueKind != JsonValueKind.String)
        {
            result = default;
            return false;
        }

        JsonString text = value.AsString;
        if (text.TryGetValue(TimeParser, default(object?), out result))
        {
            return true;
        }

        if (text.TryGetValue(LeapSecondTimeParser, options, out result))
        {
            isLeapSecond = true;
            return true;
        }

        result = default;
        return false;
    }

#if NET8_0_OR_GREATER
    /// <summary>
    /// Reads a value as a <see cref="TimeOnly"/>, reading a leap second (a second of <c>60</c>) as the options say.
    /// </summary>
    /// <typeparam name="T">The type of the value.</typeparam>
    /// <param name="value">The value.</param>
    /// <param name="options">How to read a leap second.</param>
    /// <param name="result">The time of day of the value, as a <see cref="TimeOnly"/>.</param>
    /// <param name="isLeapSecond"><see langword="true"/> if the value is a valid <c>time</c> whose second is
    /// <c>60</c>, read as the options say; otherwise <see langword="false"/>.</param>
    /// <returns><see langword="true"/> if the value could be read as a <see cref="TimeOnly"/>.</returns>
    /// <remarks>
    /// A time has no day, so under <see cref="LeapSecondOptions.NextDay"/> <c>23:59:60Z</c> reads as
    /// <c>00:00:00</c>.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="options"/> is not a
    /// <see cref="LeapSecondOptions"/> value.</exception>
    public static bool TryGetTimeWithLeapSecond<T>(in T value, LeapSecondOptions options, out TimeOnly result, out bool isLeapSecond)
        where T : struct, IJsonValue<T>
    {
        if (TryGetTimeWithLeapSecond(value, options, out OffsetTime offsetTime, out isLeapSecond))
        {
            result = new(offsetTime.TickOfDay);
            return true;
        }

        result = default;
        return false;
    }
#endif

    private static bool MatchLeapSecondDateTime(ReadOnlySpan<byte> text, in object? state, out bool value)
    {
        value = FormatMatchers.MatchLeapSecondDateTime(text);
        return value;
    }

    private static bool MatchLeapSecondTime(ReadOnlySpan<byte> text, in object? state, out bool value)
    {
        value = FormatMatchers.MatchLeapSecondTime(text);
        return value;
    }

    private static bool LeapSecondDateTimeParser(ReadOnlySpan<byte> text, in LeapSecondOptions options, out OffsetDateTime value)
    {
        Span<char> rewritten = stackalloc char[FormatMatchers.MaximumLeapSecondRewriteLength];
        if (!FormatMatchers.MatchLeapSecondDateTime(text) ||
            !DateTimeParser(RewriteLeapSecond(text, FormatMatchers.DateTimeSecondIndex, options, rewritten), default, out value))
        {
            value = default;
            return false;
        }

        if (options == LeapSecondOptions.NextDay)
        {
            value = value.PlusSeconds(1);
        }

        return true;
    }

    private static bool LeapSecondTimeParser(ReadOnlySpan<byte> text, in LeapSecondOptions options, out OffsetTime value)
    {
        Span<char> rewritten = stackalloc char[FormatMatchers.MaximumLeapSecondRewriteLength];
        if (!FormatMatchers.MatchLeapSecondTime(text) ||
            !TimeParser(RewriteLeapSecond(text, FormatMatchers.TimeSecondIndex, options, rewritten), default, out value))
        {
            value = default;
            return false;
        }

        if (options == LeapSecondOptions.NextDay)
        {
            value = new OffsetTime(value.TimeOfDay.PlusSeconds(1), value.Offset);
        }

        return true;
    }

    /// <summary>
    /// Writes a valid leap second as the second before it, with the fraction the options give, as UTF-16 (the
    /// value is ASCII once it has been matched).
    /// </summary>
    private static ReadOnlySpan<char> RewriteLeapSecond(ReadOnlySpan<byte> text, int secondIndex, LeapSecondOptions options, Span<char> destination)
    {
        Span<byte> buffer = stackalloc byte[FormatMatchers.MaximumLeapSecondRewriteLength];
        int written = FormatMatchers.RewriteLeapSecond(text, secondIndex, options == LeapSecondOptions.LastInstant, buffer);
        for (int i = 0; i < written; ++i)
        {
            destination[i] = (char)buffer[i];
        }

        return destination.Slice(0, written);
    }

    private static void ValidateLeapSecondOptions(LeapSecondOptions options)
    {
        if ((uint)options > (uint)LeapSecondOptions.Truncate)
        {
            throw new ArgumentOutOfRangeException(nameof(options));
        }
    }

    private static bool ParseDateCore(ReadOnlySpan<char> text, out int year, out int month, out int day)
    {
        if (text[4] != '-' ||
            text[7] != '-' ||
            IsNotNumeric(text[0]) ||
            IsNotNumeric(text[1]) ||
            IsNotNumeric(text[2]) ||
            IsNotNumeric(text[3]) ||
            IsNotNumeric(text[5]) ||
            IsNotNumeric(text[6]) ||
            IsNotNumeric(text[8]) ||
            IsNotNumeric(text[9]))
        {
            year = 0;
            month = 0;
            day = 0;
            return false;
        }

        year = ((text[0] - '0') * 1000) + ((text[1] - '0') * 100) + ((text[2] - '0') * 10) + (text[3] - '0');
        month = ((text[5] - '0') * 10) + (text[6] - '0');
        day = ((text[8] - '0') * 10) + (text[9] - '0');
        return GregorianYearMonthDayCalculator.TryValidateGregorianYearMonthDay(year, month, day);
    }

    private static bool ParseOffsetTimeCore(ReadOnlySpan<char> text, out int hours, out int minutes, out int seconds, out int milliseconds, out int microseconds, out int nanoseconds, out int offsetSeconds)
    {
        // We can start searching from 8 after the beginning as we know it won't come in
        // the time section
        int indexOfOffset = text[8..].IndexOfAny("zZ+-".AsSpan());

        if (indexOfOffset < 0)
        {
            hours = 0;
            minutes = 0;
            seconds = 0;
            milliseconds = 0;
            microseconds = 0;
            nanoseconds = 0;
            offsetSeconds = 0;
            return false;
        }

        // Add the 8 characters back on!
        indexOfOffset += 8;

        if (!ParseTimeCore(text[..indexOfOffset], out hours, out minutes, out seconds, out milliseconds, out microseconds, out nanoseconds))
        {
            offsetSeconds = 0;
            return false;
        }

        if (text[indexOfOffset] == 'Z' || text[indexOfOffset] == 'z')
        {
            offsetSeconds = 0;
            if (text.Length == indexOfOffset + 1)
            {
                return true;
            }

            hours = 0;
            minutes = 0;
            seconds = 0;
            milliseconds = 0;
            microseconds = 0;
            offsetSeconds = 0;
            nanoseconds = 0;
            return false;
        }

        ReadOnlySpan<char> offsetText = text[(indexOfOffset + 1)..];

        if (!(offsetText.Length == 2 || offsetText.Length == 5) ||
            IsNotNumeric(offsetText[0]) ||
            IsNotNumeric(offsetText[1]) ||
            (offsetText.Length == 5 &&
             offsetText[2] != ':'))
        {
            hours = 0;
            minutes = 0;
            seconds = 0;
            milliseconds = 0;
            microseconds = 0;
            offsetSeconds = 0;
            return false;
        }

        int offsetHours = ((offsetText[0] - '0') * 10) + (offsetText[1] - '0');
        int offsetMinutes = offsetText.Length == 5 ? ((offsetText[3] - '0') * 10) + (offsetText[4] - '0') : 0;

        if (offsetHours > 18 || offsetMinutes >= 60)
        {
            hours = 0;
            minutes = 0;
            seconds = 0;
            milliseconds = 0;
            microseconds = 0;
            offsetSeconds = 0;
            return false;
        }

        offsetSeconds = (offsetHours * 3600) + (offsetMinutes * 60);

        // You can't have an offset more than +/- 18 hours
        if (offsetSeconds > 64800)
        {
            hours = 0;
            minutes = 0;
            seconds = 0;
            milliseconds = 0;
            microseconds = 0;
            offsetSeconds = 0;
            return false;
        }

        if (text[indexOfOffset] == '-')
        {
            offsetSeconds *= -1;
        }

        return true;
    }

    private static bool ParseTimeCore(ReadOnlySpan<char> text, out int hours, out int minutes, out int seconds, out int milliseconds, out int microseconds, out int nanoseconds)
    {
        if (text[2] != ':' ||
            text[5] != ':' ||
            IsNotNumeric(text[0]) ||
            IsNotNumeric(text[1]) ||
            IsNotNumeric(text[3]) ||
            IsNotNumeric(text[4]) ||
            IsNotNumeric(text[6]) ||
            IsNotNumeric(text[7]))
        {
            hours = 0;
            minutes = 0;
            seconds = 0;
            milliseconds = 0;
            microseconds = 0;
            nanoseconds = 0;
            return false;
        }

        hours = ((text[0] - '0') * 10) + (text[1] - '0');
        minutes = ((text[3] - '0') * 10) + (text[4] - '0');
        seconds = ((text[6] - '0') * 10) + (text[7] - '0');
        milliseconds = 0;
        microseconds = 0;
        nanoseconds = 0;

        if (text.Length > 8)
        {
            // There must be a dot for milliseconds, and
            // there must be at least 1 millisecond digit
            if (text[8] != '.' || text.Length <= 9)
            {
                hours = 0;
                minutes = 0;
                seconds = 0;
                milliseconds = 0;
                microseconds = 0;
                nanoseconds = 0;
                return false;
            }

            // This does the milliseconds
            // The initial multiplier is 10^(number of digits remaining - 1)
            int multiplier = 100;
            for (int i = 9; i < Math.Min(12, text.Length); ++i)
            {
                if (IsNotNumeric(text[i]))
                {
                    hours = 0;
                    minutes = 0;
                    seconds = 0;
                    milliseconds = 0;
                    microseconds = 0;
                    nanoseconds = 0;
                    return false;
                }

                milliseconds += (text[i] - '0') * multiplier;
                multiplier /= 10;
            }

            // This does the microseconds
            multiplier = 100;
            for (int i = 12; i < Math.Min(15, text.Length); ++i)
            {
                if (IsNotNumeric(text[i]))
                {
                    hours = 0;
                    minutes = 0;
                    seconds = 0;
                    milliseconds = 0;
                    microseconds = 0;
                    nanoseconds = 0;
                    return false;
                }

                microseconds += (text[i] - '0') * multiplier;
                multiplier /= 10;
            }

            // This does the nanoseconds
            multiplier = 100;
            for (int i = 15; i < Math.Min(18, text.Length); ++i)
            {
                if (IsNotNumeric(text[i]))
                {
                    hours = 0;
                    minutes = 0;
                    seconds = 0;
                    milliseconds = 0;
                    microseconds = 0;
                    nanoseconds = 0;
                    return false;
                }

                nanoseconds += (text[i] - '0') * multiplier;
                multiplier /= 10;
            }
        }

        if (hours < 24 && minutes < 60 && seconds < 60 && milliseconds < 1000 && microseconds < 1000 && nanoseconds < 1000)
        {
            return true;
        }

        hours = 0;
        minutes = 0;
        seconds = 0;
        milliseconds = 0;
        microseconds = 0;
        nanoseconds = 0;
        return false;
    }

    private static bool IsNotNumeric(char v)
    {
        return v < '0' || v > '9';
    }
}