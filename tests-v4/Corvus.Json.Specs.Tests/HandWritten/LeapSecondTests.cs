// <copyright file="LeapSecondTests.cs" company="Endjin Limited">
// Copyright (c) Endjin Limited. All rights reserved.
// </copyright>

using Corvus.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NodaTime;

namespace Corvus.Json.Specs.Tests.HandWritten;

/// <summary>
/// Reads a leap second (a second of 60) through <c>HasLeapSecond()</c> and the <c>TryGetWithLeapSecond</c> accessors
/// of <see cref="JsonDateTime"/> and <see cref="JsonTime"/>, backed by a JSON element and by a string.
/// </summary>
[TestClass]
public class LeapSecondTests
{
    private static readonly LeapSecondOptions[] AllOptions = [LeapSecondOptions.NextDay, LeapSecondOptions.LastInstant, LeapSecondOptions.Truncate];

    [TestMethod]
    [DataRow("1998-12-31T23:59:60Z", 1998, 12, 31, 23, 59, 0, false)]
    [DataRow("1998-12-31T23:59:60Z", 1998, 12, 31, 23, 59, 0, true)]
    [DataRow("1998-12-31T15:59:60-08:00", 1998, 12, 31, 15, 59, -480, false)]
    [DataRow("1998-12-31T15:59:60-08:00", 1998, 12, 31, 15, 59, -480, true)]
    [DataRow("2017-01-01T01:29:60+01:30", 2017, 1, 1, 1, 29, 90, false)]
    [DataRow("2017-01-01T01:29:60+01:30", 2017, 1, 1, 1, 29, 90, true)]
    [DataRow("1998-12-31T23:59:60.5Z", 1998, 12, 31, 23, 59, 0, false)]
    [DataRow("1998-12-31T23:59:60.5Z", 1998, 12, 31, 23, 59, 0, true)]
    [DataRow("1972-06-30t23:59:60.1234567890123456789z", 1972, 6, 30, 23, 59, 0, false)]
    [DataRow("1972-06-30t23:59:60.1234567890123456789z", 1972, 6, 30, 23, 59, 0, true)]
    public void ADateTimeLeapSecondReadsAsTheOptionsSay(string text, int year, int month, int day, int hour, int minute, int offsetMinutes, bool stringBacked)
    {
        JsonDateTime value = DateTimeOf(text, stringBacked);
        var lastSecond = new OffsetDateTime(new LocalDateTime(year, month, day, hour, minute, 59), Offset.FromSeconds(offsetMinutes * 60));

        Assert.IsTrue(value.HasLeapSecond());
        Assert.IsFalse(value.TryGetDateTime(out _));

        foreach (LeapSecondOptions options in AllOptions)
        {
            OffsetDateTime expected = options switch
            {
                LeapSecondOptions.NextDay => lastSecond.PlusSeconds(1),
                LeapSecondOptions.LastInstant => lastSecond.PlusNanoseconds(999_999_999),
                _ => lastSecond,
            };

            Assert.IsTrue(value.TryGetWithLeapSecond(options, out OffsetDateTime result, out bool isLeapSecond), options.ToString());
            Assert.IsTrue(isLeapSecond, options.ToString());
            Assert.AreEqual(expected, result, options.ToString());
        }
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ADateTimeLeapSecondNextDayIsTheDayAsWritten(bool stringBacked)
    {
        JsonDateTime value = DateTimeOf("1998-12-31T15:59:60-08:00", stringBacked);
        Assert.IsTrue(value.TryGetWithLeapSecond(LeapSecondOptions.NextDay, out OffsetDateTime result, out bool isLeapSecond));
        Assert.IsTrue(isLeapSecond);
        Assert.AreEqual(new OffsetDateTime(new LocalDateTime(1998, 12, 31, 16, 0, 0), Offset.FromHours(-8)), result);
    }

    [TestMethod]
    [DataRow("23:59:60Z", 23, 59, 0, false)]
    [DataRow("23:59:60Z", 23, 59, 0, true)]
    [DataRow("15:59:60-08:00", 15, 59, -480, false)]
    [DataRow("15:59:60-08:00", 15, 59, -480, true)]
    [DataRow("00:29:60+00:30", 0, 29, 30, false)]
    [DataRow("00:29:60+00:30", 0, 29, 30, true)]
    [DataRow("23:59:60.75Z", 23, 59, 0, false)]
    [DataRow("23:59:60.75Z", 23, 59, 0, true)]
    public void ATimeLeapSecondReadsAsTheOptionsSay(string text, int hour, int minute, int offsetMinutes, bool stringBacked)
    {
        JsonTime value = TimeOf(text, stringBacked);
        var lastSecond = new LocalTime(hour, minute, 59);
        Offset offset = Offset.FromSeconds(offsetMinutes * 60);

        Assert.IsTrue(value.HasLeapSecond());
        Assert.IsFalse(value.TryGetTime(out _));

        foreach (LeapSecondOptions options in AllOptions)
        {
            LocalTime expected = options switch
            {
                LeapSecondOptions.NextDay => lastSecond.PlusSeconds(1),
                LeapSecondOptions.LastInstant => lastSecond.PlusNanoseconds(999_999_999),
                _ => lastSecond,
            };

            Assert.IsTrue(value.TryGetWithLeapSecond(options, out OffsetTime result, out bool isLeapSecond), options.ToString());
            Assert.IsTrue(isLeapSecond, options.ToString());
            Assert.AreEqual(new OffsetTime(expected, offset), result, options.ToString());

#if NET
            Assert.IsTrue(value.TryGetWithLeapSecond(options, out TimeOnly timeOnly, out isLeapSecond), options.ToString());
            Assert.IsTrue(isLeapSecond, options.ToString());
            Assert.AreEqual(new TimeOnly(expected.TickOfDay), timeOnly, options.ToString());
#endif
        }
    }

    [TestMethod]
    [DataRow("1998-12-31T23:59:59Z", false)]
    [DataRow("1998-12-31T23:59:59Z", true)]
    [DataRow("1998-12-31T15:59:59.5-08:00", false)]
    [DataRow("1998-12-31T15:59:59.5-08:00", true)]
    public void ADateTimeWithoutALeapSecondReadsAsTryGetDateTimeDoes(string text, bool stringBacked)
    {
        JsonDateTime value = DateTimeOf(text, stringBacked);
        Assert.IsFalse(value.HasLeapSecond());
        Assert.IsTrue(value.TryGetDateTime(out OffsetDateTime expected));

        foreach (LeapSecondOptions options in AllOptions)
        {
            Assert.IsTrue(value.TryGetWithLeapSecond(options, out OffsetDateTime result, out bool isLeapSecond));
            Assert.IsFalse(isLeapSecond);
            Assert.AreEqual(expected, result);
        }
    }

    [TestMethod]
    [DataRow("23:59:59Z", false)]
    [DataRow("23:59:59Z", true)]
    [DataRow("15:59:59.5-08:00", false)]
    [DataRow("15:59:59.5-08:00", true)]
    public void ATimeWithoutALeapSecondReadsAsTryGetTimeDoes(string text, bool stringBacked)
    {
        JsonTime value = TimeOf(text, stringBacked);
        Assert.IsFalse(value.HasLeapSecond());
        Assert.IsTrue(value.TryGetTime(out OffsetTime expected));

        foreach (LeapSecondOptions options in AllOptions)
        {
            Assert.IsTrue(value.TryGetWithLeapSecond(options, out OffsetTime result, out bool isLeapSecond));
            Assert.IsFalse(isLeapSecond);
            Assert.AreEqual(expected, result);

#if NET
            Assert.IsTrue(value.TryGetWithLeapSecond(options, out TimeOnly timeOnly, out isLeapSecond));
            Assert.IsFalse(isLeapSecond);
            Assert.AreEqual(new TimeOnly(expected.TickOfDay), timeOnly);
#endif
        }
    }

    [TestMethod]
    [DataRow("2020-12-31T23:59:60Z", false)]
    [DataRow("2020-12-31T23:59:60Z", true)]
    [DataRow("1998-12-31T23:58:60Z", false)]
    [DataRow("1998-12-31T23:58:60Z", true)]
    [DataRow("1998-12-31T23:59:60+01:00", false)]
    [DataRow("1998-12-31T23:59:60+01:00", true)]
    [DataRow("1998-12-31T23:59:60", false)]
    [DataRow("1998-12-31T23:59:60", true)]
    [DataRow("23:59:60Z", false)]
    [DataRow("23:59:60Z", true)]
    [DataRow("not a date", false)]
    [DataRow("not a date", true)]
    public void AnInvalidDateTimeIsNotRead(string text, bool stringBacked)
    {
        JsonDateTime value = DateTimeOf(text, stringBacked);
        Assert.IsFalse(value.HasLeapSecond());

        foreach (LeapSecondOptions options in AllOptions)
        {
            Assert.IsFalse(value.TryGetWithLeapSecond(options, out OffsetDateTime _, out bool isLeapSecond));
            Assert.IsFalse(isLeapSecond);
        }
    }

    [TestMethod]
    [DataRow("12:59:60Z", false)]
    [DataRow("12:59:60Z", true)]
    [DataRow("23:59:60+01:00", false)]
    [DataRow("23:59:60+01:00", true)]
    [DataRow("1998-12-31T23:59:60Z", false)]
    [DataRow("1998-12-31T23:59:60Z", true)]
    [DataRow("not a time", false)]
    [DataRow("not a time", true)]
    public void AnInvalidTimeIsNotRead(string text, bool stringBacked)
    {
        JsonTime value = TimeOf(text, stringBacked);
        Assert.IsFalse(value.HasLeapSecond());

        foreach (LeapSecondOptions options in AllOptions)
        {
            Assert.IsFalse(value.TryGetWithLeapSecond(options, out OffsetTime _, out bool isLeapSecond));
            Assert.IsFalse(isLeapSecond);
#if NET
            Assert.IsFalse(value.TryGetWithLeapSecond(options, out TimeOnly _, out isLeapSecond));
            Assert.IsFalse(isLeapSecond);
#endif
        }
    }

    [TestMethod]
    public void ANonStringHasNoLeapSecondAndIsNotRead()
    {
        var dateTime = JsonDateTime.Parse("60");
        Assert.IsFalse(dateTime.HasLeapSecond());
        Assert.IsFalse(dateTime.TryGetWithLeapSecond(LeapSecondOptions.NextDay, out OffsetDateTime _, out bool isLeapSecond));
        Assert.IsFalse(isLeapSecond);

        var time = JsonTime.Parse("null");
        Assert.IsFalse(time.HasLeapSecond());
        Assert.IsFalse(time.TryGetWithLeapSecond(LeapSecondOptions.NextDay, out OffsetTime _, out isLeapSecond));
        Assert.IsFalse(isLeapSecond);
    }

    [TestMethod]
    public void AnOptionsValueOutOfRangeThrows()
    {
        var dateTime = new JsonDateTime("1998-12-31T23:59:60Z");
        Assert.AreEqual("options", Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => dateTime.TryGetWithLeapSecond((LeapSecondOptions)3, out OffsetDateTime _, out bool _)).ParamName);

        var time = new JsonTime("23:59:59Z");
        Assert.AreEqual("options", Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => time.TryGetWithLeapSecond((LeapSecondOptions)(-1), out OffsetTime _, out bool _)).ParamName);
    }

    private static JsonDateTime DateTimeOf(string text, bool stringBacked)
    {
        return stringBacked ? new JsonDateTime(text) : JsonDateTime.Parse("\"" + text + "\"");
    }

    private static JsonTime TimeOf(string text, bool stringBacked)
    {
        return stringBacked ? new JsonTime(text) : JsonTime.Parse("\"" + text + "\"");
    }
}