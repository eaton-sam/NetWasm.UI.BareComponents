using System;
using System.Collections.Generic;
using NetWasm.UI;
using NetWasm.UI.BareComponents.Internal;
using NetWasm.UI.Date;
using NetWasm.UI.Reactive;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents;

/// <summary>
/// One registered day button of a <see cref="Calendar"/>: its date, its button element
/// (for focus moves), whether it is currently disabled (out of range, unavailable or
/// the whole calendar disabled) and whether it is filler from a neighbouring month of
/// its grid (so the roving tab stop and focus moves prefer an in-month copy of the same
/// date in multi-month views). Internal: created by <see cref="CalendarDayButton"/>
/// while it builds, in build order (month by month, day by day).
/// </summary>
internal sealed class CalendarDayEntry
{
    /// <summary>Creates one registered day button.</summary>
    /// <param name="date">The button's calendar date.</param>
    /// <param name="isDisabled">Reads whether the button is currently disabled.</param>
    /// <param name="isOutsideMonth">Reads whether the button's date lies outside the month of its grid.</param>
    public CalendarDayEntry(DateValue date, Func<bool> isDisabled, Func<bool> isOutsideMonth)
    {
        Date = date;
        IsDisabled = isDisabled;
        IsOutsideMonth = isOutsideMonth;
    }

    /// <summary>The button's calendar date.</summary>
    public DateValue Date { get; }

    /// <summary>Whether the button is currently disabled. Read inside reactive lambdas and by the roving-tabindex check.</summary>
    public Func<bool> IsDisabled { get; }

    /// <summary>Whether the button's date is outside the month its grid shows (tracked through the visible month). Read by the roving-tabindex check and focus moves, which prefer in-month copies.</summary>
    public Func<bool> IsOutsideMonth { get; }

    /// <summary>The button's element, for focus moves; assigned by <see cref="CalendarDayButton"/> right after it builds the button.</summary>
    public Element Element { get; set; } = null!;
}

/// <summary>
/// What the parts inside one <see cref="CalendarGrid"/> share: the grid's month offset
/// (0 for the first visible month). Internal: the grid provides it, the week, day and
/// weekday parts read it, and a part used outside a grid throws the context error.
/// </summary>
internal sealed class CalendarGridState
{
    /// <summary>The context the <see cref="CalendarGrid"/> part provides and its parts read.</summary>
    public static readonly Context<CalendarGridState> Context = new("NetWasm.UI.BareComponents.CalendarGrid");

    /// <summary>Creates the shared state for one grid.</summary>
    /// <param name="offset">Months after the first visible month this grid shows (0-based, clamped by the grid to be non-negative).</param>
    public CalendarGridState(int offset)
    {
        Offset = offset;
    }

    /// <summary>The grid's month offset from the first visible month.</summary>
    public int Offset { get; }
}

/// <summary>
/// What the parts inside one <see cref="CalendarDay"/> share: the
/// cell's date and its grid's month offset (so the button can publish
/// <c>data-outside-month</c> against the month its grid shows). Internal: the day
/// provides it, <see cref="CalendarDayButton"/> reads it, and a button used outside a
/// day (with no <see cref="CalendarDayButton.Date"/> of its own) throws the context error.
/// </summary>
internal sealed class CalendarDayState
{
    /// <summary>The context the <see cref="CalendarDay"/> part provides and its parts read.</summary>
    public static readonly Context<CalendarDayState> Context = new("NetWasm.UI.BareComponents.CalendarDay");

    /// <summary>
    /// Creates the shared state for one day cell.
    /// </summary>
    /// <param name="date">The cell's date.</param>
    /// <param name="monthOffset">The enclosing grid's month offset.</param>
    public CalendarDayState(DateValue date, int monthOffset)
    {
        Date = date;
        MonthOffset = monthOffset;
    }

    /// <summary>The cell's date.</summary>
    public DateValue Date { get; }

    /// <summary>The enclosing grid's month offset (0 when the cell is not inside a grid).</summary>
    public int MonthOffset { get; }
}

/// <summary>
/// The labels the calendar publishes (month names in titles and labels, short weekday
/// names in the grid header, full weekday names in day labels), resolved through the
/// <see cref="I18nProvider"/> captured while the owning part builds (the
/// <paramref name="i18n"/> argument; <see langword="null"/> outside a provider) under
/// <see cref="I18nKeys.CalendarMonth1"/>..<see cref="I18nKeys.CalendarMonth12"/>,
/// <see cref="I18nKeys.CalendarWeekday0"/>..<see cref="I18nKeys.CalendarWeekday6"/> and
/// the <c>calendar.weekdayLong.*</c>/<c>calendar.monthYear</c>/<c>calendar.dayLabel</c>
/// template keys, with the ASCII English arrays below as fallbacks. Internal and
/// deliberately tiny: no ICU, no culture tables — a dictionary override replaces these
/// strings without touching the date math. See <see cref="CalendarTitle"/>.
/// </summary>
internal static class CalendarText
{
    // English fallbacks, by 0-based month / weekday index.
    private static readonly string[] MonthNames =
    {
        "January", "February", "March", "April", "May", "June",
        "July", "August", "September", "October", "November", "December",
    };

    private static readonly string[] WeekdayShortNames = { "Sun", "Mon", "Tue", "Wed", "Thu", "Fri", "Sat" };

    private static readonly string[] WeekdayLongNames =
    {
        "Sunday", "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday",
    };

    private static string T(I18nState? i18n, string key, string fallback, params string?[] args) =>
        I18nState.Substitute(i18n?.Resolve(key, fallback) ?? fallback, args);

    private static int MonthIndex(int month)
    {
        var index = (month - 1) % 12;
        return index < 0 ? index + 12 : index;
    }

    /// <summary>The month name (<c>January</c>.. by default) for a 1-based month.</summary>
    /// <param name="i18n">The provider state captured at build time, or <see langword="null"/>.</param>
    /// <param name="month">The month, 1 = January (wraps modulo 12).</param>
    public static string MonthName(I18nState? i18n, int month) =>
        I18n.Translate(i18n, I18nKeys.CalendarMonthKey(month), MonthNames[MonthIndex(month)]);

    /// <summary>The short weekday name (<c>Sun</c>.. by default) for a day of the week (<c>0..6</c>, 0 = Sunday).</summary>
    /// <param name="i18n">The provider state captured at build time, or <see langword="null"/>.</param>
    /// <param name="dayOfWeek">The day of the week.</param>
    public static string WeekdayShort(I18nState? i18n, int dayOfWeek) =>
        I18n.Translate(i18n, I18nKeys.CalendarWeekdayKey(dayOfWeek), WeekdayShortNames[DateMath.NormalizeDayOfWeek(dayOfWeek)]);

    /// <summary>The full weekday name (<c>Sunday</c>.. by default) for a day of the week (<c>0..6</c>, 0 = Sunday).</summary>
    /// <param name="i18n">The provider state captured at build time, or <see langword="null"/>.</param>
    /// <param name="dayOfWeek">The day of the week.</param>
    public static string WeekdayLong(I18nState? i18n, int dayOfWeek) =>
        I18n.Translate(i18n, I18nKeys.CalendarWeekdayLongKey(dayOfWeek), WeekdayLongNames[DateMath.NormalizeDayOfWeek(dayOfWeek)]);

    /// <summary>The month/year heading for a date, for example <c>January 2024</c> (ASCII digits, no culture).</summary>
    /// <param name="i18n">The provider state captured at build time, or <see langword="null"/>.</param>
    /// <param name="date">Any date in the month.</param>
    public static string MonthYear(I18nState? i18n, DateValue date) =>
        T(i18n, I18nKeys.CalendarMonthYear, "{0} {1}",
            MonthName(i18n, date.Month), Forms.TextFieldState.FormatInt(date.Year));

    /// <summary>
    /// The visible-range heading: the single visible month (<c>January 2024</c>), or the
    /// first-to-last range when several months are shown (<c>January 2024 to February 2024</c>).
    /// </summary>
    /// <param name="i18n">The provider state captured at build time, or <see langword="null"/>.</param>
    /// <param name="state">The calendar state (tracked: reads the visible month).</param>
    public static string VisibleRangeLabel(I18nState? i18n, CalendarState state) =>
        state.NumberOfMonths <= 1
            ? MonthYear(i18n, state.VisibleMonthStart())
            : T(i18n, I18nKeys.CalendarDateRange, "{0} to {1}",
                MonthYear(i18n, state.VisibleMonthStart()), MonthYear(i18n, state.VisibleMonthEnd()));

    /// <summary>
    /// The full accessible label of one day cell, following Kobalte's cell label:
    /// <c>Monday, January 15, 2024</c>, prefixed <c>Today, </c> for today, suffixed
    /// <c> selected</c> while selected, and <c>, First available date</c> /
    /// <c>, Last available date</c> on the min/max bounds.
    /// </summary>
    /// <param name="i18n">The provider state captured at build time, or <see langword="null"/>.</param>
    /// <param name="state">The calendar state.</param>
    /// <param name="date">The cell's date.</param>
    public static string DayLabel(I18nState? i18n, CalendarState state, DateValue date)
    {
        var label = T(i18n, I18nKeys.CalendarDayLabel, "{0}, {1} {2}, {3}",
            WeekdayLong(i18n, date.DayOfWeek), MonthName(i18n, date.Month),
            Forms.TextFieldState.FormatInt(date.Day), Forms.TextFieldState.FormatInt(date.Year));
        if (state.IsToday(date))
        {
            label = T(i18n, I18nKeys.CalendarToday, "Today, {0}", label);
        }

        if (state.IsSelected(date))
        {
            label = T(i18n, I18nKeys.CalendarSelected, "{0} selected", label);
        }

        if (state.MinValue.HasValue && date == state.MinValue.Value)
        {
            label = T(i18n, I18nKeys.CalendarFirstAvailableDate, "{0}, First available date", label);
        }
        else if (state.MaxValue.HasValue && date == state.MaxValue.Value)
        {
            label = T(i18n, I18nKeys.CalendarLastAvailableDate, "{0}, Last available date", label);
        }

        return label;
    }
}

/// <summary>
/// What the parts of a <see cref="Calendar"/> share: the ownable selected value (single
/// selection, see <see cref="Internal.Controllable{T}"/>), the disabled/read-only flags,
/// the min/max bounds and the unavailable-date predicate, the layout knobs
/// (months per page, first day of week), the form input <c>name</c>, today's date, the
/// visible-month window, the focused (roving-tabstop) date and the registry of built day
/// buttons — in build order. Internal: callers talk to the parts only, and a part used
/// outside its root throws when it reads this context. Modeled on Kobalte's
/// <c>createCalendarState</c>, reduced to single selection.
/// </summary>
/// <remarks>
/// <para>
/// Focus model (the APG grid pattern Kobalte implements): exactly one day button is the
/// tab stop — the focused date while it is rendered and enabled, otherwise the first
/// enabled rendered day. Arrow keys move the focused date by days/weeks and PageUp/
/// PageDown/Home/End by month, year and week bounds, skipping disabled dates and moving
/// the visible window when the target leaves it; the DOM focus follows the focused date.
/// Enter/Space and click select (unless read-only); arrows never select.
/// </para>
/// <para>
/// The visible month is internal state (there is no controlled visible-month prop): it
/// starts at the selected/today month, follows keyboard focus and outside-month
/// selection, and is paged by the prev/next parts. Writing the controlled
/// <see cref="Calendar.Value"/> signal from the caller does not move the window (a
/// documented deviation from synchronizing it to the value; Kobalte likewise only
/// adjusts it around the <em>focused</em> date).
/// </para>
/// </remarks>
internal sealed class CalendarState
{
    /// <summary>The context the <see cref="Calendar"/> root provides and its parts read.</summary>
    public static readonly Context<CalendarState> Context = new("NetWasm.UI.BareComponents.Calendar");

    // Upper bound for the disabled-skip search, so an always-disabled predicate cannot
    // loop forever when no min/max bound stops it (about eleven years of days).
    private const int MaxSkipSteps = 4000;

    private readonly List<CalendarDayEntry> entries = new();

    // Bumped when a day button registers or leaves, so a tab stop chosen before all
    // buttons were built is chosen again (the same pattern as RadioGroupState).
    private readonly Signal<int> registrations = new(0);

    private readonly Signal<DateValue> visibleMonth;
    private readonly Signal<DateValue> focusedDate;

    // The date the keyboard path asked DOM focus to move to, consumed by that day
    // button's effect. A signal (not a direct Focus call) because a move that crosses
    // into another month rebuilds the grid around the new month: the old buttons are
    // gone and the new button for the target date does not exist yet when the handler
    // runs, so only an effect in the rebuilt button can land the focus there. Cleared
    // when consumed, and by any other focus/value path (click, paging, tabbing in), so
    // it can never steal focus later. Paging never sets it — the prev/next button
    // keeps focus, as in Kobalte.
    private readonly Signal<DateValue?> focusRequest = new(null);

    // Set by the Enter/Space key handler when it selects, consumed by the click handler
    // the browser then fires for the same keypress (see HandleDayKeyDown).
    private bool suppressClick;
    private DateValue suppressedDate;

    /// <summary>
    /// Creates the shared state for one calendar. The initial focused date is the
    /// selected date (or today when nothing is selected), clamped into
    /// [<paramref name="minValue"/>, <paramref name="maxValue"/>] and stepped to the next
    /// available date when it lands on a disabled one; the visible window starts at that
    /// date's month (clamped so the window intersects the bounds).
    /// </summary>
    /// <param name="value">The ownable selected value.</param>
    /// <param name="onValueChange">Called with the new value on user selections only, or <see langword="null"/>.</param>
    /// <param name="disabled">Whether the whole calendar is disabled (reactive).</param>
    /// <param name="readOnly">Whether the calendar is read-only: focusable, never selectable (reactive).</param>
    /// <param name="minValue">The minimum selectable date, or <see langword="null"/>.</param>
    /// <param name="maxValue">The maximum selectable date, or <see langword="null"/>.</param>
    /// <param name="isDateDisabled">Reports dates that are unavailable beyond the bounds, or <see langword="null"/>.</param>
    /// <param name="numberOfMonths">Months shown per page (already normalized to at least 1).</param>
    /// <param name="firstDayOfWeek">The first day of the week, <c>0..6</c> (0 = Sunday; already normalized).</param>
    /// <param name="name">The hidden form input's <c>name</c>, or <see langword="null"/> for no carrier input.</param>
    /// <param name="today">Today's date, captured by the root at build time.</param>
    public CalendarState(
        Controllable<DateValue?> value,
        Action<DateValue?>? onValueChange,
        Prop<bool> disabled,
        Prop<bool> readOnly,
        DateValue? minValue,
        DateValue? maxValue,
        Func<DateValue, bool>? isDateDisabled,
        int numberOfMonths,
        int firstDayOfWeek,
        string? name,
        DateValue today)
    {
        ValueState = value;
        OnValueChange = onValueChange;
        Disabled = disabled;
        ReadOnly = readOnly;
        MinValue = minValue;
        MaxValue = maxValue;
        IsDateDisabled = isDateDisabled;
        NumberOfMonths = numberOfMonths;
        FirstDayOfWeek = firstDayOfWeek;
        Name = name;
        Today = today;

        var seed = DateMath.Clamp(value.Signal.Peek() ?? today, minValue, maxValue);
        var initialFocused = EnsureAvailable(seed, 1) ?? seed;
        focusedDate = new Signal<DateValue>(initialFocused);
        visibleMonth = new Signal<DateValue>(ClampVisibleStart(DateMath.StartOfMonth(initialFocused)));
    }

    /// <summary>The ownable selected value (controlled signal or one seeded from the default).</summary>
    public Controllable<DateValue?> ValueState { get; }

    /// <summary>The value-change callback, fired only for user selections.</summary>
    public Action<DateValue?>? OnValueChange { get; }

    /// <summary>Whether the whole calendar is disabled (every day button disables; selection and paging stop).</summary>
    public Prop<bool> Disabled { get; }

    /// <summary>Whether the calendar is read-only (days stay focusable, selection is ignored).</summary>
    public Prop<bool> ReadOnly { get; }

    /// <summary>The minimum selectable date, or <see langword="null"/> (unbounded).</summary>
    public DateValue? MinValue { get; }

    /// <summary>The maximum selectable date, or <see langword="null"/> (unbounded).</summary>
    public DateValue? MaxValue { get; }

    /// <summary>Reports dates unavailable beyond the bounds, or <see langword="null"/> (every in-bounds date is available).</summary>
    public Func<DateValue, bool>? IsDateDisabled { get; }

    /// <summary>The number of months shown per page (at least 1).</summary>
    public int NumberOfMonths { get; }

    /// <summary>The first day of the week, <c>0..6</c> (0 = Sunday).</summary>
    public int FirstDayOfWeek { get; }

    /// <summary>The hidden form input's <c>name</c>, or <see langword="null"/> when the root renders no carrier input.</summary>
    public string? Name { get; }

    /// <summary>Today's date as captured when the root built.</summary>
    public DateValue Today { get; }

    /// <summary>Whether <paramref name="date"/> is the selected value (tracked).</summary>
    /// <param name="date">The date to test.</param>
    public bool IsSelected(DateValue date) => ValueState.Value.HasValue && ValueState.Value.Value == date;

    /// <summary>Whether <paramref name="date"/> is today (as captured at build time).</summary>
    /// <param name="date">The date to test.</param>
    public bool IsToday(DateValue date) => date == Today;

    /// <summary>
    /// Whether <paramref name="date"/> cannot be focused or selected: the calendar is
    /// disabled, the date is outside [min, max], or <see cref="IsDateDisabled"/> rejects
    /// it. Read inside reactive lambdas and event handlers (tracks <see cref="Disabled"/>).
    /// </summary>
    /// <param name="date">The date to test.</param>
    public bool IsDisabledDate(DateValue date) =>
        Disabled.Value ||
        (MinValue.HasValue && date < MinValue.Value) ||
        (MaxValue.HasValue && date > MaxValue.Value) ||
        (IsDateDisabled is not null && IsDateDisabled(date));

    /// <summary>Whether <paramref name="date"/> may be selected right now: not read-only and not disabled (tracked).</summary>
    /// <param name="date">The date to test.</param>
    public bool IsSelectable(DateValue date) => !ReadOnly.Value && !IsDisabledDate(date);

    /// <summary>
    /// Whether <paramref name="date"/> is unavailable beyond the bounds — the
    /// <see cref="IsDateDisabled"/> predicate rejects it (Kobalte's
    /// <c>data-unavailable</c>, kept distinct from <c>data-disabled</c> even though this
    /// port renders both as a native disabled button). Tracked through the predicate's
    /// own reads only.
    /// </summary>
    /// <param name="date">The date to test.</param>
    public bool IsUnavailable(DateValue date) => IsDateDisabled is not null && IsDateDisabled(date);

    /// <summary>
    /// Whether <paramref name="date"/> lies outside the visible window (before the first
    /// visible month or after the last one) — Kobalte's <c>data-outside-visible-range</c>.
    /// Unlike upstream, such filler days stay focusable and selectable here (see the
    /// deviations on <see cref="Calendar"/>). Tracked.
    /// </summary>
    /// <param name="date">The date to test.</param>
    public bool IsOutsideVisibleRange(DateValue date) =>
        date < visibleMonth.Value || date > VisibleMonthEnd();

    /// <summary>The first day of the first visible month (tracked).</summary>
    public DateValue VisibleMonthStart() => visibleMonth.Value;

    /// <summary>The last day of the last visible month (tracked).</summary>
    public DateValue VisibleMonthEnd() => visibleMonth.Value.AddMonths(NumberOfMonths).AddDays(-1);

    /// <summary>The first day of the visible month at <paramref name="offset"/> (tracked).</summary>
    /// <param name="offset">Months after the first visible month.</param>
    public DateValue MonthForOffset(int offset) =>
        offset == 0 ? visibleMonth.Value : visibleMonth.Value.AddMonths(offset);

    /// <summary>The pending keyboard focus request (tracked), or <see langword="null"/>.</summary>
    public DateValue? FocusRequest() => focusRequest.Value;

    /// <summary>Consumes the pending focus request (the requesting button's effect, after focusing itself).</summary>
    public void ClearFocusRequest()
    {
        if (focusRequest.Peek().HasValue) focusRequest.Value = null;
    }

    /// <summary>Whether <paramref name="date"/> is the focused date (tracked).</summary>
    /// <param name="date">The date to test.</param>
    public bool IsFocusedDate(DateValue date) => focusedDate.Value == date;

    /// <summary>The weekday order for the grid header (tracked through the first-day-of-week): rotated <c>0..6</c> starting at <see cref="FirstDayOfWeek"/>.</summary>
    public IReadOnlyList<int> WeekdayOrder()
    {
        var order = new List<int>(7);
        for (var i = 0; i < 7; i++) order.Add((FirstDayOfWeek + i) % 7);
        return order;
    }

    /// <summary>The week-start dates (Sundays per <see cref="FirstDayOfWeek"/>) of the month grid showing <paramref name="monthFirst"/> (tracked through the visible month when called inside a reactive reader).</summary>
    /// <param name="monthFirst">The first day of the month to lay out.</param>
    public IReadOnlyList<DateValue> WeeksForMonth(DateValue monthFirst)
    {
        var start = DateMath.StartOfWeek(monthFirst, FirstDayOfWeek);
        var weeks = DateMath.WeeksInMonth(monthFirst, FirstDayOfWeek);
        var list = new List<DateValue>(weeks);
        for (var i = 0; i < weeks; i++) list.Add(start.AddDays(i * 7));
        return list;
    }

    /// <summary>The seven dates of the week starting at <paramref name="weekStart"/>.</summary>
    /// <param name="weekStart">The week's first day.</param>
    public static IReadOnlyList<DateValue> WeekDates(DateValue weekStart)
    {
        var list = new List<DateValue>(7);
        for (var i = 0; i < 7; i++) list.Add(weekStart.AddDays(i));
        return list;
    }

    /// <summary>
    /// Whether paging in direction <paramref name="direction"/> (−1/+1) can show any new
    /// date: backwards while a day before the visible window is still at or after the
    /// minimum, forwards while a day after it is still at or before the maximum (and
    /// never while the calendar is disabled). Tracked.
    /// </summary>
    /// <param name="direction">−1 for the previous page, +1 for the next.</param>
    public bool CanPage(int direction)
    {
        if (Disabled.Value) return false;
        var start = visibleMonth.Value;
        if (direction < 0)
        {
            return !MinValue.HasValue || start.AddDays(-1) >= MinValue.Value;
        }

        var end = start.AddMonths(NumberOfMonths).AddDays(-1);
        return !MaxValue.HasValue || end.AddDays(1) <= MaxValue.Value;
    }

    /// <summary>
    /// Turns the visible window by one page (<see cref="NumberOfMonths"/> months) in
    /// <paramref name="direction"/>, clamping at the bounds, and shifts the focused date
    /// by the same amount (clamped, stepping past disabled dates). DOM focus is not moved
    /// — the paging button keeps it, as in Kobalte.
    /// </summary>
    /// <param name="direction">−1 for the previous page, +1 for the next.</param>
    public void Page(int direction)
    {
        if (Disabled.Value) return;
        ClearFocusRequest();
        var months = direction * NumberOfMonths;
        visibleMonth.Value = ClampVisibleStart(visibleMonth.Peek().AddMonths(months));
        var target = focusedDate.Peek().AddMonths(months);
        var available = EnsureAvailable(DateMath.Clamp(target, MinValue, MaxValue), direction);
        if (available.HasValue) focusedDate.Value = available.Value;
    }

    /// <summary>
    /// The user-selection path (click, Enter/Space on a day): ignored while read-only or
    /// disabled for that date; otherwise writes through
    /// <see cref="Internal.Controllable{T}.Set(T, Action{T})"/>, so re-selecting the
    /// current date fires no callback. (There is no deselect: selecting a date always
    /// replaces the value, single-selection only.)
    /// </summary>
    /// <param name="date">The date the user picked.</param>
    public void Select(DateValue date)
    {
        if (!IsSelectable(date)) return;
        ValueState.Set(date, OnValueChange);
    }

    /// <summary>
    /// The day-button click path: a click synthesized by the Enter/Space keydown handler
    /// (see <see cref="HandleDayKeyDown(DateValue, DomEvent)"/>) is swallowed; a real
    /// click selects when selectable and always moves focus to the clicked day (read-only
    /// calendars focus without selecting), scrolling the visible window when the clicked
    /// outside-month filler belongs to an adjacent month.
    /// </summary>
    /// <param name="date">The clicked day.</param>
    public void HandleDayClick(DateValue date)
    {
        if (suppressClick)
        {
            suppressClick = false;
            if (date == suppressedDate) return;
        }

        if (IsDisabledDate(date)) return;
        if (IsSelectable(date)) Select(date);
        FocusDate(date, ensureVisible: true);
        FocusElementFor(date);
    }

    /// <summary>
    /// The day-button keydown path (the APG calendar keys): ArrowLeft/Right ∓/± 1 day,
    /// ArrowUp/Down ∓/± 7 days, PageUp/PageDown ∓/± 1 month (Shift: ∓/± 1 year), Home/End
    /// the start/end of the week containing the pressed day (per
    /// <see cref="FirstDayOfWeek"/>), Enter/Space select. Moves skip disabled dates and
    /// page the visible window when the target leaves it. Left/right are not flipped for
    /// RTL (there is no direction context yet — a documented deviation).
    /// </summary>
    /// <param name="date">The day the key was pressed on.</param>
    /// <param name="e">The keydown event.</param>
    public void HandleDayKeyDown(DateValue date, DomEvent e)
    {
        switch (e.Key)
        {
            case "Enter":
            case " ":
                if (IsSelectable(date))
                {
                    Select(date);
                    FocusDate(date, ensureVisible: true);
                }

                // The browser fires a click for Enter/Space on a native button right
                // after this keydown; swallow that one click so a controlled caller who
                // rejects the change sees OnValueChange once, not twice.
                suppressClick = true;
                suppressedDate = date;
                break;
            case "ArrowLeft":
                MoveFocusTo(date.AddDays(-1), -1);
                break;
            case "ArrowRight":
                MoveFocusTo(date.AddDays(1), 1);
                break;
            case "ArrowUp":
                MoveFocusTo(date.AddDays(-7), -1);
                break;
            case "ArrowDown":
                MoveFocusTo(date.AddDays(7), 1);
                break;
            case "PageDown":
                MoveFocusTo(e.Shift ? date.AddYears(1) : date.AddMonths(1), 1);
                break;
            case "PageUp":
                MoveFocusTo(e.Shift ? date.AddYears(-1) : date.AddMonths(-1), -1);
                break;
            case "Home":
                MoveFocusTo(DateMath.StartOfWeek(date, FirstDayOfWeek), -1);
                break;
            case "End":
                MoveFocusTo(DateMath.EndOfWeek(date, FirstDayOfWeek), 1);
                break;
        }
    }

    /// <summary>
    /// Moves focus (and the roving tab stop) to <paramref name="target"/>: clamps it into
    /// [min, max], steps past disabled dates in <paramref name="direction"/>, pages the
    /// visible window when needed, then focuses the rendered button for the result. A
    /// target with no available date in that direction (all remaining days disabled, or
    /// the bound reached) leaves focus where it is.
    /// </summary>
    /// <param name="target">The requested focused date.</param>
    /// <param name="direction">The skip direction (−1/+1) when the target is disabled.</param>
    public void MoveFocusTo(DateValue target, int direction)
    {
        if (Disabled.Value) return;
        var clamped = DateMath.Clamp(target, MinValue, MaxValue);
        var available = IsDisabledDate(clamped) ? SkipDisabled(clamped, direction) : clamped;
        if (!available.HasValue) return;
        focusedDate.Value = available.Value;
        EnsureVisible(available.Value);
        // Direct focus covers buttons that already exist (same-month moves); the
        // focus request covers the rebuilt grid after a month rollover, whose button
        // for this date is built (and focuses itself) only after this handler returns.
        focusRequest.Value = available.Value;
        FocusElementFor(available.Value);
    }

    /// <summary>Records that <paramref name="date"/>'s button received DOM focus (tab/click/programmatic): it becomes the focused date, without paging (it is already rendered).</summary>
    /// <param name="date">The day that gained focus.</param>
    public void NoteFocused(DateValue date)
    {
        if (focusedDate.Peek() != date) focusedDate.Value = date;
        ClearFocusRequest();
    }

    /// <summary>Sets the focused date, optionally paging the visible window so it is shown.</summary>
    /// <param name="date">The date to focus.</param>
    /// <param name="ensureVisible">Whether to page the window when the date is outside it.</param>
    public void FocusDate(DateValue date, bool ensureVisible)
    {
        if (focusedDate.Peek() != date) focusedDate.Value = date;
        if (ensureVisible) EnsureVisible(date);
        ClearFocusRequest();
    }

    /// <summary>Records a built day button (in build order). Called by <see cref="CalendarDayButton"/> while it builds; paired with <see cref="Unregister"/> on cleanup.</summary>
    /// <param name="entry">The entry to record.</param>
    public void Register(CalendarDayEntry entry)
    {
        entries.Add(entry);
        registrations.Value = registrations.Peek() + 1;
    }

    /// <summary>Removes a day button's registration (on cleanup).</summary>
    /// <param name="entry">The entry to remove.</param>
    public void Unregister(CalendarDayEntry entry)
    {
        for (var i = 0; i < entries.Count; i++)
        {
            if (ReferenceEquals(entries[i], entry))
            {
                entries.RemoveAt(i);
                registrations.Value = registrations.Peek() + 1;
                return;
            }
        }
    }

    /// <summary>
    /// Whether <paramref name="entry"/> is the one tab stop (tracked): the rendered,
    /// enabled in-month button for the focused date, otherwise any rendered enabled
    /// button for the focused date, otherwise the first enabled in-month button,
    /// otherwise the first enabled button, otherwise none. The in-month preference is
    /// what makes a filler day of one grid never the tab stop while the same date is
    /// rendered in-month by another grid (multi-month views). Read inside the button's
    /// reactive <c>tabindex</c> binding.
    /// </summary>
    /// <param name="entry">The entry asking.</param>
    public bool IsTabStop(CalendarDayEntry entry)
    {
        _ = registrations.Value;
        var focused = focusedDate.Value;
        var tabStop = FindPreferred(focused, inMonthOnly: true)
            ?? FindPreferred(focused, inMonthOnly: false)
            ?? FindPreferred(null, inMonthOnly: true)
            ?? FindPreferred(null, inMonthOnly: false);
        return tabStop is not null && ReferenceEquals(tabStop, entry);
    }

    // The first enabled entry for <paramref name="date"/> (or the first enabled entry of
    // any date when it is null), preferring in-month copies when asked.
    private CalendarDayEntry? FindPreferred(DateValue? date, bool inMonthOnly)
    {
        for (var i = 0; i < entries.Count; i++)
        {
            var candidate = entries[i];
            if (date.HasValue && candidate.Date != date.Value) continue;
            if (candidate.IsDisabled()) continue;
            if (inMonthOnly && candidate.IsOutsideMonth()) continue;
            return candidate;
        }

        return null;
    }

    /// <summary>
    /// Focuses the preferred rendered button for a pending keyboard focus request (the
    /// in-month copy of the date when one exists, otherwise any enabled copy), consuming
    /// the request. Called from a day button's mount callback, so every copy is
    /// registered by then and the preference is over the complete set. A request that
    /// has already been consumed (by the direct focus in <see cref="MoveFocusTo(DateValue, int)"/>
    /// or by <see cref="NoteFocused(DateValue)"/>) is a no-op.
    /// </summary>
    /// <param name="date">The requested focused date.</param>
    public void TryFocusRequested(DateValue date)
    {
        if (FocusRequest() != date) return;
        var target = FindPreferred(date, inMonthOnly: true)
            ?? FindPreferred(date, inMonthOnly: false);
        if (target is null) return;
        ClearFocusRequest();
        target.Element.Focus();
    }

    /// <summary>
    /// The nearest available date at or after <paramref name="start"/> stepping in
    /// <paramref name="direction"/>, or <see langword="null"/> when the bound (or the
    /// search cap) is reached first. "Available" means not disabled; read-only dates are
    /// available for focus.
    /// </summary>
    /// <param name="start">The date to start from (inclusive).</param>
    /// <param name="direction">−1/+1.</param>
    public DateValue? SkipDisabled(DateValue start, int direction)
    {
        var current = start;
        var step = direction < 0 ? -1 : 1;
        for (var i = 0; i < MaxSkipSteps; i++)
        {
            if (!IsDisabledDate(current)) return current;
            if (step < 0 && MinValue.HasValue && current <= MinValue.Value) return null;
            if (step > 0 && MaxValue.HasValue && current >= MaxValue.Value) return null;
            current = current.AddDays(step);
        }

        return null;
    }

    /// <summary>
    /// Clamps <paramref name="target"/> into [min, max] and steps to the nearest available
    /// date (in <paramref name="direction"/>, then the other way), or <see langword="null"/>
    /// when every in-bounds date is disabled.
    /// </summary>
    /// <param name="target">The requested date.</param>
    /// <param name="direction">The preferred skip direction (−1/+1).</param>
    public DateValue? EnsureAvailable(DateValue target, int direction)
    {
        var clamped = DateMath.Clamp(target, MinValue, MaxValue);
        var forward = SkipDisabled(clamped, direction);
        if (forward.HasValue) return forward;
        return SkipDisabled(clamped, -direction);
    }

    /// <summary>
    /// Pages the visible window (if needed) so <paramref name="date"/> is inside it:
    /// backwards aligns the window's end with the date's month, forwards its start.
    /// </summary>
    /// <param name="date">The date that must become visible.</param>
    public void EnsureVisible(DateValue date)
    {
        var start = visibleMonth.Peek();
        var end = start.AddMonths(NumberOfMonths).AddDays(-1);
        if (date < start)
        {
            visibleMonth.Value = ClampVisibleStart(DateMath.StartOfMonth(date).AddMonths(-(NumberOfMonths - 1)));
        }
        else if (date > end)
        {
            visibleMonth.Value = ClampVisibleStart(DateMath.StartOfMonth(date));
        }
    }

    private DateValue ClampVisibleStart(DateValue monthStart)
    {
        var start = DateMath.StartOfMonth(monthStart);
        if (MinValue.HasValue)
        {
            var earliest = DateMath.StartOfMonth(MinValue.Value);
            if (start < earliest) start = earliest;
        }

        if (MaxValue.HasValue)
        {
            var latest = DateMath.StartOfMonth(MaxValue.Value).AddMonths(-(NumberOfMonths - 1));
            if (start > latest) start = latest;
        }

        return start;
    }

    // Direct focus for buttons that already exist (clicks and same-window key moves):
    // the in-month copy of the date when one is rendered, otherwise any enabled copy.
    private void FocusElementFor(DateValue date)
    {
        var target = FindPreferred(date, inMonthOnly: true) ?? FindPreferred(date, inMonthOnly: false);
        target?.Element.Focus();
    }
}

/// <summary>
/// A single-date calendar (modeled on Kobalte's <c>Calendar.Root</c>): a
/// <c>&lt;div role="group"&gt;</c> providing the state its parts share — typically a
/// <see cref="CalendarHeader"/> with <see cref="CalendarPrev"/>, <see cref="CalendarTitle"/>
/// and <see cref="CalendarNext"/>, and one <see cref="CalendarGrid"/> per visible month
/// (<see cref="NumberOfMonths"/>) — publishing the visible range as its
/// <c>aria-label</c> and <c>data-disabled</c>/<c>data-readonly</c> on the root. When
/// <see cref="Name"/> is set it also renders a hidden ISO input carrying the selection
/// for native form submission.
/// </summary>
/// <remarks>
/// <para>
/// Controlled and uncontrolled follow the library's ownable-state convention:
/// <see cref="Value"/> is the caller's signal when given one, otherwise the calendar
/// keeps its own state seeded from <see cref="DefaultValue"/>; <see cref="OnValueChange"/>
/// reports only user selections (click, Enter/Space), never a write the caller made to
/// the signal. Days outside the visible months are rendered as real (focusable,
/// selectable) filler days marked <c>data-outside-month</c> — selecting one pages the
/// window to its month — but they are never the tab stop while an in-month copy of the
/// same date is rendered (multi-month views).
/// </para>
/// <para>
/// Deviations from Kobalte: single selection only (upstream also offers
/// <c>multiple</c> and <c>range</c> modes with anchor/highlight state — not ported);
/// <see cref="NumberOfMonths"/> replaces its <c>visibleDuration { months }</c> and
/// <see cref="FirstDayOfWeek"/> its locale-derived week start (there is no ICU —
/// month and weekday names resolve through <see cref="I18nProvider"/> with English
/// fallbacks, see <see cref="CalendarTitle"/>);
/// <see cref="IsDateDisabled"/> is this library's name for its
/// <c>isDateUnavailable</c>, and <see cref="OnValueChange"/> for its <c>onChange</c>;
/// there are no <c>focusedValue</c>/<c>defaultFocusedValue</c>/<c>onFocusChange</c>,
/// <c>selectionAlignment</c>, <c>validationState</c> or <c>autoFocus</c> props (focus
/// starts on the selected/today date), no live-announcer announcements of the visible
/// range or selection, and no <c>as</c> polymorphism (library-wide v1 decision) — the
/// root is always a <c>&lt;div&gt;</c>. Home/End go to the start/end of the week
/// containing the focused day (the APG grid pattern), where upstream's section
/// navigation for a month duration goes to the start/end of the month. Outside-month
/// filler days stay selectable here, where upstream currently marks dates outside the
/// visible range disabled (they still publish <c>data-outside-visible-range</c> here).
/// A part used
/// outside a <see cref="Calendar"/> throws the context error (<c>No value provided for
/// context 'NetWasm.UI.BareComponents.Calendar'</c>).
/// </para>
/// </remarks>
public sealed class Calendar : Component
{
    /// <summary>The controlled selected date. When given, the caller owns the signal and writes it back (typically from <see cref="OnValueChange"/>); the component never writes it.</summary>
    public Signal<DateValue?>? Value { get; set; }

    /// <summary>The initial selected date when uncontrolled (<see cref="Value"/> is null). Defaults to none selected; the calendar then opens on today's month with today focused.</summary>
    public DateValue? DefaultValue { get; set; }

    /// <summary>Called with the newly selected date on user selections only — never when the caller writes <see cref="Value"/>.</summary>
    /// <remarks>
    /// Deviation from Kobalte's naming: Kobalte calls this <c>onChange</c>; this library's
    /// convention is <c>OnValueChange</c> (see <c>AGENTS.md</c>).
    /// </remarks>
    public Action<DateValue?>? OnValueChange { get; set; }

    /// <summary>The minimum selectable date (inclusive). Dates before it are disabled and skipped. Read once at build time.</summary>
    public DateValue? MinValue { get; set; }

    /// <summary>The maximum selectable date (inclusive). Dates after it are disabled and skipped. Read once at build time.</summary>
    public DateValue? MaxValue { get; set; }

    /// <summary>Reports dates that are unavailable beyond <see cref="MinValue"/>/<see cref="MaxValue"/> (Kobalte's <c>isDateUnavailable</c>): they render disabled, are skipped by the keyboard and cannot be selected. Null means every in-bounds date is available. Read once at build time (the predicate itself may close over reactive state).</summary>
    public Func<DateValue, bool>? IsDateDisabled { get; set; }

    /// <summary>How many months the visible window shows per page (Kobalte's <c>visibleDuration</c> in months). Defaults to 1; values below 1 count as 1. Render one <see cref="CalendarGrid"/> per month, with <see cref="CalendarGrid.Offset"/> 0, 1, … . Read once at build time.</summary>
    public int NumberOfMonths { get; set; } = 1;

    /// <summary>The first day of the week, <c>0</c> = Sunday … <c>6</c> = Saturday. Defaults to 0 (Sunday); any value is normalized modulo 7. Read once at build time. (Kobalte derives it from the locale; there is no locale here.)</summary>
    public int FirstDayOfWeek { get; set; }

    /// <summary>Whether the whole calendar is disabled. Publishes <c>data-disabled</c> on the root and every part, disables every day button and the paging buttons, and ignores selection. Publishes <c>aria-disabled</c> on the grids.</summary>
    public Prop<bool> Disabled { get; set; } = false;

    /// <summary>Whether the calendar value is read-only. Publishes <c>data-readonly</c> (and <c>aria-readonly</c> on the grids); days stay focusable and the keyboard still moves, but selection (click, Enter/Space) is ignored.</summary>
    public Prop<bool> ReadOnly { get; set; } = false;

    /// <summary>
    /// The hidden form input's <c>name</c>. When set, the root renders a
    /// <c>&lt;input type="hidden"&gt;</c> (slot <c>calendar-hidden-input</c>) carrying the
    /// selected date in ISO form (empty when nothing is selected), so a native form
    /// submission includes it — an addition beyond Kobalte, which has no carrier input.
    /// Null (the default) renders no carrier.
    /// </summary>
    public string? Name { get; set; }

    /// <summary>The calendar's parts: header (prev/title/next) and one grid per visible month, in any order.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var months = NumberOfMonths < 1 ? 1 : NumberOfMonths;
        var state = new CalendarState(
            new Controllable<DateValue?>(Value, DefaultValue),
            OnValueChange,
            Disabled,
            ReadOnly,
            MinValue,
            MaxValue,
            IsDateDisabled,
            months,
            DateMath.NormalizeDayOfWeek(FirstDayOfWeek),
            Name,
            DateValue.Today);
        Provide(CalendarState.Context, state);
        var i18n = I18n.CurrentState();
        return Div(
            Part.Slot("calendar"),
            Attr("role", "group"),
            Attr("aria-label", () => CalendarText.VisibleRangeLabel(i18n, state)),
            DataState.Disabled(() => Disabled.Value),
            Attr("data-readonly", () => ReadOnly.Value ? "" : null),
            Splat(Attributes),
            ChildContent is null ? Spread() : ChildContent,
            Name is null
                ? Spread()
                : Input(
                    Attr("type", "hidden"),
                    Part.Slot("calendar-hidden-input"),
                    Attr("name", Name),
                    Attr("aria-hidden", "true"),
                    Value(() => state.ValueState.Value?.ToString() ?? "")));
    }
}

/// <summary>
/// The container for the paging buttons and the title (Kobalte's <c>Calendar.Header</c>,
/// a <c>&lt;header&gt;</c> there): a <c>&lt;div&gt;</c> publishing
/// <c>data-disabled</c>/<c>data-readonly</c>. Must be used inside a <see cref="Calendar"/>
/// (using it outside throws the context error).
/// </summary>
/// <remarks>
/// Deviation from Kobalte: the header is a <c>&lt;div&gt;</c> here (the library's fixed
/// semantic elements for compound parts are divs; consumers needing a landmark header
/// can render this inside one).
/// </remarks>
public sealed class CalendarHeader : Component
{
    /// <summary>The header's parts: prev button, title and next button.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var state = Use(CalendarState.Context);
        return Div(
            Part.Slot("calendar-header"),
            DataState.Disabled(() => state.Disabled.Value),
            Attr("data-readonly", () => state.ReadOnly.Value ? "" : null),
            Splat(Attributes),
            ChildContent is null ? Spread() : ChildContent);
    }
}

/// <summary>
/// The button that pages the visible window back by <see cref="Calendar.NumberOfMonths"/>
/// months (clamped at <see cref="Calendar.MinValue"/>, also moving the focused date by
/// the same amount): a native <c>&lt;button type="button" aria-label="Previous month"&gt;</c>,
/// disabled (with <c>data-disabled</c>) when no earlier date is reachable or the calendar
/// is disabled. Without content it shows "Previous". Must be used inside a
/// <see cref="Calendar"/> (using it outside throws the context error).
/// </summary>
public sealed class CalendarPrev : Component
{
    /// <summary>The button's content. Null shows "Previous".</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var state = Use(CalendarState.Context);
        var i18n = I18n.CurrentState();
        return Html.Button(
            Attr("type", "button"),
            Part.Slot("calendar-prev"),
            Attr("aria-label", I18n.Translate(i18n, I18nKeys.CalendarPreviousMonth, "Previous month")),
            Attr("disabled", () => state.CanPage(-1) ? null : ""),
            DataState.Disabled(() => !state.CanPage(-1)),
            Attr("data-readonly", () => state.ReadOnly.Value ? "" : null),
            Splat(Attributes),
            OnClick(() => state.Page(-1)),
            ChildContent is null ? Text(I18n.Translate(i18n, I18nKeys.CalendarPrevious, "Previous")) : ChildContent);
    }
}

/// <summary>
/// The button that pages the visible window forward by <see cref="Calendar.NumberOfMonths"/>
/// months (clamped at <see cref="Calendar.MaxValue"/>, also moving the focused date by
/// the same amount): a native <c>&lt;button type="button" aria-label="Next month"&gt;</c>,
/// disabled (with <c>data-disabled</c>) when no later date is reachable or the calendar
/// is disabled. Without content it shows "Next". Must be used inside a
/// <see cref="Calendar"/> (using it outside throws the context error).
/// </summary>
public sealed class CalendarNext : Component
{
    /// <summary>The button's content. Null shows "Next".</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var state = Use(CalendarState.Context);
        var i18n = I18n.CurrentState();
        return Html.Button(
            Attr("type", "button"),
            Part.Slot("calendar-next"),
            Attr("aria-label", I18n.Translate(i18n, I18nKeys.CalendarNextMonth, "Next month")),
            Attr("disabled", () => state.CanPage(1) ? null : ""),
            DataState.Disabled(() => !state.CanPage(1)),
            Attr("data-readonly", () => state.ReadOnly.Value ? "" : null),
            Splat(Attributes),
            OnClick(() => state.Page(1)),
            ChildContent is null ? Text(I18n.Translate(i18n, I18nKeys.CalendarNext, "Next")) : ChildContent);
    }
}

/// <summary>
/// The month/year heading of the visible window (Kobalte's <c>Calendar.Heading</c>): an
/// <c>&lt;h2&gt;</c> showing the visible month (<c>January 2024</c>), or the first-to-last
/// month range when <see cref="Calendar.NumberOfMonths"/> exceeds 1. Must be used inside
/// a <see cref="Calendar"/> (using it outside throws the context error).
/// </summary>
/// <remarks>
/// The month names resolve through the nearest <see cref="I18nProvider"/>
/// (<see cref="I18nKeys.CalendarMonth1"/>..<see cref="I18nKeys.CalendarMonth12"/> and the
/// <c>calendar.monthYear</c>/<c>calendar.dateRange</c> templates, see
/// <see cref="CalendarText"/>), falling back to the small ASCII English table with no
/// provider. Deviation from Kobalte: there is still no ICU/locale machinery — the
/// heading format is the dictionary templates above, not a locale date formatter.
/// </remarks>
public sealed class CalendarTitle : Component
{
    /// <summary>The heading's content. Null shows the visible-range label.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var state = Use(CalendarState.Context);
        var i18n = I18n.CurrentState();
        return H2(
            Part.Slot("calendar-title"),
            DataState.Disabled(() => state.Disabled.Value),
            Attr("data-readonly", () => state.ReadOnly.Value ? "" : null),
            Splat(Attributes),
            ChildContent is null ? Text(() => CalendarText.VisibleRangeLabel(i18n, state)) : ChildContent);
    }
}

/// <summary>
/// One month grid of the calendar (Kobalte's <c>Calendar.Grid</c>): a
/// <c>&lt;table role="grid"&gt;</c> for the month at <see cref="Offset"/> months after the
/// first visible month, publishing <c>data-month</c> (the month's first day in ISO),
/// <c>aria-label</c> (the month name), <c>aria-multiselectable="false"</c> and the
/// disabled/read-only state. Without content it renders the whole month itself: a
/// weekday header row (<see cref="CalendarWeekday"/>s, short English names) and one
/// <see cref="CalendarWeek"/> per week row of <see cref="CalendarDay"/>s — the deviation
/// from Kobalte's render-prop composition (<c>GridBody</c>/<c>GridBodyRow</c> callbacks)
/// is documented on <see cref="Calendar"/>. With <see cref="ChildContent"/> the caller
/// supplies the header/body structure instead (inside the table), using
/// <see cref="CalendarWeekday"/>, <see cref="CalendarWeek"/> and <see cref="CalendarDay"/>
/// manually. Must be used inside a <see cref="Calendar"/> (using it outside throws the
/// context error).
/// </summary>
/// <remarks>
/// The auto-rendered weekday header row sits in a <c>&lt;thead aria-hidden="true"&gt;</c>,
/// as in Kobalte (the short names are visual column labels; each day button's
/// <c>aria-label</c> carries the full date). Weeks always render all seven days, including
/// the leading/trailing days of the neighbouring months (marked
/// <c>data-outside-month</c> on their buttons); a month therefore renders
/// <c>WeeksInMonth</c> × 7 day buttons.
/// </remarks>
public sealed class CalendarGrid : Component
{
    /// <summary>Which visible month this grid shows, as months after the first visible month (0 is the first). Defaults to 0; negative values count as 0. When <see cref="Calendar.NumberOfMonths"/> exceeds 1, render one grid per offset. Read once at build time.</summary>
    public int Offset { get; set; }

    /// <summary>The custom grid content (header/body structure) inside the table. Null renders the auto-generated weekday header and week rows for this grid's month.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var state = Use(CalendarState.Context);
        var offset = Offset < 0 ? 0 : Offset;
        Provide(CalendarGridState.Context, new CalendarGridState(offset));
        var custom = ChildContent;
        var i18n = I18n.CurrentState();
        return Table(
            Part.Slot("calendar-grid"),
            Attr("role", "grid"),
            Attr("aria-label", () => CalendarText.MonthYear(i18n, state.MonthForOffset(offset))),
            Attr("aria-multiselectable", "false"),
            Attr("aria-readonly", () => state.ReadOnly.Value ? "true" : null),
            Attr("aria-disabled", () => state.Disabled.Value ? "true" : null),
            Attr("data-month", () => state.MonthForOffset(offset).ToString()),
            DataState.Disabled(() => state.Disabled.Value),
            Attr("data-readonly", () => state.ReadOnly.Value ? "" : null),
            Splat(Attributes),
            custom is null
                ? Spread(
                    Thead(
                        Attr("aria-hidden", "true"),
                        Tr(
                            Part.Slot("calendar-header-row"),
                            Each(
                                () => state.WeekdayOrder(),
                                dayOfWeek => dayOfWeek,
                                dayOfWeek => new CalendarWeekday { DayOfWeek = dayOfWeek }.Render()))),
                    Tbody(
                        Each(
                            () => state.WeeksForMonth(state.MonthForOffset(offset)),
                            weekStart => weekStart.ToString(),
                            weekStart => new CalendarWeek { WeekStart = weekStart }.Render())))
                : custom);
    }
}

/// <summary>
/// One weekday column header of a <see cref="CalendarGrid"/> (Kobalte's
/// <c>Calendar.GridHeaderCell</c>): a <c>&lt;th scope="col"&gt;</c> showing the short
/// English weekday name (<c>Sun</c>..) with the full name in <c>abbr</c>. Without content
/// it shows the short name for <see cref="DayOfWeek"/>. Must be used inside a
/// <see cref="CalendarGrid"/> (using it inside a calendar but outside a grid, or outside
/// a calendar entirely, throws the context error).
/// </summary>
public sealed class CalendarWeekday : Component
{
    /// <summary>The weekday this header names, <c>0</c> = Sunday … <c>6</c> = Saturday (normalized modulo 7). Defaults to 0. Read once at build time.</summary>
    public int DayOfWeek { get; set; }

    /// <summary>The header's content. Null shows the short weekday name.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var state = Use(CalendarState.Context);
        _ = Use(CalendarGridState.Context);
        var dayOfWeek = DateMath.NormalizeDayOfWeek(DayOfWeek);
        var i18n = I18n.CurrentState();
        return Th(
            Part.Slot("calendar-weekday"),
            Attr("scope", "col"),
            Attr("abbr", CalendarText.WeekdayLong(i18n, dayOfWeek)),
            DataState.Disabled(() => state.Disabled.Value),
            Attr("data-readonly", () => state.ReadOnly.Value ? "" : null),
            Attr("data-day-of-week", Forms.TextFieldState.FormatInt(dayOfWeek)),
            Splat(Attributes),
            ChildContent is null ? Text(CalendarText.WeekdayShort(i18n, dayOfWeek)) : ChildContent);
    }
}

/// <summary>
/// One week row of a <see cref="CalendarGrid"/> (Kobalte's <c>Calendar.GridBodyRow</c>):
/// a <c>&lt;tr&gt;</c> rendering seven <see cref="CalendarDay"/> cells. Without content it
/// renders the row's days itself, taken from <see cref="WeekStart"/> when set, otherwise
/// from <see cref="WeekIndex"/> (0-based into the enclosing grid's month, clamped to the
/// month's last row). With <see cref="ChildContent"/> the caller places
/// <see cref="CalendarDay"/>s (each with its own <see cref="CalendarDay.Date"/>) itself.
/// Must be used inside a <see cref="CalendarGrid"/> (using it outside a grid throws the
/// context error).
/// </summary>
public sealed class CalendarWeek : Component
{
    /// <summary>The row's first date, when the caller (or the auto-rendering grid) knows it. Null falls back to <see cref="WeekIndex"/> in the enclosing grid's month.</summary>
    public DateValue? WeekStart { get; set; }

    /// <summary>The 0-based week row within the enclosing grid's month, used when <see cref="WeekStart"/> is null (clamped to the month's rows). Defaults to 0. Read once at build time for the fallback (the row's dates still follow the visible month reactively).</summary>
    public int WeekIndex { get; set; }

    /// <summary>The row's day cells. Null renders the auto-generated <see cref="CalendarDay"/>s for the row's week.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var state = Use(CalendarState.Context);
        var grid = Use(CalendarGridState.Context);
        var weekStart = WeekStart;
        var weekIndex = WeekIndex;
        var custom = ChildContent;
        IReadOnlyList<DateValue> Dates()
        {
            DateValue start;
            if (weekStart.HasValue)
            {
                start = weekStart.Value;
            }
            else
            {
                var weeks = state.WeeksForMonth(state.MonthForOffset(grid.Offset));
                var index = weekIndex < 0 ? 0 : weekIndex >= weeks.Count ? weeks.Count - 1 : weekIndex;
                start = weeks[index];
            }

            return CalendarState.WeekDates(start);
        }

        return Tr(
            Part.Slot("calendar-week"),
            Splat(Attributes),
            custom is null
                ? (Content)Each(
                    Dates,
                    date => date.ToString(),
                    date => new CalendarDay { Date = date }.Render())
                : custom);
    }
}

/// <summary>
/// One day cell of a <see cref="CalendarWeek"/> (Kobalte's <c>Calendar.GridBodyCell</c>):
/// a <c>&lt;td role="gridcell"&gt;</c> with <c>data-value</c> (the ISO date),
/// <c>aria-selected</c> while selected, <c>aria-current="date"</c> while today and
/// <c>aria-disabled</c> while the day cannot be selected, providing the day context its
/// <see cref="CalendarDayButton"/> reads. Without content it renders a default
/// <see cref="CalendarDayButton"/> for <see cref="Date"/>. Must be used inside a
/// <see cref="Calendar"/> (using it outside throws the context error); outside a grid its
/// button's outside-month offset counts as 0.
/// </summary>
/// <remarks>
/// <see cref="Date"/> is required in practice: the auto-rendering week always sets it,
/// and a manual cell must set it too (a null <see cref="Date"/> throws while building).
/// </remarks>
public sealed class CalendarDay : Component
{
    /// <summary>The cell's date. Required (see the remarks).</summary>
    public DateValue? Date { get; set; }

    /// <summary>The cell's content, typically a <see cref="CalendarDayButton"/>. Null renders a default day button showing the day of the month.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var state = Use(CalendarState.Context);
        if (!Date.HasValue)
        {
            throw new InvalidOperationException("CalendarDay requires a Date (the auto-rendering CalendarWeek supplies one).");
        }

        var date = Date.Value;
        var iso = date.ToString();
        var monthOffset = 0;
        if (Html.TryUse(CalendarGridState.Context, out var grid)) monthOffset = grid.Offset;
        Provide(CalendarDayState.Context, new CalendarDayState(date, monthOffset));
        var custom = ChildContent;
        return Td(
            Part.Slot("calendar-day", iso),
            Attr("role", "gridcell"),
            Attr("data-value", iso),
            Attr("aria-selected", () => state.IsSelected(date) ? "true" : null),
            Attr("aria-current", () => state.IsToday(date) ? "date" : null),
            Attr("aria-disabled", () => state.IsSelectable(date) ? null : "true"),
            Splat(Attributes),
            custom is null ? (Content)new CalendarDayButton { Date = date }.Render() : custom);
    }
}

/// <summary>
/// The button of a day cell (Kobalte's <c>Calendar.GridBodyCellTrigger</c>, here a native
/// <c>&lt;button type="button"&gt;</c> instead of its <c>role="button"</c> div): publishing
/// <c>data-value</c> (ISO), <c>data-type="day"</c>, <c>data-selected</c>, <c>data-today</c>,
/// <c>data-weekend</c> (Saturday/Sunday), <c>data-unavailable</c> (the
/// <see cref="Calendar.IsDateDisabled"/> predicate rejects the date),
/// <c>data-outside-month</c>, <c>data-outside-visible-range</c>, <c>data-disabled</c>,
/// <c>data-readonly</c> and
/// <c>data-highlighted</c> (while it holds the roving focus), <c>aria-selected</c>,
/// <c>aria-label</c> (the full English date, with today/selected/bounds suffixes) and the
/// roving <c>tabindex</c> (0 on the one tab stop, −1 elsewhere). Disabled dates render as
/// native disabled buttons. Click selects (and focuses) the day; the keyboard contract
/// (arrows, PageUp/PageDown, Home/End, Enter/Space) is documented on
/// <see cref="CalendarState.HandleDayKeyDown(DateValue, DomEvent)"/>. Without content it
/// shows the day of the month. Must be used inside a <see cref="CalendarDay"/> — or with
/// <see cref="Date"/> set, inside a <see cref="Calendar"/> (using it outside throws the
/// context error).
/// </summary>
/// <remarks>
/// Native-button Enter/Space activation would fire a click right after the keydown
/// handler selects, so the keydown path records the selection and the click path
/// swallows that one synthesized click (see <see cref="CalendarState.HandleDayClick(DateValue)"/>);
/// both routes select the same date exactly once. Outside-month is judged against the
/// month of the enclosing grid (<see cref="CalendarGrid.Offset"/>), or the first visible
/// month when there is no grid/day context.
/// </remarks>
public sealed class CalendarDayButton : Component
{
    /// <summary>The button's date. Null falls back to the enclosing <see cref="CalendarDay"/>'s date (using a dateless button outside a day throws the day context error).</summary>
    public DateValue? Date { get; set; }

    /// <summary>The button's content. Null shows the day of the month.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var state = Use(CalendarState.Context);
        var monthOffset = 0;
        DateValue date;
        if (Html.TryUse(CalendarDayState.Context, out var day))
        {
            date = day.Date;
            monthOffset = day.MonthOffset;
        }
        else if (Date.HasValue)
        {
            date = Date.Value;
            if (Html.TryUse(CalendarGridState.Context, out var grid)) monthOffset = grid.Offset;
        }
        else
        {
            // Throws the CalendarDay context error, as documented.
            date = Use(CalendarDayState.Context).Date;
        }

        var iso = date.ToString();
        var i18n = I18n.CurrentState();
        var entry = new CalendarDayEntry(
            date,
            () => state.IsDisabledDate(date),
            () => !DateMath.IsSameMonth(date, state.MonthForOffset(monthOffset)));
        Element button = null!;
        button = Html.Button(
            Attr("type", "button"),
            Part.Slot("calendar-cell", iso),
            Attr("data-value", iso),
            Attr("data-type", "day"),
            Attr("aria-label", () => CalendarText.DayLabel(i18n, state, date)),
            // No aria-selected here: it is not supported on role="button" (the enclosing
            // td role="gridcell" carries it, and data-selected styles the button).
            Attr("disabled", () => state.IsDisabledDate(date) ? "" : null),
            Attr("tabindex", () => state.IsTabStop(entry) ? "0" : "-1"),
            Attr("data-selected", () => state.IsSelected(date) ? "" : null),
            Attr("data-today", () => state.IsToday(date) ? "" : null),
            Attr("data-weekend", () => date.DayOfWeek == 0 || date.DayOfWeek == 6 ? "" : null),
            Attr("data-unavailable", () => state.IsUnavailable(date) ? "" : null),
            Attr("data-outside-visible-range", () => state.IsOutsideVisibleRange(date) ? "" : null),
            Attr("data-outside-month", () => DateMath.IsSameMonth(date, state.MonthForOffset(monthOffset)) ? null : ""),
            Attr("data-highlighted", () => state.IsFocusedDate(date) ? "" : null),
            DataState.Disabled(() => state.IsDisabledDate(date)),
            Attr("data-readonly", () => state.ReadOnly.Value ? "" : null),
            Splat(Attributes),
            OnClick(() => state.HandleDayClick(date)),
            OnKeyDown(e => state.HandleDayKeyDown(date, e)),
            On("focus", () => state.NoteFocused(date)),
            ChildContent is null ? Text(Forms.TextFieldState.FormatInt(date.Day)) : ChildContent);
        entry.Element = button;
        state.Register(entry);
        OnCleanup(() => state.Unregister(entry));

        // Follow the keyboard's focus request in the DOM (Kobalte's cell effect):
        // when a key move asked for this date, focus lands on the preferred copy of
        // that date (the in-month one in multi-month views) and the request is
        // consumed. This is what lands focus on the right day after a move rebuilds
        // the grid around a new month — the handler's direct focus call can only reach
        // buttons that were already built. Requests are only ever set by a keydown on
        // a day button, so paging buttons and tabbing in are never overridden. The
        // focus itself is deferred with OnMount (the NavigationMenu pattern): a
        // rebuilt button's effect runs while it is still detached, where Focus() is
        // a no-op, and by mount time every copy of the date is registered, so the
        // in-month preference in TryFocusRequested sees the complete set.
        _ = new Effect(() =>
        {
            if (state.FocusRequest() == date && !state.IsDisabledDate(date))
            {
                OnMount(() => state.TryFocusRequested(date));
            }
        });
        return button;
    }
}

/// <summary>
/// The alias name for <see cref="CalendarDayButton"/> (the task's
/// <c>CalendarCell</c>/<c>CalendarDayButton</c> pair): the same native day button under
/// <c>data-slot="calendar-cell"</c>. Prefer <see cref="CalendarDayButton"/>; this name
/// exists for callers who think of the button as the cell. Must be used inside a
/// <see cref="Calendar"/> (using it outside throws the context error, through the button).
/// </summary>
public sealed class CalendarCell : Component
{
    /// <summary>The button's date. Null falls back to the enclosing <see cref="CalendarDay"/>'s date.</summary>
    public DateValue? Date { get; set; }

    /// <summary>The button's content. Null shows the day of the month.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build() =>
        new CalendarDayButton
        {
            Date = Date,
            ChildContent = ChildContent,
            Attributes = Attributes,
        }.Render();
}
