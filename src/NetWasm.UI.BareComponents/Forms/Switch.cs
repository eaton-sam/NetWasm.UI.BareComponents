using System;
using NetWasm.UI;
using NetWasm.UI.BareComponents.Internal;
using NetWasm.UI.Reactive;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents.Forms;

/// <summary>
/// What the parts of a <see cref="Switch"/> share: the <see cref="FormControlState"/> every
/// field part hangs off (input id, required/disabled/invalid flags, rendered
/// description/error registrations), the ownable checked state (see
/// <see cref="Internal.Controllable{T}"/>), and the input <c>name</c>/<c>value</c> the root
/// does not keep in the form-control state. Internal: callers talk to the parts only, and a
/// part used outside its root throws when it reads this context.
/// </summary>
/// <remarks>
/// Modeled on Kobalte's <c>switch-context</c> merged with its form-control context, with one
/// structural deviation the task plan fixes: the focusable widget is a native
/// <c>&lt;button role="switch"&gt;</c> (<see cref="SwitchControl"/>), and the native checkbox
/// input (<see cref="SwitchInput"/>) is a hidden form carrier only — in Kobalte the hidden
/// input is the widget (focusable, <c>role="switch"</c>) and the control is a plain
/// <c>&lt;div&gt;</c>. A native button gives Space/Enter activation for free and needs no
/// key handler; the hidden input keeps native form submission working.
/// </remarks>
internal sealed class SwitchState
{
    /// <summary>The context the <see cref="Switch"/> root provides and its parts read.</summary>
    public static readonly Context<SwitchState> Context = new("NetWasm.UI.BareComponents.Switch");

    /// <summary>
    /// The functional visually-hidden style the input carries inline (the same one
    /// <c>LiveAnnouncer</c> documents): hiding for function, not decoration — the library
    /// ships no CSS, and a <c>display:none</c> input could not be focused by constraint
    /// validation when the switch is required.
    /// </summary>
    public const string VisuallyHiddenStyle =
        "position:absolute; width:1px; height:1px; padding:0; margin:-1px; overflow:hidden; clip:rect(0,0,0,0); white-space:nowrap; border:0";

    private readonly Signal<int> sync = new(0);

    /// <summary>
    /// Creates the shared state for one switch.
    /// </summary>
    /// <param name="form">The shared form-control wiring (input id and the required/disabled/invalid flags).</param>
    /// <param name="checkedState">The ownable checked state.</param>
    /// <param name="onCheckedChange">Called with the new checked state on user changes only, or <see langword="null"/>.</param>
    /// <param name="name">The hidden input's <c>name</c>, published on the input part.</param>
    /// <param name="formValue">The hidden input's <c>value</c> submitted with a form when checked.</param>
    public SwitchState(
        FormControlState form,
        Controllable<bool> checkedState,
        Action<bool>? onCheckedChange,
        string? name,
        string formValue)
    {
        Form = form;
        CheckedState = checkedState;
        OnCheckedChange = onCheckedChange;
        Name = name;
        FormValue = formValue;
    }

    /// <summary>The shared form-control wiring: input id, flags and description/error registrations.</summary>
    public FormControlState Form { get; }

    /// <summary>The ownable checked state (controlled signal or one seeded from the default).</summary>
    public Controllable<bool> CheckedState { get; }

    /// <summary>The checked-change callback, fired only for user changes.</summary>
    public Action<bool>? OnCheckedChange { get; }

    /// <summary>The hidden input's <c>name</c> for form submission, as given to the root.</summary>
    public string? Name { get; }

    /// <summary>The hidden input's <c>value</c> for form submission when checked (<c>"on"</c> unless the root set one).</summary>
    public string FormValue { get; }

    /// <summary>
    /// The value the hidden input's <c>checked</c> DOM property shows (tracked): the current
    /// checked state, plus the user-change sync counter so the binding also re-runs after a
    /// user change the caller rejected in controlled mode. Read inside the input's checked
    /// binding.
    /// </summary>
    public bool DisplayChecked()
    {
        _ = sync.Value;
        return CheckedState.Value;
    }

    /// <summary>
    /// The user-change path shared by the control button and the hidden input (through
    /// <see cref="HandleChange"/>): ignored while disabled, otherwise flips the uncontrolled
    /// signal and fires <see cref="OnCheckedChange"/> through
    /// <see cref="Internal.Controllable{T}.Set(T, Action{T})"/>. Always bumps the sync counter
    /// so a rejected controlled change re-syncs the hidden input.
    /// </summary>
    public void Toggle()
    {
        if (!Form.Disabled.Value)
        {
            CheckedState.Set(!CheckedState.Signal.Peek(), OnCheckedChange);
        }

        sync.Value = sync.Peek() + 1;
    }

    /// <summary>
    /// The user-change path for the hidden input's <c>change</c> event (a label click
    /// activating the input): ignored while disabled, otherwise takes the input's new checked
    /// state through the same user path as <see cref="Toggle"/>.
    /// </summary>
    /// <param name="value">The input's checked state after activation.</param>
    public void HandleChange(bool value)
    {
        if (!Form.Disabled.Value)
        {
            CheckedState.Set(value, OnCheckedChange);
        }

        sync.Value = sync.Peek() + 1;
    }
}

/// <summary>
/// The <c>data-*</c> state every switch part publishes: the form-control dataset
/// (<c>data-disabled</c>, <c>data-invalid</c>, <c>data-required</c>) plus the check-state pair
/// through <see cref="Internal.DataState.Checked(bool)"/> rendered as exactly one of
/// <c>data-checked</c>/<c>data-unchecked</c> (a switch is never indeterminate). Placed before
/// the caller's splat, so a caller attribute of the same name wins.
/// </summary>
internal static class SwitchData
{
    /// <summary>The part's state attributes for <paramref name="state"/> (reactive).</summary>
    /// <param name="state">The shared switch state.</param>
    public static Content Dataset(SwitchState state) =>
        Spread(
            FormControlData.Dataset(state.Form),
            DataState.Checked(() => state.CheckedState.Value));

    /// <summary>
    /// The attributes a switch label/description/error part forwards to the shared
    /// form-control part it renders: its own <c>data-slot</c> marker and the check-state pair
    /// first (the inner part's splat applies them after its own, so the slot wins over
    /// <c>form-control-*</c>), then the caller's attributes (which in turn win).
    /// </summary>
    /// <param name="state">The shared switch state.</param>
    /// <param name="slot">The part's slot name, for example <c>"switch-label"</c>.</param>
    /// <param name="caller">The part's own caller attributes.</param>
    public static Content[] LabelAttributes(SwitchState state, string slot, Content[]? caller = null)
    {
        var attributes = new Content[2 + (caller?.Length ?? 0)];
        attributes[0] = Part.Slot(slot);
        attributes[1] = DataState.Checked(() => state.CheckedState.Value);
        if (caller is not null) Array.Copy(caller, 0, attributes, 2, caller.Length);
        return attributes;
    }
}

/// <summary>
/// A switch with shared field wiring (modeled on Kobalte's <c>Switch.Root</c>): a
/// <c>&lt;div role="group"&gt;</c> that provides the state its parts share — a
/// <see cref="FormControlState"/> (input id, flags, description/error registration) plus the
/// ownable checked state — and renders <see cref="SwitchInput"/>, <see cref="SwitchControl"/>
/// (usually wrapping <see cref="SwitchThumb"/>), <see cref="SwitchLabel"/>,
/// <see cref="SwitchDescription"/> and <see cref="SwitchError"/> around it.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="Id"/> is the <em>hidden input's</em> id, not the wrapper's (as in
/// <see cref="FormControl"/>): the label's <c>for</c> and the derived
/// <c>&lt;id&gt;-label</c> / <c>&lt;id&gt;-description</c> / <c>&lt;id&gt;-error</c> ids hang off
/// it, the control button's id is <c>&lt;id&gt;-control</c> and the thumb's is
/// <c>&lt;id&gt;-thumb</c>, and the wrapper element itself gets no <c>id</c> from this prop.
/// When <see cref="Id"/> is null the root generates one with <c>UseId("switch")</c>.
/// </para>
/// <para>
/// Every part publishes exactly one of <c>data-checked</c> / <c>data-unchecked</c>, plus
/// <c>data-disabled</c>, <c>data-required</c> and <c>data-invalid</c> (empty while the flag is
/// set). The button control is the one tabbable element and carries <c>role="switch"</c> with
/// <c>aria-checked</c>; Space/Enter activate it natively.
/// </para>
/// <para>
/// Deviations from Kobalte: the widget is the button control, not the hidden input (see
/// <see cref="SwitchState"/>); no <c>as</c> polymorphism (library-wide v1 decision) — the root
/// is always a <c>&lt;div&gt;</c>, the control always a <c>&lt;button&gt;</c>, the thumb always
/// a <c>&lt;span&gt;</c>. There is no <c>validationState</c> enum or <c>Form</c> error
/// distribution yet (<see cref="Invalid"/> is a <see cref="Prop{T}"/> bool, so no
/// <c>data-valid</c> is published), no <c>readOnly</c>, the error part is named
/// <see cref="SwitchError"/> (Kobalte's <c>ErrorMessage</c>, matching
/// <see cref="FormControlError"/>), the checked callback follows the library convention
/// (<see cref="OnCheckedChange"/>, not Kobalte's <c>onChange</c>), and a form reset does not
/// restore <see cref="DefaultChecked"/>. A part used outside a <see cref="Switch"/> throws
/// the context error (<c>No value provided for context
/// 'NetWasm.UI.BareComponents.Switch'</c>).
/// </para>
/// </remarks>
public sealed class Switch : Component
{
    /// <summary>
    /// The hidden input's id. Null (the default) generates one with <c>UseId("switch")</c>; the
    /// label, description and error ids derive from it as <c>&lt;id&gt;-label</c>,
    /// <c>&lt;id&gt;-description</c> and <c>&lt;id&gt;-error</c>.
    /// </summary>
    /// <remarks>
    /// Deviation from Kobalte, whose root <c>id</c> belongs to the wrapper element (the input id
    /// is <c>&lt;id&gt;-input</c>): here, as in <see cref="FormControl"/>, the id belongs to the
    /// input, so a label's <c>for</c> needs no separate input id.
    /// </remarks>
    public string? Id { get; set; }

    /// <summary>The controlled checked state. When given, the caller owns the signal and writes it back (typically from <see cref="OnCheckedChange"/>); the component never writes it.</summary>
    public Signal<bool>? Checked { get; set; }

    /// <summary>The initial checked state when uncontrolled (<see cref="Checked"/> is null). Defaults to unchecked (off).</summary>
    public bool DefaultChecked { get; set; }

    /// <summary>Called with the new checked state on user changes only — never when the caller writes <see cref="Checked"/>.</summary>
    /// <remarks>
    /// Deviation from Kobalte's naming: Kobalte calls this <c>onChange</c>; this library's
    /// convention is <c>OnCheckedChange</c> (see <c>AGENTS.md</c>).
    /// </remarks>
    public Action<bool>? OnCheckedChange { get; set; }

    /// <summary>Whether the switch is disabled. Publishes <c>data-disabled</c> on the root and every part and disables the control button and the hidden input; user changes are ignored while disabled.</summary>
    public Prop<bool> Disabled { get; set; } = false;

    /// <summary>Whether the switch is required. Publishes <c>data-required</c> on the root and every part and <c>aria-required</c> on the control (and carrier input); the hidden carrier input deliberately carries no native <c>required</c> — it is <c>aria-hidden</c> and out of the tab order, so the control's <c>aria-required</c> (and any <c>Field&lt;T&gt;</c> validation) owns the message.</summary>
    public Prop<bool> Required { get; set; } = false;

    /// <summary>Whether the switch is invalid. Publishes <c>data-invalid</c> on the root and every part and <c>aria-invalid</c> on the control and the hidden input; the caller renders <see cref="SwitchError"/> while invalid.</summary>
    public Prop<bool> Invalid { get; set; } = false;

    /// <summary>The hidden input's <c>name</c>, used when submitting an HTML form. Null publishes no <c>name</c>.</summary>
    public string? Name { get; set; }

    /// <summary>The hidden input's <c>value</c>, submitted with a form when checked. Null (the default) publishes <c>"on"</c>, the native checkbox default Kobalte also uses.</summary>
    public string? Value { get; set; }

    /// <summary>The switch's parts: input, control, thumb, label, description and error, in any order.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var explicitId = Id;
        var inputId = string.IsNullOrEmpty(explicitId) ? UseId("switch") : explicitId!;
        var form = new FormControlState(inputId, Required, Disabled, Invalid);
        var state = new SwitchState(
            form,
            new Controllable<bool>(Checked, DefaultChecked),
            OnCheckedChange,
            Name,
            Value ?? "on");
        Provide(FormControlState.Context, form);
        Provide(SwitchState.Context, state);
        return Div(
            Part.Slot("switch"),
            Attr("role", "group"),
            SwitchData.Dataset(state),
            Splat(Attributes),
            ChildContent is null ? Spread() : ChildContent);
    }
}

/// <summary>
/// The hidden native <c>&lt;input type="checkbox"&gt;</c> of a <see cref="Switch"/>: it exists
/// for native form submission (and for a label click activating it), not as a widget — it is
/// visually hidden with the functional inline style documented on <see cref="SwitchState"/>,
/// <c>tabindex="-1"</c> and <c>aria-hidden="true"</c>, so the one tab stop and the one
/// accessible switch is the control button. Its id, <c>name</c>, form <c>value</c>,
/// <c>checked</c> DOM property, <c>disabled</c> and
/// <c>aria-invalid</c>/<c>aria-required</c>/<c>aria-describedby</c> follow the root reactively
/// (no native <c>required</c>: this <c>aria-hidden</c>, <c>tabindex="-1"</c> carrier is not
/// the focusable control, whose <c>aria-required</c> owns the required message),
/// and its <c>change</c> fires the root's <c>OnCheckedChange</c>. Must be used inside a
/// <see cref="Switch"/> (using it outside throws the context error).
/// </summary>
/// <remarks>
/// Deviation from Kobalte: there the input is the focusable <c>role="switch"</c> widget and
/// the control a <c>&lt;div&gt;</c>; here the button control is the widget (see
/// <see cref="SwitchState"/>). Extra input attributes go through the caller's attributes,
/// splatted after the component's own.
/// </remarks>
public sealed class SwitchInput : Component
{
    protected override Node Build()
    {
        var state = Use(SwitchState.Context);
        var form = state.Form;
        return Input(
            Id(form.InputId),
            Attr("type", "checkbox"),
            Part.Slot("switch-input"),
            Attr("name", () => state.Name),
            Attr("value", state.FormValue),
            Checked(() => state.DisplayChecked()),
            Attr("tabindex", "-1"),
            Attr("aria-hidden", "true"),
            Style(SwitchState.VisuallyHiddenStyle),
            Attr("disabled", () => form.Disabled.Value ? "" : null),
            Attr("aria-invalid", () => form.AriaInvalid()),
            Attr("aria-required", () => form.AriaRequired()),
            Attr("aria-describedby", () => form.DescribedBy()),
            SwitchData.Dataset(state),
            Splat(Attributes),
            OnChange(e => state.HandleChange(e.Checked)));
    }
}

/// <summary>
/// The switch itself: a native <c>&lt;button type="button" role="switch"&gt;</c> with id
/// <c>&lt;id&gt;-control</c>, <c>aria-checked="true|false"</c>, <c>aria-labelledby</c> at the
/// label part (the label's native <c>for</c> names the hidden input, not this button) and
/// <c>aria-describedby</c> at the rendered description/error parts, publishing the
/// check-state pair and the field flags. Clicking it toggles through the user-change path;
/// Space/Enter activate the native button, so no key handler is needed. Usually wraps a
/// <see cref="SwitchThumb"/>. Must be used inside a <see cref="Switch"/> (using it outside
/// throws the context error).
/// </summary>
public sealed class SwitchControl : Component
{
    /// <summary>The control's content, typically a <see cref="SwitchThumb"/>.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var state = Use(SwitchState.Context);
        var form = state.Form;
        return Html.Button(
            Attr("type", "button"),
            Id(form.InputId + "-control"),
            Attr("role", "switch"),
            Part.Slot("switch-control"),
            Attr("aria-checked", () => state.CheckedState.Value ? "true" : "false"),
            Attr("aria-labelledby", () => form.AriaLabelledBy()),
            Attr("aria-describedby", () => form.DescribedBy()),
            Attr("aria-invalid", () => form.AriaInvalid()),
            Attr("aria-required", () => form.AriaRequired()),
            Attr("disabled", () => form.Disabled.Value ? "" : null),
            SwitchData.Dataset(state),
            Splat(Attributes),
            OnClick(() => state.Toggle()),
            ChildContent is null ? Spread() : ChildContent);
    }
}

/// <summary>
/// The thumb that visually indicates whether the switch is on or off: a <c>&lt;span&gt;</c>
/// with id <c>&lt;id&gt;-thumb</c> publishing the check-state pair and the field flags, for
/// consumer CSS to slide. Must be used inside a <see cref="Switch"/> (using it outside
/// throws the context error).
/// </summary>
public sealed class SwitchThumb : Component
{
    /// <summary>The thumb's content (rarely used; consumer CSS usually moves the empty thumb).</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var state = Use(SwitchState.Context);
        return Span(
            Id(state.Form.InputId + "-thumb"),
            Part.Slot("switch-thumb"),
            SwitchData.Dataset(state),
            Splat(Attributes),
            ChildContent is null ? Spread() : ChildContent);
    }
}

/// <summary>
/// The label that names the switch: the shared <see cref="FormControlLabel"/> (native
/// <c>&lt;label&gt;</c>, <c>for</c> at the hidden input, own id <c>&lt;id&gt;-label</c>,
/// required indicator) re-marked as <c>data-slot="switch-label"</c> and carrying the switch
/// dataset. Clicking it activates the hidden input, which toggles through the input's change
/// handler; the control button references this label with <c>aria-labelledby</c>. Must be
/// used inside a <see cref="Switch"/> (using it outside throws the context error).
/// </summary>
public sealed class SwitchLabel : Component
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
        var state = Use(SwitchState.Context);
        return new FormControlLabel
        {
            ChildContent = ChildContent,
            RequiredIndicator = RequiredIndicator,
            Attributes = SwitchData.LabelAttributes(state, "switch-label", Attributes),
        }.Render();
    }
}

/// <summary>
/// The description that gives the user more information on the switch: the shared
/// <see cref="FormControlDescription"/> (id <c>&lt;id&gt;-description</c>) re-marked as
/// <c>data-slot="switch-description"</c>. While rendered it registers itself, so the control's
/// and the input's <c>aria-describedby</c> reference it. Must be used inside a
/// <see cref="Switch"/> (using it outside throws the context error).
/// </summary>
public sealed class SwitchDescription : Component
{
    /// <summary>The description's text/content.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var state = Use(SwitchState.Context);
        return new FormControlDescription
        {
            ChildContent = ChildContent,
            Attributes = SwitchData.LabelAttributes(state, "switch-description", Attributes),
        }.Render();
    }
}

/// <summary>
/// The error message that tells the user how to fix the switch: the shared
/// <see cref="FormControlError"/> (id <c>&lt;id&gt;-error</c>, <c>role="alert"</c>) re-marked
/// as <c>data-slot="switch-error"</c>. While rendered it registers itself, so the control's
/// and the input's <c>aria-describedby</c> reference it; the caller controls its presence
/// (typically <c>@if (invalid)</c>). Must be used inside a <see cref="Switch"/> (using it
/// outside throws the context error).
/// </summary>
/// <remarks>
/// Deviation from Kobalte's naming: Kobalte calls this part <c>ErrorMessage</c>; this library
/// uses <see cref="SwitchError"/> to match <see cref="FormControlError"/>.
/// </remarks>
public sealed class SwitchError : Component
{
    /// <summary>The error message's text/content.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var state = Use(SwitchState.Context);
        return new FormControlError
        {
            ChildContent = ChildContent,
            Attributes = SwitchData.LabelAttributes(state, "switch-error", Attributes),
        }.Render();
    }
}
