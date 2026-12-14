using System;
using NetWasm.UI;
using NetWasm.UI.BareComponents.Internal;
using NetWasm.UI.Reactive;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents.Forms;

/// <summary>
/// What the parts of a <see cref="NumberField"/> share: the <see cref="FormControlState"/>
/// every field part hangs off (input id, required/disabled/invalid flags, rendered
/// description/error registrations), the ownable numeric value (see
/// <see cref="Internal.Controllable{T}"/>; null is the empty field), the min/max/step bounds,
/// the read-only flag, the input <c>name</c>, the parse/format delegates, and the raw text
/// being edited (the input shows the raw text while focused and the formatted committed
/// value otherwise). Internal: callers talk to the parts only, and a part used outside its
/// root throws when it reads this context.
/// </summary>
/// <remarks>
/// Modeled on Kobalte's <c>number-field-context</c> merged with its form-control context,
/// simplified to this library's ownable-value triple: Kobalte carries a formatted string
/// value plus a separate raw numeric value (and Intl formatting); here the value is
/// <c>double?</c> throughout and formatting/parsing are plain delegates with culture-free
/// ASCII defaults (see <see cref="NumberField"/>).
/// </remarks>
internal sealed class NumberFieldState
{
    /// <summary>The context the <see cref="NumberField"/> root provides and its parts read.</summary>
    public static readonly Context<NumberFieldState> Context = new("NetWasm.UI.BareComponents.NumberField");

    private readonly Signal<string> rawText;
    private readonly Signal<bool> focused = new(false);
    private readonly Signal<int> sync = new(0);

    /// <summary>
    /// Creates the shared state for one number field.
    /// </summary>
    /// <param name="form">The shared form-control wiring (input id and the required/disabled/invalid flags).</param>
    /// <param name="value">The ownable numeric value (null is empty).</param>
    /// <param name="onValueChange">Called with the new value on user commits only, or <see langword="null"/>.</param>
    /// <param name="min">The smallest allowed value (reactive), or null for none.</param>
    /// <param name="max">The largest allowed value (reactive), or null for none.</param>
    /// <param name="step">The increment step (reactive). Non-positive or NaN counts as 1.</param>
    /// <param name="largeStep">The page-key step (reactive). Non-positive or NaN counts as ten steps.</param>
    /// <param name="readOnly">Whether the field is read-only (reactive).</param>
    /// <param name="name">The hidden input's <c>name</c> for form submission, as given to the root.</param>
    /// <param name="parse">Parses edited text to a value, or null for the culture-free default parser.</param>
    /// <param name="format">Formats a value for display, or null for the culture-free default formatter.</param>
    public NumberFieldState(
        FormControlState form,
        Controllable<double?> value,
        Action<double?>? onValueChange,
        Prop<double?> min,
        Prop<double?> max,
        Prop<double> step,
        Prop<double> largeStep,
        Prop<bool> readOnly,
        string? name,
        Func<string, double?>? parse,
        Func<double, string>? format)
    {
        Form = form;
        ValueState = value;
        OnValueChange = onValueChange;
        Min = min;
        Max = max;
        Step = step;
        LargeStep = largeStep;
        ReadOnly = readOnly;
        Name = name;
        Parse = parse;
        Format = format;
        rawText = new Signal<string>(FormatCurrentPeek());
    }

    /// <summary>The shared form-control wiring: input id, flags and description/error registrations.</summary>
    public FormControlState Form { get; }

    /// <summary>The ownable numeric value (controlled signal or one seeded from the default); null is empty.</summary>
    public Controllable<double?> ValueState { get; }

    /// <summary>The value-change callback, fired only for user commits/steps.</summary>
    public Action<double?>? OnValueChange { get; }

    /// <summary>The smallest allowed value. Read inside reactive lambdas to follow the root's prop.</summary>
    public Prop<double?> Min { get; }

    /// <summary>The largest allowed value. Read inside reactive lambdas to follow the root's prop.</summary>
    public Prop<double?> Max { get; }

    /// <summary>The increment step. Read inside reactive lambdas to follow the root's prop.</summary>
    public Prop<double> Step { get; }

    /// <summary>The page-key step. Read inside reactive lambdas to follow the root's prop.</summary>
    public Prop<double> LargeStep { get; }

    /// <summary>Whether the field is read-only. Read inside reactive lambdas to follow the root's prop.</summary>
    public Prop<bool> ReadOnly { get; }

    /// <summary>The hidden input's <c>name</c> for form submission, as given to the root.</summary>
    public string? Name { get; }

    /// <summary>The rendered input element, kept so a spin button can return focus to it.</summary>
    public Element? InputElement { get; set; }

    private Func<string, double?>? Parse { get; }
    private Func<double, string>? Format { get; }

    /// <summary>The effective increment step: <see cref="Step"/>, or 1 while it is not positive and finite.</summary>
    public double EffectiveStep() => EffectiveAmount(Step.Value, 1);

    /// <summary>The effective page-key step: <see cref="LargeStep"/>, or ten steps while it is not positive and finite.</summary>
    public double EffectiveLargeStep() => EffectiveAmount(LargeStep.Value, EffectiveStep() * 10);

    private static double EffectiveAmount(double amount, double fallback) =>
        amount > 0 && !double.IsNaN(amount) && !double.IsInfinity(amount) ? amount : fallback;

    /// <summary>
    /// Clamps <paramref name="value"/> to [<see cref="Min"/>, <see cref="Max"/>] and snaps it
    /// to the step grid anchored at the minimum (or 0 when no minimum is set; exact halves
    /// round away from zero), cleaning up
    /// binary floating-point noise to ten decimal places. Read inside reactive lambdas and
    /// event handlers alike (the bounds are props).
    /// </summary>
    /// <param name="value">The value to normalize.</param>
    public double Normalize(double value)
    {
        var min = Min.Value;
        var max = Max.Value;
        var step = EffectiveStep();
        if (min.HasValue && value < min.Value) value = min.Value;
        if (max.HasValue && value > max.Value) value = max.Value;
        var anchor = min ?? 0;
        var snapped = anchor + Math.Round((value - anchor) / step, MidpointRounding.AwayFromZero) * step;
        snapped = Math.Round(snapped, 10, MidpointRounding.AwayFromZero);
        if (min.HasValue && snapped < min.Value) snapped = min.Value;
        if (max.HasValue && snapped > max.Value) snapped = max.Value;
        return snapped;
    }

    /// <summary>Formats a value for display through the caller's formatter, or the culture-free default.</summary>
    /// <param name="value">The value to format.</param>
    public string FormatDisplay(double value) => Format is not null ? Format(value) : DefaultFormat(value);

    /// <summary>
    /// Formats a value as a plain invariant number (the culture-free default formatter),
    /// whatever display formatter the caller chose: used for <c>aria-valuenow</c>,
    /// <c>aria-valuemin</c>/<c>aria-valuemax</c> and the hidden form input, whose values must
    /// stay machine-readable numbers. It inherits <see cref="DefaultFormat"/>'s ten
    /// fraction-digit cap: a tiny magnitude below 1e-10 can format as <c>"0"</c> there, so
    /// <c>aria-valuenow</c> and the hidden input can read <c>0</c> while the value signal
    /// holds the tiny number (see <see cref="DefaultFormat"/>).
    /// </summary>
    /// <param name="value">The value to format.</param>
    public string FormatRaw(double value) => DefaultFormat(value);

    /// <summary>Parses trimmed edited text through the caller's parser, or the culture-free default.</summary>
    /// <param name="text">The trimmed text.</param>
    public double? ParseText(string text) => Parse is not null ? Parse(text) : DefaultParse(text);

    /// <summary>The formatted committed value without tracking (for event handlers); empty when there is none.</summary>
    public string FormatCurrentPeek()
    {
        var current = ValueState.Signal.Peek();
        return current.HasValue ? FormatDisplay(current.Value) : "";
    }

    /// <summary>
    /// The text the input shows (tracked): the raw text being edited while focused, otherwise
    /// the formatted committed value, plus the sync counter so the binding also re-runs after
    /// a commit the caller rejected in controlled mode or a revert. Read inside the input's
    /// value binding.
    /// </summary>
    public string DisplayText()
    {
        _ = sync.Value;
        if (focused.Value) return rawText.Value;
        var current = ValueState.Value;
        return current.HasValue ? FormatDisplay(current.Value) : "";
    }

    /// <summary>
    /// Whether incrementing would leave the value unchanged (tracked), for the increment
    /// button's disabled state: the normalized next value equals the normalized current
    /// value. The next value is computed exactly as <see cref="Vary(double)"/> computes it
    /// (snap the base to the grid first, then move one step and normalize again), and the
    /// comparison is against the snapped current value, so this also covers a raw maximum
    /// that sits off the grid, a maximum between grid points (stepping up from the grid
    /// point below it normalizes straight back to that point), and a current value that is
    /// itself off the grid near the bound. For an on-grid current value — the usual case,
    /// since commits snap — the normalized current value is the current value itself.
    /// </summary>
    public bool AtMax()
    {
        var current = ValueState.Value;
        if (!current.HasValue || !Max.Value.HasValue) return false;
        var snapped = Normalize(current.Value);
        return Normalize(snapped + EffectiveStep()) == snapped;
    }

    /// <summary>
    /// Whether decrementing would leave the value unchanged (tracked), for the decrement
    /// button's disabled state: the normalized next value (snap the base first, then move
    /// one step down and normalize again, as in <see cref="Vary(double)"/>) equals the
    /// normalized current value. Covers the raw minimum, a minimum between grid points,
    /// and an off-grid current value near the bound.
    /// </summary>
    public bool AtMin()
    {
        var current = ValueState.Value;
        if (!current.HasValue || !Min.Value.HasValue) return false;
        var snapped = Normalize(current.Value);
        return Normalize(snapped - EffectiveStep()) == snapped;
    }

    /// <summary>The focus handler: re-syncs the raw text from the committed value, then marks the field focused so edits show raw.</summary>
    public void HandleFocus()
    {
        ResyncRaw();
        focused.Value = true;
    }

    /// <summary>
    /// The input-event path: stores the raw edited text only. Nothing is parsed, clamped or
    /// reported until a commit (blur/Enter) — that is what lets the user type partial text
    /// such as <c>"12."</c>. Ignored while disabled or read-only (the sync bump re-displays
    /// the committed text).
    /// </summary>
    /// <param name="text">The input's new text.</param>
    public void HandleInput(string? text)
    {
        if (Form.Disabled.Value || ReadOnly.Value)
        {
            BumpSync();
            return;
        }

        rawText.Value = text ?? "";
    }

    /// <summary>The blur handler: commits the raw text, then leaves the editing display.</summary>
    public void HandleBlur()
    {
        Commit();
        focused.Value = false;
    }

    /// <summary>
    /// Commits the raw text: empty text commits the empty value (null); otherwise the text is
    /// parsed (invalid text reverts to the committed value and reports nothing), clamped and
    /// snapped to the step grid, and reported through the user-change path. Afterwards the
    /// raw text re-syncs from the committed value, so a controlled commit the caller rejected
    /// displays the caller's value again. Ignored (as a revert) while disabled or read-only.
    /// </summary>
    public void Commit()
    {
        if (Form.Disabled.Value || ReadOnly.Value)
        {
            Revert();
            return;
        }

        var text = TrimAscii(rawText.Peek());
        if (text.Length == 0)
        {
            CommitValue(null);
            ResyncRaw();
            return;
        }

        var parsed = ParseText(text);
        if (!IsUsable(parsed))
        {
            Revert();
            return;
        }

        CommitValue(Normalize(parsed!.Value));
        ResyncRaw();
    }

    /// <summary>Reverts the raw text to the formatted committed value (Escape, or an invalid commit) and re-runs the display binding.</summary>
    public void Revert()
    {
        ResyncRaw();
        BumpSync();
    }

    /// <summary>
    /// Steps the value by <paramref name="delta"/> (the spin-button and arrow/Page-key path):
    /// the base is the parsed raw text when it parses, else the committed value, else 0. The
    /// base is snapped to the step grid first (see <see cref="Normalize"/>), then moved
    /// exactly <paramref name="delta"/> in the requested direction and normalized again, so
    /// a step always advances exactly one grid step from the snapped base and never skips a
    /// grid point merely because the raw/committed value sat between grid points (or beyond
    /// a bound). The result is committed through the user-change path, firing
    /// <see cref="OnValueChange"/> (nothing fires when the value does not move, e.g. stepping
    /// past a bound). Ignored while disabled or read-only.
    /// </summary>
    /// <param name="delta">The signed amount to move by (a step or a large step, already signed).</param>
    public void Vary(double delta)
    {
        if (Form.Disabled.Value || ReadOnly.Value) return;
        var baseValue = ParseRawPeek() ?? ValueState.Signal.Peek() ?? 0;
        CommitValue(Normalize(Normalize(baseValue) + delta));
        ResyncRaw();
    }

    /// <summary>Moves to the minimum (Home): commits the (already in-range) minimum, snapped to the grid. A no-op without a minimum.</summary>
    public void GoToMin()
    {
        if (Form.Disabled.Value || ReadOnly.Value) return;
        var min = Min.Value;
        if (!min.HasValue) return;
        CommitValue(Normalize(min.Value));
        ResyncRaw();
    }

    /// <summary>Moves to the maximum (End): commits the maximum, snapped to the grid. A no-op without a maximum.</summary>
    public void GoToMax()
    {
        if (Form.Disabled.Value || ReadOnly.Value) return;
        var max = Max.Value;
        if (!max.HasValue) return;
        CommitValue(Normalize(max.Value));
        ResyncRaw();
    }

    /// <summary>
    /// The commit path: writes the uncontrolled signal and fires <see cref="OnValueChange"/>
    /// through <see cref="Internal.Controllable{T}.Set(T, Action{T})"/> (committing the
    /// current value fires nothing).
    /// </summary>
    /// <param name="value">The normalized value to commit, or null for empty.</param>
    public void CommitValue(double? value) => ValueState.Set(value, OnValueChange);

    /// <summary>Re-runs the input's display binding (after a rejected edit or a revert).</summary>
    public void BumpSync() => sync.Value = sync.Peek() + 1;

    /// <summary>Sets the raw text back to the formatted committed value.</summary>
    public void ResyncRaw() => rawText.Value = FormatCurrentPeek();

    private double? ParseRawPeek()
    {
        var text = TrimAscii(rawText.Peek());
        if (text.Length == 0) return null;
        var parsed = ParseText(text);
        return IsUsable(parsed) ? parsed : null;
    }

    private static bool IsUsable(double? value) =>
        value.HasValue && !double.IsNaN(value.Value) && !double.IsInfinity(value.Value);

    /// <summary>Trims ASCII whitespace (space, tab and control characters) from both ends with a plain loop — no culture tables.</summary>
    /// <param name="text">The text to trim.</param>
    public static string TrimAscii(string? text)
    {
        if (string.IsNullOrEmpty(text)) return "";
        var start = 0;
        var end = text!.Length;
        while (start < end && text[start] <= ' ') start++;
        while (end > start && text[end - 1] <= ' ') end--;
        if (start == 0 && end == text.Length) return text;
        return text.Substring(start, end - start);
    }

    /// <summary>
    /// The culture-free default parser: ASCII digits with an optional leading sign and one
    /// decimal point (no grouping separators, no exponent, no currency). Returns null for
    /// empty or invalid text. Callers who need other cultures or notations pass their own
    /// parser to <see cref="NumberField.Parse"/>.
    /// </summary>
    /// <param name="text">The text to parse (trimmed here).</param>
    public static double? DefaultParse(string? text)
    {
        var s = TrimAscii(text);
        if (s.Length == 0) return null;
        var i = 0;
        var negative = false;
        if (s[i] == '+' || s[i] == '-')
        {
            negative = s[i] == '-';
            i++;
        }

        var integer = 0.0;
        var any = false;
        while (i < s.Length && s[i] >= '0' && s[i] <= '9')
        {
            integer = integer * 10 + (s[i] - '0');
            i++;
            any = true;
        }

        var fraction = 0.0;
        var scale = 1.0;
        if (i < s.Length && s[i] == '.')
        {
            i++;
            while (i < s.Length && s[i] >= '0' && s[i] <= '9')
            {
                fraction = fraction * 10 + (s[i] - '0');
                scale *= 10;
                i++;
                any = true;
            }
        }

        if (!any || i != s.Length) return null;
        var value = integer + fraction / scale;
        return negative ? -value : value;
    }

    /// <summary>
    /// The culture-free default formatter: invariant ASCII digits with a decimal point,
    /// trailing fraction zeros trimmed (<c>"12.5"</c>, <c>"-3"</c>, <c>"0.25"</c>), computed
    /// with digit loops — no culture tables. NaN and infinity format as empty.
    /// <para>
    /// Honest cap: at most ten fraction digits are emitted (the value is rounded to ten
    /// decimal places, halves away from zero at the last digit, as in the grid snap in
    /// <see cref="Normalize"/>). A magnitude below 1e-10
    /// therefore formats as <c>"0"</c> (and magnitudes just above it as
    /// <c>"0.0000000001"</c>), losing the difference from zero: <c>aria-valuenow</c> and
    /// the hidden form input, which use this formatter, can then read <c>0</c> while the
    /// value signal holds a tiny non-zero number. No exponent notation is emitted (the
    /// default parser, <see cref="DefaultParse"/>, reads no exponent either, so an
    /// exponent form would not round-trip); pass a custom <see cref="NumberField.Format"/>
    /// for tiny magnitudes. Values at or above 1e-10 in magnitude keep their digits down
    /// to the tenth fraction place.
    /// </para>
    /// </summary>
    /// <param name="value">The value to format.</param>
    public static string DefaultFormat(double value)
    {
        if (double.IsNaN(value) || double.IsInfinity(value)) return "";
        if (value == 0) return "0";
        var negative = value < 0;
        var magnitude = Math.Abs(value);
        string integerDigits;
        var fractionDigits = "";
        if (magnitude <= 1000000)
        {
            var scaled = (long)Math.Round(magnitude * 10000000000.0, MidpointRounding.AwayFromZero);
            if (scaled == 0) return "0";
            integerDigits = FormatLong(scaled / 10000000000L);
            var fraction = scaled % 10000000000L;
            if (fraction != 0)
            {
                var digits = new char[10];
                for (var i = 9; i >= 0; i--)
                {
                    digits[i] = (char)('0' + (int)(fraction % 10));
                    fraction /= 10;
                }

                var end = 10;
                while (end > 0 && digits[end - 1] == '0') end--;
                fractionDigits = new string(digits, 0, end);
            }
        }
        else
        {
            var integerPart = Math.Floor(magnitude);
            integerDigits = integerPart < 9223372036854775807.0
                ? FormatLong((long)integerPart)
                : FormatDoubleInteger(integerPart);
            var remainder = magnitude - integerPart;
            if (remainder > 0)
            {
                var digits = new char[10];
                for (var i = 0; i < 10; i++)
                {
                    remainder *= 10;
                    var digit = (int)Math.Floor(remainder + 0.000000001);
                    if (digit > 9) digit = 9;
                    if (digit < 0) digit = 0;
                    digits[i] = (char)('0' + digit);
                    remainder -= digit;
                }

                var end = 10;
                while (end > 0 && digits[end - 1] == '0') end--;
                fractionDigits = new string(digits, 0, end);
            }
        }

        var prefix = negative ? "-" : "";
        return fractionDigits.Length == 0
            ? prefix + integerDigits
            : prefix + integerDigits + "." + fractionDigits;
    }

    private static string FormatDoubleInteger(double value)
    {
        if (value == 0) return "0";
        var digits = new char[32];
        var at = digits.Length;
        var remaining = value;
        while (remaining >= 1)
        {
            var digit = (int)(remaining % 10);
            digits[--at] = (char)('0' + digit);
            remaining = Math.Floor(remaining / 10);
        }

        return new string(digits, at, digits.Length - at);
    }

    /// <summary>
    /// Formats a <see cref="long"/> with an ASCII digit loop (no culture tables), for
    /// attribute values such as <c>aria-valuenow</c> and file sizes.
    /// </summary>
    /// <param name="value">The integer to format.</param>
    public static string FormatLong(long value)
    {
        if (value == 0) return "0";
        var negative = value < 0;
        var magnitude = negative ? (ulong)(-(value + 1)) + 1UL : (ulong)value;
        var digits = new char[20];
        var at = digits.Length;
        while (magnitude > 0)
        {
            digits[--at] = (char)('0' + (int)(magnitude % 10));
            magnitude /= 10;
        }

        if (negative) digits[--at] = '-';
        return new string(digits, at, digits.Length - at);
    }
}

/// <summary>
/// The <c>data-*</c> state every number-field part publishes: the form-control dataset
/// (<c>data-disabled</c>, <c>data-invalid</c>, <c>data-required</c>) plus
/// <c>data-readonly</c>, present as an empty attribute while the flag is set, absent while it
/// is not. Placed before the caller's splat, so a caller attribute of the same name wins.
/// </summary>
internal static class NumberFieldData
{
    /// <summary>The part's state attributes for <paramref name="state"/> (reactive).</summary>
    /// <param name="state">The shared number-field state.</param>
    public static Content Dataset(NumberFieldState state) =>
        Spread(
            FormControlData.Dataset(state.Form),
            Attr("data-readonly", () => state.ReadOnly.Value ? "" : null));

    /// <summary>
    /// The attributes a number-field label/description/error part forwards to the shared
    /// form-control part it renders: its own <c>data-slot</c> marker and
    /// <c>data-readonly</c> first (the inner part's splat applies them after its own, so the
    /// slot wins over <c>form-control-*</c>), then the caller's attributes (which in turn win).
    /// </summary>
    /// <param name="state">The shared number-field state.</param>
    /// <param name="slot">The part's slot name, for example <c>"number-field-label"</c>.</param>
    /// <param name="caller">The part's own caller attributes.</param>
    public static Content[] LabelAttributes(NumberFieldState state, string slot, Content[]? caller = null)
    {
        var attributes = new Content[2 + (caller?.Length ?? 0)];
        attributes[0] = Part.Slot(slot);
        attributes[1] = Attr("data-readonly", () => state.ReadOnly.Value ? "" : null);
        if (caller is not null) Array.Copy(caller, 0, attributes, 2, caller.Length);
        return attributes;
    }
}

/// <summary>
/// A numeric text input with spin-button behavior (modeled on Kobalte's
/// <c>NumberField.Root</c> + <c>SpinButton</c>, following the WAI-ARIA spinbutton pattern): a
/// <c>&lt;div role="group"&gt;</c> that provides the state its parts share — a
/// <see cref="FormControlState"/> (input id, flags, description/error registration) plus the
/// ownable numeric value — and renders <see cref="NumberFieldLabel"/>,
/// <see cref="NumberFieldInput"/>, <see cref="NumberFieldIncrement"/>/
/// <see cref="NumberFieldDecrement"/>, <see cref="NumberFieldDescription"/> and
/// <see cref="NumberFieldError"/> around it. While <see cref="Name"/> is set the root also
/// renders the hidden form input itself (<c>data-slot="number-field-hidden-input"</c>).
/// </summary>
/// <remarks>
/// <para>
/// <see cref="Id"/> is the <em>input's</em> id, not the wrapper's (as in <see cref="FormControl"/>
/// and <see cref="TextField"/>): the label's <c>for</c> and the derived
/// <c>&lt;id&gt;-label</c> / <c>&lt;id&gt;-description</c> / <c>&lt;id&gt;-error</c> ids hang off
/// it, and the wrapper element itself gets no <c>id</c> from this prop. When <see cref="Id"/>
/// is null the root generates one with <c>UseId("number-field")</c>.
/// </para>
/// <para>
/// The value is an ownable triple (<see cref="Value"/>/<see cref="DefaultValue"/>/
/// <see cref="OnValueChange"/>) with null as the empty field. Editing keeps raw text in the
/// input; a commit (blur or Enter) parses it, clamps it to [<see cref="Min"/>,
/// <see cref="Max"/>], snaps it to the <see cref="Step"/> grid anchored at the minimum (or 0)
/// and reports it; invalid text reverts and reports nothing, Escape reverts, and empty text
/// commits the empty value. ArrowUp/ArrowDown step by <see cref="Step"/>,
/// PageUp/PageDown by <see cref="LargeStep"/>, Home/End jump to the bounds; every key press
/// commits through the user-change path. Every part publishes <c>data-disabled</c>,
/// <c>data-required</c>, <c>data-invalid</c> and <c>data-readonly</c>.
/// </para>
/// <para>
/// Deviations from Kobalte: no <c>as</c> polymorphism (library-wide v1 decision) — the root is
/// always a <c>&lt;div&gt;</c> and the input always an <c>&lt;input type="text"&gt;</c>. There
/// is no Intl/locale formatting, no <c>format</c> flag, no separate formatted-string and raw
/// numeric values and no <c>allowedInput</c> pattern: parsing and formatting are the
/// <see cref="Parse"/>/<see cref="Format"/> delegates with culture-free ASCII defaults (no
/// ICU or culture data is used; pass delegates for other cultures). The value-change callback
/// follows the library convention (<see cref="OnValueChange"/>, not Kobalte's
/// <c>onChange</c>), <see cref="LargeStep"/> defaults to 10 outright (Kobalte defaults to
/// ten times <see cref="Step"/>), there is no wheel stepping (the framework's events carry
/// no wheel delta, so the direction cannot be known), no <c>validationState</c> enum or
/// <c>Form</c> error distribution yet (<see cref="Invalid"/> is a <see cref="Prop{T}"/> bool,
/// so no <c>data-valid</c> is published — see <see cref="FormControlState"/>), the error part
/// is named <see cref="NumberFieldError"/> (Kobalte's <c>ErrorMessage</c>), the spin buttons
/// are named <see cref="NumberFieldIncrement"/>/<see cref="NumberFieldDecrement"/> (Kobalte's
/// <c>IncrementTrigger</c>/<c>DecrementTrigger</c>), the hidden input is rendered by the root
/// when <see cref="Name"/> is set rather than being a separate part, and a form reset does not
/// restore <see cref="DefaultValue"/>. A part used outside a <see cref="NumberField"/> throws
/// the context error (<c>No value provided for context
/// 'NetWasm.UI.BareComponents.NumberField'</c>).
/// </para>
/// </remarks>
public sealed class NumberField : Component
{
    /// <summary>
    /// The input's id. Null (the default) generates one with <c>UseId("number-field")</c>; the
    /// label, description and error ids derive from it as <c>&lt;id&gt;-label</c>,
    /// <c>&lt;id&gt;-description</c> and <c>&lt;id&gt;-error</c>.
    /// </summary>
    /// <remarks>
    /// Deviation from Kobalte, whose root <c>id</c> belongs to the wrapper element (the input id
    /// is <c>&lt;id&gt;-input</c>): here, as in <see cref="FormControl"/>, the id belongs to the
    /// input, so a label's <c>for</c> needs no separate input id.
    /// </remarks>
    public string? Id { get; set; }

    /// <summary>The controlled numeric value; null is the empty field. When given, the caller owns the signal and writes it back (typically from <see cref="OnValueChange"/>); the component never writes it.</summary>
    public Signal<double?>? Value { get; set; }

    /// <summary>The initial numeric value when uncontrolled (<see cref="Value"/> is null). Defaults to empty (null).</summary>
    public double? DefaultValue { get; set; }

    /// <summary>Called with the new value on user commits and steps only — never when the caller writes <see cref="Value"/>.</summary>
    /// <remarks>
    /// Deviation from Kobalte's naming: Kobalte calls this <c>onChange</c>; this library's
    /// convention is <c>OnValueChange</c> (see <c>AGENTS.md</c>).
    /// </remarks>
    public Action<double?>? OnValueChange { get; set; }

    /// <summary>The smallest allowed value. Null (the default) publishes no minimum (<c>aria-valuemin</c> absent, Home is a no-op, clamping has no lower bound) and anchors the step grid at 0. Commits clamp and snap into range.</summary>
    public Prop<double?> Min { get; set; } = new Prop<double?>((double?)null);

    /// <summary>The largest allowed value. Null (the default) publishes no maximum (<c>aria-valuemax</c> absent, End is a no-op, clamping has no upper bound). Commits clamp and snap into range.</summary>
    public Prop<double?> Max { get; set; } = new Prop<double?>((double?)null);

    /// <summary>The increment step for ArrowUp/ArrowDown and the spin buttons. 1 by default. Values that are not positive and finite count as 1.</summary>
    public Prop<double> Step { get; set; } = 1;

    /// <summary>The increment step for PageUp/PageDown. 10 by default (deviation: Kobalte defaults to ten times <see cref="Step"/>). Values that are not positive and finite count as ten steps.</summary>
    public Prop<double> LargeStep { get; set; } = 10;

    /// <summary>Whether the field is disabled. Publishes <c>data-disabled</c> on the root and every part, disables the input and the spin buttons, and blocks commits and steps.</summary>
    public Prop<bool> Disabled { get; set; } = false;

    /// <summary>Whether the field is required. Publishes <c>data-required</c> on the root and every part and marks the (focusable) spinbutton input required; the hidden form input deliberately carries no native <c>required</c> (it is <c>aria-hidden</c> and out of the tab order, so the spinbutton's <c>required</c>/<c>aria-required</c> owns the message).</summary>
    public Prop<bool> Required { get; set; } = false;

    /// <summary>Whether the field is read-only. Publishes <c>data-readonly</c> on the root and every part, marks the input read-only, and blocks commits and steps (the value stays readable and focusable).</summary>
    public Prop<bool> ReadOnly { get; set; } = false;

    /// <summary>Whether the field is invalid. Publishes <c>data-invalid</c> on the root and every part and <c>aria-invalid</c> on the input; the caller renders <see cref="NumberFieldError"/> while invalid.</summary>
    public Prop<bool> Invalid { get; set; } = false;

    /// <summary>
    /// The hidden form input's <c>name</c>, used when submitting an HTML form (its value is the
    /// committed value formatted with the culture-free default formatter). When set, the root
    /// renders the hidden input (<c>data-slot="number-field-hidden-input"</c>); when null it
    /// renders none.
    /// </summary>
    /// <remarks>
    /// Deviation from Kobalte, where <c>name</c> goes on the separate <c>HiddenInput</c> part:
    /// here the root renders it automatically (as <see cref="Rating"/> does), so form
    /// submission needs no extra part.
    /// </remarks>
    public string? Name { get; set; }

    /// <summary>
    /// Parses edited text (already trimmed) on commit. Null (the default) uses the
    /// culture-free ASCII parser (<see cref="NumberFieldState.DefaultParse"/>: digits, an
    /// optional sign, one decimal point — no grouping, no exponent). Return null (or NaN) for
    /// text that is not a number: the commit then reverts and reports nothing. Pass a parser
    /// for other cultures or notations; no ICU/culture data is used by default.
    /// </summary>
    public Func<string, double?>? Parse { get; set; }

    /// <summary>
    /// Formats the committed value for display (and <c>aria-valuetext</c>). Null (the default)
    /// uses the culture-free formatter (<see cref="NumberFieldState.DefaultFormat"/>:
    /// invariant digits, trailing fraction zeros trimmed, capped at ten fraction digits —
    /// a magnitude below 1e-10 formats as <c>"0"</c> there). <c>aria-valuenow</c> and the hidden
    /// form input always use the default formatter so they stay machine-readable. Pass a
    /// formatter for other cultures; no ICU/culture data is used by default.
    /// </summary>
    public Func<double, string>? Format { get; set; }

    /// <summary>The field's parts: label, input, spin buttons, description and error, in any order.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var explicitId = Id;
        var inputId = string.IsNullOrEmpty(explicitId) ? UseId("number-field") : explicitId!;
        var form = new FormControlState(inputId, Required, Disabled, Invalid);
        var state = new NumberFieldState(
            form,
            new Controllable<double?>(Value, DefaultValue),
            OnValueChange,
            Min,
            Max,
            Step,
            LargeStep,
            ReadOnly,
            Name,
            Parse,
            Format);
        Provide(FormControlState.Context, form);
        Provide(NumberFieldState.Context, state);

        Content hidden = string.IsNullOrEmpty(Name)
            ? Spread()
            : Input(
                Attr("type", "text"),
                Part.Slot("number-field-hidden-input"),
                Attr("tabindex", "-1"),
                Attr("aria-hidden", "true"),
                Style(SwitchState.VisuallyHiddenStyle),
                Attr("name", () => state.Name),
                Value(() =>
                {
                    var current = state.ValueState.Value;
                    return current.HasValue ? state.FormatRaw(current.Value) : "";
                }),
                Attr("disabled", () => form.Disabled.Value ? "" : null),
                Attr("readonly", () => state.ReadOnly.Value ? "" : null),
                NumberFieldData.Dataset(state));

        return Div(
            Part.Slot("number-field"),
            Attr("role", "group"),
            NumberFieldData.Dataset(state),
            Splat(Attributes),
            ChildContent is null ? Spread() : ChildContent,
            hidden);
    }
}

/// <summary>
/// The label that names the field: the shared <see cref="FormControlLabel"/> (native
/// <c>&lt;label&gt;</c>, <c>for</c> at the input, own id <c>&lt;id&gt;-label</c>, required
/// indicator) re-marked as <c>data-slot="number-field-label"</c> and carrying the
/// number-field dataset (including <c>data-readonly</c>). Must be used inside a
/// <see cref="NumberField"/> (using it outside throws the context error).
/// </summary>
public sealed class NumberFieldLabel : Component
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
        var state = Use(NumberFieldState.Context);
        return new FormControlLabel
        {
            ChildContent = ChildContent,
            RequiredIndicator = RequiredIndicator,
            Attributes = NumberFieldData.LabelAttributes(state, "number-field-label", Attributes),
        }.Render();
    }
}

/// <summary>
/// The description that gives the user more information on the field: the shared
/// <see cref="FormControlDescription"/> (id <c>&lt;id&gt;-description</c>) re-marked as
/// <c>data-slot="number-field-description"</c>. While rendered it registers itself, so the
/// input's <c>aria-describedby</c> references it. Must be used inside a
/// <see cref="NumberField"/> (using it outside throws the context error).
/// </summary>
public sealed class NumberFieldDescription : Component
{
    /// <summary>The description's text/content.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var state = Use(NumberFieldState.Context);
        return new FormControlDescription
        {
            ChildContent = ChildContent,
            Attributes = NumberFieldData.LabelAttributes(state, "number-field-description", Attributes),
        }.Render();
    }
}

/// <summary>
/// The error message that tells the user how to fix the field: the shared
/// <see cref="FormControlError"/> (id <c>&lt;id&gt;-error</c>, <c>role="alert"</c>) re-marked as
/// <c>data-slot="number-field-error"</c>. While rendered it registers itself, so the input's
/// <c>aria-describedby</c> references it; the caller controls its presence (typically
/// <c>@if (invalid)</c>). Must be used inside a <see cref="NumberField"/> (using it outside
/// throws the context error).
/// </summary>
/// <remarks>
/// Deviation from Kobalte's naming: Kobalte calls this part <c>ErrorMessage</c>; this library
/// uses <see cref="NumberFieldError"/> to match <see cref="FormControlError"/>.
/// </remarks>
public sealed class NumberFieldError : Component
{
    /// <summary>The error message's text/content.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var state = Use(NumberFieldState.Context);
        return new FormControlError
        {
            ChildContent = ChildContent,
            Attributes = NumberFieldData.LabelAttributes(state, "number-field-error", Attributes),
        }.Render();
    }
}

/// <summary>
/// The spinbutton input of a <see cref="NumberField"/>: a native
/// <c>&lt;input type="text" inputmode="decimal" role="spinbutton"&gt;</c> with id,
/// <c>disabled</c>/<c>required</c>/<c>readonly</c> and
/// <c>aria-invalid</c>/<c>aria-required</c>/<c>aria-disabled</c>/<c>aria-readonly</c>/
/// <c>aria-describedby</c> wired from the field state, <c>aria-valuemin</c>/<c>aria-valuemax</c>
/// while bounds are set, and <c>aria-valuenow</c>/<c>aria-valuetext</c> only while a value
/// exists. Typing edits raw text only; blur and Enter commit (parse, clamp, snap, format),
/// Escape reverts. ArrowUp/ArrowDown step by <see cref="NumberField.Step"/>,
/// PageUp/PageDown by <see cref="NumberField.LargeStep"/>, Home/End jump to the bounds —
/// each committing through the user-change path (modified keys with Ctrl/Meta/Alt/Shift are
/// left to the browser). Must be used inside a <see cref="NumberField"/> (using it outside
/// throws the context error).
/// </summary>
/// <remarks>
/// Deviations from Kobalte: there is no wheel stepping (the framework's events carry no
/// wheel delta, so the direction cannot be known) and no live-announcer value announcements
/// (a later phase); <c>aria-valuemin</c>/<c>aria-valuemax</c> are published only while the
/// corresponding bound is set (Kobalte publishes its safe-integer defaults);
/// <c>aria-valuenow</c> uses the culture-free default formatter, whose ten-fraction-digit
/// cap formats a magnitude below 1e-10 as <c>"0"</c>, so for such tiny values
/// <c>aria-valuenow</c> (and the hidden form input) can read <c>0</c> while the value
/// signal holds the tiny number — see <see cref="NumberFieldState.DefaultFormat"/>.
/// Extra input
/// attributes (<c>placeholder</c>, …) go through the caller's attributes, splatted after the
/// component's own, so a caller <c>type</c> or <c>value</c> attribute wins.
/// </remarks>
public sealed class NumberFieldInput : Component
{
    protected override Node Build()
    {
        var state = Use(NumberFieldState.Context);
        var form = state.Form;
        var element = Input(
            Id(form.InputId),
            Attr("type", "text"),
            Attr("inputmode", "decimal"),
            Attr("autocomplete", "off"),
            Attr("autocorrect", "off"),
            Attr("spellcheck", "false"),
            Attr("role", "spinbutton"),
            Part.Slot("number-field-input"),
            Value(() => state.DisplayText()),
            Attr("disabled", () => form.Disabled.Value ? "" : null),
            Attr("required", () => form.Required.Value ? "" : null),
            Attr("readonly", () => state.ReadOnly.Value ? "" : null),
            Attr("aria-valuemin", () =>
            {
                var min = state.Min.Value;
                return min.HasValue ? state.FormatRaw(min.Value) : null;
            }),
            Attr("aria-valuemax", () =>
            {
                var max = state.Max.Value;
                return max.HasValue ? state.FormatRaw(max.Value) : null;
            }),
            Attr("aria-valuenow", () =>
            {
                var current = state.ValueState.Value;
                return current.HasValue ? state.FormatRaw(current.Value) : null;
            }),
            Attr("aria-valuetext", () =>
            {
                var current = state.ValueState.Value;
                return current.HasValue ? state.FormatDisplay(current.Value) : null;
            }),
            Attr("aria-invalid", () => form.AriaInvalid()),
            Attr("aria-required", () => form.AriaRequired()),
            Attr("aria-disabled", () => form.Disabled.Value ? "true" : null),
            Attr("aria-readonly", () => state.ReadOnly.Value ? "true" : null),
            Attr("aria-describedby", () => form.DescribedBy()),
            NumberFieldData.Dataset(state),
            Splat(Attributes),
            OnInput(e => state.HandleInput(e.Value)),
            On("focus", () => state.HandleFocus()),
            OnBlur(_ => state.HandleBlur()),
            OnKeyDown(e =>
            {
                if (e.Key == "Enter")
                {
                    state.Commit();
                    return;
                }

                if (e.Key == "Escape")
                {
                    state.Revert();
                    return;
                }

                if (e.Ctrl || e.Meta || e.Alt || e.Shift) return;
                switch (e.Key)
                {
                    case "ArrowUp":
                    case "Up":
                        state.Vary(state.EffectiveStep());
                        break;
                    case "ArrowDown":
                    case "Down":
                        state.Vary(-state.EffectiveStep());
                        break;
                    case "PageUp":
                        state.Vary(state.EffectiveLargeStep());
                        break;
                    case "PageDown":
                        state.Vary(-state.EffectiveLargeStep());
                        break;
                    case "Home":
                        state.GoToMin();
                        break;
                    case "End":
                        state.GoToMax();
                        break;
                }
            }));
        state.InputElement = element;
        OnCleanup(() =>
        {
            if (ReferenceEquals(state.InputElement, element)) state.InputElement = null;
        });
        return element;
    }
}

/// <summary>The shared builder behind <see cref="NumberFieldIncrement"/> and <see cref="NumberFieldDecrement"/>.</summary>
internal static class NumberFieldVaryButton
{
    /// <summary>Builds one spin button: a native <c>&lt;button type="button" tabindex="-1"&gt;</c> that steps the value by one step and returns focus to the input.</summary>
    /// <param name="state">The shared number-field state.</param>
    /// <param name="increment">Whether this button increments (true) or decrements (false).</param>
    /// <param name="label">The button's accessible name (<c>aria-label</c>).</param>
    /// <param name="caller">The part's caller attributes.</param>
    /// <param name="content">The button's content slot, or null.</param>
    public static Node Build(NumberFieldState state, bool increment, string label, Content[] caller, Slot? content) =>
        Html.Button(
            Attr("type", "button"),
            Attr("tabindex", "-1"),
            Part.Slot(increment ? "number-field-increment" : "number-field-decrement"),
            Attr("aria-label", label),
            Attr("aria-controls", state.Form.InputId),
            Attr("disabled", () => state.Form.Disabled.Value || (increment ? state.AtMax() : state.AtMin()) ? "" : null),
            NumberFieldData.Dataset(state),
            Splat(caller),
            OnClick(() =>
            {
                state.Vary(increment ? state.EffectiveStep() : -state.EffectiveStep());
                state.InputElement?.Focus();
            }),
            content is null ? Spread() : content);
}

/// <summary>
/// The increment spin button of a <see cref="NumberField"/>: a native
/// <c>&lt;button type="button" tabindex="-1"&gt;</c> (not a tab stop — clicking it steps the
/// value by <see cref="NumberField.Step"/> and returns focus to the input) with
/// <c>aria-controls</c> at the input, disabled while the field is disabled or stepping up
/// would leave the (normalized) value unchanged — at the maximum, at the top grid point
/// below an off-grid maximum, or off-grid near the bound (see
/// <see cref="NumberFieldState.AtMax"/>). Must be used inside a <see cref="NumberField"/>
/// (using it outside throws the context error).
/// </summary>
/// <remarks>
/// Deviation from Kobalte's naming: Kobalte calls this part <c>IncrementTrigger</c>; this
/// library uses <see cref="NumberFieldIncrement"/>.
/// </remarks>
public sealed class NumberFieldIncrement : Component
{
    /// <summary>The button's accessible name. Null (the default) resolves through the nearest <see cref="I18nProvider"/> under <see cref="I18nKeys.NumberFieldIncrease"/> (English <c>"Increase"</c>); a caller <c>aria-label</c> attribute wins over it.</summary>
    public string? Label { get; set; }

    /// <summary>The button's content (for example a + glyph or icon).</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var state = Use(NumberFieldState.Context);
        return NumberFieldVaryButton.Build(state, true, Label ?? I18n.Translate(I18nKeys.NumberFieldIncrease, "Increase"), Attributes, ChildContent);
    }
}

/// <summary>
/// The decrement spin button of a <see cref="NumberField"/>: a native
/// <c>&lt;button type="button" tabindex="-1"&gt;</c> (not a tab stop — clicking it steps the
/// value down by <see cref="NumberField.Step"/> and returns focus to the input) with
/// <c>aria-controls</c> at the input, disabled while the field is disabled or stepping down
/// would leave the (normalized) value unchanged — at the minimum, at the bottom grid point
/// above an off-grid minimum, or off-grid near the bound (see
/// <see cref="NumberFieldState.AtMin"/>). Must be used inside a <see cref="NumberField"/>
/// (using it outside throws the context error).
/// </summary>
/// <remarks>
/// Deviation from Kobalte's naming: Kobalte calls this part <c>DecrementTrigger</c>; this
/// library uses <see cref="NumberFieldDecrement"/>.
/// </remarks>
public sealed class NumberFieldDecrement : Component
{
    /// <summary>The button's accessible name. Null (the default) resolves through the nearest <see cref="I18nProvider"/> under <see cref="I18nKeys.NumberFieldDecrease"/> (English <c>"Decrease"</c>); a caller <c>aria-label</c> attribute wins over it.</summary>
    public string? Label { get; set; }

    /// <summary>The button's content (for example a − glyph or icon).</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var state = Use(NumberFieldState.Context);
        return NumberFieldVaryButton.Build(state, false, Label ?? I18n.Translate(I18nKeys.NumberFieldDecrease, "Decrease"), Attributes, ChildContent);
    }
}
