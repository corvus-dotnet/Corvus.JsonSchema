// <copyright file="JsonElementHelpers.LeapSecond.cs" company="Endjin Limited">
// Copyright (c) Endjin Limited. All rights reserved.
// </copyright>

using NodaTime;

namespace Corvus.Text.Json.Internal;

/// <summary>
/// Helper methods that read a leap second (a second of <c>60</c>) in a <c>date-time</c> or a <c>time</c>.
/// </summary>
/// <remarks>
/// <para>
/// A <c>date-time</c> with a leap second is valid at 23:59:60 UTC on a day the IERS ended with one, and a <c>time</c>
/// whenever it is 23:59 in UTC, but the date and time types cannot hold a 60th second, so the <c>TryGet...</c>
/// accessors refuse it. These helpers read the value as the <see cref="LeapSecondOptions"/> say, and read any other
/// value as the accessors do.
/// </para>
/// </remarks>
public static partial class JsonElementHelpers
{
    /// <summary>
    /// Gets a value indicating whether an element is a valid <c>date-time</c> or <c>time</c> whose second is
    /// <c>60</c>.
    /// </summary>
    /// <param name="parent">The document that holds the element.</param>
    /// <param name="index">The index of the element in the document.</param>
    /// <returns><see langword="true"/> if the element is a string that is a valid <c>date-time</c> or <c>time</c>
    /// with a leap second.</returns>
    [CLSCompliant(false)]
    public static bool HasLeapSecond(IJsonDocument parent, int index)
    {
        if (parent.GetJsonTokenType(index) != JsonTokenType.String)
        {
            return false;
        }

        using UnescapedUtf8JsonString text = parent.GetUtf8JsonString(index, JsonTokenType.String);
        return FormatMatchers.MatchLeapSecondDateTime(text.Span) || FormatMatchers.MatchLeapSecondTime(text.Span);
    }

    /// <summary>
    /// Gets a value indicating whether an element is a valid <c>date-time</c> whose second is <c>60</c>.
    /// </summary>
    /// <param name="parent">The document that holds the element.</param>
    /// <param name="index">The index of the element in the document.</param>
    /// <returns><see langword="true"/> if the element is a string that is a valid <c>date-time</c> with a leap
    /// second.</returns>
    [CLSCompliant(false)]
    public static bool HasDateTimeLeapSecond(IJsonDocument parent, int index)
    {
        if (parent.GetJsonTokenType(index) != JsonTokenType.String)
        {
            return false;
        }

        using UnescapedUtf8JsonString text = parent.GetUtf8JsonString(index, JsonTokenType.String);
        return FormatMatchers.MatchLeapSecondDateTime(text.Span);
    }

    /// <summary>
    /// Gets a value indicating whether an element is a valid <c>time</c> whose second is <c>60</c>.
    /// </summary>
    /// <param name="parent">The document that holds the element.</param>
    /// <param name="index">The index of the element in the document.</param>
    /// <returns><see langword="true"/> if the element is a string that is a valid <c>time</c> with a leap
    /// second.</returns>
    [CLSCompliant(false)]
    public static bool HasTimeLeapSecond(IJsonDocument parent, int index)
    {
        if (parent.GetJsonTokenType(index) != JsonTokenType.String)
        {
            return false;
        }

        using UnescapedUtf8JsonString text = parent.GetUtf8JsonString(index, JsonTokenType.String);
        return FormatMatchers.MatchLeapSecondTime(text.Span);
    }

    /// <summary>
    /// Reads an element as an <see cref="OffsetDateTime"/>, reading a leap second as the options say.
    /// </summary>
    /// <param name="parent">The document that holds the element.</param>
    /// <param name="index">The index of the element in the document.</param>
    /// <param name="options">How to read a leap second.</param>
    /// <param name="value">The value.</param>
    /// <param name="isLeapSecond"><see langword="true"/> if the value is a valid <c>date-time</c> whose second is
    /// <c>60</c>, read as the options say; otherwise <see langword="false"/>.</param>
    /// <returns><see langword="true"/> if the element could be read as an <see cref="OffsetDateTime"/>.</returns>
    /// <exception cref="InvalidOperationException">The element is not a string.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="options"/> is not a
    /// <see cref="LeapSecondOptions"/> value.</exception>
    [CLSCompliant(false)]
    public static bool TryGetWithLeapSecond(IJsonDocument parent, int index, LeapSecondOptions options, out OffsetDateTime value, out bool isLeapSecond)
    {
        ValidateLeapSecondOptions(options);
        isLeapSecond = false;
        if (parent.TryGetValue(index, out value))
        {
            return true;
        }

        using UnescapedUtf8JsonString text = parent.GetUtf8JsonString(index, JsonTokenType.String);
        return TryParseOffsetDateTimeWithLeapSecond(text.Span, options, out value, out isLeapSecond);
    }

    /// <summary>
    /// Reads an element as a <see cref="DateTimeOffset"/>, reading a leap second as the options say.
    /// </summary>
    /// <param name="parent">The document that holds the element.</param>
    /// <param name="index">The index of the element in the document.</param>
    /// <param name="options">How to read a leap second.</param>
    /// <param name="value">The value.</param>
    /// <param name="isLeapSecond"><see langword="true"/> if the value is a valid <c>date-time</c> whose second is
    /// <c>60</c>, read as the options say; otherwise <see langword="false"/>.</param>
    /// <returns><see langword="true"/> if the element could be read as a <see cref="DateTimeOffset"/>.</returns>
    /// <exception cref="InvalidOperationException">The element is not a string.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="options"/> is not a
    /// <see cref="LeapSecondOptions"/> value.</exception>
    [CLSCompliant(false)]
    public static bool TryGetWithLeapSecond(IJsonDocument parent, int index, LeapSecondOptions options, out DateTimeOffset value, out bool isLeapSecond)
    {
        ValidateLeapSecondOptions(options);
        isLeapSecond = false;
        if (parent.TryGetValue(index, out value))
        {
            return true;
        }

        using UnescapedUtf8JsonString text = parent.GetUtf8JsonString(index, JsonTokenType.String);
        return TryParseDateTimeOffsetWithLeapSecond(text.Span, options, out value, out isLeapSecond);
    }

    /// <summary>
    /// Reads an element as a <see cref="DateTime"/>, reading a leap second as the options say.
    /// </summary>
    /// <param name="parent">The document that holds the element.</param>
    /// <param name="index">The index of the element in the document.</param>
    /// <param name="options">How to read a leap second.</param>
    /// <param name="value">The value.</param>
    /// <param name="isLeapSecond"><see langword="true"/> if the value is a valid <c>date-time</c> whose second is
    /// <c>60</c>, read as the options say; otherwise <see langword="false"/>.</param>
    /// <returns><see langword="true"/> if the element could be read as a <see cref="DateTime"/>.</returns>
    /// <remarks>
    /// As for <see cref="JsonElement.TryGetDateTime(out DateTime)"/>, a value in UTC (<c>Z</c>) reads as a
    /// <see cref="DateTimeKind.Utc"/> time, and a value with a numeric offset as the local time of the same instant.
    /// </remarks>
    /// <exception cref="InvalidOperationException">The element is not a string.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="options"/> is not a
    /// <see cref="LeapSecondOptions"/> value.</exception>
    [CLSCompliant(false)]
    public static bool TryGetWithLeapSecond(IJsonDocument parent, int index, LeapSecondOptions options, out DateTime value, out bool isLeapSecond)
    {
        ValidateLeapSecondOptions(options);
        isLeapSecond = false;
        if (parent.TryGetValue(index, out value))
        {
            return true;
        }

        using UnescapedUtf8JsonString text = parent.GetUtf8JsonString(index, JsonTokenType.String);
        return TryParseDateTimeWithLeapSecond(text.Span, options, out value, out isLeapSecond);
    }

    /// <summary>
    /// Reads an element as an <see cref="OffsetTime"/>, reading a leap second as the options say.
    /// </summary>
    /// <param name="parent">The document that holds the element.</param>
    /// <param name="index">The index of the element in the document.</param>
    /// <param name="options">How to read a leap second.</param>
    /// <param name="value">The value.</param>
    /// <param name="isLeapSecond"><see langword="true"/> if the value is a valid <c>time</c> whose second is
    /// <c>60</c>, read as the options say; otherwise <see langword="false"/>.</param>
    /// <returns><see langword="true"/> if the element could be read as an <see cref="OffsetTime"/>.</returns>
    /// <remarks>
    /// A time has no day, so under <see cref="LeapSecondOptions.NextDay"/> <c>23:59:60Z</c> reads as
    /// <c>00:00:00Z</c>.
    /// </remarks>
    /// <exception cref="InvalidOperationException">The element is not a string.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="options"/> is not a
    /// <see cref="LeapSecondOptions"/> value.</exception>
    [CLSCompliant(false)]
    public static bool TryGetWithLeapSecond(IJsonDocument parent, int index, LeapSecondOptions options, out OffsetTime value, out bool isLeapSecond)
    {
        ValidateLeapSecondOptions(options);
        isLeapSecond = false;
        if (parent.TryGetValue(index, out value))
        {
            return true;
        }

        using UnescapedUtf8JsonString text = parent.GetUtf8JsonString(index, JsonTokenType.String);
        return TryParseOffsetTimeWithLeapSecond(text.Span, options, out value, out isLeapSecond);
    }

    /// <summary>
    /// Parses a <c>date-time</c> with a leap second as an <see cref="OffsetDateTime"/>.
    /// </summary>
    /// <param name="text">The UTF-8 encoded, unescaped value.</param>
    /// <param name="options">How to read the leap second.</param>
    /// <param name="value">The value.</param>
    /// <param name="isLeapSecond"><see langword="true"/> if the value was read.</param>
    /// <returns><see langword="true"/> if the value is a valid <c>date-time</c> with a leap second, and it could be
    /// read.</returns>
    private static bool TryParseOffsetDateTimeWithLeapSecond(ReadOnlySpan<byte> text, LeapSecondOptions options, out OffsetDateTime value, out bool isLeapSecond)
    {
        Span<byte> buffer = stackalloc byte[FormatMatchers.MaximumLeapSecondRewriteLength];
        if (!TryRewriteLeapSecond(text, FormatMatchers.DateTimeSecondIndex, options, buffer, out int written) ||
            !TryParseOffsetDateTime(buffer.Slice(0, written), out value))
        {
            value = default;
            isLeapSecond = false;
            return false;
        }

        if (options == LeapSecondOptions.NextDay)
        {
            value = value.PlusSeconds(1);
        }

        isLeapSecond = true;
        return true;
    }

    /// <summary>
    /// Parses a <c>date-time</c> with a leap second as a <see cref="DateTimeOffset"/>.
    /// </summary>
    /// <param name="text">The UTF-8 encoded, unescaped value.</param>
    /// <param name="options">How to read the leap second.</param>
    /// <param name="value">The value.</param>
    /// <param name="isLeapSecond"><see langword="true"/> if the value was read.</param>
    /// <returns><see langword="true"/> if the value is a valid <c>date-time</c> with a leap second, and it could be
    /// read.</returns>
    private static bool TryParseDateTimeOffsetWithLeapSecond(ReadOnlySpan<byte> text, LeapSecondOptions options, out DateTimeOffset value, out bool isLeapSecond)
    {
        Span<byte> buffer = stackalloc byte[FormatMatchers.MaximumLeapSecondRewriteLength];
        if (!TryRewriteLeapSecond(text, FormatMatchers.DateTimeSecondIndex, options, buffer, out int written) ||
            !JsonHelpers.TryParseAsISO(buffer.Slice(0, written), out value))
        {
            value = default;
            isLeapSecond = false;
            return false;
        }

        if (options == LeapSecondOptions.NextDay)
        {
            value = value.AddSeconds(1);
        }

        isLeapSecond = true;
        return true;
    }

    /// <summary>
    /// Parses a <c>date-time</c> with a leap second as a <see cref="DateTime"/>.
    /// </summary>
    /// <param name="text">The UTF-8 encoded, unescaped value.</param>
    /// <param name="options">How to read the leap second.</param>
    /// <param name="value">The value.</param>
    /// <param name="isLeapSecond"><see langword="true"/> if the value was read.</param>
    /// <returns><see langword="true"/> if the value is a valid <c>date-time</c> with a leap second, and it could be
    /// read.</returns>
    private static bool TryParseDateTimeWithLeapSecond(ReadOnlySpan<byte> text, LeapSecondOptions options, out DateTime value, out bool isLeapSecond)
    {
        Span<byte> buffer = stackalloc byte[FormatMatchers.MaximumLeapSecondRewriteLength];
        if (!TryRewriteLeapSecond(text, FormatMatchers.DateTimeSecondIndex, options, buffer, out int written))
        {
            value = default;
            isLeapSecond = false;
            return false;
        }

        ReadOnlySpan<byte> rewritten = buffer.Slice(0, written);
        if (options != LeapSecondOptions.NextDay)
        {
            if (!JsonHelpers.TryParseAsISO(rewritten, out value))
            {
                isLeapSecond = false;
                return false;
            }

            isLeapSecond = true;
            return true;
        }

        // The next second is taken as an instant and then read as the accessor reads it (the UTC time for "Z", the
        // local time for a numeric offset), so a local time takes the offset in force at that instant.
        if (!JsonHelpers.TryParseAsISO(rewritten, out DateTimeOffset dateTimeOffset))
        {
            value = default;
            isLeapSecond = false;
            return false;
        }

        dateTimeOffset = dateTimeOffset.AddSeconds(1);
        byte offsetToken = rewritten[rewritten.Length - 1];
        value = offsetToken == JsonConstants.UtcOffsetToken ? dateTimeOffset.UtcDateTime : dateTimeOffset.LocalDateTime;
        isLeapSecond = true;
        return true;
    }

    /// <summary>
    /// Parses a <c>time</c> with a leap second as an <see cref="OffsetTime"/>.
    /// </summary>
    /// <param name="text">The UTF-8 encoded, unescaped value.</param>
    /// <param name="options">How to read the leap second.</param>
    /// <param name="value">The value.</param>
    /// <param name="isLeapSecond"><see langword="true"/> if the value was read.</param>
    /// <returns><see langword="true"/> if the value is a valid <c>time</c> with a leap second, and it could be
    /// read.</returns>
    private static bool TryParseOffsetTimeWithLeapSecond(ReadOnlySpan<byte> text, LeapSecondOptions options, out OffsetTime value, out bool isLeapSecond)
    {
        Span<byte> buffer = stackalloc byte[FormatMatchers.MaximumLeapSecondRewriteLength];
        if (!TryRewriteLeapSecond(text, FormatMatchers.TimeSecondIndex, options, buffer, out int written) ||
            !TryParseOffsetTime(buffer.Slice(0, written), out value))
        {
            value = default;
            isLeapSecond = false;
            return false;
        }

        if (options == LeapSecondOptions.NextDay)
        {
            value = new OffsetTime(value.TimeOfDay.PlusSeconds(1), value.Offset);
        }

        isLeapSecond = true;
        return true;
    }

    /// <summary>
    /// Writes a valid leap second as the second before it, with the fraction the options give.
    /// </summary>
    /// <param name="text">The UTF-8 encoded, unescaped value.</param>
    /// <param name="secondIndex"><see cref="FormatMatchers.DateTimeSecondIndex"/> for a <c>date-time</c>, or
    /// <see cref="FormatMatchers.TimeSecondIndex"/> for a <c>time</c>.</param>
    /// <param name="options">How to read the leap second.</param>
    /// <param name="buffer">The buffer, <see cref="FormatMatchers.MaximumLeapSecondRewriteLength"/> bytes long.</param>
    /// <param name="written">The number of bytes written.</param>
    /// <returns><see langword="true"/> if the value is a valid <c>date-time</c> or <c>time</c> (as
    /// <paramref name="secondIndex"/> says) with a leap second.</returns>
    private static bool TryRewriteLeapSecond(ReadOnlySpan<byte> text, int secondIndex, LeapSecondOptions options, Span<byte> buffer, out int written)
    {
        bool isLeapSecond = secondIndex == FormatMatchers.DateTimeSecondIndex
            ? FormatMatchers.MatchLeapSecondDateTime(text)
            : FormatMatchers.MatchLeapSecondTime(text);

        if (!isLeapSecond)
        {
            written = 0;
            return false;
        }

        written = FormatMatchers.RewriteLeapSecond(text, secondIndex, options == LeapSecondOptions.LastInstant, buffer);
        return true;
    }

    private static void ValidateLeapSecondOptions(LeapSecondOptions options)
    {
        if ((uint)options > (uint)LeapSecondOptions.Truncate)
        {
            ThrowHelper.ThrowArgumentOutOfRangeException_LeapSecondOptionsMustBeValid(nameof(options));
        }
    }
}