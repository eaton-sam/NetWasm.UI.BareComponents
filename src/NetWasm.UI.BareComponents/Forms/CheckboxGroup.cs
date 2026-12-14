using System;
using System.Collections.Generic;
using NetWasm.UI;
using NetWasm.UI.BareComponents.Internal;
using NetWasm.UI.Reactive;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents.Forms;

/// <summary>
/// One registered item of a <see cref="CheckboxGroup"/>: its value in the group's value list.
/// Internal: created by a group-owned <see cref="Checkbox"/> while it builds, in build order,
/// so the select-all checkbox can derive its all/some-checked state and select in registration
/// order (Kobalte takes an explicit <c>allValues</c> list for this; here the items themselves
/// are the list).
/// </summary>
internal sealed class CheckboxGroupEntry
{
    /// <summary>Creates one registered item.</summary>
    /// <param name="value">The item's value in the group's value list.</param>
    public CheckboxGroupEntry(string value)
    {
        Value = value;
    }

    /// <summary>The item's value in the group's value list.</summary>
    public string Value { get; }
}

/// <summary>
/// What the parts of a <see cref="CheckboxGroup"/> share: the <see cref="FormControlState"/>
/// every field part hangs off (the group's id and the required/disabled flags, plus the
/// rendered description/error registrations the group's <c>aria-describedby</c> derives from),
/// the ownable value list (the checked checkboxes' values, see
/// <see cref="Internal.Controllable{T}"/>), the input <c>name</c> submitted by every checked
/// item, and the registry of group-owned items in build order. Internal: callers talk to the
/// parts only, and a part used outside its root throws when it reads this context.
/// </summary>
/// <remarks>
/// Modeled on Kobalte's <c>checkbox-group-context</c> merged with its form-control context,
/// with the deviations documented on <see cref="CheckboxGroup"/>: no explicit <c>allValues</c>
/// (the registered items are the list), no <c>readOnly</c> and no <c>validationState</c> (the
/// group's invalid state is not modeled, as in <see cref="FormControlState"/>).
/// </remarks>
internal sealed class CheckboxGroupState
{
    /// <summary>The context the <see cref="CheckboxGroup"/> root provides and its parts read.</summary>
    public static readonly Context<CheckboxGroupState> Context = new("NetWasm.UI.BareComponents.CheckboxGroup");

    private readonly List<CheckboxGroupEntry> entries = new();

    // Bumped when an item registers or leaves, so all/some-checked derivations re-run (the
    // same pattern as ToggleGroupState).
    private readonly Signal<int> registrations = new(0);

    /// <summary>
    /// Creates the shared state for one checkbox group.
    /// </summary>
    /// <param name="form">The shared form-control wiring (the group's id and the required/disabled flags).</param>
    /// <param name="values">The ownable value list (the checked items' values).</param>
    /// <param name="onValueChange">Called with the new value list on user changes only, or <see langword="null"/>.</param>
    /// <param name="name">The <c>name</c> every checked item submits under, as given to the root.</param>
    public CheckboxGroupState(
        FormControlState form,
        Controllable<IReadOnlyList<string>> values,
        Action<IReadOnlyList<string>>? onValueChange,
        string? name)
    {
        Form = form;
        ValuesState = values;
        OnValueChange = onValueChange;
        Name = name;
    }

    /// <summary>The shared form-control wiring: the group's id and flags, and the description/error registrations.</summary>
    public FormControlState Form { get; }

    /// <summary>The ownable value list: the checked items' values (controlled signal or one seeded from the default).</summary>
    public Controllable<IReadOnlyList<string>> ValuesState { get; }

    /// <summary>The value-change callback, fired only for user changes.</summary>
    public Action<IReadOnlyList<string>>? OnValueChange { get; }

    /// <summary>The <c>name</c> every checked item submits under, as given to the root.</summary>
    public string? Name { get; }

    /// <summary>Whether the group is disabled (through the shared form state). Read inside reactive lambdas to follow the root's prop.</summary>
    public bool IsDisabled() => Form.Disabled.Value;

    /// <summary>Records a built item (in build order). Called by a group-owned <see cref="Checkbox"/> while it builds; paired with <see cref="Unregister"/> on cleanup.</summary>
    /// <param name="entry">The item to record.</param>
    public void Register(CheckboxGroupEntry entry)
    {
        entries.Add(entry);
        registrations.Value = registrations.Peek() + 1;
    }

    /// <summary>Removes an item's registration (on cleanup).</summary>
    /// <param name="entry">The item to remove.</param>
    public void Unregister(CheckboxGroupEntry entry)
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

    private static bool Contains(IReadOnlyList<string>? values, string value)
    {
        if (values is null) return false;
        for (var i = 0; i < values.Count; i++)
        {
            if (values[i] == value) return true;
        }

        return false;
    }

    /// <summary>Whether <paramref name="value"/> is in the group's values (tracked).</summary>
    /// <param name="value">The item's value.</param>
    public bool IsChecked(string value) => Contains(ValuesState.Value, value);

    /// <summary>Whether <paramref name="value"/> is in the group's values, without tracking (for event handlers).</summary>
    /// <param name="value">The item's value.</param>
    public bool IsCheckedPeek(string value) => Contains(ValuesState.Signal.Peek(), value);

    /// <summary>
    /// Whether every registered item is checked (tracked): false while no item is registered.
    /// Read inside reactive lambdas (the select-all checkbox's checked state).
    /// </summary>
    public bool IsAllChecked()
    {
        _ = registrations.Value;
        if (entries.Count == 0) return false;
        var values = ValuesState.Value;
        for (var i = 0; i < entries.Count; i++)
        {
            if (!Contains(values, entries[i].Value)) return false;
        }

        return true;
    }

    /// <summary>Whether every registered item is checked, without tracking (for event handlers).</summary>
    public bool IsAllCheckedPeek()
    {
        if (entries.Count == 0) return false;
        var values = ValuesState.Signal.Peek();
        for (var i = 0; i < entries.Count; i++)
        {
            if (!Contains(values, entries[i].Value)) return false;
        }

        return true;
    }

    /// <summary>
    /// Whether at least one registered item is checked (tracked). Read inside reactive lambdas
    /// (the select-all checkbox's indeterminate state is some-but-not-all).
    /// </summary>
    public bool IsSomeChecked()
    {
        _ = registrations.Value;
        var values = ValuesState.Value;
        for (var i = 0; i < entries.Count; i++)
        {
            if (Contains(values, entries[i].Value)) return true;
        }

        return false;
    }

    /// <summary>
    /// Checks or unchecks one item (the user-change path for a group-owned checkbox): adds the
    /// value at the end of the list or removes it, writes the uncontrolled signal and fires
    /// <see cref="OnValueChange"/> through <see cref="Internal.Controllable{T}.Set(T, Action{T})"/>,
    /// then fires the item's own checked-change callback. A no-op when the membership already
    /// matches <paramref name="target"/> (no callback fires). Disabled checks are the item's job
    /// (its form state already includes the group's disabled flag).
    /// </summary>
    /// <param name="value">The item's value.</param>
    /// <param name="target">Whether the item should be checked.</param>
    /// <param name="onItemCheckedChange">The item's own checked-change callback, fired after the group's when the membership changed.</param>
    public void SetChecked(string value, bool target, Action<bool>? onItemCheckedChange)
    {
        var current = ValuesState.Signal.Peek();
        var has = Contains(current, value);
        if (has == target) return;

        var next = current is null ? new List<string>() : new List<string>(current);
        if (target)
        {
            next.Add(value);
        }
        else
        {
            for (var i = next.Count - 1; i >= 0; i--)
            {
                if (next[i] == value) next.RemoveAt(i);
            }
        }

        ValuesState.Set(next, OnValueChange);
        onItemCheckedChange?.Invoke(target);
    }

    /// <summary>
    /// Checks or unchecks every registered item (the user-change path for the select-all
    /// checkbox): when checking, the missing values are appended in registration order; when
    /// unchecking, the registered values are removed and any other values in the list are kept
    /// (as in Kobalte). Fires <see cref="OnValueChange"/> only when the list actually changes.
    /// Disabled checks are the select-all checkbox's job.
    /// </summary>
    /// <param name="target">Whether every item should be checked.</param>
    /// <returns>Whether the group's value list actually changed (false when no item is
    /// registered, or when the list already matched <paramref name="target"/>), so the
    /// select-all checkbox fires its own callback only for a real change.</returns>
    public bool SetAllChecked(bool target)
    {
        var current = ValuesState.Signal.Peek();
        var next = current is null ? new List<string>() : new List<string>(current);
        var changed = false;
        if (target)
        {
            for (var i = 0; i < entries.Count; i++)
            {
                if (!Contains(next, entries[i].Value))
                {
                    next.Add(entries[i].Value);
                    changed = true;
                }
            }
        }
        else
        {
            for (var i = next.Count - 1; i >= 0; i--)
            {
                for (var j = 0; j < entries.Count; j++)
                {
                    if (next[i] == entries[j].Value)
                    {
                        next.RemoveAt(i);
                        changed = true;
                        break;
                    }
                }
            }
        }

        if (changed) ValuesState.Set(next, OnValueChange);
        return changed;
    }
}

/// <summary>
/// A set of checkboxes sharing one value: the list of the checked checkboxes' values (modeled
/// on Kobalte's <c>CheckboxGroup.Root</c>): a <c>&lt;div role="group"&gt;</c> that provides the
/// state its parts share — a <see cref="FormControlState"/> plus the ownable value list — and
/// renders <see cref="CheckboxGroupLabel"/>, <see cref="CheckboxGroupDescription"/>,
/// <see cref="CheckboxGroupError"/>, <see cref="CheckboxGroupSelectAll"/> and any number of
/// <see cref="Checkbox"/>es around it. A checkbox with a <see cref="Checkbox.Value"/> inside
/// the group is owned by the group (see <see cref="Checkbox"/>); checkboxes without one keep
/// their standalone state.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="Id"/> is the <em>group element's</em> id (as in Kobalte, unlike the input-owned
/// ids of the single-field components): the label, description and error ids derive from it as
/// <c>&lt;id&gt;-label</c>, <c>&lt;id&gt;-description</c> and <c>&lt;id&gt;-error</c>, and the root
/// is named by the label part with <c>aria-labelledby</c> and described by the rendered
/// description/error parts with <c>aria-describedby</c>. When <see cref="Id"/> is null the root
/// generates one with <c>UseId("checkbox-group")</c>; a caller <c>id</c> attribute splatted on
/// the root wins over it (and then no longer matches the derived ids).
/// </para>
/// <para>
/// Deviations from Kobalte: there is no explicit <c>allValues</c> prop — the select-all
/// checkbox derives all/some-checked from the items registered in build order, and selects
/// them in that order; there is no <c>readOnly</c> (use <see cref="Disabled"/>) and no
/// <c>validationState</c> enum or <c>Form</c> error distribution (there is no <see cref="Invalid"/>
/// prop, so the group itself publishes no <c>data-invalid</c>; each checkbox keeps its own).
/// <see cref="Required"/> is presentational only, as in Kobalte (<c>data-required</c> on the
/// root and the group parts; native checkboxes have no group-level required, and it is not
/// inherited by the items, which would require every one of them to be checked). The children
/// checkboxes keep their own <see cref="Checkbox.OnCheckedChange"/> callbacks (fired after the
/// group's, as in Kobalte). The value-change callback follows the library convention
/// (<see cref="OnValueChange"/>, not Kobalte's <c>onChange</c>). The select-all part is
/// <see cref="CheckboxGroupSelectAll"/> (Kobalte's <c>Checkbox</c> with a <c>parent</c> prop).
/// There is no <c>as</c> polymorphism (library-wide v1 decision) — the root is always a
/// <c>&lt;div&gt;</c> and the label parts are native <c>&lt;label&gt;</c>s (Kobalte renders the
/// group label as a <c>&lt;span&gt;</c>). A form reset does not restore <see cref="DefaultValue"/>
/// (there is no form-reset listener in NetWasm.UI). A part used outside a
/// <see cref="CheckboxGroup"/> throws the context error (<c>No value provided for context
/// 'NetWasm.UI.BareComponents.CheckboxGroup'</c>).
/// </para>
/// </remarks>
public sealed class CheckboxGroup : Component
{
    /// <summary>
    /// The group element's id. Null (the default) generates one with
    /// <c>UseId("checkbox-group")</c>; the label, description and error ids derive from it as
    /// <c>&lt;id&gt;-label</c>, <c>&lt;id&gt;-description</c> and <c>&lt;id&gt;-error</c>.
    /// </summary>
    public string? Id { get; set; }

    /// <summary>The controlled values: the checked items' values. When given, the caller owns the signal and writes it back (typically from <see cref="OnValueChange"/>); the component never writes it.</summary>
    public Signal<IReadOnlyList<string>>? Value { get; set; }

    /// <summary>The initial checked values when uncontrolled (<see cref="Value"/> is null). Defaults to none checked; copied at build time, so later mutation of the caller's list does not leak in.</summary>
    public IReadOnlyList<string>? DefaultValue { get; set; }

    /// <summary>Called with the new value list on user changes only — never when the caller writes <see cref="Value"/>.</summary>
    /// <remarks>
    /// Deviation from Kobalte's naming: Kobalte calls this <c>onChange</c>; this library's
    /// convention is <c>OnValueChange</c> (see <c>AGENTS.md</c>).
    /// </remarks>
    public Action<IReadOnlyList<string>>? OnValueChange { get; set; }

    /// <summary>Whether every checkbox in the group is disabled. Publishes <c>data-disabled</c> on the root and the group parts and disables every item (an item's own <see cref="Checkbox.Disabled"/> disables only it); user changes anywhere in the group are then ignored.</summary>
    public Prop<bool> Disabled { get; set; } = false;

    /// <summary>Whether the user must check at least one checkbox. Presentational only (as in Kobalte): publishes <c>data-required</c> on the root and the group parts and <c>aria-required</c> on the root; it is not inherited by the items.</summary>
    public Prop<bool> Required { get; set; } = false;

    /// <summary>The <c>name</c> every checked item submits its value under with its owning form (an item's own <see cref="Checkbox.Name"/> applies when the group sets none). Null publishes no <c>name</c> on the group (each item falls back to its own).</summary>
    public string? Name { get; set; }

    /// <summary>The group's parts and items: label, select-all checkbox, checkboxes, description and error, in any order.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var explicitId = Id;
        var groupId = string.IsNullOrEmpty(explicitId) ? UseId("checkbox-group") : explicitId!;
        var form = new FormControlState(groupId, Required, Disabled, false);
        var initial = DefaultValue is null ? new List<string>() : new List<string>(DefaultValue);
        var state = new CheckboxGroupState(
            form,
            new Controllable<IReadOnlyList<string>>(Value, initial),
            OnValueChange,
            Name);
        Provide(FormControlState.Context, form);
        Provide(CheckboxGroupState.Context, state);
        return Div(
            Id(groupId),
            Part.Slot("checkbox-group"),
            Attr("role", "group"),
            Attr("aria-labelledby", () => form.AriaLabelledBy()),
            Attr("aria-describedby", () => form.DescribedBy()),
            Attr("aria-disabled", () => Disabled.Value ? "true" : null),
            Attr("aria-required", () => Required.Value ? "true" : null),
            FormControlData.Dataset(form),
            Splat(Attributes),
            ChildContent is null ? Spread() : ChildContent);
    }
}

/// <summary>
/// The "select all" checkbox of a <see cref="CheckboxGroup"/> (Kobalte's <c>Checkbox</c> with a
/// <c>parent</c> prop): a checkbox whose checked state is "every registered item checked" and
/// whose indeterminate state is "some but not all", toggling all/none. It renders a
/// <see cref="Checkbox"/> (published as <c>data-slot="checkbox-group-select-all"</c> on its
/// root), so its content is the checkbox's parts (<see cref="CheckboxInput"/>,
/// <see cref="CheckboxControl"/> with <see cref="CheckboxIndicator"/>,
/// <see cref="CheckboxLabel"/>), exactly as inside a plain <see cref="Checkbox"/>. The
/// select-all checkbox is not itself a group item and submits nothing with a form (its input
/// carries no <c>name</c>). Must be used inside a <see cref="CheckboxGroup"/> (using it outside
/// throws the context error).
/// </summary>
/// <remarks>
/// Deviation from Kobalte: there is no <c>parent</c> prop on <see cref="Checkbox"/> and no
/// <c>allValues</c> choice — the selection is every <see cref="Checkbox"/> with a
/// <see cref="Checkbox.Value"/> registered in the group, in build order. Clearing keeps values
/// in the group's list that no registered item owns, as in Kobalte.
/// </remarks>
public sealed class CheckboxGroupSelectAll : Component
{
    /// <summary>
    /// The input's id (the select-all checkbox's own, as on <see cref="Checkbox"/>). Null
    /// generates one with <c>UseId("checkbox")</c>.
    /// </summary>
    public string? Id { get; set; }

    /// <summary>Whether this select-all checkbox is disabled (in addition to the group's <see cref="CheckboxGroup.Disabled"/>).</summary>
    public Prop<bool> Disabled { get; set; } = false;

    /// <summary>The select-all checkbox's parts: input, control, indicator and label, in any order.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        // Throws the context error outside a CheckboxGroup, as every part does.
        _ = Use(CheckboxGroupState.Context);
        var attributes = new Content[1 + Attributes.Length];
        attributes[0] = Part.Slot("checkbox-group-select-all");
        Array.Copy(Attributes, 0, attributes, 1, Attributes.Length);
        return new Checkbox
        {
            Id = Id,
            Disabled = Disabled,
            SelectAllParent = true,
            ChildContent = ChildContent,
            Attributes = attributes,
        }.Render();
    }
}

/// <summary>
/// The label that names the checkbox group: the shared <see cref="FormControlLabel"/> (native
/// <c>&lt;label&gt;</c>, own id <c>&lt;id&gt;-label</c>, required indicator) re-marked as
/// <c>data-slot="checkbox-group-label"</c>. The group root references it with
/// <c>aria-labelledby</c>. Must be used inside a <see cref="CheckboxGroup"/> (using it outside
/// throws the context error).
/// </summary>
/// <remarks>
/// Deviation from Kobalte: the group label is a <c>&lt;span&gt;</c> there (there is no single
/// input to point a <c>for</c> at); here every label part is the shared native
/// <c>&lt;label&gt;</c>, whose <c>for</c> points at the group element's id and is inert.
/// </remarks>
public sealed class CheckboxGroupLabel : Component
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
        _ = Use(CheckboxGroupState.Context);
        var attributes = new Content[1 + Attributes.Length];
        attributes[0] = Part.Slot("checkbox-group-label");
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
/// The description that gives the user more information on the checkbox group: the shared
/// <see cref="FormControlDescription"/> (id <c>&lt;id&gt;-description</c>) re-marked as
/// <c>data-slot="checkbox-group-description"</c>. While rendered it registers itself, so the
/// group's <c>aria-describedby</c> references it. Must be used inside a
/// <see cref="CheckboxGroup"/> (using it outside throws the context error).
/// </summary>
public sealed class CheckboxGroupDescription : Component
{
    /// <summary>The description's text/content.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        _ = Use(CheckboxGroupState.Context);
        var attributes = new Content[1 + Attributes.Length];
        attributes[0] = Part.Slot("checkbox-group-description");
        Array.Copy(Attributes, 0, attributes, 1, Attributes.Length);
        return new FormControlDescription
        {
            ChildContent = ChildContent,
            Attributes = attributes,
        }.Render();
    }
}

/// <summary>
/// The error message that tells the user how to fix the checkbox group: the shared
/// <see cref="FormControlError"/> (id <c>&lt;id&gt;-error</c>, <c>role="alert"</c>) re-marked
/// as <c>data-slot="checkbox-group-error"</c>. While rendered it registers itself, so the
/// group's <c>aria-describedby</c> references it; the caller controls its presence (typically
/// <c>@if</c> on an empty required selection). Must be used inside a
/// <see cref="CheckboxGroup"/> (using it outside throws the context error).
/// </summary>
/// <remarks>
/// Deviation from Kobalte's naming: Kobalte calls this part <c>ErrorMessage</c>; this library
/// uses <see cref="CheckboxGroupError"/> to match <see cref="FormControlError"/>.
/// </remarks>
public sealed class CheckboxGroupError : Component
{
    /// <summary>The error message's text/content.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        _ = Use(CheckboxGroupState.Context);
        var attributes = new Content[1 + Attributes.Length];
        attributes[0] = Part.Slot("checkbox-group-error");
        Array.Copy(Attributes, 0, attributes, 1, Attributes.Length);
        return new FormControlError
        {
            ChildContent = ChildContent,
            Attributes = attributes,
        }.Render();
    }
}
