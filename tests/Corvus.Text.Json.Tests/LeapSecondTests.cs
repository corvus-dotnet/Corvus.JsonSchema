// <copyright file="LeapSecondTests.cs" company="Endjin Limited">
// Copyright (c) Endjin Limited. All rights reserved.
// </copyright>

using System;
using Corvus.Text.Json;
using Corvus.Text.Json.Internal;
using Generated = Corvus.Text.Json.Tests.GeneratedModels.Draft202012;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NodaTime;

namespace Corvus.Text.Json.Tests;

/// <summary>
/// Reads a leap second through <see cref="JsonElement.HasLeapSecond"/> and the <c>TryGetWithLeapSecond</c> accessors of
/// <see cref="JsonElement"/> and <see cref="JsonElement.Mutable"/>.
/// </summary>
/// <remarks>
/// Each expected value is what the plain accessor gives for the text the leap second reads as, so the tests hold in
/// any local time zone (a <see cref="DateTime"/> with a numeric offset reads as local time).
/// </remarks>
[TestClass]
public class LeapSecondTests
{
    private static readonly LeapSecondOptions[] AllOptions = [LeapSecondOptions.NextDay, LeapSecondOptions.LastInstant, LeapSecondOptions.Truncate];

    [TestMethod]
    [DataRow("\"1998-12-31T23:59:60Z\"", "1999-01-01T00:00:00Z", "1998-12-31T23:59:59.999999999Z", "1998-12-31T23:59:59Z", false)]
    [DataRow("\"1998-12-31T23:59:60Z\"", "1999-01-01T00:00:00Z", "1998-12-31T23:59:59.999999999Z", "1998-12-31T23:59:59Z", true)]
    [DataRow("\"1998-12-31T15:59:60-08:00\"", "1998-12-31T16:00:00-08:00", "1998-12-31T15:59:59.999999999-08:00", "1998-12-31T15:59:59-08:00", false)]
    [DataRow("\"1998-12-31T15:59:60-08:00\"", "1998-12-31T16:00:00-08:00", "1998-12-31T15:59:59.999999999-08:00", "1998-12-31T15:59:59-08:00", true)]
    [DataRow("\"2017-01-01T01:29:60+01:30\"", "2017-01-01T01:30:00+01:30", "2017-01-01T01:29:59.999999999+01:30", "2017-01-01T01:29:59+01:30", false)]
    [DataRow("\"2017-01-01T01:29:60+01:30\"", "2017-01-01T01:30:00+01:30", "2017-01-01T01:29:59.999999999+01:30", "2017-01-01T01:29:59+01:30", true)]
    [DataRow("\"1998-12-31T23:59:60.5Z\"", "1999-01-01T00:00:00Z", "1998-12-31T23:59:59.999999999Z", "1998-12-31T23:59:59Z", false)]
    [DataRow("\"1998-12-31T23:59:60.5Z\"", "1999-01-01T00:00:00Z", "1998-12-31T23:59:59.999999999Z", "1998-12-31T23:59:59Z", true)]
    [DataRow("\"1972-06-30T23:59:60.1234567890123456789012Z\"", "1972-07-01T00:00:00Z", "1972-06-30T23:59:59.999999999Z", "1972-06-30T23:59:59Z", false)]
    [DataRow("\"1972-06-30T23:59:60.1234567890123456789012Z\"", "1972-07-01T00:00:00Z", "1972-06-30T23:59:59.999999999Z", "1972-06-30T23:59:59Z", true)]
    [DataRow("\"2016-12-31T23:59:60\\u005A\"", "2017-01-01T00:00:00Z", "2016-12-31T23:59:59.999999999Z", "2016-12-31T23:59:59Z", false)]
    [DataRow("\"2016-12-31T23:59:60\\u005A\"", "2017-01-01T00:00:00Z", "2016-12-31T23:59:59.999999999Z", "2016-12-31T23:59:59Z", true)]
    public void DateTimeLeapSecondReadsAsTheOptionsSay(string json, string nextDay, string lastInstant, string truncate, bool mutable)
    {
        foreach (LeapSecondOptions options in AllOptions)
        {
            string expected = options switch
            {
                LeapSecondOptions.NextDay => nextDay,
                LeapSecondOptions.LastInstant => lastInstant,
                _ => truncate,
            };

            using ParsedJsonDocument<JsonElement> expectedDoc = ParsedJsonDocument<JsonElement>.Parse("\"" + expected + "\"");
            JsonElement expectedElement = expectedDoc.RootElement;

            Assert.IsTrue(HasLeapSecond(json, mutable), $"HasLeapSecond {json}");

            (bool ok, OffsetDateTime offsetDateTime, bool isLeapSecond) = ReadOffsetDateTime(json, options, mutable);
            Assert.IsTrue(ok, $"OffsetDateTime {json} {options}");
            Assert.IsTrue(isLeapSecond, $"OffsetDateTime isLeapSecond {json} {options}");
            Assert.AreEqual(expectedElement.GetOffsetDateTime(), offsetDateTime, $"OffsetDateTime {json} {options}");

            (ok, DateTimeOffset dateTimeOffset, isLeapSecond) = ReadDateTimeOffset(json, options, mutable);
            Assert.IsTrue(ok, $"DateTimeOffset {json} {options}");
            Assert.IsTrue(isLeapSecond, $"DateTimeOffset isLeapSecond {json} {options}");
            Assert.AreEqual(expectedElement.GetDateTimeOffset(), dateTimeOffset, $"DateTimeOffset {json} {options}");
            Assert.AreEqual(expectedElement.GetDateTimeOffset().Offset, dateTimeOffset.Offset, $"DateTimeOffset offset {json} {options}");

            (ok, DateTime dateTime, isLeapSecond) = ReadDateTime(json, options, mutable);
            Assert.IsTrue(ok, $"DateTime {json} {options}");
            Assert.IsTrue(isLeapSecond, $"DateTime isLeapSecond {json} {options}");
            Assert.AreEqual(expectedElement.GetDateTime(), dateTime, $"DateTime {json} {options}");
            Assert.AreEqual(expectedElement.GetDateTime().Kind, dateTime.Kind, $"DateTime kind {json} {options}");

            (ok, _, isLeapSecond) = ReadOffsetTime(json, options, mutable);
            Assert.IsFalse(ok, $"OffsetTime {json} {options}");
            Assert.IsFalse(isLeapSecond, $"OffsetTime isLeapSecond {json} {options}");
        }
    }

    [TestMethod]
    [DataRow("\"1998-12-31T23:59:60Z\"", "1999-01-01T00:00:00.0000000Z")]
    [DataRow("\"1998-12-31T15:59:60-08:00\"", "1998-12-31T16:00:00.0000000-08:00")]
    public void DateTimeLeapSecondNextDayIsTheDayAsWritten(string json, string expected)
    {
        (bool ok, OffsetDateTime value, bool isLeapSecond) = ReadOffsetDateTime(json, LeapSecondOptions.NextDay, mutable: false);
        Assert.IsTrue(ok);
        Assert.IsTrue(isLeapSecond);
        Assert.AreEqual(expected, JsonElementHelpersFormat(value));
    }

    [TestMethod]
    [DataRow("\"1998-12-31T23:59:60Z\"", 1999, 1, 1, 0, 0, 0, 0L)]
    [DataRow("\"1998-12-31T23:59:60.5Z\"", 1999, 1, 1, 0, 0, 0, 0L)]
    public void DateTimeUtcLeapSecondNextDayReadsAsAUtcDateTime(string json, int year, int month, int day, int hour, int minute, int second, long ticks)
    {
        (bool ok, DateTime value, bool isLeapSecond) = ReadDateTime(json, LeapSecondOptions.NextDay, mutable: false);
        Assert.IsTrue(ok);
        Assert.IsTrue(isLeapSecond);
        Assert.AreEqual(new DateTime(year, month, day, hour, minute, second, DateTimeKind.Utc).AddTicks(ticks), value);
        Assert.AreEqual(DateTimeKind.Utc, value.Kind);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void DateTimeLeapSecondLastInstantIsTheLastTickOrNanosecond(bool mutable)
    {
        const string json = "\"1998-12-31T23:59:60.25Z\"";

        (bool ok, OffsetDateTime offsetDateTime, bool isLeapSecond) = ReadOffsetDateTime(json, LeapSecondOptions.LastInstant, mutable);
        Assert.IsTrue(ok);
        Assert.IsTrue(isLeapSecond);
        Assert.AreEqual(new LocalDateTime(1998, 12, 31, 23, 59, 59).PlusNanoseconds(999_999_999).WithOffset(Offset.Zero), offsetDateTime);

        (ok, DateTimeOffset dateTimeOffset, isLeapSecond) = ReadDateTimeOffset(json, LeapSecondOptions.LastInstant, mutable);
        Assert.IsTrue(ok);
        Assert.IsTrue(isLeapSecond);
        Assert.AreEqual(new DateTimeOffset(1998, 12, 31, 23, 59, 59, TimeSpan.Zero).AddTicks(9_999_999), dateTimeOffset);

        (ok, DateTime dateTime, isLeapSecond) = ReadDateTime(json, LeapSecondOptions.LastInstant, mutable);
        Assert.IsTrue(ok);
        Assert.IsTrue(isLeapSecond);
        Assert.AreEqual(new DateTime(1998, 12, 31, 23, 59, 59, DateTimeKind.Utc).AddTicks(9_999_999), dateTime);
        Assert.AreEqual(DateTimeKind.Utc, dateTime.Kind);
    }

    [TestMethod]
    [DataRow("\"23:59:60Z\"", "00:00:00Z", "23:59:59.999999999Z", "23:59:59Z", false)]
    [DataRow("\"23:59:60Z\"", "00:00:00Z", "23:59:59.999999999Z", "23:59:59Z", true)]
    [DataRow("\"15:59:60-08:00\"", "16:00:00-08:00", "15:59:59.999999999-08:00", "15:59:59-08:00", false)]
    [DataRow("\"15:59:60-08:00\"", "16:00:00-08:00", "15:59:59.999999999-08:00", "15:59:59-08:00", true)]
    [DataRow("\"00:29:60+00:30\"", "00:30:00+00:30", "00:29:59.999999999+00:30", "00:29:59+00:30", false)]
    [DataRow("\"00:29:60+00:30\"", "00:30:00+00:30", "00:29:59.999999999+00:30", "00:29:59+00:30", true)]
    [DataRow("\"23:59:60.75Z\"", "00:00:00Z", "23:59:59.999999999Z", "23:59:59Z", false)]
    [DataRow("\"23:59:60.75Z\"", "00:00:00Z", "23:59:59.999999999Z", "23:59:59Z", true)]
    [DataRow("\"23:59:60\\u005A\"", "00:00:00Z", "23:59:59.999999999Z", "23:59:59Z", false)]
    [DataRow("\"23:59:60\\u005A\"", "00:00:00Z", "23:59:59.999999999Z", "23:59:59Z", true)]
    public void TimeLeapSecondReadsAsTheOptionsSay(string json, string nextDay, string lastInstant, string truncate, bool mutable)
    {
        foreach (LeapSecondOptions options in AllOptions)
        {
            string expected = options switch
            {
                LeapSecondOptions.NextDay => nextDay,
                LeapSecondOptions.LastInstant => lastInstant,
                _ => truncate,
            };

            using ParsedJsonDocument<JsonElement> expectedDoc = ParsedJsonDocument<JsonElement>.Parse("\"" + expected + "\"");

            Assert.IsTrue(HasLeapSecond(json, mutable), $"HasLeapSecond {json}");

            (bool ok, OffsetTime offsetTime, bool isLeapSecond) = ReadOffsetTime(json, options, mutable);
            Assert.IsTrue(ok, $"OffsetTime {json} {options}");
            Assert.IsTrue(isLeapSecond, $"OffsetTime isLeapSecond {json} {options}");
            Assert.AreEqual(expectedDoc.RootElement.GetOffsetTime(), offsetTime, $"OffsetTime {json} {options}");

            (ok, _, isLeapSecond) = ReadOffsetDateTime(json, options, mutable);
            Assert.IsFalse(ok, $"OffsetDateTime {json} {options}");
            Assert.IsFalse(isLeapSecond, $"OffsetDateTime isLeapSecond {json} {options}");

            (ok, _, isLeapSecond) = ReadDateTimeOffset(json, options, mutable);
            Assert.IsFalse(ok, $"DateTimeOffset {json} {options}");
            Assert.IsFalse(isLeapSecond, $"DateTimeOffset isLeapSecond {json} {options}");

            (ok, _, isLeapSecond) = ReadDateTime(json, options, mutable);
            Assert.IsFalse(ok, $"DateTime {json} {options}");
            Assert.IsFalse(isLeapSecond, $"DateTime isLeapSecond {json} {options}");
        }
    }

    [TestMethod]
    [DataRow("\"1998-12-31T23:59:59Z\"", false)]
    [DataRow("\"1998-12-31T23:59:59Z\"", true)]
    [DataRow("\"1998-12-31T15:59:59.5-08:00\"", false)]
    [DataRow("\"1998-12-31T15:59:59.5-08:00\"", true)]
    public void DateTimeWithoutALeapSecondReadsAsTheAccessorsDo(string json, bool mutable)
    {
        using ParsedJsonDocument<JsonElement> doc = ParsedJsonDocument<JsonElement>.Parse(json);
        JsonElement element = doc.RootElement;

        Assert.IsFalse(HasLeapSecond(json, mutable));

        foreach (LeapSecondOptions options in AllOptions)
        {
            (bool ok, OffsetDateTime offsetDateTime, bool isLeapSecond) = ReadOffsetDateTime(json, options, mutable);
            Assert.IsTrue(ok);
            Assert.IsFalse(isLeapSecond);
            Assert.AreEqual(element.GetOffsetDateTime(), offsetDateTime);

            (ok, DateTimeOffset dateTimeOffset, isLeapSecond) = ReadDateTimeOffset(json, options, mutable);
            Assert.IsTrue(ok);
            Assert.IsFalse(isLeapSecond);
            Assert.AreEqual(element.GetDateTimeOffset(), dateTimeOffset);

            (ok, DateTime dateTime, isLeapSecond) = ReadDateTime(json, options, mutable);
            Assert.IsTrue(ok);
            Assert.IsFalse(isLeapSecond);
            Assert.AreEqual(element.GetDateTime(), dateTime);
            Assert.AreEqual(element.GetDateTime().Kind, dateTime.Kind);
        }
    }

    [TestMethod]
    [DataRow("\"23:59:59Z\"", false)]
    [DataRow("\"23:59:59Z\"", true)]
    [DataRow("\"15:59:59.5-08:00\"", false)]
    [DataRow("\"15:59:59.5-08:00\"", true)]
    public void TimeWithoutALeapSecondReadsAsTheAccessorsDo(string json, bool mutable)
    {
        using ParsedJsonDocument<JsonElement> doc = ParsedJsonDocument<JsonElement>.Parse(json);

        Assert.IsFalse(HasLeapSecond(json, mutable));

        foreach (LeapSecondOptions options in AllOptions)
        {
            (bool ok, OffsetTime offsetTime, bool isLeapSecond) = ReadOffsetTime(json, options, mutable);
            Assert.IsTrue(ok);
            Assert.IsFalse(isLeapSecond);
            Assert.AreEqual(doc.RootElement.GetOffsetTime(), offsetTime);
        }
    }

    [TestMethod]
    [DataRow("\"2020-12-31T23:59:60Z\"", false)]
    [DataRow("\"2020-12-31T23:59:60Z\"", true)]
    [DataRow("\"1998-12-31T23:58:60Z\"", false)]
    [DataRow("\"1998-12-31T23:58:60Z\"", true)]
    [DataRow("\"1998-12-31T23:59:60+01:00\"", false)]
    [DataRow("\"1998-12-31T23:59:60+01:00\"", true)]
    [DataRow("\"1998-12-31T23:59:61Z\"", false)]
    [DataRow("\"1998-12-31T23:59:61Z\"", true)]
    [DataRow("\"1998-12-31T23:59:60\"", false)]
    [DataRow("\"1998-12-31T23:59:60\"", true)]
    [DataRow("\"1998-12-31T23:59:60.Z\"", false)]
    [DataRow("\"1998-12-31T23:59:60.Z\"", true)]
    [DataRow("\"12:59:60Z\"", false)]
    [DataRow("\"12:59:60Z\"", true)]
    [DataRow("\"23:59:60+01:00\"", false)]
    [DataRow("\"23:59:60+01:00\"", true)]
    [DataRow("\"not a date\"", false)]
    [DataRow("\"not a date\"", true)]
    [DataRow("\"\"", false)]
    [DataRow("\"\"", true)]
    public void AnInvalidValueIsNotRead(string json, bool mutable)
    {
        Assert.IsFalse(HasLeapSecond(json, mutable));

        foreach (LeapSecondOptions options in AllOptions)
        {
            (bool ok, _, bool isLeapSecond) = ReadOffsetDateTime(json, options, mutable);
            Assert.IsFalse(ok, $"OffsetDateTime {options}");
            Assert.IsFalse(isLeapSecond, $"OffsetDateTime isLeapSecond {options}");

            (ok, _, isLeapSecond) = ReadDateTimeOffset(json, options, mutable);
            Assert.IsFalse(ok, $"DateTimeOffset {options}");
            Assert.IsFalse(isLeapSecond, $"DateTimeOffset isLeapSecond {options}");

            (ok, _, isLeapSecond) = ReadDateTime(json, options, mutable);
            Assert.IsFalse(ok, $"DateTime {options}");
            Assert.IsFalse(isLeapSecond, $"DateTime isLeapSecond {options}");

            (ok, _, isLeapSecond) = ReadOffsetTime(json, options, mutable);
            Assert.IsFalse(ok, $"OffsetTime {options}");
            Assert.IsFalse(isLeapSecond, $"OffsetTime isLeapSecond {options}");
        }
    }

    [TestMethod]
    [DataRow("60")]
    [DataRow("null")]
    [DataRow("[\"1998-12-31T23:59:60Z\"]")]
    public void ANonStringHasNoLeapSecondAndCannotBeRead(string json)
    {
        using ParsedJsonDocument<JsonElement> doc = ParsedJsonDocument<JsonElement>.Parse(json);
        JsonElement element = doc.RootElement;

        Assert.IsFalse(element.HasLeapSecond());
        Assert.ThrowsExactly<InvalidOperationException>(() => element.TryGetWithLeapSecond(LeapSecondOptions.NextDay, out OffsetDateTime _, out bool _));
        Assert.ThrowsExactly<InvalidOperationException>(() => element.TryGetWithLeapSecond(LeapSecondOptions.NextDay, out DateTimeOffset _, out bool _));
        Assert.ThrowsExactly<InvalidOperationException>(() => element.TryGetWithLeapSecond(LeapSecondOptions.NextDay, out DateTime _, out bool _));
        Assert.ThrowsExactly<InvalidOperationException>(() => element.TryGetWithLeapSecond(LeapSecondOptions.NextDay, out OffsetTime _, out bool _));

        using JsonWorkspace workspace = JsonWorkspace.Create();
        using JsonDocumentBuilder<JsonElement.Mutable> builder = element.CreateBuilder(workspace);
        JsonElement.Mutable mutable = builder.RootElement;

        Assert.IsFalse(mutable.HasLeapSecond());
        Assert.ThrowsExactly<InvalidOperationException>(() => mutable.TryGetWithLeapSecond(LeapSecondOptions.NextDay, out OffsetDateTime _, out bool _));
        Assert.ThrowsExactly<InvalidOperationException>(() => mutable.TryGetWithLeapSecond(LeapSecondOptions.NextDay, out DateTimeOffset _, out bool _));
        Assert.ThrowsExactly<InvalidOperationException>(() => mutable.TryGetWithLeapSecond(LeapSecondOptions.NextDay, out DateTime _, out bool _));
        Assert.ThrowsExactly<InvalidOperationException>(() => mutable.TryGetWithLeapSecond(LeapSecondOptions.NextDay, out OffsetTime _, out bool _));
    }

    [TestMethod]
    [DataRow("\"1998-12-31T23:59:60Z\"")]
    [DataRow("\"1998-12-31T23:59:59Z\"")]
    [DataRow("\"23:59:60Z\"")]
    public void AnOptionsValueOutOfRangeThrows(string json)
    {
        using ParsedJsonDocument<JsonElement> doc = ParsedJsonDocument<JsonElement>.Parse(json);
        JsonElement element = doc.RootElement;
        const LeapSecondOptions invalid = (LeapSecondOptions)3;

        Assert.AreEqual("options", Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => element.TryGetWithLeapSecond(invalid, out OffsetDateTime _, out bool _)).ParamName);
        Assert.AreEqual("options", Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => element.TryGetWithLeapSecond(invalid, out DateTimeOffset _, out bool _)).ParamName);
        Assert.AreEqual("options", Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => element.TryGetWithLeapSecond(invalid, out DateTime _, out bool _)).ParamName);
        Assert.AreEqual("options", Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => element.TryGetWithLeapSecond((LeapSecondOptions)(-1), out OffsetTime _, out bool _)).ParamName);
    }

    [TestMethod]
    public void TheExistingAccessorsStillRefuseALeapSecond()
    {
        using ParsedJsonDocument<JsonElement> dateTimeDoc = ParsedJsonDocument<JsonElement>.Parse("\"1998-12-31T23:59:60Z\"");
        JsonElement dateTime = dateTimeDoc.RootElement;
        Assert.IsFalse(dateTime.TryGetOffsetDateTime(out _));
        Assert.IsFalse(dateTime.TryGetDateTimeOffset(out _));
        Assert.IsFalse(dateTime.TryGetDateTime(out _));
        Assert.ThrowsExactly<FormatException>(() => dateTime.GetOffsetDateTime());
        Assert.ThrowsExactly<FormatException>(() => dateTime.GetDateTimeOffset());
        Assert.ThrowsExactly<FormatException>(() => dateTime.GetDateTime());

        using ParsedJsonDocument<JsonElement> timeDoc = ParsedJsonDocument<JsonElement>.Parse("\"23:59:60Z\"");
        JsonElement time = timeDoc.RootElement;
        Assert.IsFalse(time.TryGetOffsetTime(out _));
        Assert.ThrowsExactly<FormatException>(() => time.GetOffsetTime());
    }

    [TestMethod]
    public void AValueSetInABuilderIsRead()
    {
        using JsonWorkspace workspace = JsonWorkspace.Create();
        using ParsedJsonDocument<JsonElement> doc = ParsedJsonDocument<JsonElement>.Parse("""{"at":"2000-01-01T00:00:00Z"}""");
        using JsonDocumentBuilder<JsonElement.Mutable> builder = doc.RootElement.CreateBuilder(workspace);
        JsonElement.Mutable root = builder.RootElement;
        root.SetProperty("at"u8, "2008-12-31T23:59:60Z");

        JsonElement.Mutable at = root.GetProperty("at"u8);
        Assert.IsTrue(at.HasLeapSecond());
        Assert.IsTrue(at.TryGetWithLeapSecond(LeapSecondOptions.NextDay, out OffsetDateTime value, out bool isLeapSecond));
        Assert.IsTrue(isLeapSecond);
        Assert.AreEqual(new LocalDateTime(2009, 1, 1, 0, 0, 0).WithOffset(Offset.Zero), value);
    }

    [TestMethod]
    [DataRow("\"1998-12-31t23:59:60z\"", "\"1998-12-31t23:59:59z\"")]
    [DataRow("\"1998-12-31T23:59:60z\"", "\"1998-12-31T23:59:59z\"")]
    [DataRow("\"1998-12-31t23:59:60Z\"", "\"1998-12-31t23:59:59Z\"")]
    public void ALowercaseLeapSecondReadsAsTheAccessorsReadTheSecondBefore(string json, string secondBefore)
    {
        using ParsedJsonDocument<JsonElement> beforeDoc = ParsedJsonDocument<JsonElement>.Parse(secondBefore);
        JsonElement before = beforeDoc.RootElement;
        Assert.IsTrue(HasLeapSecond(json, mutable: false));

        (bool ok, OffsetDateTime offsetDateTime, bool isLeapSecond) = ReadOffsetDateTime(json, LeapSecondOptions.Truncate, mutable: false);
        Assert.AreEqual(before.TryGetOffsetDateTime(out OffsetDateTime expectedOffsetDateTime), ok);
        Assert.AreEqual(ok, isLeapSecond);
        Assert.AreEqual(expectedOffsetDateTime, offsetDateTime);

        (ok, DateTimeOffset dateTimeOffset, isLeapSecond) = ReadDateTimeOffset(json, LeapSecondOptions.Truncate, mutable: false);
        Assert.AreEqual(before.TryGetDateTimeOffset(out DateTimeOffset expectedDateTimeOffset), ok);
        Assert.AreEqual(ok, isLeapSecond);
        Assert.AreEqual(expectedDateTimeOffset, dateTimeOffset);

        (ok, DateTime dateTime, isLeapSecond) = ReadDateTime(json, LeapSecondOptions.Truncate, mutable: false);
        Assert.AreEqual(before.TryGetDateTime(out DateTime expectedDateTime), ok);
        Assert.AreEqual(ok, isLeapSecond);
        Assert.AreEqual(expectedDateTime, dateTime);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AGeneratedDateTimeReadsALeapSecond(bool mutable)
    {
        using ParsedJsonDocument<Generated.JsonDateTime> doc = ParsedJsonDocument<Generated.JsonDateTime>.Parse("\"1998-12-31T15:59:60-08:00\"");
        using ParsedJsonDocument<Generated.JsonDateTime> notLeapDoc = ParsedJsonDocument<Generated.JsonDateTime>.Parse("\"1998-12-31T15:59:59-08:00\"");
        using JsonWorkspace workspace = JsonWorkspace.Create();
        using JsonDocumentBuilder<Generated.JsonDateTime.Mutable> builder = doc.RootElement.CreateBuilder(workspace);
        using JsonDocumentBuilder<Generated.JsonDateTime.Mutable> notLeapBuilder = notLeapDoc.RootElement.CreateBuilder(workspace);
        var lastSecond = new LocalDateTime(1998, 12, 31, 15, 59, 59).WithOffset(Offset.FromHours(-8));

        Assert.IsTrue(mutable ? builder.RootElement.HasLeapSecond() : doc.RootElement.HasLeapSecond());
        Assert.IsFalse(mutable ? notLeapBuilder.RootElement.HasLeapSecond() : notLeapDoc.RootElement.HasLeapSecond());
        Assert.IsFalse(mutable ? builder.RootElement.TryGetValue(out OffsetDateTime _) : doc.RootElement.TryGetValue(out OffsetDateTime _));

        foreach (LeapSecondOptions options in AllOptions)
        {
            OffsetDateTime expected = options switch
            {
                LeapSecondOptions.NextDay => lastSecond.PlusSeconds(1),
                LeapSecondOptions.LastInstant => lastSecond.PlusNanoseconds(999_999_999),
                _ => lastSecond,
            };

            OffsetDateTime value;
            bool isLeapSecond;
            Assert.IsTrue(
                mutable
                    ? builder.RootElement.TryGetWithLeapSecond(options, out value, out isLeapSecond)
                    : doc.RootElement.TryGetWithLeapSecond(options, out value, out isLeapSecond),
                options.ToString());
            Assert.IsTrue(isLeapSecond, options.ToString());
            Assert.AreEqual(expected, value, options.ToString());

            Assert.IsTrue(
                mutable
                    ? notLeapBuilder.RootElement.TryGetWithLeapSecond(options, out value, out isLeapSecond)
                    : notLeapDoc.RootElement.TryGetWithLeapSecond(options, out value, out isLeapSecond),
                options.ToString());
            Assert.IsFalse(isLeapSecond, options.ToString());
            Assert.AreEqual(lastSecond, value, options.ToString());
        }
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AGeneratedTimeReadsALeapSecond(bool mutable)
    {
        using ParsedJsonDocument<Generated.JsonTime> doc = ParsedJsonDocument<Generated.JsonTime>.Parse("\"23:59:60.5Z\"");
        using ParsedJsonDocument<Generated.JsonTime> invalidDoc = ParsedJsonDocument<Generated.JsonTime>.Parse("\"22:59:60Z\"");
        using JsonWorkspace workspace = JsonWorkspace.Create();
        using JsonDocumentBuilder<Generated.JsonTime.Mutable> builder = doc.RootElement.CreateBuilder(workspace);
        using JsonDocumentBuilder<Generated.JsonTime.Mutable> invalidBuilder = invalidDoc.RootElement.CreateBuilder(workspace);
        var lastSecond = new LocalTime(23, 59, 59);

        Assert.IsTrue(mutable ? builder.RootElement.HasLeapSecond() : doc.RootElement.HasLeapSecond());
        Assert.IsFalse(mutable ? invalidBuilder.RootElement.HasLeapSecond() : invalidDoc.RootElement.HasLeapSecond());

        foreach (LeapSecondOptions options in AllOptions)
        {
            LocalTime expected = options switch
            {
                LeapSecondOptions.NextDay => LocalTime.Midnight,
                LeapSecondOptions.LastInstant => lastSecond.PlusNanoseconds(999_999_999),
                _ => lastSecond,
            };

            OffsetTime value;
            bool isLeapSecond;
            Assert.IsTrue(
                mutable
                    ? builder.RootElement.TryGetWithLeapSecond(options, out value, out isLeapSecond)
                    : doc.RootElement.TryGetWithLeapSecond(options, out value, out isLeapSecond),
                options.ToString());
            Assert.IsTrue(isLeapSecond, options.ToString());
            Assert.AreEqual(new OffsetTime(expected, Offset.Zero), value, options.ToString());

            Assert.IsFalse(
                mutable
                    ? invalidBuilder.RootElement.TryGetWithLeapSecond(options, out value, out isLeapSecond)
                    : invalidDoc.RootElement.TryGetWithLeapSecond(options, out value, out isLeapSecond),
                options.ToString());
            Assert.IsFalse(isLeapSecond, options.ToString());
        }
    }

    [TestMethod]
    public void PropertiesNamedLikeTheFormatMethodsTakeAValueSuffix()
    {
        using ParsedJsonDocument<Generated.FormatMemberNames> obj =
            ParsedJsonDocument<Generated.FormatMemberNames>.Parse("{\"hasLeapSecond\":true,\"tryGetWithLeapSecond\":\"x\",\"tryGetValue\":\"y\"}");
        Assert.AreEqual(JsonValueKind.True, obj.RootElement.HasLeapSecondValue.ValueKind);
        Assert.AreEqual("x", obj.RootElement.TryGetWithLeapSecondValue.ToString());
        Assert.AreEqual("y", obj.RootElement.TryGetValueValue.ToString());

        using ParsedJsonDocument<Generated.FormatMemberNames> text =
            ParsedJsonDocument<Generated.FormatMemberNames>.Parse("\"1998-12-31T23:59:60Z\"");
        Assert.IsTrue(text.RootElement.HasLeapSecond());
        Assert.IsFalse(text.RootElement.TryGetValue(out OffsetDateTime _));
        Assert.IsTrue(text.RootElement.TryGetWithLeapSecond(LeapSecondOptions.NextDay, out OffsetDateTime value, out bool isLeapSecond));
        Assert.IsTrue(isLeapSecond);
        Assert.AreEqual(new LocalDateTime(1999, 1, 1, 0, 0, 0).WithOffset(Offset.Zero), value);
    }

    private static string JsonElementHelpersFormat(OffsetDateTime value)
    {
        Span<byte> buffer = stackalloc byte[64];
        Assert.IsTrue(JsonElementHelpers.TryFormatOffsetDateTime(value, buffer, out int written));
        return JsonReaderHelper.TranscodeHelper(buffer.Slice(0, written));
    }

    private static bool HasLeapSecond(string json, bool mutable)
    {
        using ParsedJsonDocument<JsonElement> doc = ParsedJsonDocument<JsonElement>.Parse(json);
        if (!mutable)
        {
            return doc.RootElement.HasLeapSecond();
        }

        using JsonWorkspace workspace = JsonWorkspace.Create();
        using JsonDocumentBuilder<JsonElement.Mutable> builder = doc.RootElement.CreateBuilder(workspace);
        return builder.RootElement.HasLeapSecond();
    }

    private static (bool Ok, OffsetDateTime Value, bool IsLeapSecond) ReadOffsetDateTime(string json, LeapSecondOptions options, bool mutable)
    {
        using ParsedJsonDocument<JsonElement> doc = ParsedJsonDocument<JsonElement>.Parse(json);
        if (!mutable)
        {
            bool ok = doc.RootElement.TryGetWithLeapSecond(options, out OffsetDateTime value, out bool isLeapSecond);
            return (ok, value, isLeapSecond);
        }

        using JsonWorkspace workspace = JsonWorkspace.Create();
        using JsonDocumentBuilder<JsonElement.Mutable> builder = doc.RootElement.CreateBuilder(workspace);
        bool mutableOk = builder.RootElement.TryGetWithLeapSecond(options, out OffsetDateTime mutableValue, out bool mutableIsLeapSecond);
        return (mutableOk, mutableValue, mutableIsLeapSecond);
    }

    private static (bool Ok, DateTimeOffset Value, bool IsLeapSecond) ReadDateTimeOffset(string json, LeapSecondOptions options, bool mutable)
    {
        using ParsedJsonDocument<JsonElement> doc = ParsedJsonDocument<JsonElement>.Parse(json);
        if (!mutable)
        {
            bool ok = doc.RootElement.TryGetWithLeapSecond(options, out DateTimeOffset value, out bool isLeapSecond);
            return (ok, value, isLeapSecond);
        }

        using JsonWorkspace workspace = JsonWorkspace.Create();
        using JsonDocumentBuilder<JsonElement.Mutable> builder = doc.RootElement.CreateBuilder(workspace);
        bool mutableOk = builder.RootElement.TryGetWithLeapSecond(options, out DateTimeOffset mutableValue, out bool mutableIsLeapSecond);
        return (mutableOk, mutableValue, mutableIsLeapSecond);
    }

    private static (bool Ok, DateTime Value, bool IsLeapSecond) ReadDateTime(string json, LeapSecondOptions options, bool mutable)
    {
        using ParsedJsonDocument<JsonElement> doc = ParsedJsonDocument<JsonElement>.Parse(json);
        if (!mutable)
        {
            bool ok = doc.RootElement.TryGetWithLeapSecond(options, out DateTime value, out bool isLeapSecond);
            return (ok, value, isLeapSecond);
        }

        using JsonWorkspace workspace = JsonWorkspace.Create();
        using JsonDocumentBuilder<JsonElement.Mutable> builder = doc.RootElement.CreateBuilder(workspace);
        bool mutableOk = builder.RootElement.TryGetWithLeapSecond(options, out DateTime mutableValue, out bool mutableIsLeapSecond);
        return (mutableOk, mutableValue, mutableIsLeapSecond);
    }

    private static (bool Ok, OffsetTime Value, bool IsLeapSecond) ReadOffsetTime(string json, LeapSecondOptions options, bool mutable)
    {
        using ParsedJsonDocument<JsonElement> doc = ParsedJsonDocument<JsonElement>.Parse(json);
        if (!mutable)
        {
            bool ok = doc.RootElement.TryGetWithLeapSecond(options, out OffsetTime value, out bool isLeapSecond);
            return (ok, value, isLeapSecond);
        }

        using JsonWorkspace workspace = JsonWorkspace.Create();
        using JsonDocumentBuilder<JsonElement.Mutable> builder = doc.RootElement.CreateBuilder(workspace);
        bool mutableOk = builder.RootElement.TryGetWithLeapSecond(options, out OffsetTime mutableValue, out bool mutableIsLeapSecond);
        return (mutableOk, mutableValue, mutableIsLeapSecond);
    }
}