using System;
using System.Collections.Generic;
using NetWasm.UI;
using NetWasm.UI.BareComponents.Forms;
using NetWasm.UI.BareComponents.Date;
using NetWasm.UI.Reactive;
using NetWasm.UI.Testing;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents.Tests;

/// <summary>
/// Covers <see cref="DateField"/> and its parts: segment rendering and ARIA, typing across
/// segments with focus advance, arrow navigation, increment/decrement with day clamping,
/// Backspace/Delete, incomplete/invalid composition, min/max, the controlled value triple,
/// disabled/read-only/required state, the hidden form input, manual segment composition,
/// caller attributes, and parts outside the root throwing.
/// </summary>
public class DateFieldTests
{
    private static readonly DateValue Jan15 = new(2024, 1, 15);

    private static DateFieldLabel MakeLabel(string text = "Date") => new()
    {
        ChildContent = new Slot(() => Text(text)),
    };

    private static DateFieldDescription MakeDescription(string text = "Pick a day.") => new()
    {
        ChildContent = new Slot(() => Text(text)),
    };

    private static DateFieldError MakeError(string text = "That date is not valid.") => new()
    {
        ChildContent = new Slot(() => Text(text)),
    };

    private static DateFieldInput MakeInput() => new();

    private static DateField Root(Content[] parts, Signal<DateValue?>? value = null,
        DateValue? defaultValue = null, Action<DateValue?>? onValueChange = null,
        DateValue? min = null, DateValue? max = null, DateValue? placeholder = null,
        bool required = false, bool disabled = false, bool readOnly = false, bool invalid = false,
        string? name = null, string? id = "date") => new()
    {
        Id = id,
        Value = value,
        DefaultValue = defaultValue,
        OnValueChange = onValueChange,
        MinValue = min,
        MaxValue = max,
        PlaceholderValue = placeholder,
        Required = required,
        Disabled = disabled,
        ReadOnly = readOnly,
        Invalid = invalid,
        Name = name,
        ChildContent = new Slot(() => parts),
    };

    private static List<TestElement> Segments(TestRenderer r) =>
        new(r.FindAll("[data-slot=date-field-segment]"));

    private static TestElement Segment(TestRenderer r, string type)
    {
        foreach (var segment in Segments(r))
        {
            if (segment.GetAttribute("data-type") == type) return segment;
        }

        throw new InvalidOperationException("No segment " + type);
    }

    [Fact]
    public void Renders_root_label_segments_description_error_and_hidden_input_with_wired_ids()
    {
        using var r = TestRenderer.Render(Root(new Content[]
        {
            MakeLabel(), MakeInput(), MakeDescription(), MakeError(),
        }, defaultValue: Jan15, name: "birthdate"));

        var root = r.Find("[data-slot=date-field]");
        Assert.Equal("div", root.Tag);
        Assert.Equal("group", root.GetAttribute("role"));
        Assert.False(root.HasAttribute("data-invalid"));

        var label = r.Find("label[data-slot=date-field-label]");
        Assert.Equal("date-label", label.GetAttribute("id"));
        Assert.Equal("date", label.GetAttribute("for"));

        // Default order is month, day, year (Kobalte's en-US order).
        var segments = Segments(r);
        Assert.Equal(3, segments.Count);
        Assert.Equal("month", segments[0].GetAttribute("data-type"));
        Assert.Equal("day", segments[1].GetAttribute("data-type"));
        Assert.Equal("year", segments[2].GetAttribute("data-type"));
        Assert.Equal("date", segments[0].GetAttribute("id"));
        Assert.Equal("date-2", segments[1].GetAttribute("id"));
        Assert.Equal("date-3", segments[2].GetAttribute("id"));

        var expectedLabels = new[] { "Month", "Day", "Year" };
        var expectedValues = new[] { "1", "15", "2024" };
        var expectedMaxLength = new[] { "2", "2", "4" };
        var expectedMax = new[] { "12", "31", "9999" };
        for (var i = 0; i < 3; i++)
        {
            Assert.Equal("input", segments[i].Tag);
            Assert.Equal("text", segments[i].GetAttribute("type"));
            Assert.Equal("numeric", segments[i].GetAttribute("inputmode"));
            Assert.Equal("spinbutton", segments[i].GetAttribute("role"));
            Assert.Equal(expectedLabels[i], segments[i].GetAttribute("aria-label"));
            Assert.Equal(expectedMaxLength[i], segments[i].GetAttribute("maxlength"));
            Assert.Equal(expectedValues[i], segments[i].GetProperty("value"));
            Assert.Equal("1", segments[i].GetAttribute("aria-valuemin"));
            Assert.Equal(expectedMax[i], segments[i].GetAttribute("aria-valuemax"));
            Assert.Equal(expectedValues[i], segments[i].GetAttribute("aria-valuenow"));
            Assert.False(segments[i].HasAttribute("data-placeholder"));
        }

        // Roving tabindex: the month segment is the one tab stop.
        Assert.Equal("0", segments[0].GetAttribute("tabindex"));
        Assert.Equal("-1", segments[1].GetAttribute("tabindex"));
        Assert.Equal("-1", segments[2].GetAttribute("tabindex"));

        // aria-describedby lands on the first segment only while valid.
        Assert.Equal("date-description date-error", segments[0].GetAttribute("aria-describedby"));
        Assert.False(segments[1].HasAttribute("aria-describedby"));

        var hidden = r.Find("[data-slot=date-field-hidden-input]");
        Assert.Equal("hidden", hidden.GetAttribute("type"));
        Assert.Equal("birthdate", hidden.GetAttribute("name"));
        Assert.Equal("2024-01-15", hidden.GetProperty("value"));
    }

    [Fact]
    public void Each_segment_is_named_by_the_field_label_plus_its_segment_name()
    {
        using (var r = TestRenderer.Render(Root(new Content[] { MakeLabel(), MakeInput() }, defaultValue: Jan15)))
        {
            var segments = Segments(r);
            var nameIds = new[] { "date-name", "date-2-name", "date-3-name" };
            var names = new[] { "Month", "Day", "Year" };
            for (var i = 0; i < 3; i++)
            {
                // aria-labelledby composes the field label id with the hidden
                // segment-name span's id, so the visible label stays in the name.
                Assert.Equal("date-label " + nameIds[i], segments[i].GetAttribute("aria-labelledby"));
                var name = r.Find("#" + nameIds[i]);
                Assert.Equal(names[i], name.Text);
                Assert.Contains("position:absolute", name.GetAttribute("style"));
            }
        }

        // Without a label part, each segment is named by its hidden name span alone.
        using (var r = TestRenderer.Render(Root(new Content[] { MakeInput() }, defaultValue: Jan15)))
        {
            var segments = Segments(r);
            Assert.Equal("date-name", segments[0].GetAttribute("aria-labelledby"));
            Assert.Equal("date-2-name", segments[1].GetAttribute("aria-labelledby"));
            Assert.Equal("date-3-name", segments[2].GetAttribute("aria-labelledby"));
        }
    }

    [Fact]
    public void A_caller_aria_label_or_labelledby_on_a_segment_wins_over_the_generated_naming()
    {
        var manual = new DateFieldInput
        {
            ChildContent = new Slot(() => new Content[]
            {
                new DateFieldSegment
                {
                    Segment = "month",
                    Attributes = new Content[] { Attr("aria-label", "Birth month") },
                },
                new DateFieldSegment
                {
                    Segment = "day",
                    Attributes = new Content[] { Attr("aria-labelledby", "custom-day-name") },
                },
                new DateFieldSegment { Segment = "year" },
            }),
        };
        using var r = TestRenderer.Render(Root(new Content[] { MakeLabel(), manual }, defaultValue: Jan15));

        var month = Segment(r, "month");
        Assert.Equal("Birth month", month.GetAttribute("aria-label"));
        var day = Segment(r, "day");
        Assert.Equal("custom-day-name", day.GetAttribute("aria-labelledby"));
        // The unlabelled segment keeps the generated composition.
        Assert.Equal("date-label date-3-name", Segment(r, "year").GetAttribute("aria-labelledby"));
    }

    [Fact]
    public void An_empty_field_shows_placeholder_state_and_no_hidden_input_without_a_name()
    {
        using var r = TestRenderer.Render(Root(new Content[] { MakeInput() }));

        foreach (var segment in Segments(r))
        {
            Assert.Equal("", segment.GetProperty("value"));
            Assert.True(segment.HasAttribute("data-placeholder"));
            Assert.False(segment.HasAttribute("aria-valuenow"));
        }

        Assert.Equal("mm", Segments(r)[0].GetAttribute("placeholder"));
        Assert.Equal("dd", Segments(r)[1].GetAttribute("placeholder"));
        Assert.Equal("yyyy", Segments(r)[2].GetAttribute("placeholder"));
        Assert.Empty(r.FindAll("[data-slot=date-field-hidden-input]"));
        Assert.False(r.Find("[data-slot=date-field]").HasAttribute("data-invalid"));
    }

    [Fact]
    public void Typing_across_segments_advances_focus_and_commits_only_when_complete()
    {
        var changes = new List<DateValue?>();
        using var r = TestRenderer.Render(Root(new Content[] { MakeInput() },
            onValueChange: changes.Add, name: "d"));

        var month = Segment(r, "month");
        var day = Segment(r, "day");
        var year = Segment(r, "year");
        r.Focus(month);

        // "3" cannot be followed by another month digit, so focus advances.
        r.Input(month, "3");
        TestKit.AssertFocused(r, day);
        Assert.Empty(changes);
        Assert.True(r.Find("[data-slot=date-field]").HasAttribute("data-invalid"));

        r.Input(day, "1");
        TestKit.AssertFocused(r, day);
        r.Input(day, "14");
        TestKit.AssertFocused(r, year);
        Assert.Empty(changes);

        r.Input(year, "2");
        r.Input(year, "20");
        r.Input(year, "202");
        Assert.Empty(changes);
        r.Input(year, "2025");

        Assert.Equal(new DateValue?[] { new DateValue(2025, 3, 14) }, changes);
        Assert.Equal("2025-03-14", r.Find("[data-slot=date-field-hidden-input]").GetProperty("value"));
        Assert.False(r.Find("[data-slot=date-field]").HasAttribute("data-invalid"));
    }

    [Fact]
    public void Typing_a_pasted_value_distributes_across_the_segments()
    {
        var changes = new List<DateValue?>();
        using var r = TestRenderer.Render(Root(new Content[] { MakeInput() },
            onValueChange: changes.Add));

        r.Input(Segment(r, "month"), "03152025");
        Assert.Equal(new DateValue?[] { new DateValue(2025, 3, 15) }, changes);
        Assert.Equal("03", Segment(r, "month").GetProperty("value"));
        Assert.Equal("15", Segment(r, "day").GetProperty("value"));
        Assert.Equal("2025", Segment(r, "year").GetProperty("value"));
    }

    [Fact]
    public void Non_digits_are_ignored_and_do_not_touch_the_value()
    {
        var changes = new List<DateValue?>();
        using var r = TestRenderer.Render(Root(new Content[] { MakeInput() },
            defaultValue: Jan15, onValueChange: changes.Add));

        r.Input(Segment(r, "month"), "x");
        Assert.Empty(changes);
        Assert.Equal("1", Segment(r, "month").GetProperty("value"));

        r.Input(Segment(r, "month"), "a2b");
        Assert.Equal(new DateValue?[] { new DateValue(2024, 2, 15) }, changes);
    }

    [Fact]
    public void Arrow_left_and_right_move_focus_between_segments_without_editing()
    {
        var changes = new List<DateValue?>();
        using var r = TestRenderer.Render(Root(new Content[] { MakeInput() },
            defaultValue: Jan15, onValueChange: changes.Add));

        var month = Segment(r, "month");
        var day = Segment(r, "day");
        var year = Segment(r, "year");

        TestKit.Press(r, month, "ArrowRight");
        TestKit.AssertFocused(r, day);
        TestKit.Press(r, day, "ArrowRight");
        TestKit.AssertFocused(r, year);
        TestKit.Press(r, year, "ArrowRight");
        TestKit.AssertFocused(r, year);
        TestKit.Press(r, year, "ArrowLeft");
        TestKit.AssertFocused(r, day);
        TestKit.Press(r, day, "ArrowLeft");
        TestKit.AssertFocused(r, month);
        TestKit.Press(r, month, "ArrowLeft");
        TestKit.AssertFocused(r, month);
        Assert.Empty(changes);
    }

    [Fact]
    public void Arrow_up_and_down_increment_and_decrement_and_clamp_the_day_to_its_month()
    {
        var changes = new List<DateValue?>();
        using (var r = TestRenderer.Render(Root(new Content[] { MakeInput() },
            defaultValue: new DateValue(2024, 1, 31), onValueChange: changes.Add)))
        {
            // Jan 31 + one month clamps to Feb 29 (2024 is a leap year).
            TestKit.ArrowUp(r, Segment(r, "month"));
            Assert.Equal(new DateValue?[] { new DateValue(2024, 2, 29) }, changes);
            Assert.Equal("29", Segment(r, "day").GetProperty("value"));

            // Back down keeps the clamped day (clamping is lossy, as in Kobalte).
            TestKit.ArrowDown(r, Segment(r, "month"));
            Assert.Equal(new DateValue(2024, 1, 29), changes[1]);
        }

        // The day cycles within its month: Jan 31 + 1 wraps to Jan 1.
        var changes2 = new List<DateValue?>();
        using (var r2 = TestRenderer.Render(Root(new Content[] { MakeInput() },
            defaultValue: new DateValue(2024, 1, 31), onValueChange: changes2.Add)))
        {
            TestKit.ArrowUp(r2, Segment(r2, "day"));
            Assert.Equal(new DateValue?[] { new DateValue(2024, 1, 1) }, changes2);
            TestKit.ArrowDown(r2, Segment(r2, "day"));
            Assert.Equal(new DateValue(2024, 1, 31), changes2[1]);
        }

        // Feb 29 decrementing the year clamps to Feb 28 in a non-leap year.
        var changes3 = new List<DateValue?>();
        using var r3 = TestRenderer.Render(Root(new Content[] { MakeInput() },
            defaultValue: new DateValue(2024, 2, 29), onValueChange: changes3.Add));
        TestKit.ArrowDown(r3, Segment(r3, "year"));
        Assert.Equal(new DateValue?[] { new DateValue(2023, 2, 28) }, changes3);
    }

    [Fact]
    public void Home_and_End_set_segment_bounds_and_Page_keys_step_by_the_page_step()
    {
        var changes = new List<DateValue?>();
        using var r = TestRenderer.Render(Root(new Content[] { MakeInput() },
            defaultValue: new DateValue(2024, 6, 15), onValueChange: changes.Add));

        // Home/End set the segment to its minimum/maximum (Kobalte's spin-button bounds).
        TestKit.Home(r, Segment(r, "month"));
        Assert.Equal(new DateValue?[] { new DateValue(2024, 1, 15) }, changes);
        TestKit.End(r, Segment(r, "month"));
        Assert.Equal(new DateValue(2024, 12, 15), changes[^1]);
        TestKit.Home(r, Segment(r, "day"));
        Assert.Equal(new DateValue(2024, 12, 1), changes[^1]);
        TestKit.End(r, Segment(r, "day"));
        Assert.Equal(new DateValue(2024, 12, 31), changes[^1]);
        TestKit.End(r, Segment(r, "year"));
        Assert.Equal(new DateValue(9999, 12, 31), changes[^1]);
        Assert.Equal("9999", Segment(r, "year").GetProperty("value"));

        // PageUp/PageDown step by the segment's page step (month 2, day 7, year 5).
        TestKit.Press(r, Segment(r, "month"), "PageDown");
        Assert.Equal(new DateValue(9999, 10, 31), changes[^1]);
        TestKit.Press(r, Segment(r, "month"), "PageUp");
        Assert.Equal(new DateValue(9999, 12, 31), changes[^1]);
        TestKit.Press(r, Segment(r, "day"), "PageDown");
        Assert.Equal(new DateValue(9999, 12, 24), changes[^1]);
        TestKit.Press(r, Segment(r, "day"), "PageUp");
        Assert.Equal(new DateValue(9999, 12, 31), changes[^1]);
        TestKit.Press(r, Segment(r, "year"), "PageDown");
        Assert.Equal(new DateValue(9994, 12, 31), changes[^1]);
        TestKit.Press(r, Segment(r, "year"), "PageUp");
        Assert.Equal(new DateValue(9999, 12, 31), changes[^1]);

        // End on the month clamps the day to the shorter month.
        // Dispose r first: TestRenderer is global, so a second Render stalls on its gate while r is live.
        r.Dispose();
        var changes2 = new List<DateValue?>();
        using var r2 = TestRenderer.Render(Root(new Content[] { MakeInput() },
            defaultValue: new DateValue(2024, 1, 31), onValueChange: changes2.Add));
        TestKit.End(r2, Segment(r2, "month"));
        Assert.Equal(new DateValue?[] { new DateValue(2024, 12, 31) }, changes2);
        TestKit.Press(r2, Segment(r2, "month"), "PageUp");
        // December + 2 cycles to February, clamping the day to Feb 29 (2024 is a leap year).
        Assert.Equal(new DateValue(2024, 2, 29), changes2[^1]);
    }

    [Fact]
    public void Home_End_and_Page_keys_are_ignored_while_disabled_or_read_only()
    {
        foreach (var blocked in new[] { true, false })
        {
            var changes = new List<DateValue?>();
            using var r = blocked
                ? TestRenderer.Render(Root(new Content[] { MakeInput() },
                    defaultValue: new DateValue(2024, 6, 15), onValueChange: changes.Add, disabled: true))
                : TestRenderer.Render(Root(new Content[] { MakeInput() },
                    defaultValue: new DateValue(2024, 6, 15), onValueChange: changes.Add, readOnly: true));

            TestKit.End(r, Segment(r, "month"));
            TestKit.Press(r, Segment(r, "day"), "PageUp");
            Assert.Empty(changes);
        }
    }

    [Fact]
    public void Arrow_keys_on_empty_segments_materialize_the_placeholder_date()
    {
        var placeholder = new DateValue(2024, 6, 15);
        var changes = new List<DateValue?>();
        using var r = TestRenderer.Render(Root(new Content[] { MakeInput() },
            placeholder: placeholder, onValueChange: changes.Add));

        TestKit.ArrowUp(r, Segment(r, "month"));
        Assert.Empty(changes);
        Assert.Equal("6", Segment(r, "month").GetProperty("value"));
        TestKit.ArrowUp(r, Segment(r, "day"));
        Assert.Empty(changes);
        TestKit.ArrowUp(r, Segment(r, "year"));
        Assert.Equal(new DateValue?[] { placeholder }, changes);
    }

    [Fact]
    public void Backspace_removes_a_digit_clears_a_segment_then_retreats()
    {
        var changes = new List<DateValue?>();
        using var r = TestRenderer.Render(Root(new Content[] { MakeInput() },
            defaultValue: Jan15, onValueChange: changes.Add));

        var month = Segment(r, "month");
        var day = Segment(r, "day");

        // "15" -> "1" commits January 1.
        TestKit.Press(r, day, "Backspace");
        Assert.Equal(new DateValue?[] { new DateValue(2024, 1, 1) }, changes);
        Assert.Equal("1", day.GetProperty("value"));

        // "1" -> "" clears the segment: the value goes null, the other segments stay.
        TestKit.Press(r, day, "Backspace");
        Assert.Equal(new DateValue?[] { new DateValue(2024, 1, 1), null }, changes);
        Assert.Equal("", day.GetProperty("value"));
        Assert.True(day.HasAttribute("data-placeholder"));
        Assert.Equal("1", month.GetProperty("value"));
        Assert.Equal("2024", Segment(r, "year").GetProperty("value"));
        Assert.True(r.Find("[data-slot=date-field]").HasAttribute("data-invalid"));

        // Backspace on the now-empty day retreats to the month.
        TestKit.Press(r, day, "Backspace");
        TestKit.AssertFocused(r, month);
        Assert.Equal(2, changes.Count);

        // Typing the day again completes the date.
        r.Input(Segment(r, "day"), "7");
        Assert.Equal(new DateValue(2024, 1, 7), changes[2]);
    }

    [Fact]
    public void Delete_clears_the_segment_and_commits_null()
    {
        var changes = new List<DateValue?>();
        using var r = TestRenderer.Render(Root(new Content[] { MakeInput() },
            defaultValue: Jan15, onValueChange: changes.Add, name: "d"));

        TestKit.Press(r, Segment(r, "year"), "Delete");
        Assert.Equal(new DateValue?[] { null }, changes);
        Assert.Equal("", Segment(r, "year").GetProperty("value"));
        Assert.Equal("", r.Find("[data-slot=date-field-hidden-input]").GetProperty("value"));
        Assert.Equal("1", Segment(r, "month").GetProperty("value"));
    }

    [Fact]
    public void An_impossible_typed_date_is_invalid_and_commits_null()
    {
        var changes = new List<DateValue?>();
        using var r = TestRenderer.Render(Root(new Content[] { MakeInput() },
            defaultValue: new DateValue(2024, 2, 15), onValueChange: changes.Add));

        // February 31 does not exist: typed days are not clamped, the composition is invalid.
        r.Input(Segment(r, "day"), "31");
        Assert.Equal(new DateValue?[] { null }, changes);
        Assert.Equal("31", Segment(r, "day").GetProperty("value"));
        var root = r.Find("[data-slot=date-field]");
        Assert.True(root.HasAttribute("data-invalid"));
        Assert.Equal("true", root.GetAttribute("aria-invalid"));
        Assert.Equal("true", Segment(r, "day").GetAttribute("aria-invalid"));
    }

    [Fact]
    public void A_month_outside_1_to_12_is_invalid()
    {
        var changes = new List<DateValue?>();
        using var r = TestRenderer.Render(Root(new Content[] { MakeInput() },
            onValueChange: changes.Add));

        r.Input(Segment(r, "month"), "13");
        Assert.Empty(changes);
        Assert.True(r.Find("[data-slot=date-field]").HasAttribute("data-invalid"));
        Assert.False(Segment(r, "month").HasAttribute("aria-valuenow"));
    }

    [Fact]
    public void Min_and_max_reject_composed_dates_outside_the_range()
    {
        var changes = new List<DateValue?>();
        using var r = TestRenderer.Render(Root(new Content[] { MakeInput() },
            defaultValue: new DateValue(2024, 6, 15),
            min: new DateValue(2024, 6, 1), max: new DateValue(2024, 6, 30),
            onValueChange: changes.Add));

        // July 15 is past the maximum: invalid, commits null.
        r.Input(Segment(r, "month"), "7");
        Assert.Equal(new DateValue?[] { null }, changes);
        Assert.True(r.Find("[data-slot=date-field]").HasAttribute("data-invalid"));

        // Back inside the range commits again.
        r.Input(Segment(r, "month"), "6");
        Assert.Equal(new DateValue(2024, 6, 15), changes[1]);
        Assert.False(r.Find("[data-slot=date-field]").HasAttribute("data-invalid"));
    }

    [Fact]
    public void An_external_value_outside_min_max_publishes_invalid_without_reporting()
    {
        var value = new Signal<DateValue?>(new DateValue(2024, 1, 1));
        var changes = new List<DateValue?>();
        using var r = TestRenderer.Render(Root(new Content[] { MakeInput() },
            value: value, min: new DateValue(2024, 6, 1), onValueChange: changes.Add));

        Assert.True(r.Find("[data-slot=date-field]").HasAttribute("data-invalid"));
        Assert.Empty(changes);
        Assert.Equal("1", Segment(r, "month").GetProperty("value"));
    }

    [Fact]
    public void Controlled_value_is_owned_by_the_caller_rejected_edits_resync_and_writes_do_not_report()
    {
        var value = new Signal<DateValue?>(Jan15);
        var changes = new List<DateValue?>();
        var writeBack = false;
        using var r = TestRenderer.Render(Root(new Content[] { MakeInput() },
            value: value,
            onValueChange: picked =>
            {
                changes.Add(picked);
                if (writeBack) value.Value = picked;
            }));

        // A user edit reports but does not write the caller's signal; the display re-syncs.
        TestKit.ArrowUp(r, Segment(r, "day"));
        Assert.Equal(new DateValue?[] { new DateValue(2024, 1, 16) }, changes);
        Assert.Equal(Jan15, value.Value);
        Assert.Equal("15", Segment(r, "day").GetProperty("value"));

        // The caller writing the signal is not a user edit: no callback, display follows.
        value.Value = new DateValue(2024, 1, 20);
        Assert.Single(changes);
        Assert.Equal("20", Segment(r, "day").GetProperty("value"));

        writeBack = true;
        TestKit.ArrowUp(r, Segment(r, "day"));
        Assert.Equal(new DateValue(2024, 1, 21), value.Value);

        value.Value = null;
        Assert.Equal("", Segment(r, "day").GetProperty("value"));
        Assert.Equal(2, changes.Count);
    }

    [Fact]
    public void Disabled_blocks_edits_and_publishes_state_on_every_segment()
    {
        var changes = new List<DateValue?>();
        using var r = TestRenderer.Render(Root(new Content[] { MakeInput() },
            defaultValue: Jan15, disabled: true, onValueChange: changes.Add));

        foreach (var segment in Segments(r))
        {
            Assert.True(segment.HasAttribute("disabled"));
            Assert.True(segment.HasAttribute("data-disabled"));
            Assert.Equal("true", segment.GetAttribute("aria-disabled"));
        }

        Assert.True(r.Find("[data-slot=date-field]").HasAttribute("data-disabled"));
        r.Input(Segment(r, "day"), "9");
        TestKit.ArrowUp(r, Segment(r, "day"));
        TestKit.Press(r, Segment(r, "day"), "Backspace");
        Assert.Empty(changes);
        Assert.Equal("15", Segment(r, "day").GetProperty("value"));
    }

    [Fact]
    public void Readonly_blocks_edits_but_focus_moves_still_work()
    {
        var changes = new List<DateValue?>();
        using var r = TestRenderer.Render(Root(new Content[] { MakeInput() },
            defaultValue: Jan15, readOnly: true, onValueChange: changes.Add));

        var day = Segment(r, "day");
        Assert.True(day.HasAttribute("readonly"));
        Assert.Equal("true", day.GetAttribute("aria-readonly"));
        Assert.True(day.HasAttribute("data-readonly"));
        Assert.True(r.Find("[data-slot=date-field]").HasAttribute("data-readonly"));

        r.Input(day, "9");
        TestKit.ArrowUp(r, day);
        Assert.Empty(changes);
        Assert.Equal("15", day.GetProperty("value"));

        TestKit.Press(r, Segment(r, "month"), "ArrowRight");
        TestKit.AssertFocused(r, day);
    }

    [Fact]
    public void Required_and_invalid_props_publish_aria_and_data_state()
    {
        using var r = TestRenderer.Render(Root(new Content[] { MakeLabel(), MakeInput(), MakeError() },
            required: true, invalid: true));

        var root = r.Find("[data-slot=date-field]");
        Assert.True(root.HasAttribute("data-required"));
        Assert.True(root.HasAttribute("data-invalid"));
        Assert.Equal("true", root.GetAttribute("aria-invalid"));
        foreach (var segment in Segments(r))
        {
            Assert.True(segment.HasAttribute("required"));
            Assert.Equal("true", segment.GetAttribute("aria-required"));
            Assert.Equal("true", segment.GetAttribute("aria-invalid"));
            Assert.True(segment.HasAttribute("data-required"));
            Assert.True(segment.HasAttribute("data-invalid"));
        }

        Assert.True(r.Find("[data-slot=date-field-label]").HasAttribute("data-invalid"));
        Assert.True(r.Find("[data-slot=date-field-error]").HasAttribute("data-required"));
    }

    [Fact]
    public void Manual_segments_compose_in_render_order_with_kind_ids()
    {
        var changes = new List<DateValue?>();
        var manual = new DateFieldInput
        {
            ChildContent = new Slot(() => new Content[]
            {
                new DateFieldSegment { Segment = "year" },
                Text("-"),
                new DateFieldSegment { Segment = "month" },
                Text("-"),
                new DateFieldSegment { Segment = "day" },
            }),
        };
        using var r = TestRenderer.Render(Root(new Content[] { manual },
            defaultValue: Jan15, onValueChange: changes.Add));

        var segments = Segments(r);
        Assert.Equal("year", segments[0].GetAttribute("data-type"));
        Assert.Equal("date", segments[1].GetAttribute("id"));
        Assert.Equal("date-2", segments[2].GetAttribute("id"));
        Assert.Equal("date-3", segments[0].GetAttribute("id"));

        // Focus moves follow render order (year -> month), not canonical order.
        TestKit.Press(r, segments[0], "ArrowRight");
        TestKit.AssertFocused(r, segments[1]);
        Assert.Empty(changes);
    }

    [Fact]
    public void The_callers_attributes_land_on_the_root()
    {
        var root = Root(new Content[] { MakeInput() });
        root.Attributes = new Content[] { Class("cal-x"), Attr("data-testid", "the-root") };
        using var r = TestRenderer.Render(root);

        var element = r.Find("[data-testid=the-root]");
        Assert.Equal("cal-x", element.GetAttribute("class"));
        Assert.Equal("date-field", element.GetAttribute("data-slot"));
    }

    [Fact]
    public void Parts_outside_a_DateField_throw_the_context_error()
    {
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(MakeLabel()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(MakeInput()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(MakeDescription()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(MakeError()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new DateFieldSegment { Segment = "month" }));
    }

    [Fact]
    public void An_unknown_segment_kind_throws()
    {
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(Root(new Content[]
        {
            new DateFieldInput
            {
                ChildContent = new Slot(() => new Content[] { new DateFieldSegment { Segment = "weekday" } }),
            },
        })));
    }
}
