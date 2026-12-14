using System;
using NetWasm.UI;
using NetWasm.UI.BareComponents.Internal;
using NetWasm.UI.Reactive;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents.Forms;

/// <summary>
/// What the parts of a <see cref="TextField"/> (and of <see cref="PasswordInput"/> and
/// <see cref="Search"/>, which reuse this state) share: the <see cref="FormControlState"/> every
/// field part hangs off (input id, required/disabled/invalid flags, rendered description/error
/// registrations), the ownable text value (see <see cref="Internal.Controllable{T}"/>), the
/// read-only flag and the input <c>name</c> the root does not keep in the form-control state, plus
/// the password/search extras the matching root fills in. Internal: callers talk to the parts
/// only, and a part used outside its root throws when it reads this context (or, for a part of
/// the wrong family, when it checks <see cref="Kind"/>).
/// </summary>
/// <remarks>
/// Modeled on Kobalte's <c>text-field-context</c> (value + input ref + input handler) merged with
/// its form-control context. The input element handle is kept so a sibling part (the search
/// clear button) can return focus to the input after acting.
/// </remarks>
internal sealed class TextFieldState
{
    /// <summary>The context the roots provide and their parts read.</summary>
    public static readonly Context<TextFieldState> Context = new("NetWasm.UI.BareComponents.TextField");

    /// <summary><see cref="Kind"/> of a <see cref="TextField"/> root.</summary>
    public const string KindTextField = "text-field";

    /// <summary><see cref="Kind"/> of a <see cref="PasswordInput"/> root.</summary>
    public const string KindPasswordInput = "password-input";

    /// <summary><see cref="Kind"/> of a <see cref="Search"/> root.</summary>
    public const string KindSearch = "search";

    private readonly Signal<int> inputSync = new(0);
    private readonly Signal<bool> capsLock = new(false);

    /// <summary>
    /// Creates the shared state for one field.
    /// </summary>
    /// <param name="kind">Which root created the state (<see cref="KindTextField"/>, <see cref="KindPasswordInput"/> or <see cref="KindSearch"/>).</param>
    /// <param name="form">The shared form-control wiring (input id and the required/disabled/invalid flags).</param>
    /// <param name="value">The ownable text value.</param>
    /// <param name="onValueChange">Called with the new text on user edits only, or <see langword="null"/>.</param>
    /// <param name="readOnly">Whether the field is read-only (reactive).</param>
    /// <param name="name">The input's <c>name</c>, published on the input part.</param>
    /// <param name="visible">The ownable password visibility, for a password root.</param>
    /// <param name="onVisibleChange">Called when the visibility changes by a user toggle, or <see langword="null"/>.</param>
    /// <param name="onSearch">Called with the current text when a search is submitted (Enter), for a search root.</param>
    public TextFieldState(
        string kind,
        FormControlState form,
        Controllable<string> value,
        Action<string>? onValueChange,
        Prop<bool> readOnly,
        string? name,
        Controllable<bool>? visible = null,
        Action<bool>? onVisibleChange = null,
        Action<string>? onSearch = null)
    {
        Kind = kind;
        Form = form;
        ValueState = value;
        OnValueChange = onValueChange;
        ReadOnly = readOnly;
        Name = name;
        VisibleState = visible;
        OnVisibleChange = onVisibleChange;
        OnSearch = onSearch;
    }

    /// <summary>Which root created this state: <see cref="KindTextField"/>, <see cref="KindPasswordInput"/> or <see cref="KindSearch"/>.</summary>
    public string Kind { get; }

    /// <summary>The shared form-control wiring: input id, flags and description/error registrations.</summary>
    public FormControlState Form { get; }

    /// <summary>The ownable text value (controlled signal or one seeded from the default).</summary>
    public Controllable<string> ValueState { get; }

    /// <summary>The value-change callback, fired only for user edits.</summary>
    public Action<string>? OnValueChange { get; }

    /// <summary>Whether the field is read-only. Read inside a reactive lambda to follow the root's prop.</summary>
    public Prop<bool> ReadOnly { get; }

    /// <summary>The input's <c>name</c> for form submission, as given to the root.</summary>
    public string? Name { get; }

    /// <summary>The ownable password visibility, present only under a <see cref="PasswordInput"/> root.</summary>
    public Controllable<bool>? VisibleState { get; }

    /// <summary>The visibility-change callback, fired only for user toggles.</summary>
    public Action<bool>? OnVisibleChange { get; }

    /// <summary>The search callback, fired with the current text on Enter under a <see cref="Search"/> root.</summary>
    public Action<string>? OnSearch { get; }

    /// <summary>
    /// Whether caps lock is believed to be on, from the password input's key heuristic (see
    /// <see cref="PasswordInputInput"/>). Read inside a reactive lambda for <c>data-caps-lock</c>.
    /// </summary>
    public Signal<bool> CapsLock => capsLock;

    /// <summary>The rendered input/textarea element, kept so a sibling part can focus it.</summary>
    public Element? InputElement { get; set; }

    /// <summary>
    /// Throws when <see cref="Kind"/> is not <paramref name="expected"/>, naming the part and the
    /// root it belongs to (the library's equivalent of Kobalte's <c>use*Context</c> errors).
    /// </summary>
    /// <param name="expected">The root kind the part belongs to.</param>
    /// <param name="partName">The part's component name, for the message.</param>
    public void RequireKind(string expected, string partName)
    {
        if (Kind == expected) return;
        throw new InvalidOperationException(
            "[NetWasm.UI.BareComponents]: `" + partName + "` must be used within a `" + KindName(expected) + "` component");
    }

    /// <summary>The root component name for a <see cref="Kind"/>.</summary>
    /// <param name="kind">One of the <c>Kind*</c> constants.</param>
    public static string KindName(string kind) =>
        kind == KindPasswordInput ? "PasswordInput" : kind == KindSearch ? "Search" : "TextField";

    /// <summary>
    /// The value the input element shows (tracked): the current text, plus the input-event sync
    /// counter so the binding also re-runs after an edit the caller rejected in controlled mode
    /// (the signal then never changed, and without the counter the typed text would linger in the
    /// DOM; Kobalte solves the same problem by re-syncing the input from an effect). Read inside
    /// the input's <c>Value</c> binding.
    /// </summary>
    public string DisplayValue()
    {
        _ = inputSync.Value;
        return ValueState.Value ?? "";
    }

    /// <summary>
    /// The user-edit path for an <c>input</c> event: ignored while disabled or read-only (a native
    /// control would not fire it, but a synthetic event still must not change the value), otherwise
    /// writes the uncontrolled signal and fires <see cref="OnValueChange"/> through
    /// <see cref="Internal.Controllable{T}.Set(T, Action{T})"/>. Always bumps the sync counter so a
    /// rejected controlled edit is re-synced into the DOM (see <see cref="DisplayValue"/>).
    /// </summary>
    /// <param name="value">The input's new text.</param>
    public void HandleInput(string? value)
    {
        if (!Form.Disabled.Value && !ReadOnly.Value)
        {
            ValueState.Set(value ?? "", OnValueChange);
        }

        inputSync.Value = inputSync.Peek() + 1;
    }

    /// <summary>Clears the text through the user-edit path (search clear / Escape): fires the callback when the text was non-empty.</summary>
    public void ClearValue() => HandleInput("");

    /// <summary>The current text without tracking, for event handlers (Enter-to-search).</summary>
    public string CurrentText() => ValueState.Signal.Peek() ?? "";

    /// <summary>
    /// Toggles the password visibility through the user-change path: ignored while disabled,
    /// otherwise flips the uncontrolled signal and fires <see cref="OnVisibleChange"/>.
    /// </summary>
    public void ToggleVisible()
    {
        if (VisibleState is null)
        {
            throw new InvalidOperationException(
                "[NetWasm.UI.BareComponents]: `PasswordInputToggle` must be used within a `PasswordInput` component");
        }

        if (Form.Disabled.Value) return;
        VisibleState.Set(!VisibleState.Signal.Peek(), OnVisibleChange);
    }

    /// <summary>
    /// The caps-lock heuristic's verdict for one keydown (see <see cref="PasswordInputInput"/>):
    /// a single ASCII letter whose case disagrees with Shift means caps lock is on. Updates
    /// <see cref="CapsLock"/>; non-letter keys (and multi-character key names) leave it unchanged,
    /// since they say nothing about the lock state.
    /// </summary>
    /// <param name="key">The keydown's <c>key</c> value.</param>
    /// <param name="shift">Whether Shift was held.</param>
    public void UpdateCapsLock(string? key, bool shift)
    {
        if (string.IsNullOrEmpty(key) || key!.Length != 1) return;
        var c = key[0];
        var upper = c >= 'A' && c <= 'Z';
        var lower = c >= 'a' && c <= 'z';
        if (!upper && !lower) return;
        capsLock.Value = upper != shift;
    }

    /// <summary>Clears the caps-lock belief (on blur: the lock state is re-derived from the next letter key).</summary>
    public void ClearCapsLock() => capsLock.Value = false;

    /// <summary>
    /// Formats an integer with an ASCII digit loop (no culture tables), for attribute values such
    /// as a textarea's <c>rows</c>.
    /// </summary>
    /// <param name="value">The integer to format.</param>
    public static string FormatInt(int value)
    {
        if (value == 0) return "0";
        var negative = value < 0;
        var remaining = negative ? -(long)value : value;
        var digits = new char[11];
        var at = digits.Length;
        while (remaining > 0)
        {
            digits[--at] = (char)('0' + (int)(remaining % 10));
            remaining /= 10;
        }

        if (negative) digits[--at] = '-';
        return new string(digits, at, digits.Length - at);
    }
}

/// <summary>
/// The <c>data-*</c> state every text-field-family part publishes: the form-control dataset
/// (<c>data-disabled</c>, <c>data-invalid</c>, <c>data-required</c>) plus <c>data-readonly</c>,
/// present as an empty attribute while the flag is set, absent while it is not. Placed before the
/// caller's splat, so a caller attribute of the same name wins.
/// </summary>
internal static class TextFieldData
{
    /// <summary>The part's state attributes for <paramref name="state"/> (reactive).</summary>
    /// <param name="state">The shared field state.</param>
    public static Content Dataset(TextFieldState state) =>
        Spread(
            FormControlData.Dataset(state.Form),
            Attr("data-readonly", () => state.ReadOnly.Value ? "" : null));

    /// <summary>
    /// The attributes a text-field label/description/error part forwards to the shared
    /// form-control part it renders: its own <c>data-slot</c> marker and <c>data-readonly</c>
    /// first (the inner part's splat applies them after its own, so the slot wins over
    /// <c>form-control-*</c>), then the caller's attributes (which in turn win).
    /// </summary>
    /// <param name="state">The shared field state.</param>
    /// <param name="slot">The part's slot name, for example <c>"text-field-label"</c>.</param>
    /// <param name="caller">The part's own caller attributes.</param>
    public static Content[] LabelAttributes(TextFieldState state, string slot, Content[]? caller = null)
    {
        var attributes = new Content[2 + (caller?.Length ?? 0)];
        attributes[0] = Part.Slot(slot);
        attributes[1] = Attr("data-readonly", () => state.ReadOnly.Value ? "" : null);
        if (caller is not null) Array.Copy(caller, 0, attributes, 2, caller.Length);
        return attributes;
    }
}

/// <summary>
/// A text input with shared field wiring (modeled on Kobalte's <c>TextField.Root</c>): a
/// <c>&lt;div role="group"&gt;</c> that provides the state its parts share (a
/// <see cref="FormControlState"/> with input id, flags and description/error registration,
/// plus the ownable text value) and renders <see cref="TextFieldLabel"/>,
/// <see cref="TextFieldInput"/> or
/// <see cref="TextFieldTextArea"/>, <see cref="TextFieldDescription"/> and
/// <see cref="TextFieldError"/> around it. <see cref="PasswordInput"/> and <see cref="Search"/>
/// reuse the same state with their own roots and input parts.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="Id"/> is the <em>input's</em> id, not the wrapper's (as in <see cref="FormControl"/>):
/// the label's <c>for</c> and the derived <c>&lt;id&gt;-label</c> / <c>&lt;id&gt;-description</c> /
/// <c>&lt;id&gt;-error</c> ids hang off it, and the wrapper element itself gets no <c>id</c> from this
/// prop. When <see cref="Id"/> is null the root generates one with <c>UseId("text-field")</c>.
/// </para>
/// <para>
/// Every part publishes <c>data-disabled</c>, <c>data-required</c>, <c>data-invalid</c> and
/// <c>data-readonly</c> (empty while the flag is set). Keyboard and focus behavior is the native
/// input's: the parts add no key handlers and never move focus.
/// </para>
/// <para>
/// Deviations from Kobalte: no <c>as</c> polymorphism (library-wide v1 decision): the root is
/// always a <c>&lt;div&gt;</c>, the input always an <c>&lt;input&gt;</c>, the textarea always a
/// <c>&lt;textarea&gt;</c>. There is no <c>validationState</c> enum and no <c>Form</c> error
/// distribution yet (<see cref="Invalid"/> is a <see cref="Prop{T}"/> bool, so no
/// <c>data-valid</c> is published; see <see cref="FormControlState"/>), the error part is named
/// <see cref="TextFieldError"/> (Kobalte's <c>ErrorMessage</c>, matching this library's
/// <see cref="FormControlError"/>), the textarea has no <c>autoResize</c>/<c>submitOnEnter</c>, and
/// a form reset does not restore <see cref="DefaultValue"/> (there is no form-reset listener in
/// NetWasm.UI; the uncontrolled signal keeps the typed text). A part used outside a
/// <see cref="TextField"/> throws the context error (<c>No value provided for context
/// 'NetWasm.UI.BareComponents.TextField'</c>).
/// </para>
/// </remarks>
public sealed class TextField : Component
{
    /// <summary>
    /// The input's id. Null (the default) generates one with <c>UseId("text-field")</c>; the
    /// label, description and error ids derive from it as <c>&lt;id&gt;-label</c>,
    /// <c>&lt;id&gt;-description</c> and <c>&lt;id&gt;-error</c>.
    /// </summary>
    /// <remarks>
    /// Deviation from Kobalte, whose root <c>id</c> belongs to the wrapper element (the input id
    /// is <c>&lt;id&gt;-input</c>): here, as in <see cref="FormControl"/>, the id belongs to the
    /// input, so a label's <c>for</c> needs no separate input id.
    /// </remarks>
    public string? Id { get; set; }

    /// <summary>The controlled text value. When given, the caller owns the signal and writes it back (typically from <see cref="OnValueChange"/>); the component never writes it.</summary>
    public Signal<string>? Value { get; set; }

    /// <summary>The initial text when uncontrolled (<see cref="Value"/> is null). Defaults to empty.</summary>
    public string DefaultValue { get; set; } = "";

    /// <summary>Called with the new text on user edits only; never when the caller writes <see cref="Value"/>.</summary>
    /// <remarks>
    /// Deviation from Kobalte's naming: Kobalte calls this <c>onChange</c>; this library's
    /// convention is <c>OnValueChange</c> (see <c>AGENTS.md</c>).
    /// </remarks>
    public Action<string>? OnValueChange { get; set; }

    /// <summary>Whether the field is disabled. Publishes <c>data-disabled</c> on the root and every part and disables the input.</summary>
    public Prop<bool> Disabled { get; set; } = false;

    /// <summary>Whether the field is required. Publishes <c>data-required</c> on the root and every part and marks the input required.</summary>
    public Prop<bool> Required { get; set; } = false;

    /// <summary>Whether the field is read-only. Publishes <c>data-readonly</c> on the root and every part and marks the input read-only.</summary>
    public Prop<bool> ReadOnly { get; set; } = false;

    /// <summary>Whether the field is invalid. Publishes <c>data-invalid</c> on the root and every part; the caller renders <see cref="TextFieldError"/> while invalid.</summary>
    public Prop<bool> Invalid { get; set; } = false;

    /// <summary>The input's <c>name</c>, used when submitting an HTML form. Null publishes no <c>name</c>.</summary>
    public string? Name { get; set; }

    /// <summary>The field's parts: label, input, description and error, in any order.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var explicitId = Id;
        var inputId = string.IsNullOrEmpty(explicitId) ? UseId("text-field") : explicitId!;
        var form = new FormControlState(inputId, Required, Disabled, Invalid);
        var state = new TextFieldState(
            TextFieldState.KindTextField,
            form,
            new Controllable<string>(Value, DefaultValue ?? ""),
            OnValueChange,
            ReadOnly,
            Name);
        Provide(FormControlState.Context, form);
        Provide(TextFieldState.Context, state);
        return Div(
            Part.Slot("text-field"),
            Attr("role", "group"),
            TextFieldData.Dataset(state),
            Splat(Attributes),
            ChildContent is null ? Spread() : ChildContent);
    }
}

/// <summary>
/// The label that names the field: the shared <see cref="FormControlLabel"/> (native
/// <c>&lt;label&gt;</c>, <c>for</c> at the input, own id <c>&lt;id&gt;-label</c>, required
/// indicator) re-marked as <c>data-slot="text-field-label"</c> and carrying the text-field
/// dataset (including <c>data-readonly</c>). Usable inside <see cref="TextField"/>,
/// <see cref="PasswordInput"/> and <see cref="Search"/>; outside them it throws the context error.
/// </summary>
public sealed class TextFieldLabel : Component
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
        var state = Use(TextFieldState.Context);
        return new FormControlLabel
        {
            ChildContent = ChildContent,
            RequiredIndicator = RequiredIndicator,
            Attributes = TextFieldData.LabelAttributes(state, "text-field-label", Attributes),
        }.Render();
    }
}

/// <summary>
/// The description that gives the user more information on the field: the shared
/// <see cref="FormControlDescription"/> (id <c>&lt;id&gt;-description</c>) re-marked as
/// <c>data-slot="text-field-description"</c>. While rendered it registers itself, so the input's
/// <c>aria-describedby</c> references it. Usable inside <see cref="TextField"/>,
/// <see cref="PasswordInput"/> and <see cref="Search"/>; outside them it throws the context error.
/// </summary>
public sealed class TextFieldDescription : Component
{
    /// <summary>The description's text/content.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var state = Use(TextFieldState.Context);
        return new FormControlDescription
        {
            ChildContent = ChildContent,
            Attributes = TextFieldData.LabelAttributes(state, "text-field-description", Attributes),
        }.Render();
    }
}

/// <summary>
/// The error message that tells the user how to fix the field: the shared
/// <see cref="FormControlError"/> (id <c>&lt;id&gt;-error</c>, <c>role="alert"</c>) re-marked as
/// <c>data-slot="text-field-error"</c>. While rendered it registers itself, so the input's
/// <c>aria-describedby</c> references it; the caller controls its presence (typically
/// <c>@if (invalid)</c>). Usable inside <see cref="TextField"/>, <see cref="PasswordInput"/> and
/// <see cref="Search"/>; outside them it throws the context error.
/// </summary>
/// <remarks>
/// Deviation from Kobalte's naming: Kobalte calls this part <c>ErrorMessage</c>; this library
/// uses <see cref="TextFieldError"/> to match <see cref="FormControlError"/>.
/// </remarks>
public sealed class TextFieldError : Component
{
    /// <summary>The error message's text/content.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var state = Use(TextFieldState.Context);
        return new FormControlError
        {
            ChildContent = ChildContent,
            Attributes = TextFieldData.LabelAttributes(state, "text-field-error", Attributes),
        }.Render();
    }
}

/// <summary>
/// The native <c>&lt;input&gt;</c> of a <see cref="TextField"/>: id, <c>name</c>, value (bound to
/// the field state as a DOM property), <c>disabled</c>/<c>required</c>/<c>readonly</c> and
/// <c>aria-invalid</c>/<c>aria-required</c>/<c>aria-disabled</c>/<c>aria-readonly</c>/
/// <c>aria-describedby</c> all follow the root's flags reactively, and edits fire the root's
/// <c>OnValueChange</c>. Must be used inside a <see cref="TextField"/> (using it inside a
/// <see cref="PasswordInput"/> or <see cref="Search"/> throws, as does using it outside any root).
/// </summary>
/// <remarks>
/// The label association is the native <c>for</c> on <see cref="TextFieldLabel"/>; no
/// <c>aria-labelledby</c> is published (see <see cref="FormControl"/>). Extra input attributes
/// (<c>placeholder</c>, <c>autocomplete</c>, <c>inputmode</c>, …) go through the caller's
/// attributes, splatted after the component's own, so a caller <c>type</c> or <c>value</c>
/// attribute wins over <see cref="Type"/> and the state binding.
/// </remarks>
public sealed class TextFieldInput : Component
{
    /// <summary>The input's <c>type</c> attribute (for example <c>"email"</c>, <c>"url"</c>, <c>"tel"</c>). <c>"text"</c> by default.</summary>
    public string Type { get; set; } = "text";

    protected override Node Build()
    {
        var state = Use(TextFieldState.Context);
        state.RequireKind(TextFieldState.KindTextField, "TextFieldInput");
        var form = state.Form;
        var element = Input(
            Id(form.InputId),
            Attr("type", string.IsNullOrEmpty(Type) ? "text" : Type),
            Part.Slot("text-field-input"),
            Attr("name", () => state.Name),
            Value(() => state.DisplayValue()),
            Attr("disabled", () => form.Disabled.Value ? "" : null),
            Attr("required", () => form.Required.Value ? "" : null),
            Attr("readonly", () => state.ReadOnly.Value ? "" : null),
            Attr("aria-invalid", () => form.AriaInvalid()),
            Attr("aria-required", () => form.AriaRequired()),
            Attr("aria-disabled", () => form.Disabled.Value ? "true" : null),
            Attr("aria-readonly", () => state.ReadOnly.Value ? "true" : null),
            Attr("aria-describedby", () => form.DescribedBy()),
            TextFieldData.Dataset(state),
            Splat(Attributes),
            OnInput(e => state.HandleInput(e.Value)));
        state.InputElement = element;
        OnCleanup(() =>
        {
            if (ReferenceEquals(state.InputElement, element)) state.InputElement = null;
        });
        return element;
    }
}

/// <summary>
/// The native <c>&lt;textarea&gt;</c> of a <see cref="TextField"/>, with the same wiring as
/// <see cref="TextFieldInput"/> (id, <c>name</c>, value binding, disabled/required/readonly,
/// ARIA flags, <c>aria-describedby</c>, edit callback) on a textarea. Must be used inside a
/// <see cref="TextField"/> (using it inside a <see cref="PasswordInput"/> or <see cref="Search"/>
/// throws, as does using it outside any root).
/// </summary>
/// <remarks>
/// Deviations from Kobalte: no <c>autoResize</c> (the textarea keeps the caller's CSS height) and
/// no <c>submitOnEnter</c> (Enter always inserts a newline, as in a native textarea).
/// </remarks>
public sealed class TextFieldTextArea : Component
{
    /// <summary>The textarea's <c>rows</c> attribute. Null publishes no <c>rows</c> (the browser default applies).</summary>
    public int? Rows { get; set; }

    protected override Node Build()
    {
        var state = Use(TextFieldState.Context);
        state.RequireKind(TextFieldState.KindTextField, "TextFieldTextArea");
        var form = state.Form;
        var rows = Rows;
        var element = Textarea(
            Id(form.InputId),
            Part.Slot("text-field-textarea"),
            Attr("rows", () => rows.HasValue ? TextFieldState.FormatInt(rows.Value) : null),
            Attr("name", () => state.Name),
            Value(() => state.DisplayValue()),
            Attr("disabled", () => form.Disabled.Value ? "" : null),
            Attr("required", () => form.Required.Value ? "" : null),
            Attr("readonly", () => state.ReadOnly.Value ? "" : null),
            Attr("aria-invalid", () => form.AriaInvalid()),
            Attr("aria-required", () => form.AriaRequired()),
            Attr("aria-disabled", () => form.Disabled.Value ? "true" : null),
            Attr("aria-readonly", () => state.ReadOnly.Value ? "true" : null),
            Attr("aria-describedby", () => form.DescribedBy()),
            TextFieldData.Dataset(state),
            Splat(Attributes),
            OnInput(e => state.HandleInput(e.Value)));
        state.InputElement = element;
        OnCleanup(() =>
        {
            if (ReferenceEquals(state.InputElement, element)) state.InputElement = null;
        });
        return element;
    }
}
