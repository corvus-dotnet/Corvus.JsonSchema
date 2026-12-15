// <copyright file="UtcOffsetRangeTests.cs" company="Endjin Limited">
// Copyright (c) Endjin Limited. All rights reserved.
// </copyright>

using System;
using System.Globalization;
using System.Text;
using Corvus.Text.Json;
using Corvus.Text.Json.Internal;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NodaTime;

namespace Corvus.Text.Json.Tests;

/// <summary>
/// RFC 3339 allows a UTC offset up to ±23:59. A <c>date-time</c> or <c>time</c> reads as each type can hold it:
/// NodaTime's offset types up to ±18:00, <see cref="DateTimeOffset"/> up to ±14:00, and <see cref="DateTime"/>, which
/// converts the value to an instant, at any offset. A value whose offset a type cannot hold is refused, and the
/// exception says why.
/// </summary>
[TestClass]
public class UtcOffsetRangeTests
{
    [TestMethod]
    [DataRow("\"2024-06-01T12:00:00+14:01\"", 14, 1, false)]
    [DataRow("\"2024-06-01T12:00:00+16:00\"", 16, 0, false)]
    [DataRow("\"2024-06-01T12:00:00-18:00\"", -18, 0, false)]
    [DataRow("\"2024-06-01T12:00:00+18:00\"", 18, 0, true)]
    [DataRow("\"2024-06-01T12:00:00-17:30\"", -17, -30, true)]
    public void AnOffsetDateTimeReadsAnOffsetUpToEighteenHours(string json, int hours, int minutes, bool mutable)
    {
        OffsetDateTime expected = new LocalDateTime(2024, 6, 1, 12, 0, 0).WithOffset(Offset.FromHoursAndMinutes(hours, minutes));
        using ParsedJsonDocument<JsonElement> doc = ParsedJsonDocument<JsonElement>.Parse(json);
        using JsonWorkspace workspace = JsonWorkspace.Create();
        using JsonDocumentBuilder<JsonElement.Mutable> builder = doc.RootElement.CreateBuilder(workspace);

        Assert.IsTrue(mutable ? builder.RootElement.TryGetOffsetDateTime(out OffsetDateTime value) : doc.RootElement.TryGetOffsetDateTime(out value));
        Assert.AreEqual(expected, value);
        Assert.AreEqual(expected, mutable ? builder.RootElement.GetOffsetDateTime() : doc.RootElement.GetOffsetDateTime());
        Assert.AreEqual(expected, JsonElementHelpers.ParseOffsetDateTime(Unquoted(json)));
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AnOffsetTimeReadsAnOffsetUpToEighteenHours(bool mutable)
    {
        const string json = "\"12:00:00+17:30\"";
        OffsetTime expected = new OffsetTime(new LocalTime(12, 0, 0), Offset.FromHoursAndMinutes(17, 30));
        using ParsedJsonDocument<JsonElement> doc = ParsedJsonDocument<JsonElement>.Parse(json);
        using JsonWorkspace workspace = JsonWorkspace.Create();
        using JsonDocumentBuilder<JsonElement.Mutable> builder = doc.RootElement.CreateBuilder(workspace);

        Assert.AreEqual(expected, mutable ? builder.RootElement.GetOffsetTime() : doc.RootElement.GetOffsetTime());
        Assert.AreEqual(expected, JsonElementHelpers.ParseOffsetTime(Unquoted(json)));
    }

    [TestMethod]
    public void AnOffsetDateReadsAnOffsetUpToEighteenHours()
    {
        Assert.IsTrue(JsonElementHelpers.TryParseOffsetDate("2024-06-01+16:00"u8, out OffsetDate value));
        Assert.AreEqual(new OffsetDate(new LocalDate(2024, 6, 1), Offset.FromHours(16)), value);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ALeapSecondWithAnOffsetOverFourteenHoursReadsAsAnOffsetDateTime(bool mutable)
    {
        // 1998-12-31T23:59:60Z, written at +16:00.
        const string json = "\"1999-01-01T15:59:60+16:00\"";
        using ParsedJsonDocument<JsonElement> doc = ParsedJsonDocument<JsonElement>.Parse(json);
        using JsonWorkspace workspace = JsonWorkspace.Create();
        using JsonDocumentBuilder<JsonElement.Mutable> builder = doc.RootElement.CreateBuilder(workspace);

        bool ok = mutable
            ? builder.RootElement.TryGetWithLeapSecond(LeapSecondOptions.NextDay, out OffsetDateTime value, out bool isLeapSecond)
            : doc.RootElement.TryGetWithLeapSecond(LeapSecondOptions.NextDay, out value, out isLeapSecond);
        Assert.IsTrue(ok);
        Assert.IsTrue(isLeapSecond);
        Assert.AreEqual(new LocalDateTime(1999, 1, 1, 16, 0, 0).WithOffset(Offset.FromHours(16)), value);

        // A DateTimeOffset cannot hold the offset.
        ok = mutable
            ? builder.RootElement.TryGetWithLeapSecond(LeapSecondOptions.NextDay, out DateTimeOffset _, out isLeapSecond)
            : doc.RootElement.TryGetWithLeapSecond(LeapSecondOptions.NextDay, out DateTimeOffset _, out isLeapSecond);
        Assert.IsFalse(ok);
        Assert.IsFalse(isLeapSecond);
    }

    [TestMethod]
    [DataRow("\"2024-06-01T12:00:00+20:00\"", 20 * 60, false)]
    [DataRow("\"2024-06-01T12:00:00+20:00\"", 20 * 60, true)]
    [DataRow("\"2024-06-01T12:00:00-23:59\"", -((23 * 60) + 59), false)]
    [DataRow("\"2024-06-01T12:00:00+14:01\"", (14 * 60) + 1, true)]
    public void ADateTimeReadsAnyOffsetAsTheLocalTimeOfTheInstant(string json, int offsetMinutes, bool mutable)
    {
        DateTime expected = new DateTime(2024, 6, 1, 12, 0, 0, DateTimeKind.Utc).AddMinutes(-offsetMinutes).ToLocalTime();
        using ParsedJsonDocument<JsonElement> doc = ParsedJsonDocument<JsonElement>.Parse(json);
        using JsonWorkspace workspace = JsonWorkspace.Create();
        using JsonDocumentBuilder<JsonElement.Mutable> builder = doc.RootElement.CreateBuilder(workspace);

        Assert.IsTrue(mutable ? builder.RootElement.TryGetDateTime(out DateTime value) : doc.RootElement.TryGetDateTime(out value));
        Assert.AreEqual(expected, value);
        Assert.AreEqual(DateTimeKind.Local, value.Kind);

        var reader = new Utf8JsonReader(Encoding.UTF8.GetBytes(json));
        Assert.IsTrue(reader.Read());
        Assert.AreEqual(expected, reader.GetDateTime());
    }

    [TestMethod]
    [DataRow(LeapSecondOptions.NextDay, false)]
    [DataRow(LeapSecondOptions.NextDay, true)]
    [DataRow(LeapSecondOptions.Truncate, false)]
    public void ALeapSecondWithAnyOffsetReadsAsADateTime(LeapSecondOptions options, bool mutable)
    {
        // 1998-12-31T23:59:60Z, written at +23:59.
        const string json = "\"1999-01-01T23:58:60+23:59\"";
        DateTime expected = options == LeapSecondOptions.NextDay
            ? new DateTime(1999, 1, 1, 0, 0, 0, DateTimeKind.Utc).ToLocalTime()
            : new DateTime(1998, 12, 31, 23, 59, 59, DateTimeKind.Utc).ToLocalTime();
        using ParsedJsonDocument<JsonElement> doc = ParsedJsonDocument<JsonElement>.Parse(json);
        using JsonWorkspace workspace = JsonWorkspace.Create();
        using JsonDocumentBuilder<JsonElement.Mutable> builder = doc.RootElement.CreateBuilder(workspace);

        bool ok = mutable
            ? builder.RootElement.TryGetWithLeapSecond(options, out DateTime value, out bool isLeapSecond)
            : doc.RootElement.TryGetWithLeapSecond(options, out value, out isLeapSecond);
        Assert.IsTrue(ok);
        Assert.IsTrue(isLeapSecond);
        Assert.AreEqual(expected, value);
        Assert.AreEqual(DateTimeKind.Local, value.Kind);
    }

    [TestMethod]
    [DataRow("\"2024-06-01T12:00:00+14:00\"", false)]
    [DataRow("\"2024-06-01T12:00:00-14:00\"", true)]
    public void ADateTimeOffsetReadsAnOffsetOfFourteenHours(string json, bool mutable)
    {
        using ParsedJsonDocument<JsonElement> doc = ParsedJsonDocument<JsonElement>.Parse(json);
        using JsonWorkspace workspace = JsonWorkspace.Create();
        using JsonDocumentBuilder<JsonElement.Mutable> builder = doc.RootElement.CreateBuilder(workspace);

        Assert.IsTrue(mutable ? builder.RootElement.TryGetDateTimeOffset(out DateTimeOffset value) : doc.RootElement.TryGetDateTimeOffset(out value));
        Assert.AreEqual(14, Math.Abs(value.Offset.TotalHours));
    }

    [TestMethod]
    [DataRow("\"2024-06-01T12:00:00+14:01\"", "+14:01", false)]
    [DataRow("\"2024-06-01T12:00:00-16:00\"", "-16:00", true)]
    public void ADateTimeOffsetRefusesAnOffsetOverFourteenHoursAndSaysWhy(string json, string offset, bool mutable)
    {
        string message = $"The UTC offset {offset} is outside the range DateTimeOffset can hold, from -14:00 to +14:00.";
        using ParsedJsonDocument<JsonElement> doc = ParsedJsonDocument<JsonElement>.Parse(json);
        using JsonWorkspace workspace = JsonWorkspace.Create();
        using JsonDocumentBuilder<JsonElement.Mutable> builder = doc.RootElement.CreateBuilder(workspace);

        Assert.IsFalse(mutable ? builder.RootElement.TryGetDateTimeOffset(out _) : doc.RootElement.TryGetDateTimeOffset(out _));
        FormatException e = Assert.ThrowsExactly<FormatException>(() => _ = mutable ? builder.RootElement.GetDateTimeOffset() : doc.RootElement.GetDateTimeOffset());
        Assert.AreEqual(message, e.Message);

        byte[] utf8 = Encoding.UTF8.GetBytes(json);
        e = Assert.ThrowsExactly<FormatException>(() =>
        {
            var reader = new Utf8JsonReader(utf8);
            reader.Read();
            _ = reader.GetDateTimeOffset();
        });
        Assert.AreEqual(message, e.Message);
    }

    [TestMethod]
    [DataRow("\"2024-06-01T12:00:00+18:01\"", "+18:01", false)]
    [DataRow("\"2024-06-01T12:00:00-23:59\"", "-23:59", true)]
    public void AnOffsetDateTimeRefusesAnOffsetOverEighteenHoursAndSaysWhy(string json, string offset, bool mutable)
    {
        string message = $"The UTC offset {offset} is outside the range OffsetDateTime can hold, from -18:00 to +18:00.";
        using ParsedJsonDocument<JsonElement> doc = ParsedJsonDocument<JsonElement>.Parse(json);
        using JsonWorkspace workspace = JsonWorkspace.Create();
        using JsonDocumentBuilder<JsonElement.Mutable> builder = doc.RootElement.CreateBuilder(workspace);

        Assert.IsFalse(mutable ? builder.RootElement.TryGetOffsetDateTime(out _) : doc.RootElement.TryGetOffsetDateTime(out _));
        FormatException e = Assert.ThrowsExactly<FormatException>(() => _ = mutable ? builder.RootElement.GetOffsetDateTime() : doc.RootElement.GetOffsetDateTime());
        Assert.AreEqual(message, e.Message);

        e = Assert.ThrowsExactly<FormatException>(() => JsonElementHelpers.ParseOffsetDateTime(Unquoted(json)));
        Assert.AreEqual(message, e.Message);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AnOffsetTimeRefusesAnOffsetOverEighteenHoursAndSaysWhy(bool mutable)
    {
        const string json = "\"12:00:00+20:00\"";
        const string message = "The UTC offset +20:00 is outside the range OffsetTime can hold, from -18:00 to +18:00.";
        using ParsedJsonDocument<JsonElement> doc = ParsedJsonDocument<JsonElement>.Parse(json);
        using JsonWorkspace workspace = JsonWorkspace.Create();
        using JsonDocumentBuilder<JsonElement.Mutable> builder = doc.RootElement.CreateBuilder(workspace);

        FormatException e = Assert.ThrowsExactly<FormatException>(() => _ = mutable ? builder.RootElement.GetOffsetTime() : doc.RootElement.GetOffsetTime());
        Assert.AreEqual(message, e.Message);

        e = Assert.ThrowsExactly<FormatException>(() => JsonElementHelpers.ParseOffsetTime(Unquoted(json)));
        Assert.AreEqual(message, e.Message);
    }

    [TestMethod]
    [DataRow("2024-06-01T12:00:00+25:00")]
    [DataRow("2024-13-01T12:00:00+16:00")]
    [DataRow("2024-06-01T12:00:00+20")]
    public void AValueRefusedForAnotherReasonKeepsTheGeneralMessage(string text)
    {
        FormatException e = Assert.ThrowsExactly<FormatException>(() => JsonElementHelpers.ParseOffsetDateTime(Encoding.UTF8.GetBytes(text)));
        Assert.AreEqual("The JSON value is not in a supported OffsetDateTime format.", e.Message);

        using ParsedJsonDocument<JsonElement> doc = ParsedJsonDocument<JsonElement>.Parse("\"" + text + "\"");
        e = Assert.ThrowsExactly<FormatException>(() => doc.RootElement.GetDateTimeOffset());
        Assert.AreEqual(new FormatException().Message, e.Message);
    }

    [TestMethod]
    [DynamicData(nameof(JsonDateTimeTestData.UtcOffsetOutsideDateTimeOffsetRangeTests), typeof(JsonDateTimeTestData))]
    public void AValueWhoseOffsetADateTimeOffsetCannotHoldReadsAsEveryOtherTypeThatCan(string json)
    {
        DateTime expected = LocalTimeOfTheInstant(json);
        bool nodaTimeCanHold = Math.Abs(OffsetOf(json).TotalHours) <= 18;
        using ParsedJsonDocument<JsonElement> doc = ParsedJsonDocument<JsonElement>.Parse(json);
        using JsonWorkspace workspace = JsonWorkspace.Create();
        using JsonDocumentBuilder<JsonElement.Mutable> builder = doc.RootElement.CreateBuilder(workspace);

        foreach (bool mutable in new[] { false, true })
        {
            Assert.AreEqual(expected, mutable ? builder.RootElement.GetDateTime() : doc.RootElement.GetDateTime());
            Assert.IsFalse(mutable ? builder.RootElement.TryGetDateTimeOffset(out _) : doc.RootElement.TryGetDateTimeOffset(out _));
            Assert.AreEqual(nodaTimeCanHold, mutable ? builder.RootElement.TryGetOffsetDateTime(out _) : doc.RootElement.TryGetOffsetDateTime(out _));
        }
    }

    /// <summary>
    /// The local time of the instant a <c>date-time</c> with a numeric offset names, computed without the parsers
    /// under test.
    /// </summary>
    /// <param name="json">The quoted value.</param>
    /// <returns>The local time.</returns>
    internal static DateTime LocalTimeOfTheInstant(string json)
    {
        string text = json.Substring(1, json.Length - 2);
        DateTime local = DateTime.ParseExact(text.Substring(0, text.Length - 6), "yyyy-MM-dd'T'HH:mm:ss.FFFFFFF", CultureInfo.InvariantCulture);
        return DateTime.SpecifyKind(local - OffsetOf(json), DateTimeKind.Utc).ToLocalTime();
    }

    private static TimeSpan OffsetOf(string json)
    {
        string offset = json.Substring(json.Length - 7, 6);
        TimeSpan magnitude = TimeSpan.ParseExact(offset.Substring(1), "hh\\:mm", CultureInfo.InvariantCulture);
        return offset[0] == '-' ? -magnitude : magnitude;
    }

    private static byte[] Unquoted(string json) => Encoding.UTF8.GetBytes(json.Substring(1, json.Length - 2));
}