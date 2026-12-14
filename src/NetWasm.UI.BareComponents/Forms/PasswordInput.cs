using System;
using NetWasm.UI;
using NetWasm.UI.BareComponents.Internal;
using NetWasm.UI.Reactive;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents.Forms;

/// <summary>
/// A text field for entering a password, with a button to toggle its visibility (modeled on
/// Kobalte's <c>PasswordInput.Root</c>, which is a <see cref="TextField"/> with a visibility
/// toggle): a <c>&lt;div role="group"&gt;</c> providing the same text-field state as
/// <see cref="TextField"/> plus the ownable visibility, publishing <c>data-visible</c> and
/// <c>data-caps-lock</c> state alongside the field flags. Compose it with
/// <see cref="TextFieldLabel"/>, <see cref="PasswordInputInput"/>, <see cref="PasswordInputToggle"/>,
/// <see cref="TextFieldDescription"/> and <see cref="TextFieldError"/> (the label/description/error
/// parts are the text field's, reused as-is).
/// </summary>
/// <remarks>
/// <para>
/// <see cref="Id"/> is the <em>input's</em> id, as on <see cref="TextField"/> (with the same
/// deviation from Kobalte's wrapper-owned id). While <see cref="Visible"/> is true the root and
/// the input publish <c>data-visible=""</c> and the input's type is <c>text</c>; while a caps-lock
/// key disagreement has been seen (see <see cref="PasswordInputInput"/> on the heuristic) the root
/// and the input publish <c>data-caps-lock=""</c> so consumer CSS can show a hint.
/// </para>
/// <para>
/// Deviations from Kobalte: no <c>as</c> polymorphism (library-wide v1 decision); the
/// toggle's two labels are plain string props on <see cref="PasswordInputToggle"/> whose
/// unset (<see langword="null"/>) defaults resolve through the nearest
/// <see cref="I18nProvider"/> (<c>"Show password"</c> / <c>"Hide password"</c> by
/// default) — and there is no separate
/// indicator part (put the eye icon in the toggle's content and switch it on
/// <c>data-visible</c> with consumer CSS, or render one of two spans with <c>@if</c> on the
/// visibility signal). The value triple follows the library convention (<see cref="OnValueChange"/>,
/// not Kobalte's <c>onChange</c>). A part used outside a <see cref="PasswordInput"/> throws.
/// </para>
/// </remarks>
public sealed class PasswordInput : Component
{
    /// <summary>
    /// The input's id. Null (the default) generates one with <c>UseId("text-field")</c>; the
    /// label, description and error ids derive from it as <c>&lt;id&gt;-label</c>,
    /// <c>&lt;id&gt;-description</c> and <c>&lt;id&gt;-error</c>.
    /// </summary>
    public string? Id { get; set; }

    /// <summary>The controlled text value. When given, the caller owns the signal and writes it back (typically from <see cref="OnValueChange"/>); the component never writes it.</summary>
    public Signal<string>? Value { get; set; }

    /// <summary>The initial text when uncontrolled (<see cref="Value"/> is null). Defaults to empty.</summary>
    public string DefaultValue { get; set; } = "";

    /// <summary>Called with the new text on user edits only — never when the caller writes <see cref="Value"/>.</summary>
    public Action<string>? OnValueChange { get; set; }

    /// <summary>Whether the field is disabled. Publishes <c>data-disabled</c> on the root and every part and disables the input and the toggle.</summary>
    public Prop<bool> Disabled { get; set; } = false;

    /// <summary>Whether the field is required. Publishes <c>data-required</c> on the root and every part and marks the input required.</summary>
    public Prop<bool> Required { get; set; } = false;

    /// <summary>Whether the field is read-only. Publishes <c>data-readonly</c> on the root and every part and marks the input read-only.</summary>
    public Prop<bool> ReadOnly { get; set; } = false;

    /// <summary>Whether the field is invalid. Publishes <c>data-invalid</c> on the root and every part; the caller renders <see cref="TextFieldError"/> while invalid.</summary>
    public Prop<bool> Invalid { get; set; } = false;

    /// <summary>The input's <c>name</c>, used when submitting an HTML form. Null publishes no <c>name</c>.</summary>
    public string? Name { get; set; }

    /// <summary>The controlled visibility: whether the password is shown as plain text. When given, the caller owns the signal and writes it back (typically from <see cref="OnVisibleChange"/>); the component never writes it.</summary>
    public Signal<bool>? Visible { get; set; }

    /// <summary>Whether the password starts shown as plain text when uncontrolled (<see cref="Visible"/> is null). Defaults to hidden.</summary>
    public bool DefaultVisible { get; set; }

    /// <summary>Called with the new visibility on user toggles only — never when the caller writes <see cref="Visible"/>.</summary>
    public Action<bool>? OnVisibleChange { get; set; }

    /// <summary>The field's parts: label, input, toggle, description and error, in any order.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var explicitId = Id;
        var inputId = string.IsNullOrEmpty(explicitId) ? UseId("text-field") : explicitId!;
        var form = new FormControlState(inputId, Required, Disabled, Invalid);
        var state = new TextFieldState(
            TextFieldState.KindPasswordInput,
            form,
            new Controllable<string>(Value, DefaultValue ?? ""),
            OnValueChange,
            ReadOnly,
            Name,
            new Controllable<bool>(Visible, DefaultVisible),
            OnVisibleChange);
        Provide(FormControlState.Context, form);
        Provide(TextFieldState.Context, state);
        return Div(
            Part.Slot("password-input"),
            Attr("role", "group"),
            Attr("data-visible", () => state.VisibleState!.Value ? "" : null),
            Attr("data-caps-lock", () => state.CapsLock.Value ? "" : null),
            TextFieldData.Dataset(state),
            Splat(Attributes),
            ChildContent is null ? Spread() : ChildContent);
    }
}

/// <summary>
/// The native <c>&lt;input&gt;</c> of a <see cref="PasswordInput"/>: <c>type="password"</c> while
/// hidden and <c>type="text"</c> while <see cref="PasswordInput.Visible"/> shows it, with the same
/// id/<c>name</c>/value/disabled/required/readonly and ARIA wiring as <see cref="TextFieldInput"/>
/// plus <c>data-visible</c> and the caps-lock hint below. Defaults
/// <c>autocomplete="current-password"</c>, <c>autocapitalize="off"</c> and
/// <c>spellcheck="false"</c> (as Kobalte does); a caller attribute for any of them wins through
/// the splat. Must be used inside a <see cref="PasswordInput"/>.
/// </summary>
/// <remarks>
/// <para>
/// Caps-lock hint (deviation from Kobalte, forced by the platform): browsers expose caps lock on
/// keyboard events (<c>getModifierState("CapsLock")</c>), but NetWasm.UI's <see cref="DomEvent"/>
/// carries only Ctrl/Shift/Alt/Meta — no caps-lock modifier. The input therefore guesses on
/// <c>keydown</c>: a single ASCII letter whose case disagrees with Shift (uppercase without
/// Shift, or lowercase with Shift) means caps lock is on, and a letter whose case agrees with
/// Shift clears the guess. The verdict publishes as <c>data-caps-lock=""</c> on the root and this
/// input, and clears on blur and whenever a consistent letter is typed.
/// </para>
/// <para>
/// Limits of the heuristic: it only learns anything from a typed ASCII letter (digits, symbols,
/// Backspace and friends leave the previous verdict untouched); it cannot tell caps lock from an
/// on-screen keyboard, a dead-key/IME composition, or a layout where Shift produces the other
/// case by design; and it is cleared on blur even if caps lock stays on, re-deriving on the next
/// letter. It is a hint for consumer CSS, never announced state.
/// </para>
/// </remarks>
public sealed class PasswordInputInput : Component
{
    protected override Node Build()
    {
        var state = Use(TextFieldState.Context);
        state.RequireKind(TextFieldState.KindPasswordInput, "PasswordInputInput");
        var form = state.Form;
        var visible = state.VisibleState!;
        var element = Input(
            Id(form.InputId),
            Attr("type", () => visible.Value ? "text" : "password"),
            Part.Slot("password-input-input"),
            Attr("name", () => state.Name),
            Value(() => state.DisplayValue()),
            Attr("autocomplete", "current-password"),
            Attr("autocapitalize", "off"),
            Attr("spellcheck", "false"),
            Attr("disabled", () => form.Disabled.Value ? "" : null),
            Attr("required", () => form.Required.Value ? "" : null),
            Attr("readonly", () => state.ReadOnly.Value ? "" : null),
            Attr("aria-invalid", () => form.AriaInvalid()),
            Attr("aria-required", () => form.AriaRequired()),
            Attr("aria-disabled", () => form.Disabled.Value ? "true" : null),
            Attr("aria-readonly", () => state.ReadOnly.Value ? "true" : null),
            Attr("aria-describedby", () => form.DescribedBy()),
            Attr("data-visible", () => visible.Value ? "" : null),
            Attr("data-caps-lock", () => state.CapsLock.Value ? "" : null),
            TextFieldData.Dataset(state),
            Splat(Attributes),
            OnInput(e => state.HandleInput(e.Value)),
            OnKeyDown(e => state.UpdateCapsLock(e.Key, e.Shift)),
            OnBlur(_ => state.ClearCapsLock()));
        state.InputElement = element;
        OnCleanup(() =>
        {
            if (ReferenceEquals(state.InputElement, element)) state.InputElement = null;
        });
        return element;
    }
}

/// <summary>
/// The button that shows or hides the password (Kobalte's <c>VisibilityTrigger</c>): a native
/// <c>&lt;button type="button"&gt;</c> with <c>aria-pressed</c> from <see cref="PasswordInput.Visible"/>,
/// <c>aria-controls</c> at the input, <c>data-visible</c> and the field dataset; clicking toggles
/// the visibility (callback on user clicks only) and does nothing while disabled. The content is
/// the caller's icon/text — switch it on <c>data-visible</c> with consumer CSS. Must be used
/// inside a <see cref="PasswordInput"/>.
/// </summary>
/// <remarks>
/// Deviations from Kobalte: the default accessible name comes from the
/// <see cref="ShowPasswordLabel"/>/<see cref="HidePasswordLabel"/> props when set, else
/// from the nearest <see cref="I18nProvider"/> (<see cref="I18nKeys.PasswordShow"/> /
/// <see cref="I18nKeys.PasswordHide"/>, English <c>"Show password"</c>/<c>"Hide password"</c>
/// by default), and a pointer press moves focus to the button
/// (Kobalte prevents the pointerdown default to keep focus and caret in the input). A caller
/// <c>aria-label</c> attribute splatted in wins over the label props at build time (after a
/// toggle the dynamic binding re-applies, so prefer the label props for a fixed name).
/// </remarks>
public sealed class PasswordInputToggle : Component
{
    /// <summary>The accessible name while the password is hidden (activating shows it). Null (the default) resolves through the nearest <see cref="I18nProvider"/> under <see cref="I18nKeys.PasswordShow"/> (English <c>"Show password"</c>).</summary>
    public string? ShowPasswordLabel { get; set; }

    /// <summary>The accessible name while the password is shown (activating hides it). Null (the default) resolves through the nearest <see cref="I18nProvider"/> under <see cref="I18nKeys.PasswordHide"/> (English <c>"Hide password"</c>).</summary>
    public string? HidePasswordLabel { get; set; }

    /// <summary>The toggle's content (for example an eye icon).</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var state = Use(TextFieldState.Context);
        state.RequireKind(TextFieldState.KindPasswordInput, "PasswordInputToggle");
        var form = state.Form;
        var visible = state.VisibleState!;
        var showLabel = ShowPasswordLabel ?? I18n.Translate(I18nKeys.PasswordShow, "Show password");
        var hideLabel = HidePasswordLabel ?? I18n.Translate(I18nKeys.PasswordHide, "Hide password");
        return Html.Button(
            Attr("type", "button"),
            Part.Slot("password-input-toggle"),
            Attr("aria-pressed", () => visible.Value ? "true" : "false"),
            Attr("aria-label", () => visible.Value ? hideLabel : showLabel),
            Attr("aria-controls", form.InputId),
            Attr("data-visible", () => visible.Value ? "" : null),
            Attr("disabled", () => form.Disabled.Value ? "" : null),
            TextFieldData.Dataset(state),
            Splat(Attributes),
            OnClick(() => state.ToggleVisible()),
            ChildContent is null ? Spread() : ChildContent);
    }
}
