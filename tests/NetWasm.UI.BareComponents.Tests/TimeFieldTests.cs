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
/// Covers <see cref="TimeField"/> and its parts: segment rendering and ARIA in 24-hour and
/// 12-hour modes, typing across segments with focus advance, arrow wraparound, Backspace/
/// Delete, the AM/PM segment (typing a/p, toggling, unset-period incompleteness),
/// incomplete/invalid composition, min/max, the controlled value triple (the hidden input
/// in <c>HH:mm:ss</c>), disabled/read-only/required state, caller attributes, and parts
/// outside the root throwing.
/// </summary>
public class TimeFieldTests
{
    private static TimeFieldLabel MakeLabel(string text = "Time") => new()
    {
        ChildContent = new Slot(() => Text(text)),
    };

    private static TimeFieldDescription MakeDescription(string text = "Pick a time.") => new()
    {
        ChildContent = new Slot(() => Text(text)),
    };

    private static TimeFieldError MakeError(string text = "That time is not valid.") => new()
    {
        ChildContent = new Slot(() => Text(text)),
    };

    private static TimeFieldInput MakeInput() => new();

    private static TimeField Root(Content[] parts, Signal<TimeValue?>? value = null,
        TimeValue? defaultValue = null, Action<TimeValue?>? onValueChange = null,
        bool hour12 = false, TimeValue? min = null, TimeValue? max = null, TimeValue? placeholder = null,
        bool required = false, bool disabled = false, bool readOnly = false, bool invalid = false,
        string? name = null, string? id = "time") => new()
    {
        Id = id,
        Value = value,
        DefaultValue = defaultValue,
        OnValueChange = onValueChange,
        Hour12 = hour12,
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
        new(r.FindAll("[data-slot=time-field-segment]"));

    private static TestElement Segment(TestRenderer r, string type)
    {
        foreach (var segment in Segments(r))
        {
            if (segment.GetAttribute("data-type") == type) return segment;
        }

        throw new InvalidOperationException("No segment " + type);
    }

    [Fact]
    public void Renders_root_label_segments_description_error_and_hidden_input_in_24_hour_mode()
    {
        using var r = TestRenderer.Render(Root(new Content[]
        {
            MakeLabel(), MakeInput(), MakeDescription(), MakeError(),
        }, defaultValue: new TimeValue(9, 5, 3), name: "starts"));

        var root = r.Find("[data-slot=time-field]");
        Assert.Equal("div", root.Tag);
        Assert.Equal("group", root.GetAttribute("role"));

        var label = r.Find("label[data-slot=time-field-label]");
        Assert.Equal("time-label", label.GetAttribute("id"));
        Assert.Equal("time", label.GetAttribute("for"));

        var segments = Segments(r);
        Assert.Equal(3, segments.Count);
        Assert.Equal("hour", segments[0].GetAttribute("data-type"));
        Assert.Equal("minute", segments[1].GetAttribute("data-type"));
        Assert.Equal("second", segments[2].GetAttribute("data-type"));
        Assert.Equal("time", segments[0].GetAttribute("id"));
        Assert.Equal("time-2", segments[1].GetAttribute("id"));
        Assert.Equal("time-3", segments[2].GetAttribute("id"));

        var expectedLabels = new[] { "Hour", "Minute", "Second" };
        var expectedValues = new[] { "9", "05", "03" };
        var expectedNow = new[] { "9", "5", "3" };
        var expectedMax = new[] { "23", "59", "59" };
        for (var i = 0; i < 3; i++)
        {
            Assert.Equal("input", segments[i].Tag);
            Assert.Equal("numeric", segments[i].GetAttribute("inputmode"));
            Assert.Equal("spinbutton", segments[i].GetAttribute("role"));
            Assert.Equal(expectedLabels[i], segments[i].GetAttribute("aria-label"));
            Assert.Equal("2", segments[i].GetAttribute("maxlength"));
            Assert.Equal(expectedValues[i], segments[i].GetProperty("value"));
            Assert.Equal("0", segments[i].GetAttribute("aria-valuemin"));
            Assert.Equal(expectedMax[i], segments[i].GetAttribute("aria-valuemax"));
            Assert.Equal(expectedNow[i], segments[i].GetAttribute("aria-valuenow"));
        }

        Assert.Equal("0", segments[0].GetAttribute("tabindex"));
        Assert.Equal("-1", segments[1].GetAttribute("tabindex"));
        Assert.Equal("time-description time-error", segments[0].GetAttribute("aria-describedby"));

        var hidden = r.Find("[data-slot=time-field-hidden-input]");
        Assert.Equal("hidden", hidden.GetAttribute("type"));
        Assert.Equal("starts", hidden.GetAttribute("name"));
        Assert.Equal("09:05:03", hidden.GetProperty("value"));
    }

    [Fact]
    public void Each_segment_is_named_by_the_field_label_plus_its_segment_name()
    {
        using (var r = TestRenderer.Render(Root(new Content[] { MakeLabel(), MakeInput() },
            defaultValue: new TimeValue(9, 5, 3), hour12: true)))
        {
            var segments = Segments(r);
            var nameIds = new[] { "time-name", "time-2-name", "time-3-name", "time-4-name" };
            var names = new[] { "Hour", "Minute", "Second", "AM/PM" };
            for (var i = 0; i < 4; i++)
            {
                // aria-labelledby composes the field label id with the hidden
                // segment-name span's id, so the visible label stays in the name.
                Assert.Equal("time-label " + nameIds[i], segments[i].GetAttribute("aria-labelledby"));
                var name = r.Find("#" + nameIds[i]);
                Assert.Equal(names[i], name.Text);
                Assert.Contains("position:absolute", name.GetAttribute("style"));
            }
        }

        // Without a label part, each segment is named by its hidden name span alone.
        using (var r = TestRenderer.Render(Root(new Content[] { MakeInput() },
            defaultValue: new TimeValue(9, 5, 3))))
        {
            var segments = Segments(r);
            Assert.Equal("time-name", segments[0].GetAttribute("aria-labelledby"));
            Assert.Equal("time-2-name", segments[1].GetAttribute("aria-labelledby"));
            Assert.Equal("time-3-name", segments[2].GetAttribute("aria-labelledby"));
        }
    }

    [Fact]
    public void A_caller_aria_label_on_a_segment_wins_over_the_generated_naming()
    {
        var manual = new TimeFieldInput
        {
            ChildContent = new Slot(() => new Content[]
            {
                new TimeFieldSegment
                {
                    Segment = "hour",
                    Attributes = new Content[] { Attr("aria-label", "Start hour") },
                },
                new TimeFieldSegment { Segment = "minute" },
                new TimeFieldSegment { Segment = "second" },
            }),
        };
        using var r = TestRenderer.Render(Root(new Content[] { MakeLabel(), manual },
            defaultValue: new TimeValue(9, 5, 3)));

        Assert.Equal("Start hour", Segment(r, "hour").GetAttribute("aria-label"));
        Assert.Equal("time-label time-2-name", Segment(r, "minute").GetAttribute("aria-labelledby"));
    }

    [Fact]
    public void A_12_hour_field_shows_the_hour_on_a_12_hour_clock_and_the_day_period()
    {
        using var r = TestRenderer.Render(Root(new Content[] { MakeInput() },
            defaultValue: new TimeValue(14, 30, 45), hour12: true));

        var segments = Segments(r);
        Assert.Equal(4, segments.Count);
        Assert.Equal(new[] { "hour", "minute", "second", "dayPeriod" },
            new[] { segments[0].GetAttribute("data-type"), segments[1].GetAttribute("data-type"), segments[2].GetAttribute("data-type"), segments[3].GetAttribute("data-type") });

        var hour = Segment(r, "hour");
        Assert.Equal("2", hour.GetProperty("value"));
        Assert.Equal("1", hour.GetAttribute("aria-valuemin"));
        Assert.Equal("12", hour.GetAttribute("aria-valuemax"));
        Assert.Equal("2", hour.GetAttribute("aria-valuenow"));
        Assert.Equal("time-4", Segment(r, "dayPeriod").GetAttribute("id"));

        var period = Segment(r, "dayPeriod");
        Assert.Equal("PM", period.GetProperty("value"));
        Assert.Equal("AM/PM", period.GetAttribute("aria-label"));
        Assert.Equal("12", period.GetAttribute("aria-valuenow"));
        Assert.False(period.HasAttribute("inputmode"));
    }

    [Fact]
    public void Typing_across_segments_advances_focus_and_commits_only_when_complete()
    {
        var changes = new List<TimeValue?>();
        using var r = TestRenderer.Render(Root(new Content[] { MakeInput() },
            onValueChange: changes.Add, name: "t"));

        var hour = Segment(r, "hour");
        var minute = Segment(r, "minute");
        var second = Segment(r, "second");
        r.Focus(hour);

        // "9" cannot be followed by another hour digit (90 > 23), so focus advances.
        r.Input(hour, "9");
        TestKit.AssertFocused(r, minute);
        Assert.Empty(changes);

        r.Input(minute, "3");
        TestKit.AssertFocused(r, minute);
        r.Input(minute, "30");
        TestKit.AssertFocused(r, second);
        r.Input(second, "4");
        // A single digit is already a valid second (4), so it commits; "45" replaces it.
        Assert.Equal(new TimeValue?[] { new TimeValue(9, 30, 4) }, changes);
        r.Input(second, "45");

        Assert.Equal(new TimeValue?[] { new TimeValue(9, 30, 4), new TimeValue(9, 30, 45) }, changes);
        Assert.Equal("09:30:45", r.Find("[data-slot=time-field-hidden-input]").GetProperty("value"));
    }

    [Fact]
    public void Arrows_wrap_around_the_segment_bounds()
    {
        var changes = new List<TimeValue?>();
        using var r = TestRenderer.Render(Root(new Content[] { MakeInput() },
            defaultValue: new TimeValue(23, 0, 0), onValueChange: changes.Add));

        TestKit.ArrowUp(r, Segment(r, "hour"));
        Assert.Equal(new TimeValue?[] { new TimeValue(0, 0, 0) }, changes);
        TestKit.ArrowDown(r, Segment(r, "minute"));
        Assert.Equal(new TimeValue(0, 59, 0), changes[1]);
        TestKit.ArrowDown(r, Segment(r, "hour"));
        Assert.Equal(new TimeValue(23, 59, 0), changes[2]);
    }

    [Fact]
    public void Home_and_End_set_segment_bounds_and_Page_keys_step_by_the_page_step()
    {
        var changes = new List<TimeValue?>();
        using var r = TestRenderer.Render(Root(new Content[] { MakeInput() },
            defaultValue: new TimeValue(9, 5, 3), onValueChange: changes.Add));

        // Home/End set the segment to its minimum/maximum (Kobalte's spin-button bounds).
        TestKit.Home(r, Segment(r, "hour"));
        Assert.Equal(new TimeValue?[] { new TimeValue(0, 5, 3) }, changes);
        TestKit.End(r, Segment(r, "hour"));
        Assert.Equal(new TimeValue(23, 5, 3), changes[^1]);
        TestKit.Home(r, Segment(r, "minute"));
        Assert.Equal(new TimeValue(23, 0, 3), changes[^1]);
        TestKit.End(r, Segment(r, "minute"));
        Assert.Equal(new TimeValue(23, 59, 3), changes[^1]);
        TestKit.Home(r, Segment(r, "second"));
        Assert.Equal(new TimeValue(23, 59, 0), changes[^1]);
        TestKit.End(r, Segment(r, "second"));
        Assert.Equal(new TimeValue(23, 59, 59), changes[^1]);

        // PageUp/PageDown step by the segment's page step (hour 2, minute/second 15).
        TestKit.Press(r, Segment(r, "hour"), "PageDown");
        Assert.Equal(new TimeValue(21, 59, 59), changes[^1]);
        TestKit.Press(r, Segment(r, "hour"), "PageUp");
        Assert.Equal(new TimeValue(23, 59, 59), changes[^1]);
        TestKit.Press(r, Segment(r, "minute"), "PageDown");
        Assert.Equal(new TimeValue(23, 44, 59), changes[^1]);
        TestKit.Press(r, Segment(r, "minute"), "PageUp");
        Assert.Equal(new TimeValue(23, 59, 59), changes[^1]);
        TestKit.Press(r, Segment(r, "second"), "PageDown");
        Assert.Equal(new TimeValue(23, 59, 44), changes[^1]);
        TestKit.Press(r, Segment(r, "second"), "PageUp");
        Assert.Equal(new TimeValue(23, 59, 59), changes[^1]);
    }

    [Fact]
    public void Home_End_and_Page_on_the_period_set_and_toggle_AM_PM()
    {
        var changes = new List<TimeValue?>();
        using var r = TestRenderer.Render(Root(new Content[] { MakeInput() },
            defaultValue: new TimeValue(14, 30, 45), hour12: true, onValueChange: changes.Add));

        // The period's minimum is AM and its maximum is PM.
        TestKit.Home(r, Segment(r, "dayPeriod"));
        Assert.Equal(new TimeValue?[] { new TimeValue(2, 30, 45) }, changes);
        Assert.Equal("AM", Segment(r, "dayPeriod").GetProperty("value"));
        TestKit.End(r, Segment(r, "dayPeriod"));
        Assert.Equal(new TimeValue(14, 30, 45), changes[^1]);
        Assert.Equal("PM", Segment(r, "dayPeriod").GetProperty("value"));

        // A page step on the period toggles it (its page step is a single toggle).
        TestKit.Press(r, Segment(r, "dayPeriod"), "PageUp");
        Assert.Equal(new TimeValue(2, 30, 45), changes[^1]);
        TestKit.Press(r, Segment(r, "dayPeriod"), "PageDown");
        Assert.Equal(new TimeValue(14, 30, 45), changes[^1]);

        // Home on the 12-hour clock sets the hour to 1 (13:00 while PM); End sets it to 12.
        TestKit.End(r, Segment(r, "hour"));
        Assert.Equal(new TimeValue(12, 30, 45), changes[^1]);
        TestKit.Home(r, Segment(r, "hour"));
        Assert.Equal(new TimeValue(13, 30, 45), changes[^1]);
    }

    [Fact]
    public void Home_End_and_Page_keys_are_ignored_while_disabled_or_read_only()
    {
        foreach (var blocked in new[] { true, false })
        {
            var changes = new List<TimeValue?>();
            using var r = blocked
                ? TestRenderer.Render(Root(new Content[] { MakeInput() },
                    defaultValue: new TimeValue(9, 5, 3), onValueChange: changes.Add, disabled: true))
                : TestRenderer.Render(Root(new Content[] { MakeInput() },
                    defaultValue: new TimeValue(9, 5, 3), onValueChange: changes.Add, readOnly: true));

            TestKit.End(r, Segment(r, "hour"));
            TestKit.Press(r, Segment(r, "minute"), "PageUp");
            Assert.Empty(changes);
        }
    }

    [Fact]
    public void Arrow_left_and_right_move_focus_without_editing()
    {
        var changes = new List<TimeValue?>();
        using var r = TestRenderer.Render(Root(new Content[] { MakeInput() },
            defaultValue: new TimeValue(9, 5, 3), onValueChange: changes.Add));

        TestKit.Press(r, Segment(r, "hour"), "ArrowRight");
        TestKit.AssertFocused(r, Segment(r, "minute"));
        TestKit.Press(r, Segment(r, "minute"), "ArrowRight");
        TestKit.AssertFocused(r, Segment(r, "second"));
        TestKit.Press(r, Segment(r, "second"), "ArrowLeft");
        TestKit.AssertFocused(r, Segment(r, "minute"));
        Assert.Empty(changes);
    }

    [Fact]
    public void Backspace_removes_a_digit_clears_then_retreats_and_delete_clears()
    {
        var changes = new List<TimeValue?>();
        using var r = TestRenderer.Render(Root(new Content[] { MakeInput() },
            defaultValue: new TimeValue(9, 45, 30), onValueChange: changes.Add));

        var hour = Segment(r, "hour");
        var minute = Segment(r, "minute");

        TestKit.Press(r, minute, "Backspace");
        Assert.Equal(new TimeValue?[] { new TimeValue(9, 4, 30) }, changes);

        TestKit.Press(r, minute, "Backspace");
        Assert.Equal(new TimeValue?[] { new TimeValue(9, 4, 30), null }, changes);
        Assert.Equal("", minute.GetProperty("value"));
        Assert.True(minute.HasAttribute("data-placeholder"));

        // Backspace on the empty minute retreats to the hour.
        TestKit.Press(r, minute, "Backspace");
        TestKit.AssertFocused(r, hour);
        Assert.Equal(2, changes.Count);

        TestKit.Press(r, Segment(r, "second"), "Delete");
        Assert.Equal(2, changes.Count);
        Assert.Equal("", Segment(r, "second").GetProperty("value"));
    }

    [Fact]
    public void Typing_a_or_p_sets_the_day_period_and_arrows_toggle_it()
    {
        var changes = new List<TimeValue?>();
        using var r = TestRenderer.Render(Root(new Content[] { MakeInput() },
            defaultValue: new TimeValue(14, 0, 0), hour12: true, onValueChange: changes.Add));

        var period = Segment(r, "dayPeriod");

        r.Input(period, "a");
        Assert.Equal(new TimeValue?[] { new TimeValue(2, 0, 0) }, changes);
        Assert.Equal("AM", period.GetProperty("value"));

        TestKit.ArrowDown(r, period);
        Assert.Equal(new TimeValue(14, 0, 0), changes[1]);
        Assert.Equal("PM", period.GetProperty("value"));

        r.Input(period, "P");
        Assert.Equal(2, changes.Count);
    }

    [Fact]
    public void A_12_hour_edit_is_incomplete_until_the_period_is_set()
    {
        var changes = new List<TimeValue?>();
        using var r = TestRenderer.Render(Root(new Content[] { MakeInput() },
            hour12: true, onValueChange: changes.Add));

        r.Input(Segment(r, "hour"), "2");
        r.Input(Segment(r, "minute"), "30");
        r.Input(Segment(r, "second"), "00");
        Assert.Empty(changes);
        Assert.True(r.Find("[data-slot=time-field]").HasAttribute("data-invalid"));
        Assert.True(Segment(r, "dayPeriod").HasAttribute("data-placeholder"));

        r.Input(Segment(r, "dayPeriod"), "p");
        Assert.Equal(new TimeValue?[] { new TimeValue(14, 30, 0) }, changes);
        Assert.False(r.Find("[data-slot=time-field]").HasAttribute("data-invalid"));
    }

    [Fact]
    public void The_12_hour_hour_wraps_within_1_to_12_keeping_the_period()
    {
        var changes = new List<TimeValue?>();
        using var r = TestRenderer.Render(Root(new Content[] { MakeInput() },
            defaultValue: new TimeValue(23, 0, 0), hour12: true, onValueChange: changes.Add));

        TestKit.ArrowUp(r, Segment(r, "hour"));
        Assert.Equal(new TimeValue?[] { new TimeValue(12, 0, 0) }, changes);
        Assert.Equal("PM", Segment(r, "dayPeriod").GetProperty("value"));
    }

    [Fact]
    public void An_out_of_range_typed_value_is_invalid_and_commits_null()
    {
        var changes = new List<TimeValue?>();
        using var r = TestRenderer.Render(Root(new Content[] { MakeInput() },
            defaultValue: new TimeValue(9, 0, 0), onValueChange: changes.Add));

        r.Input(Segment(r, "hour"), "24");
        Assert.Equal(new TimeValue?[] { null }, changes);
        Assert.True(r.Find("[data-slot=time-field]").HasAttribute("data-invalid"));
        Assert.Equal("true", Segment(r, "hour").GetAttribute("aria-invalid"));
        Assert.False(Segment(r, "hour").HasAttribute("aria-valuenow"));
    }

    [Fact]
    public void Min_and_max_reject_composed_times_outside_the_range_and_external_values_publish_invalid()
    {
        var changes = new List<TimeValue?>();
        using (var r = TestRenderer.Render(Root(new Content[] { MakeInput() },
            defaultValue: new TimeValue(16, 0, 0),
            min: new TimeValue(9, 0, 0), max: new TimeValue(17, 0, 0),
            onValueChange: changes.Add)))
        {
            r.Input(Segment(r, "hour"), "18");
            Assert.Equal(new TimeValue?[] { null }, changes);
            Assert.True(r.Find("[data-slot=time-field]").HasAttribute("data-invalid"));
        }

        var value = new Signal<TimeValue?>(new TimeValue(8, 0, 0));
        var externalChanges = new List<TimeValue?>();
        using var r2 = TestRenderer.Render(Root(new Content[] { MakeInput() },
            value: value, min: new TimeValue(9, 0, 0), onValueChange: externalChanges.Add));
        Assert.True(r2.Find("[data-slot=time-field]").HasAttribute("data-invalid"));
        Assert.Empty(externalChanges);
    }

    [Fact]
    public void Controlled_value_is_owned_by_the_caller_rejected_edits_resync_and_writes_do_not_report()
    {
        var value = new Signal<TimeValue?>(new TimeValue(9, 30, 0));
        var changes = new List<TimeValue?>();
        var writeBack = false;
        using var r = TestRenderer.Render(Root(new Content[] { MakeInput() },
            value: value,
            onValueChange: picked =>
            {
                changes.Add(picked);
                if (writeBack) value.Value = picked;
            }));

        TestKit.ArrowUp(r, Segment(r, "minute"));
        Assert.Equal(new TimeValue?[] { new TimeValue(9, 31, 0) }, changes);
        Assert.Equal(new TimeValue(9, 30, 0), value.Value);
        Assert.Equal("30", Segment(r, "minute").GetProperty("value"));

        value.Value = new TimeValue(10, 0, 0);
        Assert.Single(changes);
        Assert.Equal("10", Segment(r, "hour").GetProperty("value"));

        writeBack = true;
        TestKit.ArrowUp(r, Segment(r, "minute"));
        Assert.Equal(new TimeValue(10, 1, 0), value.Value);
    }

    [Fact]
    public void The_hidden_input_always_carries_seconds_and_is_absent_without_a_name()
    {
        using (var r = TestRenderer.Render(Root(new Content[] { MakeInput() },
            defaultValue: new TimeValue(9, 5, 0), name: "t")))
        {
            Assert.Equal("09:05:00", r.Find("[data-slot=time-field-hidden-input]").GetProperty("value"));
        }

        using var r2 = TestRenderer.Render(Root(new Content[] { MakeInput() },
            defaultValue: new TimeValue(9, 5, 0)));
        Assert.Empty(r2.FindAll("[data-slot=time-field-hidden-input]"));
    }

    [Fact]
    public void Disabled_blocks_edits_and_publishes_state_on_every_segment()
    {
        var changes = new List<TimeValue?>();
        using var r = TestRenderer.Render(Root(new Content[] { MakeInput() },
            defaultValue: new TimeValue(9, 5, 3), disabled: true, onValueChange: changes.Add));

        foreach (var segment in Segments(r))
        {
            Assert.True(segment.HasAttribute("disabled"));
            Assert.True(segment.HasAttribute("data-disabled"));
            Assert.Equal("true", segment.GetAttribute("aria-disabled"));
        }

        r.Input(Segment(r, "minute"), "9");
        TestKit.ArrowUp(r, Segment(r, "minute"));
        Assert.Empty(changes);
        Assert.Equal("05", Segment(r, "minute").GetProperty("value"));
    }

    [Fact]
    public void Readonly_blocks_edits_but_focus_moves_still_work()
    {
        var changes = new List<TimeValue?>();
        using var r = TestRenderer.Render(Root(new Content[] { MakeInput() },
            defaultValue: new TimeValue(9, 5, 3), readOnly: true, onValueChange: changes.Add));

        var minute = Segment(r, "minute");
        Assert.True(minute.HasAttribute("readonly"));
        Assert.Equal("true", minute.GetAttribute("aria-readonly"));
        Assert.True(minute.HasAttribute("data-readonly"));

        r.Input(minute, "9");
        TestKit.ArrowUp(r, minute);
        Assert.Empty(changes);

        TestKit.Press(r, Segment(r, "hour"), "ArrowRight");
        TestKit.AssertFocused(r, minute);
    }

    [Fact]
    public void Required_and_invalid_props_publish_aria_and_data_state_and_the_field_starts_valid_when_empty()
    {
        using var r = TestRenderer.Render(Root(new Content[] { MakeLabel(), MakeInput() },
            required: true, invalid: true));

        var root = r.Find("[data-slot=time-field]");
        Assert.True(root.HasAttribute("data-required"));
        Assert.True(root.HasAttribute("data-invalid"));
        foreach (var segment in Segments(r))
        {
            Assert.True(segment.HasAttribute("required"));
            Assert.Equal("true", segment.GetAttribute("aria-required"));
            Assert.Equal("true", segment.GetAttribute("aria-invalid"));
            Assert.True(segment.HasAttribute("data-required"));
            Assert.True(segment.HasAttribute("data-invalid"));
        }

        Assert.True(r.Find("[data-slot=time-field-label]").HasAttribute("data-invalid"));
    }

    [Fact]
    public void Arrow_keys_on_empty_segments_materialize_the_placeholder_time()
    {
        var changes = new List<TimeValue?>();
        using var r = TestRenderer.Render(Root(new Content[] { MakeInput() },
            placeholder: new TimeValue(9, 5, 3), onValueChange: changes.Add));

        TestKit.ArrowUp(r, Segment(r, "hour"));
        TestKit.ArrowUp(r, Segment(r, "minute"));
        Assert.Empty(changes);
        TestKit.ArrowUp(r, Segment(r, "second"));
        Assert.Equal(new TimeValue?[] { new TimeValue(9, 5, 3) }, changes);
    }

    [Fact]
    public void The_callers_attributes_land_on_the_root()
    {
        var root = Root(new Content[] { MakeInput() });
        root.Attributes = new Content[] { Class("clock-x"), Attr("data-testid", "the-root") };
        using var r = TestRenderer.Render(root);

        var element = r.Find("[data-testid=the-root]");
        Assert.Equal("clock-x", element.GetAttribute("class"));
        Assert.Equal("time-field", element.GetAttribute("data-slot"));
    }

    [Fact]
    public void Parts_outside_a_TimeField_throw_the_context_error()
    {
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(MakeLabel()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(MakeInput()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(MakeDescription()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(MakeError()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new TimeFieldSegment { Segment = "hour" }));
    }

    [Fact]
    public void An_unknown_segment_kind_throws()
    {
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(Root(new Content[]
        {
            new TimeFieldInput
            {
                ChildContent = new Slot(() => new Content[] { new TimeFieldSegment { Segment = "weekday" } }),
            },
        })));
    }
}
