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
/// Covers <see cref="DatePicker"/> and its parts: trigger/content markup and ARIA, open/
/// close through the trigger, Escape and light dismiss, calendar selection committing the
/// value and closing (or staying open with <see cref="DatePicker.CloseOnSelect"/> off),
/// controlled value and controlled open, the segmented input inside the picker, the value
/// display, disabled state, the hidden form input, caller attributes, and parts outside the
/// root throwing. As in the popover tests, the browser's light-dismiss arrives in the fake
/// DOM as a <c>beforetoggle</c> on the content.
/// </summary>
public class DatePickerTests
{
    private static readonly DateValue Jan15 = new(2024, 1, 15);

    private static DatePickerLabel MakeLabel(string text = "Date") => new()
    {
        ChildContent = new Slot(() => Text(text)),
    };

    private static DatePickerTrigger MakeTrigger() => new();

    private static DatePickerContent MakeContent(bool autoFocus = true) => new()
    {
        AutoFocus = autoFocus,
    };

    private static DatePickerDescription MakeDescription(string text = "Pick a day.") => new()
    {
        ChildContent = new Slot(() => Text(text)),
    };

    private static DatePickerError MakeError(string text = "That date is not valid.") => new()
    {
        ChildContent = new Slot(() => Text(text)),
    };

    private static DatePicker Root(Content[] parts,
        List<DateValue?>? valueChanges = null,
        List<bool>? openChanges = null,
        Signal<DateValue?>? value = null,
        DateValue? defaultValue = null,
        Signal<bool>? open = null,
        bool defaultOpen = false,
        DateValue? min = null,
        DateValue? max = null,
        Func<DateValue, bool>? isDateDisabled = null,
        int numberOfMonths = 1,
        bool closeOnSelect = true,
        bool required = false, bool disabled = false, bool readOnly = false, bool invalid = false,
        string? name = null, string? id = "picker") => new()
    {
        Id = id,
        Value = value,
        DefaultValue = defaultValue,
        OnValueChange = valueChanges is null ? null : new Action<DateValue?>(valueChanges.Add),
        Open = open,
        DefaultOpen = defaultOpen,
        OnOpenChange = openChanges is null ? null : new Action<bool>(openChanges.Add),
        MinValue = min,
        MaxValue = max,
        IsDateDisabled = isDateDisabled,
        NumberOfMonths = numberOfMonths,
        CloseOnSelect = closeOnSelect,
        Required = required,
        Disabled = disabled,
        ReadOnly = readOnly,
        Invalid = invalid,
        Name = name,
        ChildContent = new Slot(() => parts),
    };

    private static Content[] DefaultParts() => new Content[] { MakeLabel(), MakeTrigger(), MakeContent() };

    private static TestElement Trigger(TestRenderer r) => r.Find("button[data-slot=date-picker-trigger]");

    private static TestElement Content(TestRenderer r) => r.Find("[data-slot=date-picker-content]");

    private static TestElement DayButton(TestRenderer r, string iso)
    {
        foreach (var button in r.FindAll("[data-slot=calendar-cell]"))
        {
            if (button.GetAttribute("data-value") == iso) return button;
        }

        throw new InvalidOperationException("No day button for " + iso);
    }

    [Fact]
    public void Renders_root_trigger_and_content_with_popover_aria_and_a_default_calendar()
    {
        var openChanges = new List<bool>();
        using var r = TestRenderer.Render(Root(DefaultParts(), defaultValue: Jan15,
            openChanges: openChanges, name: "date"));

        var root = r.Find("[data-slot=date-picker]");
        Assert.Equal("div", root.Tag);
        Assert.Equal("group", root.GetAttribute("role"));
        Assert.Equal("closed", root.GetAttribute("data-state"));

        var trigger = Trigger(r);
        Assert.Equal("button", trigger.GetAttribute("type"));
        Assert.Equal("dialog", trigger.GetAttribute("aria-haspopup"));
        Assert.Equal("false", trigger.GetAttribute("aria-expanded"));
        Assert.Equal("closed", trigger.GetAttribute("data-state"));
        Assert.Equal("Choose date", trigger.GetAttribute("aria-label"));
        Assert.Contains("🗓", trigger.Text);

        var content = Content(r);
        Assert.Equal("dialog", content.GetAttribute("role"));
        Assert.Equal("auto", content.GetAttribute("popover"));
        Assert.Equal("closed", content.GetAttribute("data-state"));
        Assert.Equal("bottom", content.GetAttribute("data-side"));
        Assert.Equal(content.GetAttribute("id"), trigger.GetAttribute("aria-controls"));
        Assert.Equal(content.GetAttribute("id"), trigger.GetAttribute("popovertarget"));

        // The default calendar renders inside the (closed) content.
        Assert.Equal("January 2024", r.Find("[data-slot=calendar-title]").Text);
        Assert.True(DayButton(r, "2024-01-15").HasAttribute("data-selected"));

        var hidden = r.Find("[data-slot=date-picker-hidden-input]");
        Assert.Equal("date", hidden.GetAttribute("name"));
        Assert.Equal("2024-01-15", hidden.GetProperty("value"));
        Assert.Empty(openChanges);
    }

    [Fact]
    public void The_trigger_toggles_the_popover_reporting_each_change()
    {
        var openChanges = new List<bool>();
        using var r = TestRenderer.Render(Root(DefaultParts(), openChanges: openChanges));

        r.Click(Trigger(r));
        Assert.Equal("open", Content(r).GetAttribute("data-state"));
        Assert.Equal("true", Trigger(r).GetAttribute("aria-expanded"));
        Assert.Equal("open", Trigger(r).GetAttribute("data-state"));
        Assert.Equal("open", r.Find("[data-slot=date-picker]").GetAttribute("data-state"));
        Assert.Equal(new[] { true }, openChanges);

        r.Click(Trigger(r));
        Assert.Equal("closed", Content(r).GetAttribute("data-state"));
        Assert.Equal(new[] { true, false }, openChanges);
    }

    [Fact]
    public void Selecting_a_day_commits_the_value_closes_and_returns_focus_to_the_trigger()
    {
        var changes = new List<DateValue?>();
        var openChanges = new List<bool>();
        using var r = TestRenderer.Render(Root(DefaultParts(), changes, openChanges,
            defaultValue: Jan15, name: "date"));

        r.Click(Trigger(r));
        Assert.Empty(changes);

        r.Click(DayButton(r, "2024-01-20"));
        Assert.Equal(new DateValue?[] { new DateValue(2024, 1, 20) }, changes);
        Assert.Equal("closed", Content(r).GetAttribute("data-state"));
        Assert.Equal(new[] { true, false }, openChanges);
        Assert.Equal("2024-01-20", r.Find("[data-slot=date-picker-hidden-input]").GetProperty("value"));

        // Focus returns to the trigger on the next tick (After(0)), after the calendar's
        // own click path has refocused the picked day.
        r.AdvanceTime(1);
        TestKit.AssertFocused(r, Trigger(r));
    }

    [Fact]
    public void Selecting_a_day_stays_open_when_close_on_select_is_off()
    {
        var changes = new List<DateValue?>();
        var openChanges = new List<bool>();
        using var r = TestRenderer.Render(Root(DefaultParts(), changes, openChanges,
            defaultValue: Jan15, closeOnSelect: false));

        r.Click(Trigger(r));
        r.Click(DayButton(r, "2024-01-20"));
        Assert.Equal(new DateValue?[] { new DateValue(2024, 1, 20) }, changes);
        Assert.Equal("open", Content(r).GetAttribute("data-state"));
        Assert.Equal(new[] { true }, openChanges);
    }

    [Fact]
    public void Escape_closes_and_reports()
    {
        var openChanges = new List<bool>();
        using var r = TestRenderer.Render(Root(DefaultParts(), openChanges: openChanges,
            defaultValue: Jan15));

        r.Click(Trigger(r));
        TestKit.Escape(r, DayButton(r, "2024-01-15"));

        // The popover is popover="auto": the dismiss layer leaves Escape to the browser,
        // whose close arrives as beforetoggle — the fake DOM has no light dismiss of its
        // own, so dispatch it directly (as in the popover tests).
        r.Dispatch(Content(r), new DomEvent("beforetoggle") { NewState = "closed" });

        Assert.Equal("closed", Content(r).GetAttribute("data-state"));
        Assert.Equal(new[] { true, false }, openChanges);
    }

    [Fact]
    public void An_outside_click_closes_and_reports()
    {
        var openChanges = new List<bool>();
        using var r = TestRenderer.Render(Root(DefaultParts(), openChanges: openChanges));

        r.Click(Trigger(r));

        // In the fake DOM the browser's light dismiss (Escape / outside click on the
        // popover="auto" panel) arrives as beforetoggle, as in the popover tests.
        r.Dispatch(Content(r), new DomEvent("beforetoggle") { NewState = "closed" });

        Assert.Equal("closed", Content(r).GetAttribute("data-state"));
        Assert.Equal(new[] { true, false }, openChanges);
    }

    [Fact]
    public void Controlled_open_follows_the_callers_signal_and_reports_only_user_changes()
    {
        var valueChanges = new List<DateValue?>();
        var openChanges = new List<bool>();
        var open = new Signal<bool>(false);
        using var r = TestRenderer.Render(Root(DefaultParts(), valueChanges, openChanges,
            open: open, defaultValue: Jan15));

        // A caller write opens without reporting.
        open.Value = true;
        Assert.Equal("open", Content(r).GetAttribute("data-state"));
        Assert.Empty(openChanges);

        // A calendar selection closes through the user path: the signal is written (the
        // popover convention) and the change reports once.
        r.Click(DayButton(r, "2024-01-20"));
        Assert.False(open.Value);
        Assert.Equal(new[] { false }, openChanges);
        Assert.Equal(new DateValue?[] { new DateValue(2024, 1, 20) }, valueChanges);
    }

    [Fact]
    public void Controlled_value_selection_reports_and_the_caller_owns_the_signal()
    {
        var changes = new List<DateValue?>();
        var value = new Signal<DateValue?>(Jan15);
        using var r = TestRenderer.Render(Root(DefaultParts(), changes, value: value, defaultOpen: true));

        r.Click(DayButton(r, "2024-01-20"));
        Assert.Equal(new DateValue?[] { new DateValue(2024, 1, 20) }, changes);
        // The calendar keeps showing the caller's (unwritten) value...
        Assert.Equal(Jan15, value.Value);
        Assert.True(DayButton(r, "2024-01-15").HasAttribute("data-selected"));

        // ...until the caller writes it, which does not report.
        value.Value = new DateValue(2024, 1, 25);
        Assert.Single(changes);
        Assert.True(DayButton(r, "2024-01-25").HasAttribute("data-selected"));
    }

    [Fact]
    public void The_segmented_input_inside_the_picker_shares_the_value_with_the_calendar()
    {
        var changes = new List<DateValue?>();
        var parts = new Content[]
        {
            MakeLabel(),
            new DateFieldInput(),
            MakeTrigger(),
            MakeContent(),
            MakeDescription(),
        };
        using var r = TestRenderer.Render(Root(parts, changes, defaultValue: Jan15));

        var day = r.Find("[data-slot=date-field-segment][data-type=day]");
        r.Input(day, "20");
        Assert.Equal(new DateValue?[] { new DateValue(2024, 1, 20) }, changes);
        // The calendar (still on January, the value's month) shows the new selection.
        Assert.True(DayButton(r, "2024-01-20").HasAttribute("data-selected"));
        // Typing does not open the popover.
        Assert.Equal("closed", Content(r).GetAttribute("data-state"));
    }

    [Fact]
    public void The_value_part_shows_the_iso_date_or_its_placeholder()
    {
        var trigger = new DatePickerTrigger
        {
            ChildContent = new Slot(() => new Content[]
            {
                new DatePickerValue { ChildContent = new Slot(() => Text("Pick a date")) },
            }),
        };
        var parts = new Content[] { MakeLabel(), trigger, MakeContent() };

        var value = new Signal<DateValue?>(null);
        using (var r = TestRenderer.Render(Root(parts, value: value)))
        {
            var display = r.Find("[data-slot=date-picker-value]");
            Assert.Equal("Pick a date", display.Text);
            Assert.True(display.HasAttribute("data-placeholder-shown"));

            value.Value = Jan15;
            Assert.Equal("2024-01-15", r.Find("[data-slot=date-picker-value]").Text);
            Assert.False(r.Find("[data-slot=date-picker-value]").HasAttribute("data-placeholder-shown"));
        }
    }

    [Fact]
    public void Custom_content_can_place_the_wired_calendar_itself()
    {
        var changes = new List<DateValue?>();
        var content = new DatePickerContent
        {
            ChildContent = new Slot(() => new Content[] { new DatePickerCalendar() }),
        };
        var parts = new Content[] { MakeLabel(), MakeTrigger(), content };
        using var r = TestRenderer.Render(Root(parts, changes, defaultValue: Jan15));

        r.Click(Trigger(r));
        r.Click(DayButton(r, "2024-01-18"));
        Assert.Equal(new DateValue?[] { new DateValue(2024, 1, 18) }, changes);
        Assert.Equal("closed", Content(r).GetAttribute("data-state"));
    }

    [Fact]
    public void Min_max_and_unavailable_dates_disable_calendar_days()
    {
        using var r = TestRenderer.Render(Root(DefaultParts(),
            defaultValue: Jan15,
            min: new DateValue(2024, 1, 10),
            max: new DateValue(2024, 1, 20),
            isDateDisabled: date => date == new DateValue(2024, 1, 15)));

        Assert.True(DayButton(r, "2024-01-05").HasAttribute("disabled"));
        Assert.True(DayButton(r, "2024-01-15").HasAttribute("disabled"));
        Assert.True(DayButton(r, "2024-01-25").HasAttribute("disabled"));
        Assert.False(DayButton(r, "2024-01-18").HasAttribute("disabled"));
    }

    [Fact]
    public void Disabled_disables_the_trigger_and_the_calendar_and_never_opens()
    {
        var openChanges = new List<bool>();
        using var r = TestRenderer.Render(Root(DefaultParts(), openChanges: openChanges,
            defaultValue: Jan15, disabled: true));

        var trigger = Trigger(r);
        Assert.True(trigger.HasAttribute("disabled"));
        Assert.True(trigger.HasAttribute("data-disabled"));
        Assert.True(r.Find("[data-slot=date-picker]").HasAttribute("data-disabled"));

        r.Click(trigger);
        Assert.Equal("closed", Content(r).GetAttribute("data-state"));
        Assert.Empty(openChanges);
        Assert.True(DayButton(r, "2024-01-20").HasAttribute("disabled"));
    }

    [Fact]
    public void Required_and_invalid_publish_state_on_the_root()
    {
        using var r = TestRenderer.Render(Root(new Content[]
        {
            MakeLabel(), MakeTrigger(), MakeContent(), MakeError(),
        }, required: true, invalid: true));

        var root = r.Find("[data-slot=date-picker]");
        Assert.True(root.HasAttribute("data-required"));
        Assert.True(root.HasAttribute("data-invalid"));
        Assert.Equal("true", root.GetAttribute("aria-invalid"));
        Assert.True(r.Find("[data-slot=date-picker-label]").HasAttribute("data-invalid"));
        Assert.True(r.Find("[data-slot=date-picker-error]").HasAttribute("data-required"));
    }

    [Fact]
    public void The_trigger_aria_label_is_overridable_through_caller_attributes()
    {
        var trigger = MakeTrigger();
        trigger.Attributes = new Content[] { Attr("aria-label", "Pick day"), Attr("class", "trig-x") };
        var parts = new Content[] { MakeLabel(), trigger, MakeContent() };
        using var r = TestRenderer.Render(Root(parts));

        var element = Trigger(r);
        Assert.Equal("Pick day", element.GetAttribute("aria-label"));
        Assert.Equal("trig-x", element.GetAttribute("class"));
        Assert.Equal("date-picker-trigger", element.GetAttribute("data-slot"));
    }

    [Fact]
    public void The_callers_attributes_land_on_the_root()
    {
        var picker = Root(DefaultParts());
        picker.Attributes = new Content[] { Class("picker-x"), Attr("data-testid", "the-root") };
        using var r = TestRenderer.Render(picker);

        var element = r.Find("[data-testid=the-root]");
        Assert.Equal("picker-x", element.GetAttribute("class"));
        Assert.Equal("date-picker", element.GetAttribute("data-slot"));
        Assert.Equal("group", element.GetAttribute("role"));
    }

    [Fact]
    public void Parts_outside_a_DatePicker_throw_the_context_error()
    {
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(MakeLabel()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(MakeTrigger()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(MakeContent()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new DatePickerValue()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new DatePickerCalendar()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(MakeDescription()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(MakeError()));
    }
}
