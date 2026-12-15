// <copyright file="JsonElement.Mutable.LeapSecond.cs" company="Endjin Limited">
// Copyright (c) Endjin Limited. All rights reserved.
// </copyright>

using Corvus.Text.Json.Internal;
using NodaTime;

namespace Corvus.Text.Json;

/// <summary>
/// Represents a specific JSON value within a <see cref="JsonDocument"/>.
/// </summary>
public readonly partial struct JsonElement
{
    /// <summary>
    /// Represents a specific mutable JSON value within a <see cref="JsonDocumentBuilder{T}"/>.
    /// </summary>
    public partial struct Mutable
    {
        /// <summary>
        /// Gets a value indicating whether the value is a valid <c>date-time</c> or <c>time</c> whose second is <c>60</c>
        /// (a leap second).
        /// </summary>
        /// <remarks>
        /// A leap second is a valid <c>date-time</c> at 23:59:60 UTC on a day the IERS ended with one, and a valid
        /// <c>time</c> whenever it is 23:59 in UTC. The date and time types cannot hold it, so the <c>TryGet...</c>
        /// accessors refuse it; read it with a <c>TryGetWithLeapSecond</c> accessor.
        /// </remarks>
        /// <returns>
        /// <see langword="true"/> if the value is a string that is a valid <c>date-time</c> or <c>time</c> with a leap
        /// second, <see langword="false"/> otherwise.
        /// </returns>
        /// <exception cref="ObjectDisposedException">
        /// The parent <see cref="JsonDocument"/> has been disposed.
        /// </exception>
        public readonly bool HasLeapSecond()
        {
            CheckValidInstance();

            return JsonElementHelpers.HasLeapSecond(_parent, _idx);
        }

        /// <summary>
        /// Attempts to represent the current JSON string as a <see cref="OffsetDateTime"/>, reading a leap second (a second of
        /// <c>60</c>) as the <paramref name="options"/> say.
        /// </summary>
        /// <param name="options">How to read a leap second.</param>
        /// <param name="value">Receives the value.</param>
        /// <param name="isLeapSecond">
        /// Receives <see langword="true"/> if the value is a valid <c>date-time</c> whose second is <c>60</c>, read as the
        /// <paramref name="options"/> say; <see langword="false"/> otherwise, and whenever the method returns
        /// <see langword="false"/>.
        /// </param>
        /// <remarks>
        /// <para>
        /// A value without a leap second reads as <see cref="TryGetOffsetDateTime(out OffsetDateTime)"/> reads it.
        /// </para>
        /// </remarks>
        /// <returns>
        /// <see langword="true"/> if the string can be represented as a <see cref="OffsetDateTime"/>,
        /// <see langword="false"/> otherwise.
        /// </returns>
        /// <exception cref="InvalidOperationException">
        /// This value's <see cref="ValueKind"/> is not <see cref="JsonValueKind.String"/>.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        /// <paramref name="options"/> is not a <see cref="LeapSecondOptions"/> value.
        /// </exception>
        /// <exception cref="ObjectDisposedException">
        /// The parent <see cref="JsonDocument"/> has been disposed.
        /// </exception>
        public readonly bool TryGetWithLeapSecond(LeapSecondOptions options, out OffsetDateTime value, out bool isLeapSecond)
        {
            CheckValidInstance();

            return JsonElementHelpers.TryGetWithLeapSecond(_parent, _idx, options, out value, out isLeapSecond);
        }

        /// <summary>
        /// Attempts to represent the current JSON string as a <see cref="DateTimeOffset"/>, reading a leap second (a second of
        /// <c>60</c>) as the <paramref name="options"/> say.
        /// </summary>
        /// <param name="options">How to read a leap second.</param>
        /// <param name="value">Receives the value.</param>
        /// <param name="isLeapSecond">
        /// Receives <see langword="true"/> if the value is a valid <c>date-time</c> whose second is <c>60</c>, read as the
        /// <paramref name="options"/> say; <see langword="false"/> otherwise, and whenever the method returns
        /// <see langword="false"/>.
        /// </param>
        /// <remarks>
        /// <para>
        /// A value without a leap second reads as <see cref="TryGetDateTimeOffset(out DateTimeOffset)"/> reads it.
        /// </para>
        /// </remarks>
        /// <returns>
        /// <see langword="true"/> if the string can be represented as a <see cref="DateTimeOffset"/>,
        /// <see langword="false"/> otherwise.
        /// </returns>
        /// <exception cref="InvalidOperationException">
        /// This value's <see cref="ValueKind"/> is not <see cref="JsonValueKind.String"/>.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        /// <paramref name="options"/> is not a <see cref="LeapSecondOptions"/> value.
        /// </exception>
        /// <exception cref="ObjectDisposedException">
        /// The parent <see cref="JsonDocument"/> has been disposed.
        /// </exception>
        public readonly bool TryGetWithLeapSecond(LeapSecondOptions options, out DateTimeOffset value, out bool isLeapSecond)
        {
            CheckValidInstance();

            return JsonElementHelpers.TryGetWithLeapSecond(_parent, _idx, options, out value, out isLeapSecond);
        }

        /// <summary>
        /// Attempts to represent the current JSON string as a <see cref="DateTime"/>, reading a leap second (a second of
        /// <c>60</c>) as the <paramref name="options"/> say.
        /// </summary>
        /// <param name="options">How to read a leap second.</param>
        /// <param name="value">Receives the value.</param>
        /// <param name="isLeapSecond">
        /// Receives <see langword="true"/> if the value is a valid <c>date-time</c> whose second is <c>60</c>, read as the
        /// <paramref name="options"/> say; <see langword="false"/> otherwise, and whenever the method returns
        /// <see langword="false"/>.
        /// </param>
        /// <remarks>
        /// <para>
        /// A value without a leap second reads as <see cref="TryGetDateTime(out DateTime)"/> reads it.
        /// </para>
        /// <para>
        /// As for <see cref="TryGetDateTime(out DateTime)"/>, a value in UTC (<c>Z</c>) reads as a
        /// <see cref="DateTimeKind.Utc"/> time, and a value with a numeric offset as the local time of the same instant.
        /// </para>
        /// </remarks>
        /// <returns>
        /// <see langword="true"/> if the string can be represented as a <see cref="DateTime"/>,
        /// <see langword="false"/> otherwise.
        /// </returns>
        /// <exception cref="InvalidOperationException">
        /// This value's <see cref="ValueKind"/> is not <see cref="JsonValueKind.String"/>.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        /// <paramref name="options"/> is not a <see cref="LeapSecondOptions"/> value.
        /// </exception>
        /// <exception cref="ObjectDisposedException">
        /// The parent <see cref="JsonDocument"/> has been disposed.
        /// </exception>
        public readonly bool TryGetWithLeapSecond(LeapSecondOptions options, out DateTime value, out bool isLeapSecond)
        {
            CheckValidInstance();

            return JsonElementHelpers.TryGetWithLeapSecond(_parent, _idx, options, out value, out isLeapSecond);
        }

        /// <summary>
        /// Attempts to represent the current JSON string as a <see cref="OffsetTime"/>, reading a leap second (a second of
        /// <c>60</c>) as the <paramref name="options"/> say.
        /// </summary>
        /// <param name="options">How to read a leap second.</param>
        /// <param name="value">Receives the value.</param>
        /// <param name="isLeapSecond">
        /// Receives <see langword="true"/> if the value is a valid <c>time</c> whose second is <c>60</c>, read as the
        /// <paramref name="options"/> say; <see langword="false"/> otherwise, and whenever the method returns
        /// <see langword="false"/>.
        /// </param>
        /// <remarks>
        /// <para>
        /// A value without a leap second reads as <see cref="TryGetOffsetTime(out OffsetTime)"/> reads it.
        /// </para>
        /// <para>
        /// A time has no day, so under <see cref="LeapSecondOptions.NextDay"/> <c>23:59:60Z</c> reads as <c>00:00:00Z</c>.
        /// </para>
        /// </remarks>
        /// <returns>
        /// <see langword="true"/> if the string can be represented as a <see cref="OffsetTime"/>,
        /// <see langword="false"/> otherwise.
        /// </returns>
        /// <exception cref="InvalidOperationException">
        /// This value's <see cref="ValueKind"/> is not <see cref="JsonValueKind.String"/>.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        /// <paramref name="options"/> is not a <see cref="LeapSecondOptions"/> value.
        /// </exception>
        /// <exception cref="ObjectDisposedException">
        /// The parent <see cref="JsonDocument"/> has been disposed.
        /// </exception>
        public readonly bool TryGetWithLeapSecond(LeapSecondOptions options, out OffsetTime value, out bool isLeapSecond)
        {
            CheckValidInstance();

            return JsonElementHelpers.TryGetWithLeapSecond(_parent, _idx, options, out value, out isLeapSecond);
        }
    }
}