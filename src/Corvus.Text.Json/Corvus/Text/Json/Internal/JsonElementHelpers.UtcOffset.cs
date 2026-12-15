// <copyright file="JsonElementHelpers.UtcOffset.cs" company="Endjin Limited">
// Copyright (c) Endjin Limited. All rights reserved.
// </copyright>

using System;
using System.Diagnostics.CodeAnalysis;
using NodaTime;

namespace Corvus.Text.Json.Internal;

/// <summary>
/// The reason a <c>date-time</c> or <c>time</c> is refused when its UTC offset is valid RFC 3339 (up to 23:59) but
/// the type it is read as cannot hold it.
/// </summary>
public static partial class JsonElementHelpers
{
    // Room for a date-time with a fraction of up to 38 digits; a longer value is refused
    // with the general message.
    private const int MaximumUtcOffsetCheckLength = 64;

    /// <summary>
    /// Throws a <see cref="FormatException"/> that names the UTC offset when the value is refused only because the
    /// type cannot hold its offset; otherwise returns, so that the caller throws its general exception.
    /// </summary>
    /// <param name="dataType">The type the value was read as.</param>
    /// <param name="parent">The document.</param>
    /// <param name="index">The index of the string value.</param>
    internal static void ThrowIfUtcOffsetOutOfRange(DataType dataType, IJsonDocument parent, int index)
    {
        if (parent.GetJsonTokenType(index) != JsonTokenType.String)
        {
            return;
        }

        using UnescapedUtf8JsonString text = parent.GetUtf8JsonString(index, JsonTokenType.String);
        ThrowIfUtcOffsetOutOfRange(dataType, text.Span);
    }

    /// <summary>
    /// Throws a <see cref="FormatException"/> that names the UTC offset when the value is refused only because the
    /// type cannot hold its offset; otherwise returns, so that the caller throws its general exception.
    /// </summary>
    /// <param name="dataType">The type the value was read as.</param>
    /// <param name="text">The unescaped UTF-8 value.</param>
    internal static void ThrowIfUtcOffsetOutOfRange(DataType dataType, ReadOnlySpan<byte> text)
    {
        int limitHours = dataType == DataType.DateTimeOffset ? 14 : MaximumNodaTimeOffsetSeconds / 3600;

        // A numeric offset, +hh:mm or -hh:mm, at the end, within the range RFC 3339 allows and past the limit.
        int length = text.Length;
        if (length < 7 || length > MaximumUtcOffsetCheckLength ||
            (text[length - 6] != (byte)'+' && text[length - 6] != (byte)'-') ||
            text[length - 3] != (byte)':' ||
            !TryReadTwoDigits(text.Slice(length - 5, 2), out int hours) ||
            !TryReadTwoDigits(text.Slice(length - 2, 2), out int minutes) ||
            hours > 23 || minutes > 59 ||
            (hours * 60) + minutes <= limitHours * 60)
        {
            return;
        }

        // The offset is the reason only if the value reads with an offset the type can hold.
        Span<byte> buffer = stackalloc byte[MaximumUtcOffsetCheckLength];
        text.Slice(0, length - 6).CopyTo(buffer);
        "+00:00"u8.CopyTo(buffer.Slice(length - 6));
        ReadOnlySpan<byte> atZero = buffer.Slice(0, length);
        bool readsAtZero = dataType switch
        {
            DataType.DateTimeOffset => JsonHelpers.TryParseAsISO(atZero, out DateTimeOffset _),
            DataType.OffsetDateTime => TryParseOffsetDateTime(atZero, out OffsetDateTime _),
            DataType.OffsetTime => TryParseOffsetTime(atZero, out OffsetTime _),
            DataType.OffsetDate => TryParseOffsetDate(atZero, out OffsetDate _),
            _ => false,
        };

        if (readsAtZero)
        {
            ThrowUtcOffsetOutOfRange(dataType, text.Slice(length - 6), limitHours);
        }

        static bool TryReadTwoDigits(ReadOnlySpan<byte> digits, out int value)
        {
            int tens = digits[0] - '0';
            int units = digits[1] - '0';
            value = (tens * 10) + units;
            return (uint)tens <= 9 && (uint)units <= 9;
        }
    }

    [DoesNotReturn]
    private static void ThrowUtcOffsetOutOfRange(DataType dataType, ReadOnlySpan<byte> offset, int limitHours)
    {
        string limit = limitHours.ToString("00", System.Globalization.CultureInfo.InvariantCulture) + ":00";
        throw new FormatException(SR.Format(SR.UtcOffsetOutOfRange, JsonReaderHelper.TranscodeHelper(offset), dataType, limit))
        {
            Source = ThrowHelper.ExceptionSourceValueToRethrowAsJsonException,
        };
    }
}