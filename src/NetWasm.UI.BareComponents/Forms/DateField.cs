using System;
using System.Collections.Generic;
using NetWasm.UI;
using NetWasm.UI.BareComponents.Internal;
using NetWasm.UI.BareComponents.Date;
using NetWasm.UI.Reactive;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents.Forms;

/// <summary>
/// What the parts of a <see cref="DateField"/> (and of <see cref="DatePicker"/>, which reuses
/// this state for its segmented input) share: the <see cref="FormControlState"/> every field
/// part hangs off, the ownable date value (see <see cref="Internal.Controllable{T}"/>), the
/// read-only flag, the min/max bounds, the per-segment editable text, and the registry of
/// rendered segment inputs (so an edit can move focus between them). Internal: callers talk
/// to the parts only, and a part used outside its root throws when it reads this context.
/// </summary>
/// <remarks>
/// Modeled on Kobalte's <c>date-field-context</c> merged with its form-control context. The
/// committed <see cref="DateValue"/> is composed from the segment texts only when every
/// segment parses to an in-range part, the parts form a real calendar date and the result
/// lies inside [<see cref="MinValue"/>, <see cref="MaxValue"/>]; an incomplete or invalid
/// edit commits <see langword="null"/> and marks the field invalid (see
/// <see cref="SegmentInvalid"/>). Segment texts are kept separately from the value signal so
/// a partly typed date (one segment still a placeholder) stays on screen while the value
/// stays null, as in Kobalte; an external write to the signal re-seeds the texts.
/// </remarks>
internal sealed class DateFieldState
{
    /// <summary>The context the roots provide and their parts read.</summary>
    public static readonly Context<DateFieldState> Context = new("NetWasm.UI.BareComponents.DateField");

    /// <summary>The month segment kind (canonical index 0).</summary>
    public const int Month = 0;

    /// <summary>The day segment kind (canonical index 1).</summary>
    public const int Day = 1;

    /// <summary>The year segment kind (canonical index 2).</summary>
    public const int Year = 2;

    private sealed class SegmentEntry
    {
        public SegmentEntry(int kind, Element element)
        {
            Kind = kind;
            Element = element;
        }

        public int Kind { get; }

        public Element Element { get; set; }
    }

    private readonly Signal<string>[] texts = { new(""), new(""), new("") };
    private readonly Signal<bool> touched = new(false);
    private readonly Signal<int> sync = new(0);
    private readonly Signal<int> registrations = new(0);
    private readonly List<SegmentEntry> entries = new();
    private readonly Signal<bool> effectiveInvalid;
    private readonly Prop<bool> invalidProp;
    private DateValue? lastCommitted;

    /// <summary>
    /// Creates the shared state for one date field.
    /// </summary>
    /// <param name="form">The shared form-control wiring (input id and the required/disabled flags; its invalid flag is the effective one).</param>
    /// <param name="effectiveInvalid">The signal backing the form's invalid flag, kept in sync by <see cref="SyncInvalid"/>.</param>
    /// <param name="invalidProp">The caller's invalid prop, OR-ed into the effective invalid state.</param>
    /// <param name="value">The ownable date value.</param>
    /// <param name="onValueChange">Called with the composed date (or null) on user edits only, or <see langword="null"/>.</param>
    /// <param name="readOnly">Whether the field is read-only (reactive).</param>
    /// <param name="minValue">The minimum committable date, or <see langword="null"/>.</param>
    /// <param name="maxValue">The maximum committable date, or <see langword="null"/>.</param>
    /// <param name="name">The hidden input's <c>name</c> for form submission, as given to the root.</param>
    /// <param name="placeholder">The date an untouched segment materializes on ArrowUp/ArrowDown (today by default).</param>
    public DateFieldState(
        FormControlState form,
        Signal<bool> effectiveInvalid,
        Prop<bool> invalidProp,
        Controllable<DateValue?> value,
        Action<DateValue?>? onValueChange,
        Prop<bool> readOnly,
        DateValue? minValue,
        DateValue? maxValue,
        string? name,
        DateValue placeholder)
    {
        Form = form;
        this.effectiveInvalid = effectiveInvalid;
        this.invalidProp = invalidProp;
        ValueState = value;
        OnValueChange = onValueChange;
        ReadOnly = readOnly;
        MinValue = minValue;
        MaxValue = maxValue;
        Name = name;
        Placeholder = placeholder;
        lastCommitted = ValidOrNull(value.Signal.Peek());
        Reseed(lastCommitted);
    }

    /// <summary>The shared form-control wiring: input id, flags and description/error registrations.</summary>
    public FormControlState Form { get; }

    /// <summary>The ownable date value (controlled signal or one seeded from the default); null is no complete date.</summary>
    public Controllable<DateValue?> ValueState { get; }

    /// <summary>The value-change callback, fired only for user edits.</summary>
    public Action<DateValue?>? OnValueChange { get; }

    /// <summary>Whether the field is read-only. Read inside reactive lambdas to follow the root's prop.</summary>
    public Prop<bool> ReadOnly { get; }

    /// <summary>The minimum committable date, or <see langword="null"/> (unbounded).</summary>
    public DateValue? MinValue { get; }

    /// <summary>The maximum committable date, or <see langword="null"/> (unbounded).</summary>
    public DateValue? MaxValue { get; }

    /// <summary>The hidden input's <c>name</c> for form submission, as given to the root.</summary>
    public string? Name { get; }

    /// <summary>The placeholder date untouched segments materialize from (ArrowUp/ArrowDown on an empty segment).</summary>
    public DateValue Placeholder { get; }

    /// <summary>
    /// The root's invalid sync: writes the effective invalid signal from the caller's
    /// <see cref="Invalid"/> prop OR-ed with <see cref="SegmentInvalid"/>. Run by an effect in
    /// the root, so it re-runs when the prop or any segment text changes.
    /// </summary>
    public void SyncInvalid()
    {
        var invalid = invalidProp.Value || SegmentInvalid();
        if (effectiveInvalid.Peek() != invalid) effectiveInvalid.Value = invalid;
    }

    /// <summary>
    /// The external-write sync: when the caller's value signal no longer matches the last
    /// value this field committed, re-seeds the segment texts from it. Run by an effect in
    /// the root. User commits set <see cref="lastCommitted"/> before writing the signal, so
    /// they never re-seed (a partly typed date keeps its other segments, as in Kobalte).
    /// </summary>
    public void SyncExternalValue()
    {
        var current = ValidOrNull(ValueState.Value);
        if (NullableEquals(current, lastCommitted)) return;
        lastCommitted = current;
        Reseed(current);
    }

    /// <summary>
    /// Whether the segments currently make the field invalid (tracked): a complete date
    /// outside [<see cref="MinValue"/>, <see cref="MaxValue"/>], or, once the user has
    /// touched a segment, an incomplete/invalid composition. A pristine empty field is not
    /// invalid (its <c>required</c> state still publishes separately).
    /// </summary>
    public bool SegmentInvalid()
    {
        if (TryComposeCandidate(out var candidate)) return IsOutOfRange(candidate);
        return touched.Value;
    }

    /// <summary>Normalizes a nullable date: an invalid struct value (<c>default</c>) counts as no date.</summary>
    /// <param name="value">The value to normalize.</param>
    public static DateValue? ValidOrNull(DateValue? value) =>
        value.HasValue && value.Value.IsValid ? value : null;

    /// <summary>Parses a <see cref="DateFieldSegment.Segment"/> prop value to a kind, throwing for anything but month/day/year.</summary>
    /// <param name="segment">The prop value (<c>"month"</c>, <c>"day"</c> or <c>"year"</c>, any casing of those).</param>
    public static int ParseKind(string? segment)
    {
        if (IsSegment(segment, "month")) return Month;
        if (IsSegment(segment, "day")) return Day;
        if (IsSegment(segment, "year")) return Year;
        throw new InvalidOperationException(
            "[NetWasm.UI.BareComponents]: `DateFieldSegment.Segment` must be \"month\", \"day\" or \"year\", got \"" + (segment ?? "") + "\".");
    }

    private static bool IsSegment(string? segment, string name) => AsciiEqualsIgnoreCase(segment, name);

    /// <summary>Compares <paramref name="left"/> with the ASCII <paramref name="right"/> folding <c>A-Z</c> only (an ASCII loop instead of <c>OrdinalIgnoreCase</c>, whose tables must not enter the Wasm).</summary>
    /// <param name="left">The text to compare, or <see langword="null"/>.</param>
    /// <param name="right">The ASCII name to compare with.</param>
    public static bool AsciiEqualsIgnoreCase(string? left, string right)
    {
        if (left is null || left.Length != right.Length) return false;
        for (var i = 0; i < left.Length; i++)
        {
            var c = left[i];
            if (c >= 'A' && c <= 'Z') c = (char)(c + ('a' - 'A'));
            var other = right[i];
            if (other >= 'A' && other <= 'Z') other = (char)(other + ('a' - 'A'));
            if (c != other) return false;
        }

        return true;
    }

    /// <summary>The segment's Kobalte <c>data-type</c> name (<c>"month"</c>, <c>"day"</c>, <c>"year"</c>).</summary>
    /// <param name="kind">One of the kind constants.</param>
    public static string KindName(int kind) =>
        kind == Month ? "month" : kind == Day ? "day" : "year";

    /// <summary>The segment's accessible name (<c>"Month"</c>, <c>"Day"</c>, <c>"Year"</c>; English until an <c>I18nProvider</c> exists).</summary>
    /// <param name="kind">One of the kind constants.</param>
    public static string KindLabel(int kind) =>
        kind == Month ? "Month" : kind == Day ? "Day" : "Year";

    /// <summary>The segment's placeholder text (<c>mm</c>, <c>dd</c>, <c>yyyy</c>, Kobalte's placeholder strings).</summary>
    /// <param name="kind">One of the kind constants.</param>
    public static string KindPlaceholder(int kind) =>
        kind == Month ? "mm" : kind == Day ? "dd" : "yyyy";

    /// <summary>The segment's maximum digit count (2 for month/day, 4 for year).</summary>
    /// <param name="kind">One of the kind constants.</param>
    public static int MaxLength(int kind) => kind == Year ? 4 : 2;

    /// <summary>The segment input's id: the first segment (month) takes the field's input id, the rest take <c>&lt;id&gt;-2</c>, <c>&lt;id&gt;-3</c> (the OTP field's scheme).</summary>
    /// <param name="kind">One of the kind constants.</param>
    public string SegmentId(int kind) =>
        kind == Month ? Form.InputId : Form.InputId + "-" + TextFieldState.FormatInt(kind + 1);

    /// <summary>
    /// The text segment <paramref name="kind"/> shows (tracked): its editable text plus the
    /// sync counter, so the binding also re-runs after a blocked attempt (a rejected
    /// controlled edit, a non-digit keystroke). Read inside the input's value binding.
    /// </summary>
    /// <param name="kind">One of the kind constants.</param>
    public string SegmentText(int kind)
    {
        _ = sync.Value;
        return texts[kind].Value;
    }

    /// <summary>Whether segment <paramref name="kind"/> is a placeholder (empty text, tracked).</summary>
    /// <param name="kind">One of the kind constants.</param>
    public bool IsPlaceholder(int kind) => texts[kind].Value.Length == 0;

    /// <summary>The segment's inclusive minimum for ARIA (<c>aria-valuemin</c>): 1 for every date segment.</summary>
    /// <param name="kind">One of the kind constants.</param>
    public int SegmentMin(int kind) => 1;

    /// <summary>
    /// The segment's inclusive maximum for ARIA and cycling (<c>aria-valuemax</c>): 12 for
    /// the month, the days in the current month/year for the day (from the month/year
    /// segments, falling back to the placeholder), 9999 for the year.
    /// </summary>
    /// <param name="kind">One of the kind constants.</param>
    public int SegmentMax(int kind)
    {
        switch (kind)
        {
            case Month: return 12;
            case Year: return 9999;
            default: return DateValue.DaysInMonth(YearForDay(), MonthForDay());
        }
    }

    /// <summary>The segment's current numeric value for <c>aria-valuenow</c> (tracked), or <see langword="null"/> while the text is empty or out of range.</summary>
    /// <param name="kind">One of the kind constants.</param>
    public string? SegmentValueNow(int kind)
    {
        if (!TrySegmentInt(kind, out var value)) return null;
        if (value < SegmentMin(kind) || value > SegmentMax(kind)) return null;
        return TextFieldState.FormatInt(value);
    }

    /// <summary>Records a rendered segment input. Called by <see cref="DateFieldSegment"/> while it builds; paired with <see cref="Unregister"/> on cleanup.</summary>
    /// <param name="kind">The segment kind.</param>
    /// <param name="element">The segment's input element.</param>
    public void Register(int kind, Element element)
    {
        for (var i = 0; i < entries.Count; i++)
        {
            if (entries[i].Kind == kind)
            {
                entries[i].Element = element;
                registrations.Value = registrations.Peek() + 1;
                return;
            }
        }

        entries.Add(new SegmentEntry(kind, element));
        registrations.Value = registrations.Peek() + 1;
    }

    /// <summary>Removes a segment input's registration (on cleanup), when it is still the registered element.</summary>
    /// <param name="kind">The segment kind.</param>
    /// <param name="element">The element being removed.</param>
    public void Unregister(int kind, Element element)
    {
        for (var i = 0; i < entries.Count; i++)
        {
            if (entries[i].Kind == kind && ReferenceEquals(entries[i].Element, element))
            {
                entries.RemoveAt(i);
                registrations.Value = registrations.Peek() + 1;
                return;
            }
        }
    }

    /// <summary>Whether segment <paramref name="kind"/> is the tab stop (tracked): the first registered segment (roving tabindex, one tab stop for the field).</summary>
    /// <param name="kind">One of the kind constants.</param>
    public bool IsTabStop(int kind)
    {
        _ = registrations.Value;
        return entries.Count > 0 && entries[0].Kind == kind;
    }

    /// <summary>
    /// The reactive <c>aria-describedby</c> for segment <paramref name="kind"/> (Kobalte's
    /// rule): the field's described-by on the first segment, and on every segment while the
    /// field is invalid, so the description/error is not re-announced at every segment.
    /// </summary>
    /// <param name="kind">One of the kind constants.</param>
    public string? DescribedByFor(int kind)
    {
        _ = registrations.Value;
        var first = entries.Count > 0 && entries[0].Kind == kind;
        if (!first && !effectiveInvalid.Value) return null;
        return Form.DescribedBy();
    }

    /// <summary>Moves focus to the segment after <paramref name="kind"/> in registration (render) order; a no-op at the last segment.</summary>
    /// <param name="kind">One of the kind constants.</param>
    public void FocusNext(int kind) => FocusAt(IndexOfKind(kind) + 1);

    /// <summary>Moves focus to the segment before <paramref name="kind"/> in registration (render) order; a no-op at the first segment.</summary>
    /// <param name="kind">One of the kind constants.</param>
    public void FocusPrevious(int kind) => FocusAt(IndexOfKind(kind) - 1);

    /// <summary>
    /// The input-event path for segment <paramref name="kind"/>: the event's text replaces
    /// the segment (only its ASCII digits survive; a text with no digits is ignored, an
    /// empty text clears the segment). A text longer than the segment (a paste) distributes
    /// across the following segments. The composition then commits (see the class remarks)
    /// and focus advances when the segment cannot take another digit (it is full, or one
    /// more digit would pass its maximum, Kobalte's rule). Ignored while disabled or
    /// read-only (the sync bump re-displays the stored text).
    /// </summary>
    /// <param name="kind">One of the kind constants.</param>
    /// <param name="text">The input's new text.</param>
    public void HandleInput(int kind, string? text)
    {
        if (Form.Disabled.Value || ReadOnly.Value)
        {
            BumpSync();
            return;
        }

        if (string.IsNullOrEmpty(text))
        {
            touched.Value = true;
            texts[kind].Value = "";
            CommitAttempt();
            return;
        }

        var digits = FilterDigits(text!);
        if (digits.Length == 0)
        {
            BumpSync();
            return;
        }

        touched.Value = true;
        var overflow = digits.Length > MaxLength(kind);
        var filledKind = kind;
        if (overflow)
        {
            filledKind = Distribute(kind, digits);
            if (filledKind != Day) ClampDayToMonth();
        }
        else
        {
            texts[kind].Value = digits;
            if (kind != Day) ClampDayToMonth();
            filledKind = kind;
        }

        CommitAttempt();
        if (overflow)
        {
            FocusNext(filledKind);
        }
        else if (ShouldAdvance(kind))
        {
            FocusNext(kind);
        }
    }

    /// <summary>
    /// The keydown path for segment <paramref name="kind"/>: ArrowLeft/ArrowRight move
    /// focus, ArrowUp/ArrowDown increment/decrement the segment (cycling within its bounds,
    /// the year clamping, Kobalte's <c>cycleField</c>, with the day clamped to its month
    /// when the month/year changes), PageUp/PageDown step by the segment's page step
    /// (Kobalte's <c>PAGE_STEP</c>: month 2, day 7, year 5) through the same cycling/clamping
    /// adjustment, Home/End set the segment to its minimum/maximum, Backspace removes the
    /// last digit, clears a one-digit segment, or retreats on an empty segment, Delete
    /// clears the segment. Modified keys (Ctrl/Meta/Alt/Shift) are left to the browser.
    /// </summary>
    /// <param name="kind">One of the kind constants.</param>
    /// <param name="e">The keydown event.</param>
    public void HandleKey(int kind, DomEvent e)
    {
        if (e.Ctrl || e.Meta || e.Alt || e.Shift) return;
        switch (e.Key)
        {
            case "ArrowLeft":
            case "Left":
                if (!Form.Disabled.Value) FocusPrevious(kind);
                break;
            case "ArrowRight":
            case "Right":
                if (!Form.Disabled.Value) FocusNext(kind);
                break;
            case "ArrowUp":
            case "Up":
                Adjust(kind, 1);
                break;
            case "ArrowDown":
            case "Down":
                Adjust(kind, -1);
                break;
            case "PageUp":
                Adjust(kind, PageStep(kind));
                break;
            case "PageDown":
                Adjust(kind, -PageStep(kind));
                break;
            case "Home":
                SetToBound(kind, toMax: false);
                break;
            case "End":
                SetToBound(kind, toMax: true);
                break;
            case "Backspace":
                Backspace(kind);
                break;
            case "Delete":
                Delete(kind);
                break;
        }
    }

    /// <summary>
    /// The calendar-selection path (used by <see cref="DatePicker"/>): records
    /// <paramref name="date"/> as the last committed value and re-seeds the segment texts
    /// from it, without firing the value callback (the calendar's own commit already did).
    /// </summary>
    /// <param name="date">The date the user picked.</param>
    public void SetValueFromCalendar(DateValue date)
    {
        lastCommitted = date;
        Reseed(date);
    }

    /// <summary>Kobalte's <c>PAGE_STEP</c> for PageUp/PageDown: month 2, day 7, year 5.</summary>
    /// <param name="kind">One of the kind constants.</param>
    public static int PageStep(int kind) =>
        kind == Month ? 2 : kind == Day ? 7 : 5;

    /// <summary>Home/End: sets the segment to its minimum/maximum (Kobalte's spin-button <c>onDecrementToMin</c>/<c>onIncrementToMax</c>), clamping the day to its month when the month/year changes. Ignored while disabled or read-only.</summary>
    /// <param name="kind">One of the kind constants.</param>
    /// <param name="toMax">Whether to set the maximum (<see langword="true"/>, End) or the minimum (<see langword="false"/>, Home).</param>
    private void SetToBound(int kind, bool toMax)
    {
        if (Form.Disabled.Value || ReadOnly.Value) return;
        touched.Value = true;
        var value = toMax ? SegmentMax(kind) : SegmentMin(kind);
        texts[kind].Value = kind == Year ? PadYear(value) : TextFieldState.FormatInt(value);
        if (kind != Day) ClampDayToMonth();
        CommitAttempt();
    }

    private void Adjust(int kind, int delta)
    {
        if (Form.Disabled.Value || ReadOnly.Value) return;
        touched.Value = true;
        var min = SegmentMin(kind);
        var max = SegmentMax(kind);
        int next;
        if (TrySegmentInt(kind, out var current) && IsIntrinsicValid(kind, current))
        {
            var clamped = current < min ? min : current > max ? max : current;
            if (kind == Year)
            {
                next = clamped + delta;
                if (next < min) next = min;
                if (next > max) next = max;
            }
            else
            {
                var range = max - min + 1;
                next = min + (((clamped - min + delta) % range) + range) % range;
            }
        }
        else
        {
            // An untouched segment materializes its placeholder value first (Kobalte:
            // ArrowUp/Down on a placeholder segment only marks it valid).
            next = PlaceholderSegmentValue(kind);
        }

        texts[kind].Value = kind == Year ? PadYear(next) : TextFieldState.FormatInt(next);
        if (kind != Day) ClampDayToMonth();
        CommitAttempt();
    }

    private void Backspace(int kind)
    {
        if (Form.Disabled.Value || ReadOnly.Value) return;
        var text = texts[kind].Peek();
        if (text.Length == 0)
        {
            FocusPrevious(kind);
            return;
        }

        touched.Value = true;
        texts[kind].Value = text.Length > 1 ? text.Substring(0, text.Length - 1) : "";
        CommitAttempt();
    }

    private void Delete(int kind)
    {
        if (Form.Disabled.Value || ReadOnly.Value) return;
        if (texts[kind].Peek().Length == 0) return;
        touched.Value = true;
        texts[kind].Value = "";
        CommitAttempt();
    }

    /// <summary>The commit path: composes the segments and writes through <see cref="Internal.Controllable{T}.Set(T, Action{T})"/> (an unchanged value fires nothing); a controlled edit the caller rejects re-seeds the texts from the caller's value.</summary>
    private void CommitAttempt()
    {
        var composed = TryComposeCommittable();
        lastCommitted = composed;
        ValueState.Set(composed, OnValueChange);
        if (ValueState.IsControlled)
        {
            var peek = ValidOrNull(ValueState.Signal.Peek());
            if (!NullableEquals(peek, composed))
            {
                lastCommitted = peek;
                Reseed(peek);
            }
        }
    }

    private void Reseed(DateValue? value)
    {
        if (value.HasValue)
        {
            texts[Month].Value = TextFieldState.FormatInt(value.Value.Month);
            texts[Day].Value = TextFieldState.FormatInt(value.Value.Day);
            texts[Year].Value = PadYear(value.Value.Year);
        }
        else
        {
            texts[Month].Value = "";
            texts[Day].Value = "";
            texts[Year].Value = "";
        }
    }

    /// <summary>Clamps a parsed day past the end of its month down to that month's last day (the month/year-change path).</summary>
    private void ClampDayToMonth()
    {
        if (!TrySegmentInt(Month, out var month) || month < 1 || month > 12) return;
        if (!TrySegmentInt(Year, out var year) || year < 1 || year > 9999) return;
        if (!TrySegmentInt(Day, out var day)) return;
        var limit = DateValue.DaysInMonth(year, month);
        if (day > limit) texts[Day].Value = TextFieldState.FormatInt(limit);
    }

    private bool TryComposeCandidate(out DateValue candidate)
    {
        candidate = default;
        if (!TrySegmentInt(Month, out var month) || !IsIntrinsicValid(Month, month)) return false;
        if (!TrySegmentInt(Day, out var day) || !IsIntrinsicValid(Day, day)) return false;
        if (!TrySegmentInt(Year, out var year) || !IsIntrinsicValid(Year, year)) return false;
        // The year segment composes only once all four digits are in (a partly typed
        // "202" is an incomplete segment, not the year 202).
        if (texts[Year].Value.Length != MaxLength(Year)) return false;
        if (day > DateValue.DaysInMonth(year, month)) return false;
        candidate = new DateValue(year, month, day);
        return true;
    }

    private DateValue? TryComposeCommittable()
    {
        if (!TryComposeCandidate(out var candidate)) return null;
        return IsOutOfRange(candidate) ? (DateValue?)null : candidate;
    }

    private bool IsOutOfRange(DateValue candidate) =>
        (MinValue.HasValue && candidate < MinValue.Value) ||
        (MaxValue.HasValue && candidate > MaxValue.Value);

    private static bool IsIntrinsicValid(int kind, int value)
    {
        switch (kind)
        {
            case Month: return value >= 1 && value <= 12;
            case Year: return value >= 1 && value <= 9999;
            default: return value >= 1 && value <= 31;
        }
    }

    private int PlaceholderSegmentValue(int kind)
    {
        switch (kind)
        {
            case Month: return Placeholder.Month;
            case Year: return Placeholder.Year;
            default: return Placeholder.Day;
        }
    }

    // Reads with .Value (not Peek) so reactive readers (the invalid sync, aria-valuemax)
    // subscribe to segment edits; in event handlers the same read is just a snapshot.
    private bool TrySegmentInt(int kind, out int value) => TryParseDigits(texts[kind].Value, out value);

    private int YearForDay() =>
        TrySegmentInt(Year, out var year) && year >= 1 && year <= 9999 ? year : Placeholder.Year;

    private int MonthForDay() =>
        TrySegmentInt(Month, out var month) && month >= 1 && month <= 12 ? month : Placeholder.Month;

    private bool ShouldAdvance(int kind)
    {
        var text = texts[kind].Peek();
        if (text.Length >= MaxLength(kind)) return true;
        return TryParseDigits(text, out var value) && value * 10 > SegmentMax(kind);
    }

    private int Distribute(int startKind, string digits)
    {
        var position = IndexOfKind(startKind);
        if (position < 0) position = startKind;
        var filled = startKind;
        var at = 0;
        while (at < digits.Length && position >= 0 && position < 3)
        {
            var kind = KindAtPosition(position);
            var take = Math.Min(MaxLength(kind), digits.Length - at);
            texts[kind].Value = digits.Substring(at, take);
            filled = kind;
            at += take;
            position++;
        }

        return filled;
    }

    private int KindAtPosition(int position) =>
        position < entries.Count ? entries[position].Kind : position;

    private int IndexOfKind(int kind)
    {
        for (var i = 0; i < entries.Count; i++)
        {
            if (entries[i].Kind == kind) return i;
        }

        return -1;
    }

    private void FocusAt(int index)
    {
        if (index < 0 || index >= entries.Count) return;
        var element = entries[index].Element;
        element.Focus();
        element.Select();
    }

    /// <summary>Re-runs the segment value bindings without editing (after a blocked attempt).</summary>
    public void BumpSync() => sync.Value = sync.Peek() + 1;

    /// <summary>Keeps only the ASCII digits of <paramref name="text"/> (the segment filter, no culture tables).</summary>
    /// <param name="text">The raw input text.</param>
    public static string FilterDigits(string text)
    {
        var buffer = new List<char>(text.Length);
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (c >= '0' && c <= '9') buffer.Add(c);
        }

        return new string(buffer.ToArray());
    }

    /// <summary>Parses a digit string (ASCII digits only, as <see cref="FilterDigits"/> leaves) to an int.</summary>
    /// <param name="text">The digit text, or <see langword="null"/>.</param>
    /// <param name="value">The parsed value, or 0.</param>
    public static bool TryParseDigits(string? text, out int value)
    {
        value = 0;
        if (string.IsNullOrEmpty(text)) return false;
        for (var i = 0; i < text!.Length; i++)
        {
            var c = text[i];
            if (c < '0' || c > '9') return false;
            value = value * 10 + (c - '0');
        }

        return true;
    }

    /// <summary>Pads a year to four digits with leading zeros (ASCII loop).</summary>
    /// <param name="year">The year value (<c>1..9999</c>).</param>
    public static string PadYear(int year)
    {
        var text = TextFieldState.FormatInt(year);
        while (text.Length < 4) text = "0" + text;
        return text;
    }

    private static bool NullableEquals(DateValue? left, DateValue? right)
    {
        if (!left.HasValue || !right.HasValue) return left.HasValue == right.HasValue;
        return left.Value == right.Value;
    }
}

/// <summary>
/// The <c>data-*</c> state every date-field part publishes: the form-control dataset
/// (<c>data-disabled</c>, <c>data-invalid</c>, <c>data-required</c>) plus <c>data-readonly</c>,
/// present as an empty attribute while the flag is set, absent while it is not. Placed before
/// the caller's splat, so a caller attribute of the same name wins.
/// </summary>
internal static class DateFieldData
{
    /// <summary>The part's state attributes for <paramref name="state"/> (reactive).</summary>
    /// <param name="state">The shared date-field state.</param>
    public static Content Dataset(DateFieldState state) =>
        Spread(
            FormControlData.Dataset(state.Form),
            Attr("data-readonly", () => state.ReadOnly.Value ? "" : null));

    /// <summary>
    /// The attributes a date-field label/description/error part forwards to the shared
    /// form-control part it renders: its own <c>data-slot</c> marker and <c>data-readonly</c>
    /// first (the inner part's splat applies them after its own, so the slot wins over
    /// <c>form-control-*</c>), then the caller's attributes (which in turn win).
    /// </summary>
    /// <param name="state">The shared date-field state.</param>
    /// <param name="slot">The part's slot name, for example <c>"date-field-label"</c>.</param>
    /// <param name="caller">The part's own caller attributes.</param>
    public static Content[] LabelAttributes(DateFieldState state, string slot, Content[]? caller = null)
    {
        var attributes = new Content[2 + (caller?.Length ?? 0)];
        attributes[0] = Part.Slot(slot);
        attributes[1] = Attr("data-readonly", () => state.ReadOnly.Value ? "" : null);
        if (caller is not null) Array.Copy(caller, 0, attributes, 2, caller.Length);
        return attributes;
    }
}

/// <summary>
/// A segmented date input (modeled on Kobalte's <c>DateField.Root</c>): a
/// <c>&lt;div role="group"&gt;</c> that provides the state its parts share (a
/// <see cref="FormControlState"/> with input id, flags and description/error registration,
/// plus the ownable date value) and renders <see cref="DateFieldLabel"/>,
/// <see cref="DateFieldInput"/>
/// (the segments), <see cref="DateFieldDescription"/> and <see cref="DateFieldError"/> around
/// it. While <see cref="Name"/> is set the root also renders the hidden form input itself
/// (<c>data-slot="date-field-hidden-input"</c>) carrying the ISO date.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="Id"/> is the <em>first segment input's</em> id (the month segment, first in the
/// default order), not the wrapper's (as in <see cref="FormControl"/>): the label's <c>for</c>
/// and the derived <c>&lt;id&gt;-label</c> / <c>&lt;id&gt;-description</c> / <c>&lt;id&gt;-error</c>
/// ids hang off it, and the other segment ids are <c>&lt;id&gt;-2</c> (day) and
/// <c>&lt;id&gt;-3</c> (year). When <see cref="Id"/> is null the root generates one with
/// <c>UseId("date-field")</c>.
/// </para>
/// <para>
/// Every segment is a native <c>&lt;input role="spinbutton"&gt;</c> (<c>inputmode="numeric"</c>,
/// <c>maxlength</c> 2/2/4, an English <c>aria-label</c> (the segment's
/// <c>Month</c>/<c>Day</c>/<c>Year</c>) plus a reactive <c>aria-labelledby</c> composing the
/// field label with a visually hidden segment-name span, and
/// <c>aria-valuemin</c>/<c>aria-valuemax</c>/<c>aria-valuenow</c>). Typing fills the segment
/// and advances focus when it cannot take another digit; ArrowLeft/ArrowRight move between
/// segments; ArrowUp/ArrowDown increment/decrement (cycling, the year clamping, the day
/// clamped to its month), PageUp/PageDown step by the segment's page step, Home/End set the
/// segment minimum/maximum; Backspace removes a digit, clears, or retreats; Delete clears. One
/// segment is the tab stop (roving tabindex). The value composes only when every segment is
/// valid and inside [<see cref="MinValue"/>, <see cref="MaxValue"/>]; an incomplete/invalid
/// edit commits <see langword="null"/> and publishes <c>data-invalid</c>/<c>aria-invalid</c>
/// on the root (a pristine empty field is not invalid). Every part publishes
/// <c>data-disabled</c>, <c>data-required</c>, <c>data-invalid</c> and <c>data-readonly</c>.
/// </para>
/// <para>
/// Deviations from Kobalte: no <c>as</c> polymorphism (library-wide v1 decision): the root is
/// always a <c>&lt;div&gt;</c> and each segment always an <c>&lt;input&gt;</c> (Kobalte renders
/// content-editable divs driven by <c>beforeinput</c>). There is no ICU/locale: the segment
/// order is fixed month/day/year (Kobalte's default en-US order), the labels are English, and
/// the segments always number three (no <c>granularity</c>/<c>maxGranularity</c>/
/// <c>hourCycle</c> options here). <see cref="PlaceholderValue"/> is this library's name for
/// Kobalte's <c>placeholderValue</c> (the date an untouched segment materializes on
/// ArrowUp/ArrowDown; today by default). There is no <c>validationState</c> enum or
/// <c>Form</c> error distribution yet (<see cref="Invalid"/> is a <see cref="Prop{T}"/> bool,
/// so no <c>data-valid</c> is published; see <see cref="FormControlState"/>), the error part is
/// named <see cref="DateFieldError"/> (Kobalte's <c>ErrorMessage</c>), the value callback
/// follows the library convention (<see cref="OnValueChange"/>, not Kobalte's
/// <c>onChange</c>), the hidden input is rendered by the root when <see cref="Name"/> is set
/// rather than being a separate part (as <see cref="NumberField"/> does), and a form reset
/// does not restore <see cref="DefaultValue"/>. A part used outside a <see cref="DateField"/>
/// (or a <see cref="DatePicker"/>, which provides the same state) throws the context error
/// (<c>No value provided for context 'NetWasm.UI.BareComponents.DateField'</c>).
/// </para>
/// </remarks>
public sealed class DateField : Component
{
    /// <summary>
    /// The first segment input's id. Null (the default) generates one with
    /// <c>UseId("date-field")</c>; the label, description and error ids derive from it as
    /// <c>&lt;id&gt;-label</c>, <c>&lt;id&gt;-description</c> and <c>&lt;id&gt;-error</c>, and the
    /// day/year segment ids are <c>&lt;id&gt;-2</c> and <c>&lt;id&gt;-3</c>.
    /// </summary>
    public string? Id { get; set; }

    /// <summary>The controlled date value. When given, the caller owns the signal and writes it back (typically from <see cref="OnValueChange"/>); the component never writes it.</summary>
    public Signal<DateValue?>? Value { get; set; }

    /// <summary>The initial date when uncontrolled (<see cref="Value"/> is null). Defaults to none.</summary>
    public DateValue? DefaultValue { get; set; }

    /// <summary>Called with the composed date on user edits only; never when the caller writes <see cref="Value"/>. An incomplete/invalid edit reports <see langword="null"/>.</summary>
    /// <remarks>
    /// Deviation from Kobalte's naming: Kobalte calls this <c>onChange</c>; this library's
    /// convention is <c>OnValueChange</c> (see <c>AGENTS.md</c>).
    /// </remarks>
    public Action<DateValue?>? OnValueChange { get; set; }

    /// <summary>The minimum committable date (inclusive). A composed date before it is invalid and commits null. Read once at build time.</summary>
    public DateValue? MinValue { get; set; }

    /// <summary>The maximum committable date (inclusive). A composed date after it is invalid and commits null. Read once at build time.</summary>
    public DateValue? MaxValue { get; set; }

    /// <summary>The date an untouched segment materializes on ArrowUp/ArrowDown (Kobalte's <c>placeholderValue</c>). Null uses today, captured at build time.</summary>
    public DateValue? PlaceholderValue { get; set; }

    /// <summary>Whether the field is disabled. Publishes <c>data-disabled</c> on the root and every part and disables every segment input; user edits are then ignored.</summary>
    public Prop<bool> Disabled { get; set; } = false;

    /// <summary>Whether the field is required. Publishes <c>data-required</c> on the root and every part and marks every segment input required.</summary>
    public Prop<bool> Required { get; set; } = false;

    /// <summary>Whether the field is read-only. Publishes <c>data-readonly</c> on the root and every part, marks the segment inputs read-only, and blocks edits (focus moves still work).</summary>
    public Prop<bool> ReadOnly { get; set; } = false;

    /// <summary>Whether the field is invalid. Publishes <c>data-invalid</c> on the root and every part and <c>aria-invalid</c> on the segments; OR-ed with the segment-invalid state (an incomplete/invalid composition after a user edit, or a complete date outside the bounds).</summary>
    public Prop<bool> Invalid { get; set; } = false;

    /// <summary>
    /// The hidden form input's <c>name</c>, used when submitting an HTML form (its value is the
    /// committed date in ISO form, empty while there is none). When set, the root renders the
    /// hidden input (<c>data-slot="date-field-hidden-input"</c>); when null it renders none.
    /// </summary>
    /// <remarks>
    /// Deviation from Kobalte, where <c>name</c> goes on the separate <c>HiddenInput</c> part:
    /// here the root renders it automatically (as <see cref="NumberField"/> does), so form
    /// submission needs no extra part.
    /// </remarks>
    public string? Name { get; set; }

    /// <summary>The field's parts: label, input, description and error, in any order.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var explicitId = Id;
        var inputId = string.IsNullOrEmpty(explicitId) ? UseId("date-field") : explicitId!;
        var effectiveInvalid = new Signal<bool>(false);
        var form = new FormControlState(inputId, Required, Disabled, new Prop<bool>(() => effectiveInvalid.Value));
        var state = new DateFieldState(
            form,
            effectiveInvalid,
            Invalid,
            new Controllable<DateValue?>(Value, DefaultValue),
            OnValueChange,
            ReadOnly,
            MinValue,
            MaxValue,
            Name,
            PlaceholderValue ?? DateValue.Today);
        Provide(FormControlState.Context, form);
        Provide(DateFieldState.Context, state);
        _ = new Effect(() => state.SyncExternalValue());
        _ = new Effect(() => state.SyncInvalid());

        Content hidden = string.IsNullOrEmpty(Name)
            ? Spread()
            : Input(
                Attr("type", "hidden"),
                Part.Slot("date-field-hidden-input"),
                Attr("name", () => state.Name),
                Attr("aria-hidden", "true"),
                Value(() =>
                {
                    var current = DateFieldState.ValidOrNull(state.ValueState.Value);
                    return current.HasValue ? current.Value.ToString() : "";
                }),
                DateFieldData.Dataset(state));

        return Div(
            Part.Slot("date-field"),
            Attr("role", "group"),
            DateFieldData.Dataset(state),
            Attr("aria-invalid", () => effectiveInvalid.Value ? "true" : null),
            Splat(Attributes),
            ChildContent is null ? Spread() : ChildContent,
            hidden);
    }
}

/// <summary>
/// The label that names the field: the shared <see cref="FormControlLabel"/> (native
/// <c>&lt;label&gt;</c>, <c>for</c> at the first segment input, own id <c>&lt;id&gt;-label</c>,
/// required indicator) re-marked as <c>data-slot="date-field-label"</c> and carrying the
/// date-field dataset (including <c>data-readonly</c>). Must be used inside a
/// <see cref="DateField"/> (using it outside throws the context error).
/// </summary>
public sealed class DateFieldLabel : Component
{
    /// <summary>The label's text/content.</summary>
    public Slot? ChildContent { get; set; }

    /// <summary>
    /// Optional content for the required indicator (for example <c>*</c>), forwarded to
    /// <see cref="FormControlLabel.RequiredIndicator"/>.
    /// </summary>
    public Slot? RequiredIndicator { get; set; }

    protected override Node Build()
    {
        var state = Use(DateFieldState.Context);
        return new FormControlLabel
        {
            ChildContent = ChildContent,
            RequiredIndicator = RequiredIndicator,
            Attributes = DateFieldData.LabelAttributes(state, "date-field-label", Attributes),
        }.Render();
    }
}

/// <summary>
/// The description that gives the user more information on the field: the shared
/// <see cref="FormControlDescription"/> (id <c>&lt;id&gt;-description</c>) re-marked as
/// <c>data-slot="date-field-description"</c>. While rendered it registers itself, so the
/// segments' <c>aria-describedby</c> references it. Must be used inside a
/// <see cref="DateField"/> (using it outside throws the context error).
/// </summary>
public sealed class DateFieldDescription : Component
{
    /// <summary>The description's text/content.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var state = Use(DateFieldState.Context);
        return new FormControlDescription
        {
            ChildContent = ChildContent,
            Attributes = DateFieldData.LabelAttributes(state, "date-field-description", Attributes),
        }.Render();
    }
}

/// <summary>
/// The error message that tells the user how to fix the field: the shared
/// <see cref="FormControlError"/> (id <c>&lt;id&gt;-error</c>, <c>role="alert"</c>) re-marked as
/// <c>data-slot="date-field-error"</c>. While rendered it registers itself, so the segments'
/// <c>aria-describedby</c> references it; the caller controls its presence (typically while the
/// field is invalid: the root's <c>data-invalid</c> publishes whether the invalid state came
/// from the <see cref="DateField.Invalid"/> prop or from the segments). Must be used inside a
/// <see cref="DateField"/> (using it outside throws the context error).
/// </summary>
/// <remarks>
/// Deviation from Kobalte's naming: Kobalte calls this part <c>ErrorMessage</c>; this library
/// uses <see cref="DateFieldError"/> to match <see cref="FormControlError"/>.
/// </remarks>
public sealed class DateFieldError : Component
{
    /// <summary>The error message's text/content.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var state = Use(DateFieldState.Context);
        return new FormControlError
        {
            ChildContent = ChildContent,
            Attributes = DateFieldData.LabelAttributes(state, "date-field-error", Attributes),
        }.Render();
    }
}

/// <summary>
/// The segmented input of a <see cref="DateField"/> (Kobalte's <c>DateField.Input</c>): a
/// <c>&lt;div role="presentation"&gt;</c> carrying the caller's attributes. Without content it
/// renders the default segments itself: month, day, year (Kobalte's default order) separated
/// by <c>/</c> literals. With <see cref="ChildContent"/> the caller places
/// <see cref="DateFieldSegment"/>s (and any separators) itself, in any order; focus moves
/// follow that render order. Must be used inside a <see cref="DateField"/> (using it outside
/// throws the context error).
/// </summary>
/// <remarks>
/// Deviation from Kobalte: its <c>Input</c> is a render-prop that calls the caller's function
/// per segment; here the uncontented part renders the segments (the <see cref="OtpFieldInput"/>
/// pattern), and custom order/content is plain composition instead.
/// </remarks>
public sealed class DateFieldInput : Component
{
    /// <summary>The custom segment/separator content. Null renders the default month/day/year segments.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var state = Use(DateFieldState.Context);
        var custom = ChildContent;
        if (custom is not null)
        {
            return Div(
                Part.Slot("date-field-input"),
                Attr("role", "presentation"),
                DateFieldData.Dataset(state),
                Splat(Attributes),
                custom);
        }

        return Div(
            Part.Slot("date-field-input"),
            Attr("role", "presentation"),
            DateFieldData.Dataset(state),
            Splat(Attributes),
            new DateFieldSegment { Segment = "month" }.Render(),
            Span(Attr("aria-hidden", "true"), Text("/")),
            new DateFieldSegment { Segment = "day" }.Render(),
            Span(Attr("aria-hidden", "true"), Text("/")),
            new DateFieldSegment { Segment = "year" }.Render());
    }
}

/// <summary>
/// One segment input of a <see cref="DateField"/> (Kobalte's <c>DateField.Segment</c>): a
/// bare wrapper <c>&lt;span&gt;</c> holding a visually hidden name span
/// (<c>&lt;segment-id&gt;-name</c>, carrying the English segment name, <c>Month</c>/<c>Day</c>/
/// <c>Year</c>) and the native <c>&lt;input type="text" inputmode="numeric" role="spinbutton"&gt;</c>
/// for the part named by <see cref="Segment"/> (<c>"month"</c>, <c>"day"</c> or <c>"year"</c>),
/// publishing <c>data-slot="date-field-segment"</c>, <c>data-type</c>/<c>data-segment</c> (the kind
/// name), <c>data-placeholder</c> while empty, its <c>maxlength</c> (2/2/4), an English
/// <c>aria-label</c> plus a reactive <c>aria-labelledby</c> composing the field label's id
/// (while a label part is rendered) with the hidden name span's id, so the visible field
/// label stays in the segment's accessible name, <c>aria-valuemin</c>/<c>aria-valuemax</c>/
/// <c>aria-valuenow</c>, the roving <c>tabindex</c> and the field's
/// disabled/required/read-only/invalid ARIA. A caller <c>aria-label</c>/<c>aria-labelledby</c>
/// attribute splatted on the segment wins over the generated naming. Typing,
/// arrows, Home/End, PageUp/PageDown and Backspace/Delete behave as documented on
/// <see cref="DateField"/>. Must be used inside a <see cref="DateField"/> (using it outside
/// throws the context error).
/// </summary>
/// <remarks>
/// Deviation from Kobalte: its segment is a content-editable div taking a render-prop segment
/// object; here each segment is a real input named by a plain <see cref="Segment"/> string
/// (the library's orientation-string pattern), and <use cref="DateFieldInput"/> renders the
/// three default ones when given no content. The <c>aria-describedby</c> follows Kobalte's
/// rule (first segment, plus every segment while invalid). Because a component builds exactly
/// one root node and an <c>&lt;input&gt;</c> cannot contain the hidden name span, the segment
/// sits in a bare wrapper <c>&lt;span&gt;</c> (no slot or attributes of its own; the caller's
/// attributes still land on the input).
/// </remarks>
public sealed class DateFieldSegment : Component
{
    /// <summary>Which part this segment edits: <c>"month"</c>, <c>"day"</c> or <c>"year"</c> (any casing). Defaults to <c>"month"</c>. An unknown value throws while building.</summary>
    public string Segment { get; set; } = "month";

    protected override Node Build()
    {
        var state = Use(DateFieldState.Context);
        var form = state.Form;
        var kind = DateFieldState.ParseKind(Segment);
        var nameId = state.SegmentId(kind) + "-name";
        var element = Input(
            Id(state.SegmentId(kind)),
            Attr("type", "text"),
            Attr("inputmode", () => form.Disabled.Value ? null : "numeric"),
            Attr("autocomplete", "off"),
            Attr("autocorrect", "off"),
            Attr("spellcheck", "false"),
            Attr("role", "spinbutton"),
            Part.Slot("date-field-segment"),
            Attr("data-type", DateFieldState.KindName(kind)),
            Attr("data-segment", DateFieldState.KindName(kind)),
            Attr("data-placeholder", () => state.IsPlaceholder(kind) ? "" : null),
            Attr("maxlength", TextFieldState.FormatInt(DateFieldState.MaxLength(kind))),
            Attr("placeholder", DateFieldState.KindPlaceholder(kind)),
            Attr("aria-label", DateFieldState.KindLabel(kind)),
            Attr("aria-labelledby", () => form.SegmentLabelledBy(nameId)),
            Value(() => state.SegmentText(kind)),
            Attr("tabindex", () => state.IsTabStop(kind) ? "0" : "-1"),
            Attr("disabled", () => form.Disabled.Value ? "" : null),
            Attr("required", () => form.Required.Value ? "" : null),
            Attr("readonly", () => state.ReadOnly.Value ? "" : null),
            Attr("aria-valuemin", TextFieldState.FormatInt(state.SegmentMin(kind))),
            Attr("aria-valuemax", () => TextFieldState.FormatInt(state.SegmentMax(kind))),
            Attr("aria-valuenow", () => state.SegmentValueNow(kind)),
            Attr("aria-invalid", () => form.AriaInvalid()),
            Attr("aria-required", () => form.AriaRequired()),
            Attr("aria-disabled", () => form.Disabled.Value ? "true" : null),
            Attr("aria-readonly", () => state.ReadOnly.Value ? "true" : null),
            Attr("aria-describedby", () => state.DescribedByFor(kind)),
            DateFieldData.Dataset(state),
            Splat(Attributes),
            OnInput(e => state.HandleInput(kind, e.Value)),
            OnKeyDown(e => state.HandleKey(kind, e)));
        state.Register(kind, element);
        OnCleanup(() => state.Unregister(kind, element));
        return Span(
            Span(
                Id(nameId),
                Style(SwitchState.VisuallyHiddenStyle),
                Text(DateFieldState.KindLabel(kind))),
            element);
    }
}
