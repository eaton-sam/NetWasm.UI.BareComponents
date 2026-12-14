using System;
using System.Collections.Generic;
using NetWasm.UI;
using NetWasm.UI.BareComponents.Internal;
using NetWasm.UI.Primitives;
using NetWasm.UI.Reactive;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents.Forms;

/// <summary>
/// One registered item of a <see cref="RadioGroup"/>: its value, whether it is currently
/// disabled (the item's own flag or the group's) and its native input element (assigned by
/// <see cref="RadioGroupItemInput"/> while it builds; an item without an input part has none
/// and simply cannot be focused to). Internal: created by <see cref="RadioGroupItem"/> in
/// build order.
/// </summary>
internal sealed class RadioGroupEntry
{
    /// <summary>Creates one registered item.</summary>
    /// <param name="value">The item's value in the group.</param>
    /// <param name="isDisabled">Reads the item's effective disabled state (own or group's).</param>
    public RadioGroupEntry(string value, Func<bool> isDisabled)
    {
        Value = value;
        IsDisabled = isDisabled;
    }

    /// <summary>The item's value in the group.</summary>
    public string Value { get; }

    /// <summary>Whether the item is currently disabled (own flag or the group's).</summary>
    public Func<bool> IsDisabled { get; }

    /// <summary>The item's native input element, for focus moves; null until its input part builds.</summary>
    public Element? Element { get; set; }
}

/// <summary>
/// What the parts of a <see cref="RadioGroup"/> share: the <see cref="FormControlState"/> every
/// field part hangs off (the group's id and the required/disabled flags, plus the rendered
/// description/error registrations), the ownable selected value (see
/// <see cref="Internal.Controllable{T}"/>), the orientation, the input <c>name</c>, and the
/// roving-tabindex registry — items in build order. Internal: callers talk to the parts only,
/// and a part used outside its root throws when it reads this context.
/// </summary>
/// <remarks>
/// Modeled on Kobalte's <c>radio-group-context</c> merged with its form-control context, with
/// the deviations documented on <see cref="RadioGroup"/>. The tab stop is derived, not
/// remembered: the checked item while it is enabled, otherwise the first enabled item (the
/// APG radio group pattern — arrow keys select, so focus and selection never diverge except
/// after a rejected controlled change, where the tab stop correctly returns to the checked
/// item).
/// </remarks>
internal sealed class RadioGroupState
{
    /// <summary>The context the <see cref="RadioGroup"/> root provides and its parts read.</summary>
    public static readonly Context<RadioGroupState> Context = new("NetWasm.UI.BareComponents.RadioGroup");

    private readonly List<RadioGroupEntry> entries = new();

    // Bumped when an item registers or leaves, so a tab stop chosen before all items were
    // built is chosen again (the same pattern as ToggleGroupState).
    private readonly Signal<int> registrations = new(0);

    // Bumped on every user selection attempt, so the inputs' checked bindings re-run after a
    // rejected controlled change (the signal then never changed, and without it the browser's
    // own flip of the native input would linger in the DOM).
    private readonly Signal<int> sync = new(0);

    /// <summary>
    /// Creates the shared state for one radio group.
    /// </summary>
    /// <param name="form">The shared form-control wiring (the group's id and the required/disabled flags).</param>
    /// <param name="value">The ownable selected value.</param>
    /// <param name="onValueChange">Called with the new value on user selections only, or <see langword="null"/>.</param>
    /// <param name="orientation">The normalized orientation: <c>"horizontal"</c> or <c>"vertical"</c>.</param>
    /// <param name="name">The inputs' <c>name</c> for form submission, as given to the root.</param>
    public RadioGroupState(
        FormControlState form,
        Controllable<string?> value,
        Action<string?>? onValueChange,
        string orientation,
        string? name)
    {
        Form = form;
        ValueState = value;
        OnValueChange = onValueChange;
        Orientation = orientation;
        Name = name;
    }

    /// <summary>The shared form-control wiring: the group's id and flags, and the description/error registrations.</summary>
    public FormControlState Form { get; }

    /// <summary>The ownable selected value (controlled signal or one seeded from the default).</summary>
    public Controllable<string?> ValueState { get; }

    /// <summary>The value-change callback, fired only for user selections.</summary>
    public Action<string?>? OnValueChange { get; }

    /// <summary>The normalized orientation (<c>"horizontal"</c> or <c>"vertical"</c>).</summary>
    public string Orientation { get; }

    /// <summary>Whether arrow keys are up/down (the orientation is vertical).</summary>
    public bool Vertical => Orientation == "vertical";

    /// <summary>The inputs' <c>name</c> for form submission, as given to the root.</summary>
    public string? Name { get; }

    /// <summary>Whether <paramref name="value"/> is the selected value (tracked).</summary>
    /// <param name="value">The item's value.</param>
    public bool IsSelectedValue(string value) => ValueState.Value == value;

    /// <summary>
    /// The value an item's input <c>checked</c> DOM property shows (tracked): the selection,
    /// plus the sync counter so the binding also re-runs after a rejected controlled change.
    /// Read inside the input's checked binding.
    /// </summary>
    /// <param name="value">The item's value.</param>
    public bool DisplayChecked(string value)
    {
        _ = sync.Value;
        return IsSelectedValue(value);
    }

    /// <summary>
    /// The user-selection path: ignored while the group is disabled, otherwise writes the
    /// uncontrolled signal and fires <see cref="OnValueChange"/> through
    /// <see cref="Internal.Controllable{T}.Set(T, Action{T})"/> (selecting the already-selected
    /// value fires nothing). Always bumps the sync counter so a rejected controlled change
    /// re-syncs the inputs. Per-item disabled checks are the item's job (see
    /// <see cref="RadioGroupItemState.SelectItem"/>).
    /// </summary>
    /// <param name="value">The newly selected value.</param>
    public void Select(string? value)
    {
        if (!Form.Disabled.Value)
        {
            ValueState.Set(value, OnValueChange);
        }

        sync.Value = sync.Peek() + 1;
    }

    /// <summary>Re-runs the inputs' checked bindings without selecting (after a blocked attempt).</summary>
    public void BumpSync() => sync.Value = sync.Peek() + 1;

    /// <summary>Records a built item (in build order). Called by the item while it builds; paired with <see cref="Unregister"/> on cleanup.</summary>
    /// <param name="entry">The item to record.</param>
    public void Register(RadioGroupEntry entry)
    {
        entries.Add(entry);
        registrations.Value = registrations.Peek() + 1;
    }

    /// <summary>Removes an item's registration (on cleanup).</summary>
    /// <param name="entry">The item to remove.</param>
    public void Unregister(RadioGroupEntry entry)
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

    /// <summary>The build-order index of <paramref name="entry"/>, or -1 when it is not registered.</summary>
    /// <param name="entry">The item.</param>
    public int IndexOf(RadioGroupEntry entry)
    {
        for (var i = 0; i < entries.Count; i++)
        {
            if (ReferenceEquals(entries[i], entry)) return i;
        }

        return -1;
    }

    /// <summary>Whether the item at <paramref name="index"/> is disabled, for <see cref="RovingFocus.Move(string?, int, int, bool, bool, Func{int, bool}?, bool)"/>.</summary>
    /// <param name="index">The item index in build order.</param>
    public bool IsDisabledAt(int index) => index < 0 || index >= entries.Count || entries[index].IsDisabled();

    /// <summary>
    /// Whether <paramref name="entry"/> is the one tab stop (tracked): the checked item while
    /// it is enabled, otherwise the first enabled item, otherwise none. Read inside the item
    /// input's reactive <c>tabindex</c> binding.
    /// </summary>
    /// <param name="entry">The item asking.</param>
    public bool IsTabStop(RadioGroupEntry entry)
    {
        _ = registrations.Value;
        var selected = ValueState.Value;
        RadioGroupEntry? tabStop = null;
        if (selected is not null)
        {
            for (var i = 0; i < entries.Count; i++)
            {
                if (entries[i].Value == selected && !entries[i].IsDisabled())
                {
                    tabStop = entries[i];
                    break;
                }
            }
        }

        if (tabStop is null)
        {
            for (var i = 0; i < entries.Count; i++)
            {
                if (!entries[i].IsDisabled())
                {
                    tabStop = entries[i];
                    break;
                }
            }
        }

        return tabStop is not null && ReferenceEquals(tabStop, entry);
    }

    /// <summary>
    /// The roving-key path: moves focus from <paramref name="from"/> for <paramref name="key"/>
    /// — ArrowUp/ArrowDown in a vertical group, ArrowLeft/ArrowRight in a horizontal one,
    /// Home/End in both — wrapping around and skipping disabled items, and <em>selects</em>
    /// the item it lands on (the APG radio group pattern, through
    /// <see cref="RovingFocus.Move(string?, int, int, bool, bool, Func{int, bool}?, bool)"/>).
    /// </summary>
    /// <param name="key">The <c>keydown</c> key.</param>
    /// <param name="from">The item the key was pressed on.</param>
    public void MoveAndSelect(string? key, RadioGroupEntry from)
    {
        var to = RovingFocus.Move(key, IndexOf(from), entries.Count, Vertical, false, IsDisabledAt);
        if (to >= 0)
        {
            var target = entries[to];
            Select(target.Value);
            target.Element?.Focus();
        }
    }
}

/// <summary>
/// What the parts of one <see cref="RadioGroupItem"/> share: the group state, the item's value
/// and base id (the input/control/indicator/label ids derive from it), its registration entry,
/// the rendered input element (so the control can focus it), and whether a label part is
/// rendered (so the input can publish <c>aria-labelledby</c>). Internal: callers talk to the
/// parts only, and a part used outside its item throws when it reads this context.
/// </summary>
internal sealed class RadioGroupItemState
{
    /// <summary>The context the <see cref="RadioGroupItem"/> provides and its parts read.</summary>
    public static readonly Context<RadioGroupItemState> Context = new("NetWasm.UI.BareComponents.RadioGroupItem");

    private readonly Signal<bool> hasLabel = new(false);

    /// <summary>
    /// Creates the shared state for one radio item.
    /// </summary>
    /// <param name="group">The enclosing group's shared state.</param>
    /// <param name="value">The item's value.</param>
    /// <param name="disabled">Whether this item is disabled on its own (reactive); the group's flag applies on top.</param>
    /// <param name="entry">The item's registration entry in the group.</param>
    /// <param name="baseId">The item root's id; part ids are this plus <c>-input</c>/<c>-control</c>/<c>-indicator</c>/<c>-label</c>.</param>
    public RadioGroupItemState(
        RadioGroupState group,
        string value,
        Prop<bool> disabled,
        RadioGroupEntry entry,
        string baseId)
    {
        Group = group;
        Value = value;
        Disabled = disabled;
        Entry = entry;
        BaseId = baseId;
    }

    /// <summary>The enclosing group's shared state.</summary>
    public RadioGroupState Group { get; }

    /// <summary>The item's value in the group.</summary>
    public string Value { get; }

    /// <summary>Whether this item is disabled on its own. Read inside reactive lambdas to follow the item's prop.</summary>
    public Prop<bool> Disabled { get; }

    /// <summary>The item's registration entry in the group.</summary>
    public RadioGroupEntry Entry { get; }

    /// <summary>The item root's id; part ids derive from it.</summary>
    public string BaseId { get; }

    /// <summary>The rendered native input element, kept so the control part can focus it.</summary>
    public Element? InputElement { get; set; }

    /// <summary>Whether the item is effectively disabled (its own flag or the group's). Read inside reactive lambdas and event handlers.</summary>
    public bool EffectiveDisabled() => Disabled.Value || Group.Form.Disabled.Value;

    /// <summary>Whether this item is the group's selected value (tracked).</summary>
    public bool IsSelected() => Group.IsSelectedValue(Value);

    /// <summary>
    /// The item's user-selection path: ignored while effectively disabled (after bumping the
    /// group's sync counter, so a synthetic change on a disabled input re-syncs), otherwise
    /// selects this item's value through the group.
    /// </summary>
    public void SelectItem()
    {
        if (EffectiveDisabled())
        {
            Group.BumpSync();
            return;
        }

        Group.Select(Value);
    }

    /// <summary>Whether a label part is currently rendered (tracked).</summary>
    public bool HasLabel => hasLabel.Value;

    /// <summary>Records a rendered label part. Called by the label part while it builds; paired with <see cref="UnregisterLabel"/> on cleanup.</summary>
    public void RegisterLabel() => hasLabel.Value = true;

    /// <summary>Removes the label part's registration (on cleanup), so the input stops publishing <c>aria-labelledby</c>.</summary>
    public void UnregisterLabel() => hasLabel.Value = false;
}

/// <summary>
/// The <c>data-*</c> state every radio-group part publishes: the group's required/invalid flags,
/// the effective disabled state (item or group) and <c>data-checked</c> while the item is
/// selected (Kobalte's radio dataset). Placed before the caller's splat, so a caller
/// attribute of the same name wins.
/// </summary>
internal static class RadioGroupData
{
    /// <summary>The part's state attributes (reactive).</summary>
    /// <param name="group">The enclosing group's shared state.</param>
    /// <param name="effectiveDisabled">Reads the item's effective disabled state.</param>
    /// <param name="selected">Reads whether the item is selected.</param>
    public static Content Dataset(RadioGroupState group, Func<bool> effectiveDisabled, Func<bool> selected) =>
        Spread(
            Attr("data-required", () => group.Form.Required.Value ? "" : null),
            Attr("data-invalid", () => group.Form.Invalid.Value ? "" : null),
            DataState.Disabled(effectiveDisabled),
            Attr("data-checked", () => selected() ? "" : null));
}

/// <summary>
/// A set of checkable buttons of which one may be checked at a time (modeled on Kobalte's
/// <c>RadioGroup.Root</c>, following the WAI-ARIA radio group pattern): a
/// <c>&lt;div role="radiogroup"&gt;</c> that provides the state its parts share — a
/// <see cref="FormControlState"/> plus the ownable selected value and the roving-tabindex
/// registry — and renders <see cref="RadioGroupLabel"/>,
/// <see cref="RadioGroupDescription"/>, <see cref="RadioGroupError"/> and any number of
/// <see cref="RadioGroupItem"/>s around it.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="Id"/> is the <em>group element's</em> id (as in Kobalte): the label, description
/// and error ids derive from it as <c>&lt;id&gt;-label</c>, <c>&lt;id&gt;-description</c> and
/// <c>&lt;id&gt;-error</c>, and the root is named by the label part with
/// <c>aria-labelledby</c>, described by the rendered description/error parts with
/// <c>aria-describedby</c>, and publishes <c>aria-orientation</c>, <c>aria-required</c> and
/// <c>aria-disabled</c>. When <see cref="Id"/> is null the root generates one with
/// <c>UseId("radio-group")</c>; a caller <c>id</c> attribute splatted on the root wins over it
/// (and then no longer matches the derived ids).
/// </para>
/// <para>
/// One item is in the tab order at a time (roving tabindex on the native inputs): the checked
/// item, else the first enabled one. Arrow keys (up/down in a vertical group, left/right in a
/// horizontal one), Home and End move focus <em>and select</em> the item they land on,
/// wrapping around and skipping disabled items; Space selects the focused item (on the native
/// input through its native <c>change</c> — the input deliberately has no Space keydown
/// handler, so one keypress selects once — and on the control through its Space handler;
/// both route through the same selection path).
/// </para>
/// <para>
/// Deviations from Kobalte: there is no <c>readOnly</c> (a read-only group is a disabled-looking
/// one; use <see cref="Disabled"/>) and no <c>validationState</c> enum (there is no
/// <see cref="Invalid"/> prop, so no <c>data-invalid</c> is published by the group and every
/// input is valid; each item still publishes the absent attribute for parity), no per-item
/// description part (<see cref="RadioGroupItemDescription"/> in Kobalte — use the group's
/// <see cref="RadioGroupDescription"/>), no custom per-part <c>id</c> props (ids are the
/// deterministic item-id suffixes, see <see cref="RadioGroupItem"/>), the group label is a
/// native <c>&lt;label&gt;</c> (Kobalte renders a <c>&lt;span&gt;</c>) whose <c>for</c> points at
/// the group element and is inert, the value-change callback follows the library convention
/// (<see cref="OnValueChange"/>, not Kobalte's <c>onChange</c>), there is no <c>as</c>
/// polymorphism (library-wide v1 decision) — the root is always a <c>&lt;div&gt;</c> —, the
/// native inputs are not visually hidden by the library (no CSS ships here; consumers hide
/// them with their own CSS, as the demo does), and a form reset does not restore
/// <see cref="DefaultValue"/>. A part used outside a <see cref="RadioGroup"/> throws the
/// context error (<c>No value provided for context
/// 'NetWasm.UI.BareComponents.RadioGroup'</c>).
/// </para>
/// </remarks>
public sealed class RadioGroup : Component
{
    /// <summary>
    /// The group element's id. Null (the default) generates one with
    /// <c>UseId("radio-group")</c>; the label, description and error ids derive from it as
    /// <c>&lt;id&gt;-label</c>, <c>&lt;id&gt;-description</c> and <c>&lt;id&gt;-error</c>.
    /// </summary>
    public string? Id { get; set; }

    /// <summary>The controlled selected value. When given, the caller owns the signal and writes it back (typically from <see cref="OnValueChange"/>); the component never writes it.</summary>
    public Signal<string?>? Value { get; set; }

    /// <summary>The initial selected value when uncontrolled (<see cref="Value"/> is null). Defaults to none selected.</summary>
    public string? DefaultValue { get; set; }

    /// <summary>Called with the new selected value on user selections only — never when the caller writes <see cref="Value"/>.</summary>
    /// <remarks>
    /// Deviation from Kobalte's naming: Kobalte calls this <c>onChange</c>; this library's
    /// convention is <c>OnValueChange</c> (see <c>AGENTS.md</c>).
    /// </remarks>
    public Action<string?>? OnValueChange { get; set; }

    /// <summary>Whether the whole group is disabled. Publishes <c>data-disabled</c> on the root and every part and disables every input (an item's own <see cref="RadioGroupItem.Disabled"/> disables only it); user selections are then ignored.</summary>
    public Prop<bool> Disabled { get; set; } = false;

    /// <summary>Whether the user must select an item before the owning form can be submitted. Publishes <c>data-required</c> on the root and every part, <c>aria-required</c> on the root, and marks every input required (natively, the group is then invalid until one is checked, as in Kobalte).</summary>
    public Prop<bool> Required { get; set; } = false;

    /// <summary>The axis the items align with: <c>"vertical"</c> (the default) or <c>"horizontal"</c>, published as <c>aria-orientation</c> and <c>data-orientation</c> on the root and selecting the arrow keys. Any value other than <c>"horizontal"</c> counts as vertical.</summary>
    public string Orientation { get; set; } = "vertical";

    /// <summary>The inputs' <c>name</c>, submitted with the owning form as a name/value pair. Null publishes no <c>name</c> (the roving arrow keys still work; they are implemented, not native).</summary>
    public string? Name { get; set; }

    /// <summary>The group's parts and items: label, items, description and error, in any order.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var orientation = Orientation == "horizontal" ? "horizontal" : "vertical";
        var explicitId = Id;
        var groupId = string.IsNullOrEmpty(explicitId) ? UseId("radio-group") : explicitId!;
        var form = new FormControlState(groupId, Required, Disabled, false);
        var state = new RadioGroupState(
            form,
            new Controllable<string?>(Value, DefaultValue),
            OnValueChange,
            orientation,
            Name);
        Provide(FormControlState.Context, form);
        Provide(RadioGroupState.Context, state);
        return Div(
            Id(groupId),
            Part.Slot("radio-group"),
            Attr("role", "radiogroup"),
            Attr("aria-orientation", orientation),
            DataState.Orientation(orientation),
            Attr("aria-labelledby", () => form.AriaLabelledBy()),
            Attr("aria-describedby", () => form.DescribedBy()),
            Attr("aria-required", () => Required.Value ? "true" : null),
            Attr("aria-disabled", () => Disabled.Value ? "true" : null),
            FormControlData.Dataset(form),
            Splat(Attributes),
            ChildContent is null ? Spread() : ChildContent);
    }
}

/// <summary>
/// The label that names the radio group: the shared <see cref="FormControlLabel"/> (native
/// <c>&lt;label&gt;</c>, own id <c>&lt;id&gt;-label</c>, required indicator) re-marked as
/// <c>data-slot="radio-group-label"</c>. The group root references it with
/// <c>aria-labelledby</c>. Must be used inside a <see cref="RadioGroup"/> (using it outside
/// throws the context error).
/// </summary>
/// <remarks>
/// Deviation from Kobalte: the group label is a <c>&lt;span&gt;</c> there (there is no single
/// input to point a <c>for</c> at); here every label part is the shared native
/// <c>&lt;label&gt;</c>, whose <c>for</c> points at the group element's id and is inert.
/// </remarks>
public sealed class RadioGroupLabel : Component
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
        _ = Use(RadioGroupState.Context);
        var attributes = new Content[1 + Attributes.Length];
        attributes[0] = Part.Slot("radio-group-label");
        Array.Copy(Attributes, 0, attributes, 1, Attributes.Length);
        return new FormControlLabel
        {
            ChildContent = ChildContent,
            RequiredIndicator = RequiredIndicator,
            Attributes = attributes,
        }.Render();
    }
}

/// <summary>
/// The description that gives the user more information on the radio group: the shared
/// <see cref="FormControlDescription"/> (id <c>&lt;id&gt;-description</c>) re-marked as
/// <c>data-slot="radio-group-description"</c>. While rendered it registers itself, so the
/// group's and every input's <c>aria-describedby</c> reference it. Must be used inside a
/// <see cref="RadioGroup"/> (using it outside throws the context error).
/// </summary>
public sealed class RadioGroupDescription : Component
{
    /// <summary>The description's text/content.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        _ = Use(RadioGroupState.Context);
        var attributes = new Content[1 + Attributes.Length];
        attributes[0] = Part.Slot("radio-group-description");
        Array.Copy(Attributes, 0, attributes, 1, Attributes.Length);
        return new FormControlDescription
        {
            ChildContent = ChildContent,
            Attributes = attributes,
        }.Render();
    }
}

/// <summary>
/// The error message that tells the user how to fix the radio group: the shared
/// <see cref="FormControlError"/> (id <c>&lt;id&gt;-error</c>, <c>role="alert"</c>) re-marked
/// as <c>data-slot="radio-group-error"</c>. While rendered it registers itself, so the group's
/// and every input's <c>aria-describedby</c> reference it; the caller controls its presence
/// (typically <c>@if</c> on an empty required selection). Must be used inside a
/// <see cref="RadioGroup"/> (using it outside throws the context error).
/// </summary>
/// <remarks>
/// Deviation from Kobalte's naming: Kobalte calls this part <c>ErrorMessage</c>; this library
/// uses <see cref="RadioGroupError"/> to match <see cref="FormControlError"/>.
/// </remarks>
public sealed class RadioGroupError : Component
{
    /// <summary>The error message's text/content.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        _ = Use(RadioGroupState.Context);
        var attributes = new Content[1 + Attributes.Length];
        attributes[0] = Part.Slot("radio-group-error");
        Array.Copy(Attributes, 0, attributes, 1, Attributes.Length);
        return new FormControlError
        {
            ChildContent = ChildContent,
            Attributes = attributes,
        }.Render();
    }
}

/// <summary>
/// The root container for one radio button (Kobalte's <c>RadioGroup.Item</c>): a
/// <c>&lt;div role="group"&gt;</c> with <see cref="Value"/>'s slot marker, publishing the
/// group's required flag, the effective disabled state and <c>data-checked</c> while selected,
/// rendering <see cref="RadioGroupItemInput"/>, <see cref="RadioGroupItemControl"/> (usually
/// wrapping <see cref="RadioGroupItemIndicator"/>) and <see cref="RadioGroupItemLabel"/>
/// around it. The item registers itself with the group in build order (for the roving
/// tabindex and the arrow keys) and unregisters on cleanup. Must be used inside a
/// <see cref="RadioGroup"/> (using it outside throws the context error).
/// </summary>
/// <remarks>
/// <para>
/// <see cref="Id"/> is the item root's id (as in Kobalte): the input id is <c>&lt;id&gt;-input</c>,
/// the control's <c>&lt;id&gt;-control</c>, the indicator's <c>&lt;id&gt;-indicator</c> and the
/// label's <c>&lt;id&gt;-label</c> (its <c>for</c> points at the input). When <see cref="Id"/> is
/// null the item generates one with <c>UseId("radio-group-item")</c>. There are no custom
/// per-part <c>id</c> props (a deviation from Kobalte, whose parts accept their own ids).
/// </para>
/// <para>
/// Deviations: no per-item description part (see <see cref="RadioGroup"/>); there is no
/// <c>data-valid</c> (there is no validation state); no <c>as</c> polymorphism — the item is
/// always a <c>&lt;div&gt;</c>.
/// </para>
/// </remarks>
public sealed class RadioGroupItem : Component
{
    /// <summary>
    /// The item root's id; part ids derive from it as <c>&lt;id&gt;-input</c>,
    /// <c>&lt;id&gt;-control</c>, <c>&lt;id&gt;-indicator</c> and <c>&lt;id&gt;-label</c>. Null (the
    /// default) generates one with <c>UseId("radio-group-item")</c>.
    /// </summary>
    public string? Id { get; set; }

    /// <summary>The item's value in the group, submitted as the group's value when selected. Every item should use a unique value; an item without one has the empty value.</summary>
    public string? Value { get; set; }

    /// <summary>Whether this item is disabled (in addition to the group's <see cref="RadioGroup.Disabled"/>). Publishes <c>data-disabled</c>, disables its input, is skipped by the arrow keys, and cannot be selected.</summary>
    public Prop<bool> Disabled { get; set; } = false;

    /// <summary>The item's parts: input, control, indicator and label, in any order.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var group = Use(RadioGroupState.Context);
        var value = Value ?? "";
        var explicitId = Id;
        var itemId = string.IsNullOrEmpty(explicitId) ? UseId("radio-group-item") : explicitId!;
        var ownDisabled = Disabled;
        Func<bool> effectiveDisabled = () => ownDisabled.Value || group.Form.Disabled.Value;
        var entry = new RadioGroupEntry(value, effectiveDisabled);
        var state = new RadioGroupItemState(group, value, ownDisabled, entry, itemId);
        group.Register(entry);
        OnCleanup(() => group.Unregister(entry));
        Provide(RadioGroupItemState.Context, state);
        return Div(
            Id(itemId),
            string.IsNullOrEmpty(value) ? Part.Slot("radio-group-item") : Part.Slot("radio-group-item", value),
            Attr("role", "group"),
            RadioGroupData.Dataset(group, effectiveDisabled, () => state.IsSelected()),
            Splat(Attributes),
            ChildContent is null ? Spread() : ChildContent);
    }
}

/// <summary>
/// The native <c>&lt;input type="radio"&gt;</c> of a <see cref="RadioGroupItem"/>: the focusable
/// widget, with <c>name</c>/<c>value</c>, the bound <c>checked</c> DOM property, the roving
/// <c>tabindex</c> (0 on the checked item, else the first enabled), <c>disabled</c>/<c>required</c>
/// and <c>aria-labelledby</c> (at the label part while rendered) / <c>aria-describedby</c> (at
/// the group's description/error parts) all following the group and item reactively. A native
/// <c>change</c> (clicking the input, a label click activating it, or the browser's native
/// Space activation of a focused radio) selects the item; the arrow keys, Home and End move
/// <em>and select</em> (see <see cref="RadioGroupState.MoveAndSelect"/>). There is deliberately
/// no Space keydown handler on this input: the native input already selects on Space (through
/// the <c>change</c> above), so a keydown branch would fire the selection twice — a controlled
/// caller who rejects the change would see <c>OnValueChange</c> twice for one keypress. Must
/// be used inside a <see cref="RadioGroupItem"/> (using it outside throws the context error).
/// </summary>
/// <remarks>
/// The label association is the native <c>for</c> on <see cref="RadioGroupItemLabel"/>. Input
/// visibility policy: this input <em>is</em> the widget, so the library does not visually hide
/// it (no CSS ships here, and no hiding style is applied) — it stays visible by default;
/// consumers hide it with their own CSS and style <see cref="RadioGroupItemControl"/> instead,
/// as the demo does. (Carrier inputs that only submit a form value — <see cref="SwitchInput"/>,
/// the OTP hidden input, the Rating and NumberField hidden inputs and <see cref="FileFieldInput"/> —
/// are the opposite: functionally visually hidden by the library.) Extra input attributes go
/// through the caller's attributes, splatted after the component's own, so a caller attribute
/// wins.
/// </remarks>
public sealed class RadioGroupItemInput : Component
{
    protected override Node Build()
    {
        var state = Use(RadioGroupItemState.Context);
        var group = state.Group;
        var form = group.Form;
        var entry = state.Entry;
        Element input = null!;
        input = Input(
            Id(state.BaseId + "-input"),
            Attr("type", "radio"),
            Part.Slot("radio-group-item-input"),
            Attr("name", () => group.Name),
            Attr("value", state.Value),
            Checked(() => group.DisplayChecked(state.Value)),
            Attr("tabindex", () => group.IsTabStop(entry) ? "0" : "-1"),
            Attr("disabled", () => state.EffectiveDisabled() ? "" : null),
            Attr("required", () => form.Required.Value ? "" : null),
            Attr("aria-labelledby", () => state.HasLabel ? state.BaseId + "-label" : null),
            Attr("aria-describedby", () => form.DescribedBy()),
            RadioGroupData.Dataset(group, () => state.EffectiveDisabled(), () => state.IsSelected()),
            Splat(Attributes),
            OnChange(e =>
            {
                if (e.Checked) state.SelectItem();
            }),
            // No Space handling here: the native radio input already selects on Space
            // (the browser fires change, routed through the handler above), so a Space
            // keydown branch would select twice — a caller who rejects the change in
            // controlled mode would see OnValueChange fire twice for one keypress.
            // MoveAndSelect ignores non-navigation keys (Space included).
            OnKeyDown(e => group.MoveAndSelect(e.Key, entry)));
        entry.Element = input;
        state.InputElement = input;
        OnCleanup(() =>
        {
            if (ReferenceEquals(entry.Element, input)) entry.Element = null;
            if (ReferenceEquals(state.InputElement, input)) state.InputElement = null;
        });
        return input;
    }
}

/// <summary>
/// The element that visually represents the radio item: a <c>&lt;div&gt;</c> publishing the
/// item dataset. Clicking it (or pressing Space on it, as in Kobalte) selects the item through
/// the group and focuses the native input, so keyboard focus lands on the one tabbable element.
/// The arrow keys on it rove and select like the input's. Usually wraps a
/// <see cref="RadioGroupItemIndicator"/>. Must be used inside a <see cref="RadioGroupItem"/>
/// (using it outside throws the context error).
/// </summary>
/// <remarks>
/// The control itself is not tabbable (no <c>tabindex</c>): the native input is. A caller
/// <c>tabindex</c> attribute would make the div focusable in addition — do not add one.
/// </remarks>
public sealed class RadioGroupItemControl : Component
{
    /// <summary>The control's content, typically a <see cref="RadioGroupItemIndicator"/>.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var state = Use(RadioGroupItemState.Context);
        var group = state.Group;
        var entry = state.Entry;
        return Div(
            Id(state.BaseId + "-control"),
            Part.Slot("radio-group-item-control"),
            RadioGroupData.Dataset(group, () => state.EffectiveDisabled(), () => state.IsSelected()),
            Splat(Attributes),
            OnClick(() =>
            {
                state.SelectItem();
                state.InputElement?.Focus();
            }),
            OnKeyDown(e =>
            {
                if (e.Key == " ")
                {
                    state.SelectItem();
                    state.InputElement?.Focus();
                }
                else
                {
                    group.MoveAndSelect(e.Key, entry);
                }
            }),
            ChildContent is null ? Spread() : ChildContent);
    }
}

/// <summary>
/// The visual indicator rendered only while the item is selected (or while
/// <see cref="ForceMount"/> is set): a <c>&lt;div&gt;</c> with id <c>&lt;id&gt;-indicator</c>
/// publishing the item dataset, for a dot or icon — or as a wrapper around one. Must be used
/// inside a <see cref="RadioGroupItem"/> (using it outside throws the context error).
/// </summary>
/// <remarks>
/// A component builds exactly one root node, so the indicator sits in a bare wrapper
/// <c>&lt;span&gt;</c> (no slot, no attributes of its own) that is always present; the
/// indicator — the part consumers style — appears and leaves with the selection. The caller's
/// attributes land on the indicator. Deviation from Kobalte: there is no exit-animation hold
/// before the indicator leaves (Kobalte keeps it mounted for its exit transition); it leaves
/// at once when the selection moves away.
/// </remarks>
public sealed class RadioGroupItemIndicator : Component
{
    /// <summary>Whether to render the indicator even while the item is not selected (for exit animations or always-mounted styling hooks).</summary>
    public Prop<bool> ForceMount { get; set; } = false;

    /// <summary>The indicator's content (for example a dot or icon).</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var state = Use(RadioGroupItemState.Context);
        var group = state.Group;
        var forceMount = ForceMount;
        return Span(
            When(
                () => forceMount.Value || state.IsSelected(),
                () => Div(
                    Id(state.BaseId + "-indicator"),
                    Part.Slot("radio-group-item-indicator"),
                    RadioGroupData.Dataset(group, () => state.EffectiveDisabled(), () => state.IsSelected()),
                    Splat(Attributes),
                    ChildContent is null ? Spread() : ChildContent)));
    }
}

/// <summary>
/// The label that names the radio item: a native <c>&lt;label&gt;</c> with id
/// <c>&lt;id&gt;-label</c> and <c>for</c> at the item's input, publishing the item dataset.
/// Clicking it activates the native input, which selects the item through its change handler.
/// While rendered it registers itself, so the input publishes <c>aria-labelledby</c> at it.
/// Must be used inside a <see cref="RadioGroupItem"/> (using it outside throws the context error).
/// </summary>
public sealed class RadioGroupItemLabel : Component
{
    /// <summary>The label's text/content.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var state = Use(RadioGroupItemState.Context);
        state.RegisterLabel();
        OnCleanup(() => state.UnregisterLabel());
        return Label(
            Id(state.BaseId + "-label"),
            Attr("for", state.BaseId + "-input"),
            Part.Slot("radio-group-item-label"),
            RadioGroupData.Dataset(state.Group, () => state.EffectiveDisabled(), () => state.IsSelected()),
            Splat(Attributes),
            ChildContent is null ? Spread() : ChildContent);
    }
}
