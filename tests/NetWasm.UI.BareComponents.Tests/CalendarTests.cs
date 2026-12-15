using System;
using System.Collections.Generic;
using NetWasm.UI;
using NetWasm.UI.BareComponents.Date;
using NetWasm.UI.Reactive;
using NetWasm.UI.Testing;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents.Tests;

/// <summary>
/// Covers the <see cref="Calendar"/> family: the auto-rendered month grid shape
/// (weekday headers, week rows, outside-month filler days), first-day-of-week rotation,
/// multi-month windows, selected/today/disabled state, min/max paging limits, prev/next
/// buttons, the full keyboard contract (arrows, PageUp/PageDown with Shift, Home/End,
/// Enter/Space) including month rollover and disabled skipping, controlled/uncontrolled
/// selection with the callback firing only on user change, read-only mode, the hidden
/// form input, caller attributes, manual part composition, and parts outside the root
/// (or grid/day) throwing. January 2024 is the pinned month throughout (the 15th was a
/// Monday), so no test depends on the real today except the two that read
/// <see cref="DateValue.Today"/> themselves.
/// </summary>
public class CalendarTests
{
    private static readonly DateValue Jan15 = new(2024, 1, 15);

    private static Calendar Standard(
        List<DateValue?>? changes = null,
        Signal<DateValue?>? value = null,
        DateValue? defaultValue = null,
        DateValue? min = null,
        DateValue? max = null,
        Func<DateValue, bool>? isDateDisabled = null,
        int numberOfMonths = 1,
        int firstDayOfWeek = 0,
        bool disabled = false,
        bool readOnly = false,
        string? name = null,
        Content[]? rootAttributes = null,
        Content[]? prevAttributes = null,
        object? grids = null)
    {
        Content[] gridParts;
        if (grids is Content[] manualGrids)
        {
            gridParts = manualGrids;
        }
        else if (numberOfMonths > 1)
        {
            gridParts = new Content[numberOfMonths];
            for (var i = 0; i < numberOfMonths; i++) gridParts[i] = new CalendarGrid { Offset = i };
        }
        else
        {
            gridParts = [new CalendarGrid()];
        }

        var parts = new List<Content>
        {
            new CalendarHeader
            {
                ChildContent = new Slot(() => new Content[]
                {
                    new CalendarPrev { Attributes = prevAttributes ?? [], ChildContent = new Slot(() => Text("Prev")) },
                    new CalendarTitle(),
                    new CalendarNext { ChildContent = new Slot(() => Text("Next")) },
                }),
            },
        };
        parts.AddRange(gridParts);

        return new Calendar
        {
            Value = value,
            DefaultValue = defaultValue,
            OnValueChange = changes is null ? null : changes.Add,
            MinValue = min,
            MaxValue = max,
            IsDateDisabled = isDateDisabled,
            NumberOfMonths = numberOfMonths,
            FirstDayOfWeek = firstDayOfWeek,
            Disabled = disabled,
            ReadOnly = readOnly,
            Name = name,
            Attributes = rootAttributes ?? [],
            ChildContent = new Slot(() => parts.ToArray()),
        };
    }

    private static TestElement DayButton(TestRenderer r, string iso)
    {
        foreach (var button in r.FindAll("[data-slot=calendar-cell]"))
        {
            if (button.GetAttribute("data-value") == iso) return button;
        }

        throw new InvalidOperationException("No day button for " + iso);
    }

    private static TestElement DayCell(TestRenderer r, string iso)
    {
        foreach (var cell in r.FindAll("[data-slot=calendar-day]"))
        {
            if (cell.GetAttribute("data-value") == iso) return cell;
        }

        throw new InvalidOperationException("No day cell for " + iso);
    }

    private static List<TestElement> TabStops(TestRenderer r)
    {
        var stops = new List<TestElement>();
        foreach (var button in r.FindAll("[data-slot=calendar-cell]"))
        {
            if (button.GetAttribute("tabindex") == "0") stops.Add(button);
        }

        return stops;
    }

    private static List<string> WeekdayTexts(TestRenderer r)
    {
        var texts = new List<string>();
        foreach (var cell in r.FindAll("[data-slot=calendar-weekday]")) texts.Add(cell.Text);
        return texts;
    }

    [Fact]
    public void Renders_the_january_2024_grid_shape_with_outside_month_filler_days()
    {
        using var r = TestRenderer.Render(Standard(defaultValue: Jan15));

        var root = r.Find("[data-slot=calendar]");
        Assert.Equal("div", root.Tag);
        Assert.Equal("group", root.GetAttribute("role"));
        Assert.Equal("January 2024", root.GetAttribute("aria-label"));
        Assert.Equal("January 2024", r.Find("[data-slot=calendar-title]").Text);
        Assert.Equal("h2", r.Find("[data-slot=calendar-title]").Tag);

        var grid = r.Find("[data-slot=calendar-grid]");
        Assert.Equal("table", grid.Tag);
        Assert.Equal("grid", grid.GetAttribute("role"));
        Assert.Equal("January 2024", grid.GetAttribute("aria-label"));
        Assert.Equal("2024-01-01", grid.GetAttribute("data-month"));
        Assert.Equal("false", grid.GetAttribute("aria-multiselectable"));

        // Sunday-first: Jan 1 2024 was a Monday, so 5 week rows (35 cells), one leading
        // filler day (Dec 31) and three trailing ones (Feb 1-3).
        Assert.Equal(new[] { "Sun", "Mon", "Tue", "Wed", "Thu", "Fri", "Sat" }, WeekdayTexts(r));
        Assert.Equal(5, r.FindAll("[data-slot=calendar-week]").Count);
        var headerCells = r.FindAll("[data-slot=calendar-weekday]");
        Assert.Equal("th", headerCells[0].Tag);
        Assert.Equal("col", headerCells[0].GetAttribute("scope"));

        var buttons = r.FindAll("[data-slot=calendar-cell]");
        Assert.Equal(35, buttons.Count);
        var outside = 0;
        var inMonth = 0;
        foreach (var button in buttons)
        {
            if (button.HasAttribute("data-outside-month")) outside++;
            else inMonth++;
        }

        Assert.Equal(31, inMonth);
        Assert.Equal(4, outside);
        Assert.True(DayButton(r, "2023-12-31").HasAttribute("data-outside-month"));
        Assert.False(DayButton(r, "2024-01-01").HasAttribute("data-outside-month"));
        Assert.False(DayButton(r, "2024-02-03").HasAttribute("data-outside-month") == false);

        // The td part wraps the button and publishes the same identity.
        var day = DayButton(r, "2024-01-15");
        Assert.Equal("2024-01-15", day.GetAttribute("data-value"));
        Assert.Equal("day", day.GetAttribute("data-type"));
        Assert.Equal("15", day.Text);
        var cell = r.Find("[data-slot-value=2024-01-15]");
        Assert.Equal("td", cell.Tag);
        Assert.Equal("gridcell", cell.GetAttribute("role"));
    }

    [Fact]
    public void FirstDayOfWeek_rotates_the_header_and_the_first_week()
    {
        using (var r = TestRenderer.Render(Standard(defaultValue: Jan15, firstDayOfWeek: 1)))
        {
            Assert.Equal(new[] { "Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun" }, WeekdayTexts(r));
            var buttons = r.FindAll("[data-slot=calendar-cell]");
            Assert.Equal("2024-01-01", buttons[0].GetAttribute("data-value"));
            Assert.False(buttons[0].HasAttribute("data-outside-month"));
            Assert.Equal(5, r.FindAll("[data-slot=calendar-week]").Count);
            Assert.True(DayButton(r, "2024-02-04").HasAttribute("data-outside-month"));
        }

        using (var r = TestRenderer.Render(Standard(defaultValue: Jan15, firstDayOfWeek: 6)))
        {
            Assert.Equal("Sat", WeekdayTexts(r)[0]);
            Assert.Equal("Sun", WeekdayTexts(r)[1]);
            var buttons = r.FindAll("[data-slot=calendar-cell]");
            Assert.Equal("2023-12-30", buttons[0].GetAttribute("data-value"));
        }
    }

    [Fact]
    public void Selected_today_and_bounds_publish_their_data_and_labels()
    {
        var today = DateValue.Today;
        using var r = TestRenderer.Render(Standard(
            defaultValue: today,
            min: today.AddDays(-5),
            max: today.AddDays(5)));

        var selected = DayButton(r, today.ToString());
        Assert.True(selected.HasAttribute("data-selected"));
        // aria-selected belongs to the gridcell, not the button (unsupported on role=button).
        Assert.Null(selected.GetAttribute("aria-selected"));
        Assert.Equal("true", DayCell(r, today.ToString()).GetAttribute("aria-selected"));
        Assert.True(selected.HasAttribute("data-today"));
        Assert.Equal("date", r.Find("[data-slot-value=" + today + "]").GetAttribute("aria-current"));
        Assert.StartsWith("Today, ", selected.GetAttribute("aria-label"));
        Assert.Contains(" selected", selected.GetAttribute("aria-label"));

        var other = DayButton(r, today.AddDays(1).ToString());
        Assert.False(other.HasAttribute("data-selected"));
        Assert.Null(DayCell(r, today.AddDays(1).ToString()).GetAttribute("aria-selected"));
        Assert.False(other.HasAttribute("data-today"));

        var first = DayButton(r, today.AddDays(-5).ToString());
        Assert.EndsWith(", First available date", first.GetAttribute("aria-label"));
        var last = DayButton(r, today.AddDays(5).ToString());
        Assert.EndsWith(", Last available date", last.GetAttribute("aria-label"));

        // The selected day is the single tab stop and is highlighted.
        var stops = TabStops(r);
        Assert.Single(stops);
        Assert.Equal(today.ToString(), stops[0].GetAttribute("data-value"));
        Assert.True(selected.HasAttribute("data-highlighted"));
        Assert.False(other.HasAttribute("data-highlighted"));
    }

    [Fact]
    public void Min_and_max_disable_out_of_range_days_and_both_paging_buttons()
    {
        var changes = new List<DateValue?>();
        using var r = TestRenderer.Render(Standard(
            changes,
            defaultValue: Jan15,
            min: new DateValue(2024, 1, 10),
            max: new DateValue(2024, 1, 20)));

        var before = DayButton(r, "2024-01-05");
        Assert.True(before.HasAttribute("disabled"));
        Assert.True(before.HasAttribute("data-disabled"));
        var after = DayButton(r, "2024-01-25");
        Assert.True(after.HasAttribute("disabled"));
        Assert.True(after.HasAttribute("data-disabled"));
        Assert.False(DayButton(r, "2024-01-15").HasAttribute("disabled"));

        r.Click(before);
        r.Click(after);
        Assert.Empty(changes);

        Assert.True(r.Find("[data-slot=calendar-prev]").HasAttribute("disabled"));
        Assert.True(r.Find("[data-slot=calendar-next]").HasAttribute("disabled"));
        Assert.Equal("Previous month", r.Find("[data-slot=calendar-prev]").GetAttribute("aria-label"));
        Assert.Equal("Next month", r.Find("[data-slot=calendar-next]").GetAttribute("aria-label"));
        Assert.Equal("button", r.Find("[data-slot=calendar-prev]").GetAttribute("type"));

        // Disabled paging changes nothing.
        r.Click(r.Find("[data-slot=calendar-next]"));
        Assert.Equal("January 2024", r.Find("[data-slot=calendar-title]").Text);
    }

    [Fact]
    public void Prev_and_next_page_by_one_month_and_move_the_focused_date()
    {
        using var r = TestRenderer.Render(Standard(
            defaultValue: Jan15,
            min: new DateValue(2023, 12, 1),
            max: new DateValue(2024, 2, 29)));

        Assert.False(r.Find("[data-slot=calendar-prev]").HasAttribute("disabled"));
        Assert.False(r.Find("[data-slot=calendar-next]").HasAttribute("disabled"));

        r.Click(r.Find("[data-slot=calendar-next]"));
        Assert.Equal("February 2024", r.Find("[data-slot=calendar-title]").Text);
        Assert.Equal("2024-02-01", r.Find("[data-slot=calendar-grid]").GetAttribute("data-month"));
        Assert.Equal("2024-02-15", TabStops(r)[0].GetAttribute("data-value"));
        // February (the max month) disables Next.
        Assert.True(r.Find("[data-slot=calendar-next]").HasAttribute("disabled"));

        r.Click(r.Find("[data-slot=calendar-prev]"));
        Assert.Equal("January 2024", r.Find("[data-slot=calendar-title]").Text);
        r.Click(r.Find("[data-slot=calendar-prev]"));
        Assert.Equal("December 2023", r.Find("[data-slot=calendar-title]").Text);
        Assert.Equal("2023-12-15", TabStops(r)[0].GetAttribute("data-value"));
        Assert.True(r.Find("[data-slot=calendar-prev]").HasAttribute("disabled"));
    }

    [Fact]
    public void Multi_month_shows_one_grid_per_month_with_one_tab_stop()
    {
        using var r = TestRenderer.Render(Standard(defaultValue: Jan15, numberOfMonths: 2));

        Assert.Equal("January 2024 to February 2024", r.Find("[data-slot=calendar-title]").Text);
        var grids = r.FindAll("[data-slot=calendar-grid]");
        Assert.Equal(2, grids.Count);
        Assert.Equal("2024-01-01", grids[0].GetAttribute("data-month"));
        Assert.Equal("2024-02-01", grids[1].GetAttribute("data-month"));
        Assert.Equal("January 2024", grids[0].GetAttribute("aria-label"));
        Assert.Equal("February 2024", grids[1].GetAttribute("aria-label"));

        var stops = TabStops(r);
        Assert.Single(stops);
        Assert.Equal("2024-01-15", stops[0].GetAttribute("data-value"));

        // Paging moves the whole two-month window.
        r.Click(r.Find("[data-slot=calendar-next]"));
        Assert.Equal("2024-03-01", r.FindAll("[data-slot=calendar-grid]")[0].GetAttribute("data-month"));
        Assert.Equal("March 2024 to April 2024", r.Find("[data-slot=calendar-title]").Text);
    }

    [Fact]
    public void Arrows_move_focus_by_day_and_week_without_selecting()
    {
        var changes = new List<DateValue?>();
        using var r = TestRenderer.Render(Standard(changes, defaultValue: Jan15));

        var day15 = DayButton(r, "2024-01-15");
        r.Focus(day15);
        Assert.Empty(changes);

        TestKit.Press(r, day15, "ArrowRight");
        TestKit.AssertFocused(r, DayButton(r, "2024-01-16"));
        Assert.Equal("2024-01-16", TabStops(r)[0].GetAttribute("data-value"));

        TestKit.Press(r, DayButton(r, "2024-01-16"), "ArrowLeft");
        TestKit.AssertFocused(r, DayButton(r, "2024-01-15"));

        TestKit.Press(r, DayButton(r, "2024-01-15"), "ArrowDown");
        TestKit.AssertFocused(r, DayButton(r, "2024-01-22"));

        TestKit.Press(r, DayButton(r, "2024-01-22"), "ArrowUp");
        TestKit.AssertFocused(r, DayButton(r, "2024-01-15"));
        Assert.Empty(changes);
        Assert.True(DayButton(r, "2024-01-15").HasAttribute("data-selected"));
    }

    [Fact]
    public void PageUp_PageDown_Home_End_and_shift_page_move_by_month_year_and_week()
    {
        using var r = TestRenderer.Render(Standard(defaultValue: Jan15));

        r.Focus(DayButton(r, "2024-01-15"));
        TestKit.Press(r, DayButton(r, "2024-01-15"), "PageDown");
        TestKit.AssertFocused(r, DayButton(r, "2024-02-15"));
        Assert.Equal("February 2024", r.Find("[data-slot=calendar-title]").Text);

        TestKit.Press(r, DayButton(r, "2024-02-15"), "PageUp");
        TestKit.AssertFocused(r, DayButton(r, "2024-01-15"));

        TestKit.Press(r, DayButton(r, "2024-01-15"), "PageDown", EventModifiers.Shift);
        TestKit.AssertFocused(r, DayButton(r, "2025-01-15"));
        Assert.Equal("January 2025", r.Find("[data-slot=calendar-title]").Text);

        TestKit.Press(r, DayButton(r, "2025-01-15"), "PageUp", EventModifiers.Shift);
        TestKit.AssertFocused(r, DayButton(r, "2024-01-15"));

        // Jan 15 2024 is a Monday; the Sunday-first week starts on the 14th, ends on the 20th.
        TestKit.Home(r, DayButton(r, "2024-01-15"));
        TestKit.AssertFocused(r, DayButton(r, "2024-01-14"));

        TestKit.End(r, DayButton(r, "2024-01-14"));
        TestKit.AssertFocused(r, DayButton(r, "2024-01-20"));
    }

    [Fact]
    public void Arrows_cross_month_boundaries_and_page_the_window()
    {
        using var r = TestRenderer.Render(Standard(defaultValue: Jan15));

        r.Focus(DayButton(r, "2024-01-31"));
        TestKit.Press(r, DayButton(r, "2024-01-31"), "ArrowRight");
        TestKit.AssertFocused(r, DayButton(r, "2024-02-01"));
        Assert.Equal("February 2024", r.Find("[data-slot=calendar-title]").Text);

        TestKit.Press(r, DayButton(r, "2024-02-01"), "ArrowLeft");
        TestKit.AssertFocused(r, DayButton(r, "2024-01-31"));
        Assert.Equal("January 2024", r.Find("[data-slot=calendar-title]").Text);

        TestKit.Press(r, DayButton(r, "2024-01-31"), "ArrowDown");
        TestKit.AssertFocused(r, DayButton(r, "2024-02-07"));
        Assert.Equal("February 2024", r.Find("[data-slot=calendar-title]").Text);
    }

    [Fact]
    public void Arrows_skip_disabled_dates()
    {
        var disabled16 = new DateValue(2024, 1, 16);
        var disabled17 = new DateValue(2024, 1, 17);
        var disabledFeb15 = new DateValue(2024, 2, 15);
        {
            using var r = TestRenderer.Render(Standard(
                defaultValue: Jan15,
                isDateDisabled: date => date == disabled16 || date == disabled17 || date == disabledFeb15));

            Assert.True(DayButton(r, "2024-01-16").HasAttribute("data-disabled"));
            Assert.True(DayButton(r, "2024-01-16").HasAttribute("disabled"));

            r.Focus(DayButton(r, "2024-01-15"));
            TestKit.Press(r, DayButton(r, "2024-01-15"), "ArrowRight");
            TestKit.AssertFocused(r, DayButton(r, "2024-01-18"));

            // Backwards over the same disabled run lands on the 15th again...
            TestKit.Press(r, DayButton(r, "2024-01-18"), "ArrowLeft");
            TestKit.AssertFocused(r, DayButton(r, "2024-01-15"));

            // ...and PageDown onto a disabled Feb 15 lands on Feb 16.
            TestKit.Press(r, DayButton(r, "2024-01-15"), "PageDown");
            TestKit.AssertFocused(r, DayButton(r, "2024-02-16"));
        }

        // Clicking a disabled date selects nothing.
        var changes = new List<DateValue?>();
        using var r2 = TestRenderer.Render(Standard(
            changes,
            defaultValue: Jan15,
            isDateDisabled: date => date == disabled16));
        r2.Click(DayButton(r2, "2024-01-16"));
        Assert.Empty(changes);
    }

    [Fact]
    public void Clicking_and_keyboard_select_in_uncontrolled_mode()
    {
        var changes = new List<DateValue?>();
        using var r = TestRenderer.Render(Standard(changes, defaultValue: Jan15));
        Assert.Empty(changes);

        r.Click(DayButton(r, "2024-01-20"));
        Assert.Equal(new DateValue?[] { new DateValue(2024, 1, 20) }, changes);
        Assert.True(DayButton(r, "2024-01-20").HasAttribute("data-selected"));
        Assert.False(DayButton(r, "2024-01-15").HasAttribute("data-selected"));
        TestKit.AssertFocused(r, DayButton(r, "2024-01-20"));

        // Re-selecting the same date fires nothing.
        r.Click(DayButton(r, "2024-01-20"));
        Assert.Single(changes);

        // Keyboard: arrows move only, Enter and Space select (once each, no click echo).
        TestKit.Press(r, DayButton(r, "2024-01-20"), "ArrowRight");
        Assert.Single(changes);
        TestKit.Enter(r, DayButton(r, "2024-01-21"));
        Assert.Equal(2, changes.Count);
        Assert.Equal(new DateValue(2024, 1, 21), changes[1]);
        Assert.True(DayButton(r, "2024-01-21").HasAttribute("data-selected"));

        TestKit.Press(r, DayButton(r, "2024-01-21"), "ArrowRight");
        TestKit.Space(r, DayButton(r, "2024-01-22"));
        Assert.Equal(new DateValue(2024, 1, 22), changes[2]);
    }

    [Fact]
    public void Controlled_value_is_owned_by_the_caller_and_the_callback_fires_only_for_user_changes()
    {
        var changes = new List<DateValue?>();
        var value = new Signal<DateValue?>(Jan15);
        using var r = TestRenderer.Render(Standard(changes, value: value));

        Assert.True(DayButton(r, "2024-01-15").HasAttribute("data-selected"));
        Assert.Empty(changes);

        // A user selection reports but does not write the caller's signal...
        r.Click(DayButton(r, "2024-01-20"));
        Assert.Equal(new DateValue?[] { new DateValue(2024, 1, 20) }, changes);
        Assert.Equal(Jan15, value.Value);
        Assert.True(DayButton(r, "2024-01-15").HasAttribute("data-selected"));
        Assert.False(DayButton(r, "2024-01-20").HasAttribute("data-selected"));

        // ...while a caller write moves the selection without reporting.
        value.Value = new DateValue(2024, 1, 25);
        Assert.Single(changes);
        Assert.True(DayButton(r, "2024-01-25").HasAttribute("data-selected"));
        Assert.False(DayButton(r, "2024-01-15").HasAttribute("data-selected"));
    }

    [Fact]
    public void A_writeback_handler_makes_the_controlled_calendar_follow_user_changes()
    {
        var value = new Signal<DateValue?>(Jan15);
        var calendar = Standard(defaultValue: null, value: value);
        calendar.OnValueChange = picked =>
        {
            value.Value = picked;
        };
        using var r = TestRenderer.Render(calendar);

        r.Click(DayButton(r, "2024-01-18"));
        Assert.Equal(new DateValue(2024, 1, 18), value.Value);
        Assert.True(DayButton(r, "2024-01-18").HasAttribute("data-selected"));
    }

    [Fact]
    public void No_default_value_focuses_today_and_opens_on_todays_month()
    {
        var today = DateValue.Today;
        using var r = TestRenderer.Render(Standard(defaultValue: null));

        var stops = TabStops(r);
        Assert.Single(stops);
        Assert.Equal(today.ToString(), stops[0].GetAttribute("data-value"));
        Assert.Equal(today.Year, int.Parse(r.Find("[data-slot=calendar-grid]").GetAttribute("data-month")!.Substring(0, 4)));
        Assert.False(DayButton(r, today.ToString()).HasAttribute("data-selected"));
    }

    [Fact]
    public void Read_only_keeps_focus_movement_but_never_selects()
    {
        var changes = new List<DateValue?>();
        using var r = TestRenderer.Render(Standard(changes, defaultValue: Jan15, readOnly: true));

        Assert.True(r.Find("[data-slot=calendar]").HasAttribute("data-readonly"));
        Assert.Equal("true", r.Find("[data-slot=calendar-grid]").GetAttribute("aria-readonly"));
        Assert.False(DayButton(r, "2024-01-20").HasAttribute("disabled"));
        Assert.True(DayButton(r, "2024-01-20").HasAttribute("data-readonly"));

        r.Click(DayButton(r, "2024-01-20"));
        Assert.Empty(changes);
        Assert.True(DayButton(r, "2024-01-15").HasAttribute("data-selected"));

        // Keyboard focus still moves; Enter still does not select.
        r.Focus(DayButton(r, "2024-01-15"));
        TestKit.Press(r, DayButton(r, "2024-01-15"), "ArrowRight");
        TestKit.AssertFocused(r, DayButton(r, "2024-01-16"));
        TestKit.Enter(r, DayButton(r, "2024-01-16"));
        Assert.Empty(changes);
    }

    [Fact]
    public void Disabled_disables_everything_and_removes_the_tab_stop()
    {
        var changes = new List<DateValue?>();
        using var r = TestRenderer.Render(Standard(changes, defaultValue: Jan15, disabled: true));

        Assert.True(r.Find("[data-slot=calendar]").HasAttribute("data-disabled"));
        Assert.Equal("true", r.Find("[data-slot=calendar-grid]").GetAttribute("aria-disabled"));

        var buttons = r.FindAll("[data-slot=calendar-cell]");
        Assert.NotEmpty(buttons);
        foreach (var button in buttons)
        {
            Assert.True(button.HasAttribute("disabled"));
            Assert.True(button.HasAttribute("data-disabled"));
            Assert.Equal("-1", button.GetAttribute("tabindex"));
        }

        Assert.True(r.Find("[data-slot=calendar-prev]").HasAttribute("disabled"));
        Assert.True(r.Find("[data-slot=calendar-next]").HasAttribute("disabled"));

        r.Click(DayButton(r, "2024-01-20"));
        Assert.Empty(changes);

        r.Focus(DayButton(r, "2024-01-15"));
        TestKit.Press(r, DayButton(r, "2024-01-15"), "ArrowRight");
        Assert.True(DayButton(r, "2024-01-15").HasAttribute("data-selected"));
        Assert.Empty(changes);
    }

    [Fact]
    public void The_hidden_form_input_carries_the_iso_selection_when_named()
    {
        using (var r = TestRenderer.Render(Standard(defaultValue: Jan15, name: "birthdate")))
        {
            var input = r.Find("[data-slot=calendar-hidden-input]");
            Assert.Equal("input", input.Tag);
            Assert.Equal("hidden", input.GetAttribute("type"));
            Assert.Equal("birthdate", input.GetAttribute("name"));
            // Like the slider's carrier, the value is the input's DOM property.
            Assert.Equal("2024-01-15", input.GetProperty("value"));

            r.Click(DayButton(r, "2024-01-20"));
            Assert.Equal("2024-01-20", r.Find("[data-slot=calendar-hidden-input]").GetProperty("value"));
        }

        using (var r = TestRenderer.Render(Standard(defaultValue: Jan15)))
        {
            Assert.Empty(r.FindAll("[data-slot=calendar-hidden-input]"));
        }
    }

    [Fact]
    public void Caller_attributes_land_on_the_root_and_the_parts()
    {
        using var r = TestRenderer.Render(Standard(
            defaultValue: Jan15,
            rootAttributes: [Class("cal-x"), Attr("data-testid", "the-root")],
            prevAttributes: [Class("prev-x")]));

        var root = r.Find("[data-testid=the-root]");
        Assert.Equal("cal-x", root.GetAttribute("class"));
        Assert.Equal("calendar", root.GetAttribute("data-slot"));

        var prev = r.Find("[data-slot=calendar-prev]");
        Assert.Equal("prev-x", prev.GetAttribute("class"));
        Assert.Equal("Prev", prev.Text);
    }

    [Fact]
    public void Manual_parts_compose_inside_a_grid()
    {
        {
            var week = new CalendarWeek { WeekIndex = 0 };
            var grid = new CalendarGrid { ChildContent = new Slot(() => new Content[] { week }) };
            using var r = TestRenderer.Render(Standard(defaultValue: Jan15, grids: new Content[] { grid }));

            // The first Sunday-first week of January 2024 runs Dec 31 .. Jan 6.
            var buttons = r.FindAll("[data-slot=calendar-cell]");
            Assert.Equal(7, buttons.Count);
            Assert.Equal("2023-12-31", buttons[0].GetAttribute("data-value"));
            Assert.Equal("2024-01-06", buttons[6].GetAttribute("data-value"));
        }

        // A manual day + button inside a manual week.
        var changes = new List<DateValue?>();
        var manualDay = new CalendarDay
        {
            Date = new DateValue(2024, 1, 16),
            ChildContent = new Slot(() => new Content[]
            {
                new CalendarDayButton { Attributes = [Class("mine")] },
            }),
        };
        var manualWeek = new CalendarWeek
        {
            WeekStart = new DateValue(2024, 1, 14),
            ChildContent = new Slot(() => new Content[] { manualDay }),
        };
        var manualGrid = new CalendarGrid { ChildContent = new Slot(() => new Content[] { manualWeek }) };
        using var r2 = TestRenderer.Render(Standard(changes, defaultValue: Jan15, grids: new Content[] { manualGrid }));

        var button = r2.Find("[data-slot=calendar-cell]");
        Assert.Equal("mine", button.GetAttribute("class"));
        Assert.Equal("16", button.Text);
        r2.Click(button);
        Assert.Equal(new DateValue(2024, 1, 16), changes[0]);
    }

    [Fact]
    public void The_calendar_cell_alias_renders_the_day_button()
    {
        var day = new CalendarDay
        {
            Date = new DateValue(2024, 1, 15),
            ChildContent = new Slot(() => new Content[] { new CalendarCell() }),
        };
        using var r = TestRenderer.Render(Standard(defaultValue: Jan15, grids: new Content[]
        {
            new CalendarGrid { ChildContent = new Slot(() => new Content[] { day }) },
        }));

        Assert.Equal("2024-01-15", r.Find("[data-slot=calendar-cell]").GetAttribute("data-value"));
    }

    [Fact]
    public void Multi_month_tab_stop_and_focus_prefer_the_in_month_copy_of_a_duplicated_date()
    {
        using var r = TestRenderer.Render(Standard(defaultValue: Jan15, numberOfMonths: 2));

        // Feb 1 2024 is rendered twice: as trailing filler in the January grid and
        // in-month in the February grid. Moving onto it keeps exactly one tab stop —
        // the in-month copy — and DOM focus lands there too.
        r.Focus(DayButton(r, "2024-01-31"));
        TestKit.Press(r, DayButton(r, "2024-01-31"), "ArrowRight");

        var stops = TabStops(r);
        Assert.Single(stops);
        Assert.Equal("2024-02-01", stops[0].GetAttribute("data-value"));
        Assert.False(stops[0].HasAttribute("data-outside-month"));
        TestKit.AssertFocused(r, stops[0]);
    }

    [Fact]
    public void Weekend_unavailable_and_outside_visible_range_are_published()
    {
        var saturday = new DateValue(2024, 1, 6); // Jan 6 2024 was a Saturday.
        using var r = TestRenderer.Render(Standard(
            defaultValue: Jan15,
            isDateDisabled: date => date == saturday));

        Assert.True(DayButton(r, "2024-01-06").HasAttribute("data-weekend"));
        Assert.True(DayButton(r, "2024-01-07").HasAttribute("data-weekend"));
        Assert.False(DayButton(r, "2024-01-15").HasAttribute("data-weekend"));

        Assert.True(DayButton(r, "2024-01-06").HasAttribute("data-unavailable"));
        Assert.False(DayButton(r, "2024-01-15").HasAttribute("data-unavailable"));

        // Single-month window (January): the Dec 31 / Feb 1 filler days lie outside it.
        Assert.True(DayButton(r, "2023-12-31").HasAttribute("data-outside-visible-range"));
        Assert.True(DayButton(r, "2024-02-01").HasAttribute("data-outside-visible-range"));
        Assert.False(DayButton(r, "2024-01-15").HasAttribute("data-outside-visible-range"));
    }

    [Fact]
    public void Day_labels_are_full_english_dates()
    {
        using var r = TestRenderer.Render(Standard(defaultValue: Jan15, min: new DateValue(2024, 1, 10)));
        Assert.Equal("Monday, January 15, 2024 selected", DayButton(r, "2024-01-15").GetAttribute("aria-label"));
        Assert.Equal("Wednesday, January 10, 2024, First available date", DayButton(r, "2024-01-10").GetAttribute("aria-label"));
        Assert.Equal("Sunday, December 31, 2023", DayButton(r, "2023-12-31").GetAttribute("aria-label"));
    }

    [Fact]
    public void Parts_outside_a_calendar_throw_the_context_error()
    {
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new CalendarHeader()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new CalendarPrev()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new CalendarNext()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new CalendarTitle()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new CalendarGrid()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new CalendarWeekday()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new CalendarWeek()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new CalendarDay { Date = Jan15 }));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new CalendarDayButton { Date = Jan15 }));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new CalendarCell { Date = Jan15 }));
    }

    [Fact]
    public void A_day_button_without_a_date_or_day_throws()
    {
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new Calendar
        {
            ChildContent = new Slot(() => new Content[] { new CalendarDayButton() }),
        }));
    }
}
