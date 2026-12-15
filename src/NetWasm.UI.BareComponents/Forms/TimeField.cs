using System;
using System.Collections.Generic;
using NetWasm.UI;
using NetWasm.UI.BareComponents.Internal;
using NetWasm.UI.BareComponents.Date;
using NetWasm.UI.Reactive;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents.Forms;

/// <summary>
/// What the parts of a <see cref="TimeField"/> share: the <see cref="FormControlState"/> every
/// field part hangs off, the ownable time value (see <see cref="Internal.Controllable{T}"/>),
/// the read-only flag, the min/max bounds, the 12/24-hour mode, the per-segment editable
/// text (plus the AM/PM period state), and the registry of rendered segment inputs (so an
/// edit can move focus between them). Internal: callers talk to the parts only, and a part
/// used outside its root throws when it reads this context.
/// </summary>
/// <remarks>
/// Modeled on Kobalte's <c>time-field-context</c> merged with its form-control context. The
/// committed <see cref="TimeValue"/> is composed only when hour, minute and second parse to
/// in-range parts (and, on a 12-hour clock, the AM/PM segment has been set) and the result
/// lies inside [<see cref="MinValue"/>, <see cref="MaxValue"/>]; an incomplete or invalid
/// edit commits <see langword="null"/> and marks the field invalid (see
/// <see cref="SegmentInvalid"/>). Segment texts are kept separately from the value signal so
/// a partly typed time stays on screen while the value stays null, as in Kobalte; an
/// external write to the signal re-seeds the texts. On a 12-hour clock the hour segment
/// holds the 1..12 display hour and the period segment the AM/PM choice, composed through
/// <see cref="TimeValue.From12Hour(int, int, int, bool)"/>.
/// </remarks>
internal sealed class TimeFieldState
{
    /// <summary>The context the root provides and its parts read.</summary>
    public static readonly Context<TimeFieldState> Context = new("NetWasm.UI.BareComponents.TimeField");

    /// <summary>The hour segment kind (canonical index 0).</summary>
    public const int Hour = 0;

    /// <summary>The minute segment kind (canonical index 1).</summary>
    public const int Minute = 1;

    /// <summary>The second segment kind (canonical index 2).</summary>
    public const int Second = 2;

    /// <summary>The AM/PM segment kind (canonical index 3, present only on a 12-hour clock).</summary>
    public const int Period = 3;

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
    private readonly Signal<bool> isPm = new(false);
    private readonly Signal<bool> periodTouched = new(false);
    private readonly Signal<bool> touched = new(false);
    private readonly Signal<int> sync = new(0);
    private readonly Signal<int> registrations = new(0);
    private readonly List<SegmentEntry> entries = new();
    private readonly Signal<bool> effectiveInvalid;
    private readonly Prop<bool> invalidProp;
    private TimeValue? lastCommitted;

    /// <summary>
    /// Creates the shared state for one time field.
    /// </summary>
    /// <param name="form">The shared form-control wiring (input id and the required/disabled flags; its invalid flag is the effective one).</param>
    /// <param name="effectiveInvalid">The signal backing the form's invalid flag, kept in sync by <see cref="SyncInvalid"/>.</param>
    /// <param name="invalidProp">The caller's invalid prop, OR-ed into the effective invalid state.</param>
    /// <param name="value">The ownable time value.</param>
    /// <param name="onValueChange">Called with the composed time (or null) on user edits only, or <see langword="null"/>.</param>
    /// <param name="readOnly">Whether the field is read-only (reactive).</param>
    /// <param name="hour12">Whether the field uses a 12-hour clock with an AM/PM segment.</param>
    /// <param name="minValue">The minimum committable time, or <see langword="null"/>.</param>
    /// <param name="maxValue">The maximum committable time, or <see langword="null"/>.</param>
    /// <param name="name">The hidden input's <c>name</c> for form submission, as given to the root.</param>
    /// <param name="placeholder">The time an untouched segment materializes on ArrowUp/ArrowDown (midnight by default).</param>
    public TimeFieldState(
        FormControlState form,
        Signal<bool> effectiveInvalid,
        Prop<bool> invalidProp,
        Controllable<TimeValue?> value,
        Action<TimeValue?>? onValueChange,
        Prop<bool> readOnly,
        bool hour12,
        TimeValue? minValue,
        TimeValue? maxValue,
        string? name,
        TimeValue placeholder)
    {
        Form = form;
        this.effectiveInvalid = effectiveInvalid;
        this.invalidProp = invalidProp;
        ValueState = value;
        OnValueChange = onValueChange;
        ReadOnly = readOnly;
        Hour12 = hour12;
        MinValue = minValue;
        MaxValue = maxValue;
        Name = name;
        Placeholder = placeholder;
        lastCommitted = value.Signal.Peek();
        Reseed(lastCommitted);
    }

    /// <summary>The shared form-control wiring: input id, flags and description/error registrations.</summary>
    public FormControlState Form { get; }

    /// <summary>The ownable time value (controlled signal or one seeded from the default); null is no complete time.</summary>
    public Controllable<TimeValue?> ValueState { get; }

    /// <summary>The value-change callback, fired only for user edits.</summary>
    public Action<TimeValue?>? OnValueChange { get; }

    /// <summary>Whether the field is read-only. Read inside reactive lambdas to follow the root's prop.</summary>
    public Prop<bool> ReadOnly { get; }

    /// <summary>Whether the field uses a 12-hour clock (an AM/PM segment is rendered).</summary>
    public bool Hour12 { get; }

    /// <summary>The minimum committable time, or <see langword="null"/> (unbounded).</summary>
    public TimeValue? MinValue { get; }

    /// <summary>The maximum committable time, or <see langword="null"/> (unbounded).</summary>
    public TimeValue? MaxValue { get; }

    /// <summary>The hidden input's <c>name</c> for form submission, as given to the root.</summary>
    public string? Name { get; }

    /// <summary>The placeholder time untouched segments materialize from (ArrowUp/ArrowDown on an empty segment).</summary>
    public TimeValue Placeholder { get; }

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
    /// they never re-seed (a partly typed time keeps its other segments, as in Kobalte).
    /// </summary>
    public void SyncExternalValue()
    {
        var current = ValueState.Value;
        if (NullableEquals(current, lastCommitted)) return;
        lastCommitted = current;
        Reseed(current);
    }

    /// <summary>
    /// Whether the segments currently make the field invalid (tracked): a complete time
    /// outside [<see cref="MinValue"/>, <see cref="MaxValue"/>], or, once the user has
    /// touched a segment, an incomplete/invalid composition (on a 12-hour clock that
    /// includes an unset AM/PM segment). A pristine empty field is not invalid.
    /// </summary>
    public bool SegmentInvalid()
    {
        if (TryComposeCandidate(out var candidate)) return IsOutOfRange(candidate);
        return touched.Value;
    }

    /// <summary>Parses a <see cref="TimeFieldSegment.Segment"/> prop value to a kind, throwing for anything but hour/minute/second/dayPeriod.</summary>
    /// <param name="segment">The prop value (<c>"hour"</c>, <c>"minute"</c>, <c>"second"</c> or <c>"dayPeriod"</c>, any casing).</param>
    public static int ParseKind(string? segment)
    {
        if (IsSegment(segment, "hour")) return Hour;
        if (IsSegment(segment, "minute")) return Minute;
        if (IsSegment(segment, "second")) return Second;
        if (IsSegment(segment, "dayPeriod") || IsSegment(segment, "am/pm") || IsSegment(segment, "ampm")) return Period;
        throw new InvalidOperationException(
            "[NetWasm.UI.BareComponents]: `TimeFieldSegment.Segment` must be \"hour\", \"minute\", \"second\" or \"dayPeriod\", got \"" + (segment ?? "") + "\".");
    }

    private static bool IsSegment(string? segment, string name) =>
        DateFieldState.AsciiEqualsIgnoreCase(segment, name);

    /// <summary>The segment's Kobalte <c>data-type</c> name (<c>"hour"</c>, <c>"minute"</c>, <c>"second"</c>, <c>"dayPeriod"</c>).</summary>
    /// <param name="kind">One of the kind constants.</param>
    public static string KindName(int kind) =>
        kind == Hour ? "hour" : kind == Minute ? "minute" : kind == Second ? "second" : "dayPeriod";

    /// <summary>The segment's accessible name (<c>"Hour"</c>, <c>"Minute"</c>, <c>"Second"</c>, <c>"AM/PM"</c>; English until an <c>I18nProvider</c> exists).</summary>
    /// <param name="kind">One of the kind constants.</param>
    public static string KindLabel(int kind) =>
        kind == Hour ? "Hour" : kind == Minute ? "Minute" : kind == Second ? "Second" : "AM/PM";

    /// <summary>The segment's placeholder text (<c>hh</c>, <c>mm</c>, <c>ss</c>, <c>AM/PM</c>).</summary>
    /// <param name="kind">One of the kind constants.</param>
    public static string KindPlaceholder(int kind) =>
        kind == Hour ? "hh" : kind == Minute ? "mm" : kind == Second ? "ss" : "AM/PM";

    /// <summary>Every time segment takes at most two characters.</summary>
    /// <param name="kind">One of the kind constants.</param>
    public static int MaxLength(int kind) => 2;

    /// <summary>The segment input's id: the first segment (hour) takes the field's input id, the rest take <c>&lt;id&gt;-2</c>, <c>&lt;id&gt;-3</c>, <c>&lt;id&gt;-4</c>.</summary>
    /// <param name="kind">One of the kind constants.</param>
    public string SegmentId(int kind) =>
        kind == Hour ? Form.InputId : Form.InputId + "-" + TextFieldState.FormatInt(kind + 1);

    /// <summary>
    /// The text segment <paramref name="kind"/> shows (tracked): its editable text (for the
    /// period segment, <c>AM</c>/<c>PM</c> once set, empty while a placeholder) plus the sync
    /// counter, so the binding also re-runs after a blocked attempt. Read inside the input's
    /// value binding.
    /// </summary>
    /// <param name="kind">One of the kind constants.</param>
    public string SegmentText(int kind)
    {
        _ = sync.Value;
        if (kind == Period) return periodTouched.Value ? (isPm.Value ? "PM" : "AM") : "";
        return texts[kind].Value;
    }

    /// <summary>Whether segment <paramref name="kind"/> is a placeholder (empty text, or an unset period; tracked).</summary>
    /// <param name="kind">One of the kind constants.</param>
    public bool IsPlaceholder(int kind) =>
        kind == Period ? !periodTouched.Value : texts[kind].Value.Length == 0;

    /// <summary>The segment's inclusive minimum for ARIA (<c>aria-valuemin</c>): 1 for a 12-hour hour, 0 elsewhere.</summary>
    /// <param name="kind">One of the kind constants.</param>
    public int SegmentMin(int kind) => kind == Hour && Hour12 ? 1 : 0;

    /// <summary>The segment's inclusive maximum for ARIA and cycling (<c>aria-valuemax</c>): 23 or 12 for the hour, 59 for minute/second, 12 for the period.</summary>
    /// <param name="kind">One of the kind constants.</param>
    public int SegmentMax(int kind)
    {
        switch (kind)
        {
            case Hour: return Hour12 ? 12 : 23;
            case Period: return 12;
            default: return 59;
        }
    }

    /// <summary>The segment's current numeric value for <c>aria-valuenow</c> (tracked), or <see langword="null"/> while the text is empty or out of range. The period reports 0 (AM) / 12 (PM) once set.</summary>
    /// <param name="kind">One of the kind constants.</param>
    public string? SegmentValueNow(int kind)
    {
        if (kind == Period) return periodTouched.Value ? (isPm.Value ? "12" : "0") : null;
        if (!TrySegmentInt(kind, out var value)) return null;
        if (value < SegmentMin(kind) || value > SegmentMax(kind)) return null;
        return TextFieldState.FormatInt(value);
    }

    /// <summary>Records a rendered segment input. Called by <see cref="TimeFieldSegment"/> while it builds; paired with <see cref="Unregister"/> on cleanup.</summary>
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
    /// field is invalid.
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
    /// the segment (only ASCII digits for a numeric segment: a text with no digits is
    /// ignored, an empty text clears it; a longer paste distributes across the following
    /// numeric segments). The period segment takes the first letter (<c>a</c> for AM,
    /// <c>p</c> for PM, any case). The composition then commits and focus advances when the
    /// segment cannot take another digit (full, or one more digit would pass its maximum).
    /// Ignored while disabled or read-only (the sync bump re-displays the stored text).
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

        if (kind == Period)
        {
            HandlePeriodInput(text);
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
        var filled = kind;
        if (overflow)
        {
            filled = Distribute(kind, digits);
        }
        else
        {
            texts[kind].Value = digits;
        }

        CommitAttempt();
        if (overflow)
        {
            FocusNext(filled);
        }
        else if (ShouldAdvance(kind))
        {
            FocusNext(kind);
        }
    }

    private void HandlePeriodInput(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            touched.Value = true;
            periodTouched.Value = false;
            CommitAttempt();
            return;
        }

        var letter = '\0';
        for (var i = 0; i < text!.Length; i++)
        {
            var c = text[i];
            if ((c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z'))
            {
                letter = c;
                break;
            }
        }

        bool? pm = null;
        if (letter == 'a' || letter == 'A') pm = false;
        else if (letter == 'p' || letter == 'P') pm = true;
        if (pm is null)
        {
            BumpSync();
            return;
        }

        touched.Value = true;
        periodTouched.Value = true;
        isPm.Value = pm.Value;
        CommitAttempt();
        FocusNext(Period);
    }

    /// <summary>
    /// The keydown path for segment <paramref name="kind"/>: ArrowLeft/ArrowRight move
    /// focus, ArrowUp/ArrowDown increment/decrement with wraparound (the hour within its
    /// clock's bounds, AM/PM toggling the period), PageUp/PageDown step by the segment's page
    /// step (Kobalte's <c>PAGE_STEP</c>: hour 2, minute/second 15; the period toggles),
    /// Home/End set the segment to its minimum/maximum (AM/PM for the period), Backspace
    /// removes the last digit, clears a one-digit segment, retreats on an empty segment, and
    /// on the period segment resets PM to AM or retreats; Delete clears the segment (the
    /// period's choice). Modified keys (Ctrl/Meta/Alt/Shift) are left to the browser.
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

    /// <summary>Kobalte's <c>PAGE_STEP</c> for PageUp/PageDown: hour 2, minute/second 15, period 1 (a toggle).</summary>
    /// <param name="kind">One of the kind constants.</param>
    public static int PageStep(int kind) =>
        kind == Hour ? 2 : kind == Period ? 1 : 15;

    /// <summary>Home/End: sets the segment to its minimum/maximum (Kobalte's spin-button <c>onDecrementToMin</c>/<c>onIncrementToMax</c>; AM/PM for the period segment). Ignored while disabled or read-only.</summary>
    /// <param name="kind">One of the kind constants.</param>
    /// <param name="toMax">Whether to set the maximum (<see langword="true"/>, End) or the minimum (<see langword="false"/>, Home).</param>
    private void SetToBound(int kind, bool toMax)
    {
        if (Form.Disabled.Value || ReadOnly.Value) return;
        touched.Value = true;
        if (kind == Period)
        {
            periodTouched.Value = true;
            isPm.Value = toMax;
            CommitAttempt();
            return;
        }

        var value = toMax ? SegmentMax(kind) : SegmentMin(kind);
        texts[kind].Value = FormatSegmentText(kind, value);
        CommitAttempt();
    }

    private void Adjust(int kind, int delta)
    {
        if (Form.Disabled.Value || ReadOnly.Value) return;
        touched.Value = true;
        if (kind == Period)
        {
            periodTouched.Value = true;
            isPm.Value = !isPm.Peek();
            CommitAttempt();
            return;
        }

        var min = SegmentMin(kind);
        var max = SegmentMax(kind);
        int next;
        if (TrySegmentInt(kind, out var current) && IsIntrinsicValid(kind, current))
        {
            var clamped = current < min ? min : current > max ? max : current;
            var range = max - min + 1;
            next = min + (((clamped - min + delta) % range) + range) % range;
        }
        else
        {
            next = PlaceholderSegmentValue(kind);
        }

        texts[kind].Value = FormatSegmentText(kind, next);
        CommitAttempt();
    }

    private void Backspace(int kind)
    {
        if (Form.Disabled.Value || ReadOnly.Value) return;
        if (kind == Period)
        {
            if (periodTouched.Peek() && isPm.Peek())
            {
                touched.Value = true;
                isPm.Value = false;
                CommitAttempt();
            }
            else
            {
                FocusPrevious(kind);
            }

            return;
        }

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
        if (kind == Period)
        {
            if (!periodTouched.Peek()) return;
            touched.Value = true;
            periodTouched.Value = false;
            CommitAttempt();
            return;
        }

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
            var peek = ValueState.Signal.Peek();
            if (!NullableEquals(peek, composed))
            {
                lastCommitted = peek;
                Reseed(peek);
            }
        }
    }

    private void Reseed(TimeValue? value)
    {
        if (value.HasValue)
        {
            var time = value.Value;
            texts[Hour].Value = TextFieldState.FormatInt(Hour12 ? time.Hour12 : time.Hour);
            texts[Minute].Value = Pad2(time.Minute);
            texts[Second].Value = Pad2(time.Second);
            isPm.Value = time.IsPm;
            periodTouched.Value = true;
        }
        else
        {
            texts[Hour].Value = "";
            texts[Minute].Value = "";
            texts[Second].Value = "";
            isPm.Value = Placeholder.IsPm;
            periodTouched.Value = false;
        }
    }

    private bool TryComposeCandidate(out TimeValue candidate)
    {
        candidate = default;
        if (!TrySegmentInt(Hour, out var hour) || !IsIntrinsicValid(Hour, hour)) return false;
        if (!TrySegmentInt(Minute, out var minute) || !IsIntrinsicValid(Minute, minute)) return false;
        if (!TrySegmentInt(Second, out var second) || !IsIntrinsicValid(Second, second)) return false;
        if (Hour12)
        {
            // .Value (not Peek) so the invalid sync subscribes to the period state too.
            if (!periodTouched.Value) return false;
            candidate = TimeValue.From12Hour(hour, minute, second, isPm.Value);
        }
        else
        {
            candidate = new TimeValue(hour, minute, second);
        }

        return true;
    }

    private TimeValue? TryComposeCommittable()
    {
        if (!TryComposeCandidate(out var candidate)) return null;
        return IsOutOfRange(candidate) ? (TimeValue?)null : candidate;
    }

    private bool IsOutOfRange(TimeValue candidate) =>
        (MinValue.HasValue && candidate < MinValue.Value) ||
        (MaxValue.HasValue && candidate > MaxValue.Value);

    private bool IsIntrinsicValid(int kind, int value)
    {
        switch (kind)
        {
            case Hour: return Hour12 ? value >= 1 && value <= 12 : value >= 0 && value <= 23;
            default: return value >= 0 && value <= 59;
        }
    }

    private int PlaceholderSegmentValue(int kind)
    {
        switch (kind)
        {
            case Hour: return Hour12 ? Placeholder.Hour12 : Placeholder.Hour;
            case Minute: return Placeholder.Minute;
            default: return Placeholder.Second;
        }
    }

    // Reads with .Value (not Peek) so reactive readers (the invalid sync) subscribe to
    // segment edits; in event handlers the same read is just a snapshot.
    private bool TrySegmentInt(int kind, out int value) => DateFieldState.TryParseDigits(texts[kind].Value, out value);

    private bool ShouldAdvance(int kind)
    {
        var text = texts[kind].Peek();
        if (text.Length >= MaxLength(kind)) return true;
        return DateFieldState.TryParseDigits(text, out var value) && value * 10 > SegmentMax(kind);
    }

    private int Distribute(int startKind, string digits)
    {
        var position = IndexOfKind(startKind);
        if (position < 0) position = startKind;
        var filled = startKind;
        var at = 0;
        while (at < digits.Length && position >= 0 && position < 4)
        {
            var kind = KindAtPosition(position);
            if (kind == Period) break;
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

    /// <summary>Pads a two-digit field (minute/second) with a leading zero where needed (ASCII loop, via <see cref="TextFieldState.FormatInt(int)"/>).</summary>
    /// <param name="value">The field value (<c>0..59</c>).</param>
    public static string Pad2(int value) =>
        value >= 0 && value < 10 ? "0" + TextFieldState.FormatInt(value) : TextFieldState.FormatInt(value);

    private string FormatSegmentText(int kind, int value) =>
        kind == Hour ? TextFieldState.FormatInt(value) : Pad2(value);

    /// <summary>Formats a time for the hidden form input: always <c>HH:mm:ss</c> (zero-padded, seconds included even at zero, unlike <see cref="TimeValue.ToString()"/>, which omits them).</summary>
    /// <param name="value">The time to format.</param>
    public static string FormatHms(TimeValue value) =>
        Pad2(value.Hour) + ":" + Pad2(value.Minute) + ":" + Pad2(value.Second);

    /// <summary>Re-runs the segment value bindings without editing (after a blocked attempt).</summary>
    public void BumpSync() => sync.Value = sync.Peek() + 1;

    /// <summary>Keeps only the ASCII digits of <paramref name="text"/> (the segment filter, no culture tables).</summary>
    /// <param name="text">The raw input text.</param>
    public static string FilterDigits(string text) => DateFieldState.FilterDigits(text);

    private static bool NullableEquals(TimeValue? left, TimeValue? right)
    {
        if (!left.HasValue || !right.HasValue) return left.HasValue == right.HasValue;
        return left.Value == right.Value;
    }
}

/// <summary>
/// The <c>data-*</c> state every time-field part publishes: the form-control dataset
/// (<c>data-disabled</c>, <c>data-invalid</c>, <c>data-required</c>) plus <c>data-readonly</c>,
/// present as an empty attribute while the flag is set, absent while it is not. Placed before
/// the caller's splat, so a caller attribute of the same name wins.
/// </summary>
internal static class TimeFieldData
{
    /// <summary>The part's state attributes for <paramref name="state"/> (reactive).</summary>
    /// <param name="state">The shared time-field state.</param>
    public static Content Dataset(TimeFieldState state) =>
        Spread(
            FormControlData.Dataset(state.Form),
            Attr("data-readonly", () => state.ReadOnly.Value ? "" : null));

    /// <summary>
    /// The attributes a time-field label/description/error part forwards to the shared
    /// form-control part it renders: its own <c>data-slot</c> marker and <c>data-readonly</c>
    /// first (the inner part's splat applies them after its own, so the slot wins over
    /// <c>form-control-*</c>), then the caller's attributes (which in turn win).
    /// </summary>
    /// <param name="state">The shared time-field state.</param>
    /// <param name="slot">The part's slot name, for example <c>"time-field-label"</c>.</param>
    /// <param name="caller">The part's own caller attributes.</param>
    public static Content[] LabelAttributes(TimeFieldState state, string slot, Content[]? caller = null)
    {
        var attributes = new Content[2 + (caller?.Length ?? 0)];
        attributes[0] = Part.Slot(slot);
        attributes[1] = Attr("data-readonly", () => state.ReadOnly.Value ? "" : null);
        if (caller is not null) Array.Copy(caller, 0, attributes, 2, caller.Length);
        return attributes;
    }
}

/// <summary>
/// A segmented time input (modeled on Kobalte's <c>TimeField.Root</c>): a
/// <c>&lt;div role="group"&gt;</c> that provides the state its parts share (a
/// <see cref="FormControlState"/> with input id, flags and description/error registration,
/// plus the ownable time value) and renders <see cref="TimeFieldLabel"/>,
/// <see cref="TimeFieldInput"/> (the segments), <see cref="TimeFieldDescription"/> and
/// <see cref="TimeFieldError"/> around it. While <see cref="Name"/> is set the root also
/// renders the hidden form input itself (<c>data-slot="time-field-hidden-input"</c>) carrying
/// the time as <c>HH:mm:ss</c>.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="Id"/> is the <em>first segment input's</em> id (the hour segment), not the
/// wrapper's (as in <see cref="FormControl"/>): the label's <c>for</c> and the derived
/// <c>&lt;id&gt;-label</c> / <c>&lt;id&gt;-description</c> / <c>&lt;id&gt;-error</c> ids hang off
/// it, and the other segment ids are <c>&lt;id&gt;-2</c> (minute), <c>&lt;id&gt;-3</c> (second)
/// and <c>&lt;id&gt;-4</c> (AM/PM). When <see cref="Id"/> is null the root generates one with
/// <c>UseId("time-field")</c>.
/// </para>
/// <para>
/// Every segment is a native <c>&lt;input role="spinbutton"&gt;</c> (<c>inputmode="numeric"</c>
/// except the period segment, <c>maxlength="2"</c>, an English <c>aria-label</c>
/// (the segment's <c>Hour</c>/<c>Minute</c>/<c>Second</c>/<c>AM/PM</c>) plus a reactive
/// <c>aria-labelledby</c> composing the field label with a visually hidden segment-name
/// span, and <c>aria-valuemin</c>/<c>aria-valuemax</c>/<c>aria-valuenow</c>). Typing fills the segment
/// and advances focus when it cannot take another digit; typing <c>a</c>/<c>p</c> on the
/// period segment sets AM/PM. ArrowLeft/ArrowRight move between segments;
/// ArrowUp/ArrowDown increment/decrement with wraparound (the period toggles AM/PM),
/// PageUp/PageDown step by the segment's page step, Home/End set the segment
/// minimum/maximum;
/// Backspace removes a digit, clears, or retreats (on the period it resets PM to AM, else
/// retreats); Delete clears. One segment is the tab stop (roving tabindex). The value
/// composes only when every segment is valid and inside
/// [<see cref="MinValue"/>, <see cref="MaxValue"/>]; on a 12-hour clock the AM/PM segment
/// must be set; otherwise an edit commits <see langword="null"/> and publishes
/// <c>data-invalid</c>/<c>aria-invalid</c> on the root (a pristine empty field is not
/// invalid). Every part publishes <c>data-disabled</c>, <c>data-required</c>,
/// <c>data-invalid</c> and <c>data-readonly</c>.
/// </para>
/// <para>
/// Deviations from Kobalte: no <c>as</c> polymorphism (library-wide v1 decision): the root is
/// always a <c>&lt;div&gt;</c> and each segment always an <c>&lt;input&gt;</c>. There is no
/// ICU/locale: <see cref="Hour12"/> (a bool) replaces Kobalte's <c>hourCycle</c> (<c>12</c>/<c>24</c>,
/// defaulting there from the locale; here 24-hour), the labels are English, and the segments
/// always include the second (no <c>granularity</c> option: a composed time's seconds
/// default to the second segment's value, 0 once typed). <see cref="PlaceholderValue"/> is
/// this library's name for Kobalte's <c>placeholder</c> (the time an untouched segment
/// materializes on ArrowUp/ArrowDown; midnight by default). There is no
/// <c>validationState</c> enum or <c>Form</c> error distribution yet (<see cref="Invalid"/> is
/// a <see cref="Prop{T}"/> bool, so no <c>data-valid</c> is published; see
/// <see cref="FormControlState"/>), the error part is named <see cref="TimeFieldError"/>
/// (Kobalte's <c>ErrorMessage</c>), the value callback follows the library convention
/// (<see cref="OnValueChange"/>, not Kobalte's <c>onChange</c>), Kobalte's partial
/// <c>{hour?, minute?, second?}</c> value is this library's <see cref="TimeValue"/> (a
/// complete time or null), the hidden input is rendered by the root when <see cref="Name"/>
/// is set rather than being a separate part (as <see cref="NumberField"/> does), and a form
/// reset does not restore <see cref="DefaultValue"/>. A part used outside a
/// <see cref="TimeField"/> throws the context error (<c>No value provided for context
/// 'NetWasm.UI.BareComponents.TimeField'</c>).
/// </para>
/// </remarks>
public sealed class TimeField : Component
{
    /// <summary>
    /// The first segment input's id. Null (the default) generates one with
    /// <c>UseId("time-field")</c>; the label, description and error ids derive from it as
    /// <c>&lt;id&gt;-label</c>, <c>&lt;id&gt;-description</c> and <c>&lt;id&gt;-error</c>, and the
    /// minute/second/AM-PM segment ids are <c>&lt;id&gt;-2</c>, <c>&lt;id&gt;-3</c> and
    /// <c>&lt;id&gt;-4</c>.
    /// </summary>
    public string? Id { get; set; }

    /// <summary>The controlled time value. When given, the caller owns the signal and writes it back (typically from <see cref="OnValueChange"/>); the component never writes it.</summary>
    public Signal<TimeValue?>? Value { get; set; }

    /// <summary>The initial time when uncontrolled (<see cref="Value"/> is null). Defaults to none.</summary>
    public TimeValue? DefaultValue { get; set; }

    /// <summary>Called with the composed time on user edits only; never when the caller writes <see cref="Value"/>. An incomplete/invalid edit reports <see langword="null"/>.</summary>
    /// <remarks>
    /// Deviation from Kobalte's naming: Kobalte calls this <c>onChange</c>; this library's
    /// convention is <c>OnValueChange</c> (see <c>AGENTS.md</c>).
    /// </remarks>
    public Action<TimeValue?>? OnValueChange { get; set; }

    /// <summary>Whether to display and edit the time on a 12-hour clock (an AM/PM segment; Kobalte's <c>hourCycle={12}</c>). False (the default) is a 24-hour clock. Read once at build time.</summary>
    public bool Hour12 { get; set; }

    /// <summary>The minimum committable time (inclusive). A composed time before it is invalid and commits null. Read once at build time.</summary>
    public TimeValue? MinValue { get; set; }

    /// <summary>The maximum committable time (inclusive). A composed time after it is invalid and commits null. Read once at build time.</summary>
    public TimeValue? MaxValue { get; set; }

    /// <summary>The time an untouched segment materializes on ArrowUp/ArrowDown (Kobalte's <c>placeholder</c>). Null uses midnight.</summary>
    public TimeValue? PlaceholderValue { get; set; }

    /// <summary>Whether the field is disabled. Publishes <c>data-disabled</c> on the root and every part and disables every segment input; user edits are then ignored.</summary>
    public Prop<bool> Disabled { get; set; } = false;

    /// <summary>Whether the field is required. Publishes <c>data-required</c> on the root and every part and marks every segment input required.</summary>
    public Prop<bool> Required { get; set; } = false;

    /// <summary>Whether the field is read-only. Publishes <c>data-readonly</c> on the root and every part, marks the segment inputs read-only, and blocks edits (focus moves still work).</summary>
    public Prop<bool> ReadOnly { get; set; } = false;

    /// <summary>Whether the field is invalid. Publishes <c>data-invalid</c> on the root and every part and <c>aria-invalid</c> on the segments; OR-ed with the segment-invalid state (an incomplete/invalid composition after a user edit, an unset AM/PM on a 12-hour clock, or a complete time outside the bounds).</summary>
    public Prop<bool> Invalid { get; set; } = false;

    /// <summary>
    /// The hidden form input's <c>name</c>, used when submitting an HTML form (its value is
    /// the committed time as <c>HH:mm:ss</c>, empty while there is none). When set, the root
    /// renders the hidden input (<c>data-slot="time-field-hidden-input"</c>); when null it
    /// renders none.
    /// </summary>
    /// <remarks>
    /// Deviation from Kobalte, where <c>name</c> goes on the separate <c>HiddenInput</c> part
    /// (and serializes the locale display string): here the root renders it automatically (as
    /// <see cref="NumberField"/> does) in ISO form, so form submission needs no extra part.
    /// </remarks>
    public string? Name { get; set; }

    /// <summary>The field's parts: label, input, description and error, in any order.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var explicitId = Id;
        var inputId = string.IsNullOrEmpty(explicitId) ? UseId("time-field") : explicitId!;
        var effectiveInvalid = new Signal<bool>(false);
        var form = new FormControlState(inputId, Required, Disabled, new Prop<bool>(() => effectiveInvalid.Value));
        var state = new TimeFieldState(
            form,
            effectiveInvalid,
            Invalid,
            new Controllable<TimeValue?>(Value, DefaultValue),
            OnValueChange,
            ReadOnly,
            Hour12,
            MinValue,
            MaxValue,
            Name,
            PlaceholderValue ?? default);
        Provide(FormControlState.Context, form);
        Provide(TimeFieldState.Context, state);
        _ = new Effect(() => state.SyncExternalValue());
        _ = new Effect(() => state.SyncInvalid());

        Content hidden = string.IsNullOrEmpty(Name)
            ? Spread()
            : Input(
                Attr("type", "hidden"),
                Part.Slot("time-field-hidden-input"),
                Attr("name", () => state.Name),
                Attr("aria-hidden", "true"),
                Value(() =>
                {
                    var current = state.ValueState.Value;
                    return current.HasValue ? TimeFieldState.FormatHms(current.Value) : "";
                }),
                TimeFieldData.Dataset(state));

        return Div(
            Part.Slot("time-field"),
            Attr("role", "group"),
            TimeFieldData.Dataset(state),
            Attr("aria-invalid", () => effectiveInvalid.Value ? "true" : null),
            Splat(Attributes),
            ChildContent is null ? Spread() : ChildContent,
            hidden);
    }
}

/// <summary>
/// The label that names the field: the shared <see cref="FormControlLabel"/> (native
/// <c>&lt;label&gt;</c>, <c>for</c> at the first segment input, own id <c>&lt;id&gt;-label</c>,
/// required indicator) re-marked as <c>data-slot="time-field-label"</c> and carrying the
/// time-field dataset (including <c>data-readonly</c>). Must be used inside a
/// <see cref="TimeField"/> (using it outside throws the context error).
/// </summary>
public sealed class TimeFieldLabel : Component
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
        var state = Use(TimeFieldState.Context);
        return new FormControlLabel
        {
            ChildContent = ChildContent,
            RequiredIndicator = RequiredIndicator,
            Attributes = TimeFieldData.LabelAttributes(state, "time-field-label", Attributes),
        }.Render();
    }
}

/// <summary>
/// The description that gives the user more information on the field: the shared
/// <see cref="FormControlDescription"/> (id <c>&lt;id&gt;-description</c>) re-marked as
/// <c>data-slot="time-field-description"</c>. While rendered it registers itself, so the
/// segments' <c>aria-describedby</c> references it. Must be used inside a
/// <see cref="TimeField"/> (using it outside throws the context error).
/// </summary>
public sealed class TimeFieldDescription : Component
{
    /// <summary>The description's text/content.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var state = Use(TimeFieldState.Context);
        return new FormControlDescription
        {
            ChildContent = ChildContent,
            Attributes = TimeFieldData.LabelAttributes(state, "time-field-description", Attributes),
        }.Render();
    }
}

/// <summary>
/// The error message that tells the user how to fix the field: the shared
/// <see cref="FormControlError"/> (id <c>&lt;id&gt;-error</c>, <c>role="alert"</c>) re-marked as
/// <c>data-slot="time-field-error"</c>. While rendered it registers itself, so the segments'
/// <c>aria-describedby</c> references it; the caller controls its presence (typically while the
/// field is invalid: the root's <c>data-invalid</c> publishes whether the invalid state came
/// from the <see cref="TimeField.Invalid"/> prop or from the segments). Must be used inside a
/// <see cref="TimeField"/> (using it outside throws the context error).
/// </summary>
/// <remarks>
/// Deviation from Kobalte's naming: Kobalte calls this part <c>ErrorMessage</c>; this library
/// uses <see cref="TimeFieldError"/> to match <see cref="FormControlError"/>.
/// </remarks>
public sealed class TimeFieldError : Component
{
    /// <summary>The error message's text/content.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var state = Use(TimeFieldState.Context);
        return new FormControlError
        {
            ChildContent = ChildContent,
            Attributes = TimeFieldData.LabelAttributes(state, "time-field-error", Attributes),
        }.Render();
    }
}

/// <summary>
/// The segmented input of a <see cref="TimeField"/> (Kobalte's <c>TimeField.Input</c>): a
/// <c>&lt;div role="presentation"&gt;</c> carrying the caller's attributes. Without content it
/// renders the default segments itself: hour, minute, second (and AM/PM on a 12-hour clock)
/// separated by <c>:</c> literals. With <see cref="ChildContent"/> the caller places
/// <see cref="TimeFieldSegment"/>s (and any separators) itself, in any order; focus moves
/// follow that render order. Must be used inside a <see cref="TimeField"/> (using it outside
/// throws the context error).
/// </summary>
/// <remarks>
/// Deviation from Kobalte: its <c>Input</c> is a render-prop that calls the caller's function
/// per segment; here the uncontented part renders the segments (the
/// <see cref="OtpFieldInput"/> pattern), and custom order/content is plain composition
/// instead. The default segments always include the second (no <c>granularity</c> option).
/// </remarks>
public sealed class TimeFieldInput : Component
{
    /// <summary>The custom segment/separator content. Null renders the default hour/minute/second (and AM/PM on a 12-hour clock) segments.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var state = Use(TimeFieldState.Context);
        var custom = ChildContent;
        if (custom is not null)
        {
            return Div(
                Part.Slot("time-field-input"),
                Attr("role", "presentation"),
                TimeFieldData.Dataset(state),
                Splat(Attributes),
                custom);
        }

        if (state.Hour12)
        {
            return Div(
                Part.Slot("time-field-input"),
                Attr("role", "presentation"),
                TimeFieldData.Dataset(state),
                Splat(Attributes),
                new TimeFieldSegment { Segment = "hour" }.Render(),
                Span(Attr("aria-hidden", "true"), Text(":")),
                new TimeFieldSegment { Segment = "minute" }.Render(),
                Span(Attr("aria-hidden", "true"), Text(":")),
                new TimeFieldSegment { Segment = "second" }.Render(),
                Span(Attr("aria-hidden", "true"), Text(" ")),
                new TimeFieldSegment { Segment = "dayPeriod" }.Render());
        }

        return Div(
            Part.Slot("time-field-input"),
            Attr("role", "presentation"),
            TimeFieldData.Dataset(state),
            Splat(Attributes),
            new TimeFieldSegment { Segment = "hour" }.Render(),
            Span(Attr("aria-hidden", "true"), Text(":")),
            new TimeFieldSegment { Segment = "minute" }.Render(),
            Span(Attr("aria-hidden", "true"), Text(":")),
            new TimeFieldSegment { Segment = "second" }.Render());
    }
}

/// <summary>
/// One segment input of a <see cref="TimeField"/> (Kobalte's <c>TimeField.Segment</c>): a
/// bare wrapper <c>&lt;span&gt;</c> holding a visually hidden name span
/// (<c>&lt;segment-id&gt;-name</c>, carrying the English segment name) and the native
/// <c>&lt;input type="text" role="spinbutton"&gt;</c> for the part named by
/// <see cref="Segment"/> (<c>"hour"</c>, <c>"minute"</c>, <c>"second"</c> or
/// <c>"dayPeriod"</c>), publishing <c>data-slot="time-field-segment"</c>,
/// <c>data-type</c>/<c>data-segment</c> (the kind name), <c>data-placeholder</c> while
/// empty/unset, <c>maxlength="2"</c>, an English <c>aria-label</c> plus a reactive
/// <c>aria-labelledby</c> composing the field label's id (while a label part is rendered)
/// with the hidden name span's id, so the visible field label stays in the segment's
/// accessible name, <c>aria-valuemin</c>/<c>aria-valuemax</c>/<c>aria-valuenow</c> (the period
/// reports 0 for AM, 12 for PM, once set), the roving <c>tabindex</c> and the field's
/// disabled/required/read-only/invalid ARIA. A caller <c>aria-label</c>/<c>aria-labelledby</c>
/// attribute splatted on the segment wins over the generated naming. Typing (a digit, or
/// <c>a</c>/<c>p</c> on the period), arrows, Home/End, PageUp/PageDown and Backspace/Delete
/// behave as documented on <see cref="TimeField"/>.
/// Must be used inside a <see cref="TimeField"/> (using it outside throws the context error).
/// </summary>
/// <remarks>
/// Deviation from Kobalte: its segment is a content-editable div taking a render-prop segment
/// object; here each segment is a real input named by a plain <see cref="Segment"/> string,
/// and <see cref="TimeFieldInput"/> renders the default ones when given no content. The
/// <c>aria-describedby</c> follows Kobalte's rule (first segment, plus every segment while
/// invalid). A period segment placed on a 24-hour clock still renders and toggles the
/// period state, which the composition then ignores. Because a component builds exactly one
/// root node and an <c>&lt;input&gt;</c> cannot contain the hidden name span, the segment
/// sits in a bare wrapper <c>&lt;span&gt;</c> (no slot or attributes of its own; the caller's
/// attributes still land on the input).
/// </remarks>
public sealed class TimeFieldSegment : Component
{
    /// <summary>Which part this segment edits: <c>"hour"</c>, <c>"minute"</c>, <c>"second"</c> or <c>"dayPeriod"</c> (any casing). Defaults to <c>"hour"</c>. An unknown value throws while building.</summary>
    public string Segment { get; set; } = "hour";

    protected override Node Build()
    {
        var state = Use(TimeFieldState.Context);
        var form = state.Form;
        var kind = TimeFieldState.ParseKind(Segment);
        var nameId = state.SegmentId(kind) + "-name";
        var period = kind == TimeFieldState.Period;
        var element = Input(
            Id(state.SegmentId(kind)),
            Attr("type", "text"),
            Attr("inputmode", () => period || form.Disabled.Value ? null : "numeric"),
            Attr("autocomplete", "off"),
            Attr("autocorrect", "off"),
            Attr("spellcheck", "false"),
            Attr("role", "spinbutton"),
            Part.Slot("time-field-segment"),
            Attr("data-type", TimeFieldState.KindName(kind)),
            Attr("data-segment", TimeFieldState.KindName(kind)),
            Attr("data-placeholder", () => state.IsPlaceholder(kind) ? "" : null),
            Attr("maxlength", "2"),
            Attr("placeholder", TimeFieldState.KindPlaceholder(kind)),
            Attr("aria-label", TimeFieldState.KindLabel(kind)),
            Attr("aria-labelledby", () => form.SegmentLabelledBy(nameId)),
            Value(() => state.SegmentText(kind)),
            Attr("tabindex", () => state.IsTabStop(kind) ? "0" : "-1"),
            Attr("disabled", () => form.Disabled.Value ? "" : null),
            Attr("required", () => form.Required.Value ? "" : null),
            Attr("readonly", () => state.ReadOnly.Value ? "" : null),
            Attr("aria-valuemin", TextFieldState.FormatInt(state.SegmentMin(kind))),
            Attr("aria-valuemax", TextFieldState.FormatInt(state.SegmentMax(kind))),
            Attr("aria-valuenow", () => state.SegmentValueNow(kind)),
            Attr("aria-valuetext", () => period ? state.SegmentText(kind) : null),
            Attr("aria-invalid", () => form.AriaInvalid()),
            Attr("aria-required", () => form.AriaRequired()),
            Attr("aria-disabled", () => form.Disabled.Value ? "true" : null),
            Attr("aria-readonly", () => state.ReadOnly.Value ? "true" : null),
            Attr("aria-describedby", () => state.DescribedByFor(kind)),
            TimeFieldData.Dataset(state),
            Splat(Attributes),
            OnInput(e => state.HandleInput(kind, e.Value)),
            OnKeyDown(e => state.HandleKey(kind, e)));
        state.Register(kind, element);
        OnCleanup(() => state.Unregister(kind, element));
        return Span(
            Span(
                Id(nameId),
                Style(SwitchState.VisuallyHiddenStyle),
                Text(TimeFieldState.KindLabel(kind))),
            element);
    }
}
