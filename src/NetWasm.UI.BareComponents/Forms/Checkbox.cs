using System;
using NetWasm.UI;
using NetWasm.UI.BareComponents.Internal;
using NetWasm.UI.Reactive;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents.Forms;

/// <summary>
/// What the parts of a <see cref="Checkbox"/> share: the <see cref="FormControlState"/> every
/// field part hangs off (input id, required/disabled/invalid flags, rendered
/// description/error registrations), the ownable checked state (see
/// <see cref="Internal.Controllable{T}"/>), the indeterminate flag and the input
/// <c>name</c>/<c>value</c> the root does not keep in the form-control state. Internal:
/// callers talk to the parts only, and a part used outside its root throws when it reads
/// this context.
/// </summary>
/// <remarks>
/// Modeled on Kobalte's <c>checkbox-context</c> merged with its form-control context. Per
/// <c>PLAN.md</c> the checkbox is built on the native <c>&lt;input type="checkbox"&gt;</c>
/// (the input part is the focusable widget), unlike Kobalte's visually hidden input whose
/// hidden style is inline: this library ships no CSS, so hiding or styling the input is the
/// consumer's CSS job (the demo hides it with a visually-hidden class and styles the control).
/// </remarks>
internal sealed class CheckboxState
{
    /// <summary>The context the <see cref="Checkbox"/> root provides and its parts read.</summary>
    public static readonly Context<CheckboxState> Context = new("NetWasm.UI.BareComponents.Checkbox");

    private readonly Signal<int> sync = new(0);

    /// <summary>
    /// Creates the shared state for one checkbox.
    /// </summary>
    /// <param name="form">The shared form-control wiring (input id and the required/disabled/invalid flags).</param>
    /// <param name="checkedState">The ownable checked state.</param>
    /// <param name="onCheckedChange">Called with the new checked state on user changes only, or <see langword="null"/>.</param>
    /// <param name="indeterminate">Whether the checkbox is indeterminate (reactive). While true the check state is indeterminate whatever <paramref name="checkedState"/> holds.</param>
    /// <param name="name">The input's <c>name</c>, published on the input part.</param>
    /// <param name="formValue">The input's <c>value</c> submitted with a form when checked.</param>
    /// <param name="group">The enclosing checkbox group, when the checkbox is rendered inside one.</param>
    /// <param name="isParent">Whether this is the group's select-all ("parent") checkbox, whose state derives from every registered item.</param>
    /// <param name="groupValue">This item's value in the group's value list, or <see langword="null"/> when the group does not own this checkbox.</param>
    public CheckboxState(
        FormControlState form,
        Controllable<bool> checkedState,
        Action<bool>? onCheckedChange,
        Prop<bool> indeterminate,
        string? name,
        string formValue,
        CheckboxGroupState? group = null,
        bool isParent = false,
        string? groupValue = null)
    {
        Form = form;
        CheckedState = checkedState;
        OnCheckedChange = onCheckedChange;
        Indeterminate = indeterminate;
        Name = name;
        FormValue = formValue;
        Group = group;
        IsParent = isParent;
        GroupValue = groupValue;
    }

    /// <summary>The shared form-control wiring: input id, flags and description/error registrations.</summary>
    public FormControlState Form { get; }

    /// <summary>The ownable checked state (controlled signal or one seeded from the default).</summary>
    public Controllable<bool> CheckedState { get; }

    /// <summary>The checked-change callback, fired only for user changes.</summary>
    public Action<bool>? OnCheckedChange { get; }

    /// <summary>Whether the checkbox is indeterminate. Read inside a reactive lambda to follow the root's prop.</summary>
    public Prop<bool> Indeterminate { get; }

    /// <summary>The input's <c>name</c> for form submission, as given to the root.</summary>
    public string? Name { get; }

    /// <summary>The input's <c>value</c> for form submission when checked (<c>"on"</c> unless the root set one).</summary>
    public string FormValue { get; }

    /// <summary>The rendered native input element, kept so the control part can focus it.</summary>
    public Element? InputElement { get; set; }

    /// <summary>The enclosing checkbox group, or <see langword="null"/> for a standalone checkbox.</summary>
    public CheckboxGroupState? Group { get; }

    /// <summary>Whether this is the group's select-all ("parent") checkbox. Its checked state is "every registered item checked" and its indeterminate state is "some but not all".</summary>
    public bool IsParent { get; }

    /// <summary>This item's value in the group's value list, or <see langword="null"/> when no group owns this checkbox.</summary>
    public string? GroupValue { get; }

    /// <summary>Whether a <see cref="CheckboxGroup"/> owns this checkbox's checked state (it carries a <see cref="GroupValue"/> and is not the select-all checkbox).</summary>
    public bool IsGroupOwned => Group is not null && !IsParent && GroupValue is not null;

    /// <summary>
    /// The effective checked state (tracked): the group's all-checked state for the select-all
    /// checkbox, membership in the group's values for a group-owned item, otherwise the own
    /// <see cref="CheckedState"/>. Read inside reactive lambdas.
    /// </summary>
    public bool CurrentChecked() =>
        IsParent
            ? Group!.IsAllChecked()
            : IsGroupOwned ? Group!.IsChecked(GroupValue!) : CheckedState.Value;

    /// <summary>
    /// The check state for <see cref="Internal.DataState.Checked(Func{bool?})"/> (tracked):
    /// <see langword="null"/> while indeterminate (the indeterminate flag wins over the checked
    /// value, as in Kobalte), otherwise the checked value. The select-all checkbox derives its
    /// indeterminate state from the group (some but not all registered items checked) instead of
    /// the flag. Read inside a reactive lambda.
    /// </summary>
    public bool? CheckState() =>
        IsParent
            ? Group!.IsSomeChecked() && !Group.IsAllChecked() ? null : Group.IsAllChecked()
            : Indeterminate.Value ? null : CurrentChecked();

    /// <summary>
    /// The value the input's <c>checked</c> DOM property shows (tracked): the current checked
    /// state, plus the user-change sync counter so the binding also re-runs after a user change
    /// the caller rejected in controlled mode (the signal then never changed, and without the
    /// counter the browser's own flip of the native input would linger in the DOM). Read inside
    /// the input's checked binding.
    /// </summary>
    public bool DisplayChecked()
    {
        _ = sync.Value;
        return CurrentChecked();
    }

    /// <summary>
    /// The indeterminate value for the input's DOM property binding (tracked): the flag, plus
    /// the sync counter, because a native click clears the DOM <c>indeterminate</c> property
    /// while the flag (a prop) does not change; re-running the binding from the counter puts
    /// the flag back, as Kobalte's effect keyed on <c>[indeterminate, checked]</c> does.
    /// </summary>
    public bool DisplayIndeterminate()
    {
        _ = sync.Value;
        return IsParent
            ? Group!.IsSomeChecked() && !Group.IsAllChecked()
            : Indeterminate.Value;
    }

    /// <summary>
    /// The user-change path shared by the control part (click / Space) and the native input
    /// (through <see cref="HandleChange"/>): ignored while disabled, otherwise flips the
    /// uncontrolled signal and fires <see cref="OnCheckedChange"/> through
    /// <see cref="Internal.Controllable{T}.Set(T, Action{T})"/>, or, inside a group, updates the
    /// group's value list (and fires the group's callback) through
    /// <see cref="CheckboxGroupState.SetChecked(string, bool, Action{bool})"/> /
    /// <see cref="CheckboxGroupState.SetAllChecked(bool)"/>. Always bumps the sync counter
    /// so a rejected controlled change re-syncs the input's DOM properties.
    /// </summary>
    public void Toggle()
    {
        if (!Form.Disabled.Value)
        {
            if (IsParent)
            {
                var target = !Group!.IsAllCheckedPeek();
                // Only a real list change is a user change worth reporting to this
                // checkbox's own callback (no registered items means no change).
                if (Group.SetAllChecked(target)) OnCheckedChange?.Invoke(target);
            }
            else if (IsGroupOwned)
            {
                Group!.SetChecked(GroupValue!, !Group.IsCheckedPeek(GroupValue!), OnCheckedChange);
            }
            else
            {
                CheckedState.Set(!CheckedState.Signal.Peek(), OnCheckedChange);
            }
        }

        sync.Value = sync.Peek() + 1;
    }

    /// <summary>
    /// The user-change path for the native input's <c>change</c> event: ignored while disabled,
    /// otherwise takes the input's new checked state (the browser, or a label click activating
    /// the input, has already flipped it) through the same user path as <see cref="Toggle"/>.
    /// </summary>
    /// <param name="value">The input's checked state after the user's click.</param>
    public void HandleChange(bool value)
    {
        if (!Form.Disabled.Value)
        {
            if (IsParent)
            {
                // As in Toggle: fire this checkbox's own callback only when the
                // group's list actually changed.
                if (Group!.SetAllChecked(value)) OnCheckedChange?.Invoke(value);
            }
            else if (IsGroupOwned)
            {
                Group!.SetChecked(GroupValue!, value, OnCheckedChange);
            }
            else
            {
                CheckedState.Set(value, OnCheckedChange);
            }
        }

        sync.Value = sync.Peek() + 1;
    }
}

/// <summary>
/// The <c>data-*</c> state every checkbox part publishes: the form-control dataset
/// (<c>data-disabled</c>, <c>data-invalid</c>, <c>data-required</c>) plus the check-state
/// triple (<c>data-checked</c>/<c>data-indeterminate</c>/<c>data-unchecked</c>, exactly one
/// present). Placed before the caller's splat, so a caller attribute of the same name wins.
/// </summary>
internal static class CheckboxData
{
    /// <summary>The part's state attributes for <paramref name="state"/> (reactive).</summary>
    /// <param name="state">The shared checkbox state.</param>
    public static Content Dataset(CheckboxState state) =>
        Spread(
            FormControlData.Dataset(state.Form),
            DataState.Checked(() => state.CheckState()));

    /// <summary>
    /// The attributes a checkbox label/description/error part forwards to the shared
    /// form-control part it renders: its own <c>data-slot</c> marker and the check-state
    /// triple first (the inner part's splat applies them after its own, so the slot wins over
    /// <c>form-control-*</c> and the form-control dataset the inner part adds still applies),
    /// then the caller's attributes (which in turn win).
    /// </summary>
    /// <param name="state">The shared checkbox state.</param>
    /// <param name="slot">The part's slot name, for example <c>"checkbox-label"</c>.</param>
    /// <param name="caller">The part's own caller attributes.</param>
    public static Content[] LabelAttributes(CheckboxState state, string slot, Content[]? caller = null)
    {
        var attributes = new Content[2 + (caller?.Length ?? 0)];
        attributes[0] = Part.Slot(slot);
        attributes[1] = DataState.Checked(() => state.CheckState());
        if (caller is not null) Array.Copy(caller, 0, attributes, 2, caller.Length);
        return attributes;
    }
}

/// <summary>
/// A checkbox with shared field wiring (modeled on Kobalte's <c>Checkbox.Root</c>): a
/// <c>&lt;div role="group"&gt;</c> that provides the state its parts share (a
/// <see cref="FormControlState"/> with input id, flags and description/error registration,
/// plus the ownable checked state) and renders <see cref="CheckboxInput"/>,
/// <see cref="CheckboxControl"/>
/// (usually wrapping <see cref="CheckboxIndicator"/>), <see cref="CheckboxLabel"/>,
/// <see cref="CheckboxDescription"/> and <see cref="CheckboxError"/> around it.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="Id"/> is the <em>input's</em> id, not the wrapper's (as in <see cref="FormControl"/>
/// and <see cref="TextField"/>): the label's <c>for</c> and the derived
/// <c>&lt;id&gt;-label</c> / <c>&lt;id&gt;-description</c> / <c>&lt;id&gt;-error</c> ids hang off
/// it, the control's id is <c>&lt;id&gt;-control</c> and the indicator's is
/// <c>&lt;id&gt;-indicator</c>, and the wrapper element itself gets no <c>id</c> from this prop.
/// When <see cref="Id"/> is null the root generates one with <c>UseId("checkbox")</c>.
/// </para>
/// <para>
/// Every part publishes exactly one of <c>data-checked</c> / <c>data-indeterminate</c> /
/// <c>data-unchecked</c>, plus <c>data-disabled</c>, <c>data-required</c> and
/// <c>data-invalid</c> (empty while the flag is set). Keyboard behavior is the native input's:
/// Space toggles the focused input, and the control part toggles on click/Space and focuses
/// the input.
/// </para>
/// <para>
/// Inside a <see cref="CheckboxGroup"/>, a checkbox with a <see cref="Value"/> is owned by the
/// group instead: its checked state is membership of that value in the group's values, user
/// changes update the group list (and still fire this checkbox's <see cref="OnCheckedChange"/>,
/// as in Kobalte), it submits under the group's <see cref="CheckboxGroup.Name"/> (when the group
/// sets one), and the group's disabled state disables it too. Its own <see cref="Checked"/>/
/// <see cref="DefaultChecked"/> are then ignored. A checkbox without a <see cref="Value"/>
/// inside a group keeps its standalone state (a deviation from Kobalte, which group-owns it
/// under an undefined value and warns in development). The group's select-all checkbox is a
/// <see cref="CheckboxGroupSelectAll"/>: checked when every registered item is checked,
/// indeterminate when some but not all are, and it submits nothing.
/// </para>
/// <para>
/// Deviations from Kobalte: no <c>as</c> polymorphism (library-wide v1 decision): the root is
/// always a <c>&lt;div&gt;</c>, the control always a <c>&lt;div&gt;</c>, the indicator always a
/// <c>&lt;div&gt;</c>. There is no <c>validationState</c> enum or <c>Form</c> error distribution
/// yet (<see cref="Invalid"/> is a <see cref="Prop{T}"/> bool, so no <c>data-valid</c> is
/// published; see <see cref="FormControlState"/>), no <c>readOnly</c> (a read-only checkbox is
/// a disabled-looking one; use <see cref="Disabled"/>), the error part is named <see cref="CheckboxError"/>
/// (Kobalte's <c>ErrorMessage</c>, matching <see cref="FormControlError"/>), the checked
/// callback follows the library convention (<see cref="OnCheckedChange"/>, not Kobalte's
/// <c>onChange</c>), a form reset does not restore <see cref="DefaultChecked"/> (there is no
/// form-reset listener in NetWasm.UI), and the native input is not visually hidden by the
/// library (no CSS ships here; consumers hide it with their own CSS, as the demo does). A part
/// used outside a <see cref="Checkbox"/> throws the context error (<c>No value provided for
/// context 'NetWasm.UI.BareComponents.Checkbox'</c>).
/// </para>
/// </remarks>
public sealed class Checkbox : Component
{
    /// <summary>
    /// The input's id. Null (the default) generates one with <c>UseId("checkbox")</c>; the
    /// label, description and error ids derive from it as <c>&lt;id&gt;-label</c>,
    /// <c>&lt;id&gt;-description</c> and <c>&lt;id&gt;-error</c>.
    /// </summary>
    /// <remarks>
    /// Deviation from Kobalte, whose root <c>id</c> belongs to the wrapper element (the input id
    /// is <c>&lt;id&gt;-input</c>): here, as in <see cref="FormControl"/>, the id belongs to the
    /// input, so a label's <c>for</c> needs no separate input id.
    /// </remarks>
    public string? Id { get; set; }

    /// <summary>The controlled checked state. When given, the caller owns the signal and writes it back (typically from <see cref="OnCheckedChange"/>); the component never writes it. Ignored inside a <see cref="CheckboxGroup"/> when the checkbox has a <see cref="Value"/> (the group owns the state then).</summary>
    public Signal<bool>? Checked { get; set; }

    /// <summary>The initial checked state when uncontrolled (<see cref="Checked"/> is null). Defaults to unchecked. Ignored inside a <see cref="CheckboxGroup"/> when the checkbox has a <see cref="Value"/>.</summary>
    public bool DefaultChecked { get; set; }

    /// <summary>Called with the new checked state on user changes only; never when the caller writes <see cref="Checked"/>. Inside a group it is called with the item's new membership state, after the group's <see cref="CheckboxGroup.OnValueChange"/>.</summary>
    /// <remarks>
    /// Deviation from Kobalte's naming: Kobalte calls this <c>onChange</c>; this library's
    /// convention is <c>OnCheckedChange</c> (see <c>AGENTS.md</c>).
    /// </remarks>
    public Action<bool>? OnCheckedChange { get; set; }

    /// <summary>Whether the checkbox is indeterminate. Publishes <c>data-indeterminate</c> (instead of checked/unchecked) on the root and every part, sets the input's <c>indeterminate</c> DOM property, and shows the indicator. The visual state remains while set, whatever the user toggles (as in Kobalte).</summary>
    public Prop<bool> Indeterminate { get; set; } = false;

    /// <summary>Whether the checkbox is disabled. Publishes <c>data-disabled</c> on the root and every part and disables the input; user changes are ignored while disabled.</summary>
    public Prop<bool> Disabled { get; set; } = false;

    /// <summary>Whether the checkbox is required. Publishes <c>data-required</c> on the root and every part and marks the input required.</summary>
    public Prop<bool> Required { get; set; } = false;

    /// <summary>Whether the checkbox is invalid. Publishes <c>data-invalid</c> on the root and every part and <c>aria-invalid</c> on the input; the caller renders <see cref="CheckboxError"/> while invalid.</summary>
    public Prop<bool> Invalid { get; set; } = false;

    /// <summary>The input's <c>name</c>, used when submitting an HTML form. Null publishes no <c>name</c>.</summary>
    public string? Name { get; set; }

    /// <summary>The input's <c>value</c>, submitted with a form when checked. Null (the default) publishes <c>"on"</c>, the native checkbox default Kobalte also uses. Inside a <see cref="CheckboxGroup"/> a non-null value is also the item's identity in the group's value list (every item should use a unique value).</summary>
    public string? Value { get; set; }

    /// <summary>
    /// Marks the checkbox created by <see cref="CheckboxGroupSelectAll"/> as the group's
    /// select-all ("parent") checkbox. Internal: callers use the select-all part, not this flag.
    /// </summary>
    internal bool SelectAllParent { get; set; }

    /// <summary>The checkbox's parts: input, control, indicator, label, description and error, in any order.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        // Inside a CheckboxGroup the group may own this checkbox (see the class remarks).
        var inGroup = TryUse(CheckboxGroupState.Context, out var group);
        if (!inGroup) group = null;
        var isParent = SelectAllParent && inGroup;
        var groupOwned = inGroup && !isParent && Value is not null;
        var ownDisabled = Disabled;
        var effectiveDisabled = inGroup
            ? new Prop<bool>(() => ownDisabled.Value || group!.Form.Disabled.Value)
            : Disabled;
        var effectiveName = isParent
            ? null
            : inGroup && group!.Name is not null ? group.Name : Name;

        var explicitId = Id;
        var inputId = string.IsNullOrEmpty(explicitId) ? UseId("checkbox") : explicitId!;
        var form = new FormControlState(inputId, Required, effectiveDisabled, Invalid);
        var state = new CheckboxState(
            form,
            new Controllable<bool>(Checked, DefaultChecked),
            OnCheckedChange,
            Indeterminate,
            effectiveName,
            Value ?? "on",
            inGroup ? group : null,
            isParent,
            groupOwned ? Value : null);
        Provide(FormControlState.Context, form);
        Provide(CheckboxState.Context, state);

        if (groupOwned)
        {
            // Register in build order, so the select-all checkbox can derive all/some-checked
            // and select in registration order. Unregister on cleanup (an @if/@foreach removal).
            var entry = new CheckboxGroupEntry(Value!);
            group!.Register(entry);
            OnCleanup(() => group.Unregister(entry));
        }

        return Div(
            Part.Slot("checkbox"),
            Attr("role", "group"),
            CheckboxData.Dataset(state),
            Splat(Attributes),
            ChildContent is null ? Spread() : ChildContent);
    }
}

/// <summary>
/// The native <c>&lt;input type="checkbox"&gt;</c> of a <see cref="Checkbox"/>: id, <c>name</c>,
/// form <c>value</c>, the <c>checked</c> and <c>indeterminate</c> DOM properties (both bound,
/// never attributes (<c>indeterminate</c> has no attribute form),
/// <c>disabled</c>/<c>required</c> and <c>aria-invalid</c>/<c>aria-required</c>/
/// <c>aria-disabled</c>/<c>aria-describedby</c> all follow the root's flags reactively, and a
/// native <c>change</c> (a click on the input, Space while focused, or a label click
/// activating it) fires the root's <c>OnCheckedChange</c>. Must be used inside a
/// <see cref="Checkbox"/> (using it outside throws the context error).
/// </summary>
/// <remarks>
/// The label association is the native <c>for</c> on <see cref="CheckboxLabel"/>; no
/// <c>aria-labelledby</c> is published (see <see cref="FormControl"/>). Both DOM properties
/// are bound as real booleans (<c>Attr.BoolProperty</c>, the mechanism behind
/// <c>Html.Checked</c>): binding <c>indeterminate</c> through the string-valued
/// <c>Attr.Property</c> instead would set the JavaScript string <c>"false"</c> when off,
/// which the browser coerces to <see langword="true"/> and would leave every checkbox
/// visually indeterminate. Extra input attributes
/// go through the caller's attributes, splatted after the component's own, so a caller
/// attribute wins over the component's. Input visibility policy: this input <em>is</em> the
/// widget, so the library does not visually hide it (no CSS ships here, and no hiding style
/// is applied); it stays visible by default; consumers hide it with their own CSS (for
/// example a visually-hidden class) and style <see cref="CheckboxControl"/> instead, as the
/// demo does. (Carrier inputs that only submit a form value, such as <see cref="SwitchInput"/>,
/// the OTP hidden input, the Rating and NumberField hidden inputs and
/// <see cref="FileFieldInput"/>, are the opposite: functionally visually hidden by the
/// library. The same visible-by-default policy applies to
/// <see cref="RadioGroupItemInput"/>.)
/// </remarks>
public sealed class CheckboxInput : Component
{
    protected override Node Build()
    {
        var state = Use(CheckboxState.Context);
        var form = state.Form;
        var element = Input(
            Id(form.InputId),
            Attr("type", "checkbox"),
            Part.Slot("checkbox-input"),
            Attr("name", () => state.Name),
            Attr("value", state.FormValue),
            Checked(() => state.DisplayChecked()),
            Attr.BoolProperty("indeterminate", () => state.DisplayIndeterminate()),
            Attr("disabled", () => form.Disabled.Value ? "" : null),
            Attr("required", () => form.Required.Value ? "" : null),
            Attr("aria-invalid", () => form.AriaInvalid()),
            Attr("aria-required", () => form.AriaRequired()),
            Attr("aria-disabled", () => form.Disabled.Value ? "true" : null),
            Attr("aria-describedby", () => form.DescribedBy()),
            CheckboxData.Dataset(state),
            Splat(Attributes),
            OnChange(e => state.HandleChange(e.Checked)));
        state.InputElement = element;
        OnCleanup(() =>
        {
            if (ReferenceEquals(state.InputElement, element)) state.InputElement = null;
        });
        return element;
    }
}

/// <summary>
/// The element that visually represents the checkbox: a <c>&lt;div&gt;</c> publishing the
/// check-state triple and the field flags. Clicking it (or pressing Space on it, as in
/// Kobalte) toggles through the user-change path and focuses the native input, so keyboard
/// focus lands on the one tabbable element. Usually wraps a <see cref="CheckboxIndicator"/>.
/// Must be used inside a <see cref="Checkbox"/> (using it outside throws the context error).
/// </summary>
/// <remarks>
/// The control itself is not tabbable (no <c>tabindex</c>): the native input is. A caller
/// <c>tabindex</c> attribute would make the div focusable in addition; do not add one.
/// </remarks>
public sealed class CheckboxControl : Component
{
    /// <summary>The control's content, typically a <see cref="CheckboxIndicator"/>.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var state = Use(CheckboxState.Context);
        return Div(
            Id(state.Form.InputId + "-control"),
            Part.Slot("checkbox-control"),
            CheckboxData.Dataset(state),
            Splat(Attributes),
            OnClick(() =>
            {
                state.Toggle();
                state.InputElement?.Focus();
            }),
            OnKeyDown(e =>
            {
                if (e.Key == " ")
                {
                    state.Toggle();
                    state.InputElement?.Focus();
                }
            }),
            ChildContent is null ? Spread() : ChildContent);
    }
}

/// <summary>
/// The visual indicator rendered only while the checkbox is checked or indeterminate (or
/// while <see cref="ForceMount"/> is set): a <c>&lt;div&gt;</c> with id
/// <c>&lt;id&gt;-indicator</c> publishing the check-state triple, for a check mark or dash,
/// or as a wrapper around an icon. Must be used inside a <see cref="Checkbox"/> (using it
/// outside throws the context error).
/// </summary>
/// <remarks>
/// A component builds exactly one root node, so the indicator sits in a bare wrapper
/// <c>&lt;span&gt;</c> (no slot, no attributes of its own) that is always present; the
/// indicator (the part consumers style) appears and leaves with the check state. The
/// caller's attributes land on the indicator. Deviation from Kobalte: there is no exit
/// animation hold before the indicator leaves (Kobalte keeps it mounted for its exit
/// transition); it leaves at once when the state does.
/// </remarks>
public sealed class CheckboxIndicator : Component
{
    /// <summary>Whether to render the indicator even while unchecked and not indeterminate (for exit animations or always-mounted styling hooks).</summary>
    public Prop<bool> ForceMount { get; set; } = false;

    /// <summary>The indicator's content (for example a check glyph or icon).</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var state = Use(CheckboxState.Context);
        var forceMount = ForceMount;
        return Span(
            When(
                () => forceMount.Value || state.CheckState() != false,
                () => Div(
                    Id(state.Form.InputId + "-indicator"),
                    Part.Slot("checkbox-indicator"),
                    CheckboxData.Dataset(state),
                    Splat(Attributes),
                    ChildContent is null ? Spread() : ChildContent)));
    }
}

/// <summary>
/// The label that names the checkbox: the shared <see cref="FormControlLabel"/> (native
/// <c>&lt;label&gt;</c>, <c>for</c> at the input, own id <c>&lt;id&gt;-label</c>, required
/// indicator) re-marked as <c>data-slot="checkbox-label"</c> and carrying the checkbox dataset
/// (including the check-state triple). Clicking it activates the native input, which toggles
/// through the input's change handler. Must be used inside a <see cref="Checkbox"/> (using it
/// outside throws the context error).
/// </summary>
public sealed class CheckboxLabel : Component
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
        var state = Use(CheckboxState.Context);
        return new FormControlLabel
        {
            ChildContent = ChildContent,
            RequiredIndicator = RequiredIndicator,
            Attributes = CheckboxData.LabelAttributes(state, "checkbox-label", Attributes),
        }.Render();
    }
}

/// <summary>
/// The description that gives the user more information on the checkbox: the shared
/// <see cref="FormControlDescription"/> (id <c>&lt;id&gt;-description</c>) re-marked as
/// <c>data-slot="checkbox-description"</c>. While rendered it registers itself, so the input's
/// <c>aria-describedby</c> references it. Must be used inside a <see cref="Checkbox"/> (using
/// it outside throws the context error).
/// </summary>
public sealed class CheckboxDescription : Component
{
    /// <summary>The description's text/content.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var state = Use(CheckboxState.Context);
        return new FormControlDescription
        {
            ChildContent = ChildContent,
            Attributes = CheckboxData.LabelAttributes(state, "checkbox-description", Attributes),
        }.Render();
    }
}

/// <summary>
/// The error message that tells the user how to fix the checkbox: the shared
/// <see cref="FormControlError"/> (id <c>&lt;id&gt;-error</c>, <c>role="alert"</c>) re-marked
/// as <c>data-slot="checkbox-error"</c>. While rendered it registers itself, so the input's
/// <c>aria-describedby</c> references it; the caller controls its presence (typically
/// <c>@if (invalid)</c>). Must be used inside a <see cref="Checkbox"/> (using it outside
/// throws the context error).
/// </summary>
/// <remarks>
/// Deviation from Kobalte's naming: Kobalte calls this part <c>ErrorMessage</c>; this library
/// uses <see cref="CheckboxError"/> to match <see cref="FormControlError"/>.
/// </remarks>
public sealed class CheckboxError : Component
{
    /// <summary>The error message's text/content.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var state = Use(CheckboxState.Context);
        return new FormControlError
        {
            ChildContent = ChildContent,
            Attributes = CheckboxData.LabelAttributes(state, "checkbox-error", Attributes),
        }.Render();
    }
}
