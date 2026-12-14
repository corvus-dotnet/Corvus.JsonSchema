// <copyright file="LeapSecondOptions.cs" company="Endjin Limited">
// Copyright (c) Endjin Limited. All rights reserved.
// </copyright>

namespace Corvus.Text.Json;

/// <summary>
/// How a <c>TryGetWithLeapSecond</c> accessor reads a leap second (a second of <c>60</c>) in a <c>date-time</c> or a
/// <c>time</c>, which the date and time types cannot hold.
/// </summary>
/// <remarks>
/// <para>
/// The offset is kept, so the day is the day as written: <c>1998-12-31T15:59:60-08:00</c> under
/// <see cref="NextDay"/> reads as <c>1998-12-31T16:00:00-08:00</c>.
/// </para>
/// <para>
/// The fraction of a leap second (<c>23:59:60.5Z</c>) is dropped by <see cref="NextDay"/> and <see cref="Truncate"/>.
/// Under <see cref="LastInstant"/> the result is the last instant of the second whatever the fraction.
/// </para>
/// </remarks>
public enum LeapSecondOptions
{
    /// <summary>
    /// The first instant of the next day: <c>23:59:60</c> reads as <c>00:00:00</c> of the day after.
    /// </summary>
    NextDay,

    /// <summary>
    /// The last instant the type can hold on the same day: <c>23:59:59.9999999</c> for the .NET types, or
    /// <c>23:59:59.999999999</c> for the NodaTime types.
    /// </summary>
    LastInstant,

    /// <summary>
    /// The start of the last second of the same day, <c>23:59:59</c>, so that second is repeated.
    /// </summary>
    Truncate,
}