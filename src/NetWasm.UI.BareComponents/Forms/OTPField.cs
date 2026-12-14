using System;
using System.Collections.Generic;
using NetWasm.UI;
using NetWasm.UI.BareComponents.Internal;
using NetWasm.UI.Reactive;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents.Forms;

/// <summary>
/// What the parts of an <see cref="OTPField"/> share: the <see cref="FormControlState"/>
/// every field part hangs off (input id, required/disabled/invalid flags, rendered
/// description/error registrations), the ownable composed code, the slot count, the
/// character filter, the rendered slot inputs (so an edit can move focus), and the
/// completion tracking behind <see cref="OTPField.OnComplete"/>. Internal: callers talk to
/// the parts only, and a part used outside its root throws when it reads this context.
/// </summary>
/// <remarks>
/// Modeled on Kobalte's <c>otp-field-context</c> merged with its form-control context, with
/// the structural deviation documented on <see cref="OTPField"/>: Kobalte renders one
/// full-code input with invisible selection styling; here each slot is its own
/// single-character input and the composed value is the concatenation of the filled slots
/// (compact, so a caller-written value always fills slots from the first).
/// </remarks>
internal sealed class OtpFieldState
{
    /// <summary>The context the <see cref="OTPField"/> root provides and its parts read.</summary>
    public static readonly Context<OtpFieldState> Context = new("NetWasm.UI.BareComponents.OTPField");

    private readonly Signal<int> sync = new(0);
    private readonly Element?[] elements;
    private readonly Func<char, bool> allowed;
    private bool wasComplete;

    /// <summary>
    /// Creates the shared state for one OTP field.
    /// </summary>
    /// <param name="form">The shared form-control wiring (input id and the required/disabled/invalid flags).</param>
    /// <param name="value">The ownable composed code.</param>
    /// <param name="onValueChange">Called with the composed code on user edits only, or <see langword="null"/>.</param>
    /// <param name="onComplete">Called once when the code becomes complete, or <see langword="null"/>.</param>
    /// <param name="length">The number of slots (at least 1, normalized by the root).</param>
    /// <param name="readOnly">Whether the field is read-only (reactive).</param>
    /// <param name="name">The hidden input's <c>name</c> for form submission, as given to the root.</param>
    /// <param name="isAllowed">The character filter, or null for the default ASCII digits only.</param>
    public OtpFieldState(
        FormControlState form,
        Controllable<string> value,
        Action<string>? onValueChange,
        Action<string>? onComplete,
        int length,
        Prop<bool> readOnly,
        string? name,
        Func<char, bool>? isAllowed)
    {
        Form = form;
        ValueState = value;
        OnValueChange = onValueChange;
        OnComplete = onComplete;
        Length = length;
        ReadOnly = readOnly;
        Name = name;
        UsesDefaultFilter = isAllowed is null;
        allowed = isAllowed ?? DefaultAllowed;
        elements = new Element?[length];
        wasComplete = IsCompletePeek();
    }

    /// <summary>The shared form-control wiring: input id, flags and description/error registrations.</summary>
    public FormControlState Form { get; }

    /// <summary>The ownable composed code (controlled signal or one seeded from the default).</summary>
    public Controllable<string> ValueState { get; }

    /// <summary>The value-change callback, fired only for user edits.</summary>
    public Action<string>? OnValueChange { get; }

    /// <summary>The completion callback, fired once per transition into a complete code.</summary>
    public Action<string>? OnComplete { get; }

    /// <summary>The number of slots (at least 1).</summary>
    public int Length { get; }

    /// <summary>Whether the field is read-only. Read inside reactive lambdas to follow the root's prop.</summary>
    public Prop<bool> ReadOnly { get; }

    /// <summary>The hidden input's <c>name</c> for form submission, as given to the root.</summary>
    public string? Name { get; }

    /// <summary>Whether the default ASCII digit filter is in use (drives <c>inputmode="numeric"</c>; a custom filter drops the inputmode).</summary>
    public bool UsesDefaultFilter { get; }

    /// <summary>The default character filter: ASCII digits only (matching Kobalte's default <c>pattern="^\\d*$"</c>).</summary>
    /// <param name="c">The character to test.</param>
    public static bool DefaultAllowed(char c) =>
        c >= '0' && c <= '9';

    /// <summary>Whether <paramref name="c"/> may enter a slot.</summary>
    /// <param name="c">The character to test.</param>
    public bool IsAllowed(char c) => allowed(c);

    /// <summary>The current composed code truncated to <see cref="Length"/>, without tracking (for event handlers).</summary>
    public string CurrentPeek() => Truncate(ValueState.Signal.Peek());

    /// <summary>Whether the current code fills every slot, without tracking.</summary>
    public bool IsCompletePeek() => CurrentPeek().Length >= Length;

    /// <summary>Truncates a code to <see cref="Length"/> characters.</summary>
    /// <param name="code">The code to truncate.</param>
    public string Truncate(string? code)
    {
        if (string.IsNullOrEmpty(code)) return "";
        return code!.Length <= Length ? code : code.Substring(0, Length);
    }

    /// <summary>
    /// The character slot <paramref name="index"/> shows (tracked): the composed code's
    /// character there, or empty, plus the sync counter so the binding also re-runs after an
    /// edit the caller rejected in controlled mode. Read inside the input's value binding.
    /// </summary>
    /// <param name="index">The slot index.</param>
    public string SlotText(int index)
    {
        _ = sync.Value;
        var current = ValueState.Value ?? "";
        return index < current.Length ? current.Substring(index, 1) : "";
    }

    /// <summary>
    /// Whether slot <paramref name="index"/> is the tab stop (tracked): the first empty slot,
    /// or the last slot while the code is complete (roving tabindex — one tab stop for the
    /// field, focus still moves freely with the arrow keys).
    /// </summary>
    /// <param name="index">The slot index.</param>
    public bool IsTabStop(int index)
    {
        var current = ValueState.Value ?? "";
        var stop = current.Length < Length ? current.Length : Length - 1;
        return index == stop;
    }

    /// <summary>Records a rendered slot input. Called by <see cref="OtpFieldInput"/> while it builds; paired with <see cref="ClearElement"/> on cleanup.</summary>
    /// <param name="index">The slot index.</param>
    /// <param name="element">The slot's input element.</param>
    public void RegisterElement(int index, Element element)
    {
        if (index >= 0 && index < elements.Length) elements[index] = element;
    }

    /// <summary>Removes a slot input's registration (on cleanup), when it is still the registered element.</summary>
    /// <param name="index">The slot index.</param>
    /// <param name="element">The element being removed.</param>
    public void ClearElement(int index, Element element)
    {
        if (index >= 0 && index < elements.Length && ReferenceEquals(elements[index], element))
        {
            elements[index] = null;
        }
    }

    /// <summary>Moves focus to a slot input, when it is rendered.</summary>
    /// <param name="index">The slot index to focus (clamped by the caller).</param>
    public void FocusElement(int index)
    {
        if (index < 0 || index >= elements.Length) return;
        var element = elements[index];
        element?.Focus();
        element?.Select();
    }

    /// <summary>
    /// The completion watcher, run by an effect in the root: fires <see cref="OnComplete"/>
    /// once when the code becomes complete and not again until it changes away from complete.
    /// A code that starts complete does not fire (the initial state seeds
    /// <see cref="wasComplete"/>).
    /// </summary>
    public void CheckComplete()
    {
        var current = Truncate(ValueState.Value);
        var complete = current.Length >= Length;
        if (complete && !wasComplete)
        {
            OnComplete?.Invoke(current);
        }

        wasComplete = complete;
    }

    /// <summary>
    /// The input-event path for slot <paramref name="index"/>: filters the typed/pasted text
    /// through the character filter and ignored disallowed characters. One character fills
    /// (or replaces) the slot and advances focus; several characters (a paste or an autofill)
    /// distribute across the following slots and focus follows the filled position. Empty
    /// text does nothing (deletion is the key path's job, so a browser's input event after a
    /// Backspace keydown cannot clear twice). Ignored while disabled or read-only.
    /// </summary>
    /// <param name="index">The slot the event fired on.</param>
    /// <param name="text">The input's new text.</param>
    public void HandleInput(int index, string? text)
    {
        if (Form.Disabled.Value || ReadOnly.Value)
        {
            BumpSync();
            return;
        }

        if (string.IsNullOrEmpty(text))
        {
            BumpSync();
            return;
        }

        var filtered = Filter(text!);
        if (filtered.Length == 0)
        {
            BumpSync();
            return;
        }

        var current = CurrentPeek();
        string next;
        int focus;
        if (filtered.Length == 1)
        {
            next = SetSlot(current, index, filtered[0]);
            focus = index + 1;
        }
        else
        {
            var buffer = new List<char>(current.Length);
            for (var i = 0; i < current.Length; i++) buffer.Add(current[i]);
            for (var k = 0; k < filtered.Length; k++)
            {
                var position = index + k;
                if (position >= Length) break;
                if (position < buffer.Count) buffer[position] = filtered[k];
                else buffer.Add(filtered[k]);
            }

            next = new string(buffer.ToArray());
            focus = index + filtered.Length;
        }

        ApplyEdit(Truncate(next), focus);
    }

    /// <summary>
    /// The keydown path for slot <paramref name="index"/>: Backspace clears the slot or
    /// retreats-and-clears the previous one, Delete clears the slot, ArrowLeft/ArrowRight
    /// move focus, Home/End jump to the first/last slot. Edits are ignored while disabled or
    /// read-only (focus moves still work while read-only).
    /// </summary>
    /// <param name="index">The slot the key was pressed on.</param>
    /// <param name="key">The keydown's <c>key</c> value.</param>
    public void HandleKey(int index, string? key)
    {
        switch (key)
        {
            case "ArrowLeft":
                FocusElement(Math.Max(0, index - 1));
                break;
            case "ArrowRight":
                FocusElement(Math.Min(Length - 1, index + 1));
                break;
            case "Home":
                FocusElement(0);
                break;
            case "End":
                FocusElement(Length - 1);
                break;
            case "Backspace":
                if (Form.Disabled.Value || ReadOnly.Value) return;
                Backspace(index);
                break;
            case "Delete":
                if (Form.Disabled.Value || ReadOnly.Value) return;
                Delete(index);
                break;
        }
    }

    private void Backspace(int index)
    {
        var current = CurrentPeek();
        if (index < current.Length)
        {
            ApplyEdit(RemoveSlot(current, index), index);
        }
        else if (index > 0)
        {
            var previous = index - 1;
            var next = previous < current.Length ? RemoveSlot(current, previous) : current;
            ApplyEdit(next, previous);
        }
        else
        {
            BumpSync();
        }
    }

    private void Delete(int index)
    {
        var current = CurrentPeek();
        if (index < current.Length)
        {
            ApplyEdit(RemoveSlot(current, index), index);
        }
        else
        {
            BumpSync();
        }
    }

    /// <summary>
    /// The user-edit path: writes the uncontrolled signal and fires
    /// <see cref="OnValueChange"/> through <see cref="Internal.Controllable{T}.Set(T, Action{T})"/>,
    /// bumps the sync counter so a rejected controlled edit re-syncs the slot inputs, and
    /// moves focus to <paramref name="focusIndex"/> (clamped).
    /// </summary>
    /// <param name="next">The new composed code.</param>
    /// <param name="focusIndex">The slot to focus afterwards.</param>
    public void ApplyEdit(string next, int focusIndex)
    {
        ValueState.Set(next, OnValueChange);
        BumpSync();
        FocusElement(Math.Min(Math.Max(focusIndex, 0), Length - 1));
    }

    /// <summary>Re-runs the slot value bindings without editing (after a blocked attempt).</summary>
    public void BumpSync() => sync.Value = sync.Peek() + 1;

    private string Filter(string text)
    {
        var buffer = new List<char>(text.Length);
        for (var i = 0; i < text.Length; i++)
        {
            if (allowed(text[i])) buffer.Add(text[i]);
        }

        return new string(buffer.ToArray());
    }

    private static string SetSlot(string current, int index, char value)
    {
        if (index < current.Length)
        {
            var chars = current.ToCharArray();
            chars[index] = value;
            return new string(chars);
        }

        // At or past the end the code is compact: the character appends (there is no gap in
        // the composed value — see the class remarks).
        return current + value;
    }

    private static string RemoveSlot(string current, int index) =>
        current.Substring(0, index) + current.Substring(index + 1);
}

/// <summary>
/// The <c>data-*</c> state every OTP-field part publishes: the form-control dataset
/// (<c>data-disabled</c>, <c>data-invalid</c>, <c>data-required</c>) plus
/// <c>data-readonly</c>, present as an empty attribute while the flag is set, absent while it
/// is not. Placed before the caller's splat, so a caller attribute of the same name wins.
/// </summary>
internal static class OtpFieldData
{
    /// <summary>The part's state attributes for <paramref name="state"/> (reactive).</summary>
    /// <param name="state">The shared OTP-field state.</param>
    public static Content Dataset(OtpFieldState state) =>
        Spread(
            FormControlData.Dataset(state.Form),
            Attr("data-readonly", () => state.ReadOnly.Value ? "" : null));

    /// <summary>
    /// The attributes an OTP-field label/description/error part forwards to the shared
    /// form-control part it renders: its own <c>data-slot</c> marker and
    /// <c>data-readonly</c> first (the inner part's splat applies them after its own, so the
    /// slot wins over <c>form-control-*</c>), then the caller's attributes (which in turn win).
    /// </summary>
    /// <param name="state">The shared OTP-field state.</param>
    /// <param name="slot">The part's slot name, for example <c>"otp-field-label"</c>.</param>
    /// <param name="caller">The part's own caller attributes.</param>
    public static Content[] LabelAttributes(OtpFieldState state, string slot, Content[]? caller = null)
    {
        var attributes = new Content[2 + (caller?.Length ?? 0)];
        attributes[0] = Part.Slot(slot);
        attributes[1] = Attr("data-readonly", () => state.ReadOnly.Value ? "" : null);
        if (caller is not null) Array.Copy(caller, 0, attributes, 2, caller.Length);
        return attributes;
    }
}

/// <summary>
/// A one-time-code field of <see cref="Length"/> single-character slots (modeled on
/// Kobalte's <c>OTPField.Root</c>): a <c>&lt;div role="group"&gt;</c> that provides the
/// state its parts share — a <see cref="FormControlState"/> (input id, flags,
/// description/error registration) plus the ownable composed code — and renders
/// <see cref="OtpFieldLabel"/>, <see cref="OtpFieldInput"/> (the slots),
/// <see cref="OtpFieldHiddenInput"/>, <see cref="OtpFieldDescription"/> and
/// <see cref="OtpFieldError"/> around it.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="Id"/> is the <em>first slot input's</em> id, not the wrapper's (as in
/// <see cref="FormControl"/>): the label's <c>for</c> points at it and the derived
/// <c>&lt;id&gt;-label</c> / <c>&lt;id&gt;-description</c> / <c>&lt;id&gt;-error</c> ids hang
/// off it; the remaining slot ids are <c>&lt;id&gt;-2</c>, <c>&lt;id&gt;-3</c>, … and the
/// wrapper element itself gets no <c>id</c> from this prop. When <see cref="Id"/> is null the
/// root generates one with <c>UseId("otp-field")</c>.
/// </para>
/// <para>
/// Typing fills the slot and advances focus; Backspace clears the slot or retreats and
/// clears the previous one; Delete clears; ArrowLeft/ArrowRight and Home/End move focus; a
/// paste (or autofill) arriving as several characters in one input event distributes across
/// the slots. Disallowed characters (see <see cref="IsAllowed"/>) are ignored. One slot is
/// the tab stop (roving tabindex: the first empty slot, else the last). The value is an
/// ownable triple (<see cref="Value"/>/<see cref="DefaultValue"/>/
/// <see cref="OnValueChange"/>); <see cref="OnValueChange"/> fires for every user edit with
/// the composed code and <see cref="OnComplete"/> fires once when the code becomes complete.
/// </para>
/// <para>
/// Deviations from Kobalte: no <c>as</c> polymorphism (library-wide v1 decision) — the root
/// is always a <c>&lt;div&gt;</c>. Each slot is its own single-character <c>&lt;input&gt;</c>
/// (deliberately with no <c>maxlength</c> attribute: a <c>maxlength="1"</c> would truncate
/// a pasted or autofilled multi-character code before the input event, making paste
/// distribution unreachable in real browsers — <see cref="OtpFieldState.HandleInput"/>
/// enforces one character per slot instead)
/// rather than Kobalte's single full-code input with password-manager shifting and selection
/// styling: the single input's invisible-input presentation is a styling layer this library
/// does not ship, and per-slot inputs give each digit its own label (<c>"Digit N of M"</c>,
/// English until an <c>I18nProvider</c> exists) and focus target — named through
/// <c>aria-labelledby</c> (field label plus a visually hidden slot-name span) so the field
/// label is not lost, as the class remarks on <see cref="OtpFieldInput"/> describe. The composed value is
/// compact (filled slots concatenated), so typing past a gap appends at the end of the code.
/// There is no <c>pattern</c> string (the <see cref="IsAllowed"/> delegate replaces it; the
/// default allows ASCII digits only, matching Kobalte, and publishes
/// <c>inputmode="numeric"</c> only while that default filter is in use — a custom filter
/// drops the inputmode), no
/// <c>validationState</c> enum or <c>Form</c> error distribution yet (<see cref="Invalid"/>
/// is a <see cref="Prop{T}"/> bool, so no <c>data-valid</c> is published — see
/// <see cref="FormControlState"/>), the error part is named <see cref="OtpFieldError"/>
/// (Kobalte's <c>ErrorMessage</c>), the value callbacks follow the library convention
/// (<see cref="OnValueChange"/>, not Kobalte's <c>onChange</c>), paste distribution relies on
/// the input event carrying several characters (the slots carry no <c>maxlength</c>, so a
/// paste/autofill reaches the input event whole and distributes across slots; no
/// clipboard-text API is exposed), and a form reset does not restore
/// <see cref="DefaultValue"/>. A part used
/// outside an <see cref="OTPField"/> throws the context error (<c>No value provided for
/// context 'NetWasm.UI.BareComponents.OTPField'</c>).
/// </para>
/// </remarks>
public sealed class OTPField : Component
{
    /// <summary>
    /// The first slot input's id. Null (the default) generates one with
    /// <c>UseId("otp-field")</c>; the label, description and error ids derive from it as
    /// <c>&lt;id&gt;-label</c>, <c>&lt;id&gt;-description</c> and <c>&lt;id&gt;-error</c>, and the
    /// other slot ids are <c>&lt;id&gt;-2</c>, <c>&lt;id&gt;-3</c>, ….
    /// </summary>
    public string? Id { get; set; }

    /// <summary>The number of code slots. 6 by default; values below 1 count as 1. Read once at build (a plain prop).</summary>
    public int Length { get; set; } = 6;

    /// <summary>The controlled composed code. When given, the caller owns the signal and writes it back (typically from <see cref="OnValueChange"/>); the component never writes it. Displayed truncated to <see cref="Length"/>.</summary>
    public Signal<string>? Value { get; set; }

    /// <summary>The initial composed code when uncontrolled (<see cref="Value"/> is null). Defaults to empty.</summary>
    public string DefaultValue { get; set; } = "";

    /// <summary>Called with the composed code on user edits only — never when the caller writes <see cref="Value"/>.</summary>
    /// <remarks>
    /// Deviation from Kobalte's naming: Kobalte calls this <c>onChange</c>; this library's
    /// convention is <c>OnValueChange</c> (see <c>AGENTS.md</c>).
    /// </remarks>
    public Action<string>? OnValueChange { get; set; }

    /// <summary>Called with the composed code once when it becomes complete (every slot filled), and not again until the code changes away from complete and back. A code that starts complete does not fire on mount.</summary>
    public Action<string>? OnComplete { get; set; }

    /// <summary>Whether the field is disabled. Publishes <c>data-disabled</c> on the root and every part and disables every slot input; user edits are then ignored.</summary>
    public Prop<bool> Disabled { get; set; } = false;

    /// <summary>Whether the field is required. Publishes <c>data-required</c> on the root and every part and marks every slot input required.</summary>
    public Prop<bool> Required { get; set; } = false;

    /// <summary>Whether the field is read-only. Publishes <c>data-readonly</c> on the root and every part, marks the slot inputs read-only, and blocks edits (focus moves still work).</summary>
    public Prop<bool> ReadOnly { get; set; } = false;

    /// <summary>Whether the field is invalid. Publishes <c>data-invalid</c> on the root and every part and <c>aria-invalid</c> on every slot input; the caller renders <see cref="OtpFieldError"/> while invalid.</summary>
    public Prop<bool> Invalid { get; set; } = false;

    /// <summary>The hidden input's <c>name</c>, used when submitting an HTML form (the composed code is its value). Null publishes no <c>name</c> on <see cref="OtpFieldHiddenInput"/>.</summary>
    public string? Name { get; set; }

    /// <summary>
    /// Decides which characters may enter a slot. Null (the default) allows ASCII digits
    /// only (matching Kobalte) and publishes <c>inputmode="numeric"</c> on the slots; a custom filter replaces
    /// both (no <c>inputmode</c> is published then). Disallowed characters are ignored,
    /// including inside a paste.
    /// </summary>
    public Func<char, bool>? IsAllowed { get; set; }

    /// <summary>The field's parts: label, input, hidden input, description and error, in any order.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var length = Length < 1 ? 1 : Length;
        var explicitId = Id;
        var inputId = string.IsNullOrEmpty(explicitId) ? UseId("otp-field") : explicitId!;
        var form = new FormControlState(inputId, Required, Disabled, Invalid);
        var state = new OtpFieldState(
            form,
            new Controllable<string>(Value, DefaultValue ?? ""),
            OnValueChange,
            OnComplete,
            length,
            ReadOnly,
            Name,
            IsAllowed);
        Provide(FormControlState.Context, form);
        Provide(OtpFieldState.Context, state);
        // The completion watcher: reads the value for its lifetime (dispose with this root).
        _ = new Effect(() => state.CheckComplete());
        return Div(
            Part.Slot("otp-field"),
            Attr("role", "group"),
            OtpFieldData.Dataset(state),
            Splat(Attributes),
            ChildContent is null ? Spread() : ChildContent);
    }
}

/// <summary>
/// The label that names the field: the shared <see cref="FormControlLabel"/> (native
/// <c>&lt;label&gt;</c>, <c>for</c> at the first slot input, own id <c>&lt;id&gt;-label</c>,
/// required indicator) re-marked as <c>data-slot="otp-field-label"</c> and carrying the
/// OTP-field dataset (including <c>data-readonly</c>). Must be used inside an
/// <see cref="OTPField"/> (using it outside throws the context error).
/// </summary>
public sealed class OtpFieldLabel : Component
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
        var state = Use(OtpFieldState.Context);
        return new FormControlLabel
        {
            ChildContent = ChildContent,
            RequiredIndicator = RequiredIndicator,
            Attributes = OtpFieldData.LabelAttributes(state, "otp-field-label", Attributes),
        }.Render();
    }
}

/// <summary>
/// The description that gives the user more information on the field: the shared
/// <see cref="FormControlDescription"/> (id <c>&lt;id&gt;-description</c>) re-marked as
/// <c>data-slot="otp-field-description"</c>. While rendered it registers itself, so the slot
/// inputs' <c>aria-describedby</c> references it. Must be used inside an <see cref="OTPField"/>
/// (using it outside throws the context error).
/// </summary>
public sealed class OtpFieldDescription : Component
{
    /// <summary>The description's text/content.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var state = Use(OtpFieldState.Context);
        return new FormControlDescription
        {
            ChildContent = ChildContent,
            Attributes = OtpFieldData.LabelAttributes(state, "otp-field-description", Attributes),
        }.Render();
    }
}

/// <summary>
/// The error message that tells the user how to fix the field: the shared
/// <see cref="FormControlError"/> (id <c>&lt;id&gt;-error</c>, <c>role="alert"</c>) re-marked as
/// <c>data-slot="otp-field-error"</c>. While rendered it registers itself, so the slot
/// inputs' <c>aria-describedby</c> references it; the caller controls its presence (typically
/// <c>@if (invalid)</c>). Must be used inside an <see cref="OTPField"/> (using it outside
/// throws the context error).
/// </summary>
/// <remarks>
/// Deviation from Kobalte's naming: Kobalte calls this part <c>ErrorMessage</c>; this library
/// uses <see cref="OtpFieldError"/> to match <see cref="FormControlError"/>.
/// </remarks>
public sealed class OtpFieldError : Component
{
    /// <summary>The error message's text/content.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var state = Use(OtpFieldState.Context);
        return new FormControlError
        {
            ChildContent = ChildContent,
            Attributes = OtpFieldData.LabelAttributes(state, "otp-field-error", Attributes),
        }.Render();
    }
}

/// <summary>
/// The slot inputs of an <see cref="OTPField"/>: <see cref="OTPField.Length"/>
/// single-character <c>&lt;input&gt;</c>s (each <c>data-slot="otp-field-input"</c> with its
/// <c>data-index</c>), in a bare wrapper <c>&lt;span&gt;</c> that carries the caller's
/// attributes. Each slot has id <c>&lt;id&gt;</c> (first) or <c>&lt;id&gt;-2</c>,
/// <c>&lt;id&gt;-3</c>, …, <c>autocomplete="one-time-code"</c> on the
/// first slot (<c>"off"</c> on the rest), <c>inputmode="numeric"</c> while the default
/// character filter is in use, an English <c>aria-label</c> (<c>"Digit N of M"</c>) plus a
/// reactive <c>aria-labelledby</c> composing the field label's id (while a label part is
/// rendered) with a visually hidden span's id (<c>&lt;slot-id&gt;-name</c>, carrying the
/// same <c>"Digit N of M"</c> text), so the visible field label stays in each slot's
/// accessible name instead of being replaced by the slot name alone,
/// <c>aria-required</c>/<c>aria-invalid</c>/<c>aria-disabled</c>/<c>aria-readonly</c>/
/// <c>aria-describedby</c> from the field state, a roving <c>tabindex</c> (the first empty
/// slot, else the last), and its character bound to the composed code. Typing fills and
/// advances focus, Backspace clears or retreats, Delete clears, arrows/Home/End move focus,
/// and a multi-character input event (paste/autofill) distributes across slots. Must be used
/// inside an <see cref="OTPField"/> (using it outside throws the context error).
/// </summary>
/// <remarks>
/// Deviation from Kobalte: Kobalte's part is one full-code input; here the part renders all
/// slots itself (in a wrapper, because a component builds exactly one root node — the inputs
/// are the styled parts, each with <c>data-slot="otp-field-input"</c>). The per-slot
/// <c>aria-label</c> resolves through the nearest <see cref="I18nProvider"/> under
/// <see cref="I18nKeys.OtpDigit"/> (English <c>"Digit {0} of {1}"</c> by default). The slots carry no
/// <c>maxlength</c> attribute on purpose: it would truncate a pasted/autofilled
/// multi-character code before the input event, making paste distribution unreachable in
/// real browsers. <see cref="OtpFieldState.HandleInput"/> enforces one character per slot
/// instead (a single character fills its slot; several distribute).
/// </remarks>
public sealed class OtpFieldInput : Component
{
    protected override Node Build()
    {
        var state = Use(OtpFieldState.Context);
        var form = state.Form;
        var length = state.Length;
        var slots = new List<Content>();
        for (var i = 0; i < length; i++)
        {
            var index = i;
            var slotId = index == 0 ? form.InputId : form.InputId + "-" + TextFieldState.FormatInt(index + 1);
            var nameId = slotId + "-name";
            var nameText = I18n.Translate(I18nKeys.OtpDigit, "Digit {0} of {1}", TextFieldState.FormatInt(index + 1), TextFieldState.FormatInt(length));
            var element = Input(
                Id(slotId),
                Attr("type", "text"),
                Part.Slot("otp-field-input"),
                Attr("data-index", TextFieldState.FormatInt(index)),
                Attr("inputmode", () => state.UsesDefaultFilter ? "numeric" : null),
                Attr("autocomplete", index == 0 ? "one-time-code" : "off"),
                Attr("spellcheck", "false"),
                Attr("aria-label", nameText),
                Attr("aria-labelledby", () => form.SegmentLabelledBy(nameId)),
                Value(() => state.SlotText(index)),
                Attr("tabindex", () => state.IsTabStop(index) ? "0" : "-1"),
                Attr("disabled", () => form.Disabled.Value ? "" : null),
                Attr("required", () => form.Required.Value ? "" : null),
                Attr("readonly", () => state.ReadOnly.Value ? "" : null),
                Attr("aria-invalid", () => form.AriaInvalid()),
                Attr("aria-required", () => form.AriaRequired()),
                Attr("aria-disabled", () => form.Disabled.Value ? "true" : null),
                Attr("aria-readonly", () => state.ReadOnly.Value ? "true" : null),
                Attr("aria-describedby", () => form.DescribedBy()),
                OtpFieldData.Dataset(state),
                OnInput(e => state.HandleInput(index, e.Value)),
                OnKeyDown(e => state.HandleKey(index, e.Key)));
            state.RegisterElement(index, element);
            OnCleanup(() => state.ClearElement(index, element));
            slots.Add(Span(
                Id(nameId),
                Style(SwitchState.VisuallyHiddenStyle),
                Text(nameText)));
            slots.Add(element);
        }

        return Span(
            Splat(Attributes),
            Spread(slots.ToArray()));
    }
}

/// <summary>
/// The hidden form input of an <see cref="OTPField"/>: a visually hidden text input carrying
/// the composed code with the root's <see cref="OTPField.Name"/> for form submission. It is
/// always rendered (with no <c>name</c> attribute while the root sets none, so it submits
/// nothing then), <c>tabindex="-1"</c> and <c>aria-hidden="true"</c>. Must be used inside an
/// <see cref="OTPField"/> (using it outside throws the context error).
/// </summary>
/// <remarks>
/// Deviation from Kobalte, which has no hidden input (its single input is the field): the
/// per-slot inputs carry no <c>name</c>, so this part carries the code in a form. It
/// deliberately carries no native <c>required</c>: it is <c>aria-hidden</c> and out of the
/// tab order, so the focusable slot inputs' <c>required</c>/<c>aria-required</c> (and any
/// <c>Field&lt;T&gt;</c> validation) owns the required message.
/// </remarks>
public sealed class OtpFieldHiddenInput : Component
{
    protected override Node Build()
    {
        var state = Use(OtpFieldState.Context);
        var form = state.Form;
        return Input(
            Attr("type", "text"),
            Part.Slot("otp-field-hidden-input"),
            Attr("tabindex", "-1"),
            Attr("aria-hidden", "true"),
            Style(SwitchState.VisuallyHiddenStyle),
            Attr("name", () => state.Name),
            Value(() => state.Truncate(state.ValueState.Value)),
            Attr("disabled", () => form.Disabled.Value ? "" : null),
            Attr("readonly", () => state.ReadOnly.Value ? "" : null),
            OtpFieldData.Dataset(state),
            Splat(Attributes));
    }
}
