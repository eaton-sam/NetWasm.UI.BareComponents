using System;
using System.Collections.Generic;
using NetWasm.UI;
using NetWasm.UI.BareComponents.Internal;
using NetWasm.UI.Primitives;
using NetWasm.UI.Reactive;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents.Forms;

/// <summary>
/// One registered item of a <see cref="ToggleGroup"/>: its value, its element (for focus
/// moves) and whether it is currently disabled (the item's own flag or the group's). Internal:
/// created by <see cref="ToggleButton"/> while it builds in group mode, in build order.
/// </summary>
internal sealed class ToggleGroupEntry
{
    /// <summary>Creates one registered item.</summary>
    /// <param name="value">The item's value in the group's value list.</param>
    /// <param name="element">The item's button element.</param>
    /// <param name="isDisabled">Reads the item's effective disabled state (own or group's).</param>
    public ToggleGroupEntry(string value, Element element, Func<bool> isDisabled)
    {
        Value = value;
        Element = element;
        IsDisabled = isDisabled;
    }

    /// <summary>The item's value in the group's value list.</summary>
    public string Value { get; }

    /// <summary>The item's button element, for focus moves.</summary>
    public Element Element { get; }

    /// <summary>Whether the item is currently disabled (own flag or the group's). Read inside reactive lambdas and by the roving-focus skip check.</summary>
    public Func<bool> IsDisabled { get; }
}

/// <summary>
/// What the items of a <see cref="ToggleGroup"/> share: the ownable value list (see
/// <see cref="Internal.Controllable{T}"/>), the single/multiple mode, and the roving-tabindex
/// registry — items in build order, the remembered tab stop (the first enabled item, or the
/// last focused/moved-to one) and focus moves through
/// <see cref="RovingFocus.Move(string?, int, int, bool, bool, Func{int, bool}?, bool)"/>
/// (the same helper <c>NwUi.Primitives.Tabs</c> uses). Internal: callers talk to the parts
/// only, and a <see cref="ToggleGroupItem"/> used outside its root throws when it reads this
/// context.
/// </summary>
internal sealed class ToggleGroupState
{
    /// <summary>The context the <see cref="ToggleGroup"/> root provides and its items read.</summary>
    public static readonly Context<ToggleGroupState> Context = new("NetWasm.UI.BareComponents.ToggleGroup");

    private readonly List<ToggleGroupEntry> entries = new();

    // Bumped when an item registers or leaves, so a tab stop chosen before all items were
    // built is chosen again (the same pattern as NwUi.Primitives.TabsState).
    private readonly Signal<int> registrations = new(0);

    // The remembered tab stop: an index into entries, -1 for "none yet" (the first enabled
    // item is the tab stop then). Set when an item is focused, clicked or moved to.
    private readonly Signal<int> activeIndex = new(-1);

    /// <summary>
    /// Creates the shared state for one toggle group.
    /// </summary>
    /// <param name="values">The ownable value list (pressed items' values, in selection order).</param>
    /// <param name="onValueChange">Called with the new value list on user toggles only, or <see langword="null"/>.</param>
    /// <param name="multiple">Whether more than one item may be pressed at a time.</param>
    /// <param name="disabled">Whether the whole group is disabled (reactive).</param>
    /// <param name="orientation">The normalized orientation: <c>"horizontal"</c> or <c>"vertical"</c>.</param>
    public ToggleGroupState(
        Controllable<IReadOnlyList<string>> values,
        Action<IReadOnlyList<string>>? onValueChange,
        bool multiple,
        Prop<bool> disabled,
        string orientation)
    {
        ValuesState = values;
        OnValueChange = onValueChange;
        Multiple = multiple;
        Disabled = disabled;
        Orientation = orientation;
    }

    /// <summary>The ownable value list: the pressed items' values (controlled signal or one seeded from the default).</summary>
    public Controllable<IReadOnlyList<string>> ValuesState { get; }

    /// <summary>The value-change callback, fired only for user toggles.</summary>
    public Action<IReadOnlyList<string>>? OnValueChange { get; }

    /// <summary>Whether more than one item may be pressed at a time.</summary>
    public bool Multiple { get; }

    /// <summary>Whether the group is disabled. Read inside a reactive lambda to follow the root's prop.</summary>
    public Prop<bool> Disabled { get; }

    /// <summary>The normalized orientation (<c>"horizontal"</c> or <c>"vertical"</c>).</summary>
    public string Orientation { get; }

    /// <summary>Whether arrow keys are up/down (the orientation is vertical).</summary>
    public bool Vertical => Orientation == "vertical";

    /// <summary>The number of registered items.</summary>
    public int Count => entries.Count;

    /// <summary>Whether the item at <paramref name="index"/> is disabled, for <see cref="RovingFocus.Move(string?, int, int, bool, bool, Func{int, bool}?, bool)"/>.</summary>
    /// <param name="index">The item index in build order.</param>
    public bool IsDisabledAt(int index) => index < 0 || index >= entries.Count || entries[index].IsDisabled();

    /// <summary>Records a built item (in build order). Called by the item while it builds; paired with <see cref="Unregister"/> on cleanup.</summary>
    /// <param name="entry">The item to record.</param>
    public void Register(ToggleGroupEntry entry)
    {
        entries.Add(entry);
        registrations.Value = registrations.Peek() + 1;
    }

    /// <summary>Removes an item's registration (on cleanup) and forgets it as the tab stop.</summary>
    /// <param name="entry">The item to remove.</param>
    public void Unregister(ToggleGroupEntry entry)
    {
        var index = IndexOf(entry.Element);
        if (index < 0) return;
        entries.RemoveAt(index);
        var active = activeIndex.Peek();
        if (active == index) activeIndex.Value = -1;
        else if (active > index) activeIndex.Value = active - 1;
        registrations.Value = registrations.Peek() + 1;
    }

    /// <summary>The build-order index of <paramref name="element"/>, or -1 when it is not registered.</summary>
    /// <param name="element">The item's element.</param>
    public int IndexOf(Element element)
    {
        for (var i = 0; i < entries.Count; i++)
        {
            if (ReferenceEquals(entries[i].Element, element)) return i;
        }

        return -1;
    }

    /// <summary>
    /// Whether <paramref name="element"/> is the one tab stop (tracked): the remembered item
    /// while it is enabled, otherwise the first enabled item, otherwise none. Read inside the
    /// item's reactive <c>tabindex</c> binding.
    /// </summary>
    /// <param name="element">The item asking.</param>
    public bool IsTabStop(Element element)
    {
        _ = registrations.Value;
        var active = activeIndex.Value;
        if (active >= 0 && active < entries.Count && !entries[active].IsDisabled())
        {
            return ReferenceEquals(entries[active].Element, element);
        }

        for (var i = 0; i < entries.Count; i++)
        {
            if (!entries[i].IsDisabled())
            {
                return ReferenceEquals(entries[i].Element, element);
            }
        }

        return false;
    }

    /// <summary>Whether <paramref name="value"/> is in the group's value list (tracked in the button's pressed bindings).</summary>
    /// <param name="value">The item's value.</param>
    public bool IsPressed(string value)
    {
        var values = ValuesState.Value;
        if (values is null) return false;
        for (var i = 0; i < values.Count; i++)
        {
            if (values[i] == value) return true;
        }

        return false;
    }

    /// <summary>
    /// The user-toggle path for one item: in multiple mode adds the value (at the end, keeping
    /// the existing order) or removes it; in single mode presses it alone, or empties the list
    /// when it was the pressed one (an empty selection is allowed, as in Kobalte). Writes the
    /// uncontrolled signal and fires <see cref="OnValueChange"/> through
    /// <see cref="Internal.Controllable{T}.Set(T, Action{T})"/>; in controlled mode it never
    /// writes the caller's signal. Disabled checks are the item's job (the button is disabled
    /// and its click handler guards), as in Kobalte's item.
    /// </summary>
    /// <param name="value">The toggled item's value.</param>
    public void Toggle(string value)
    {
        var current = ValuesState.Signal.Peek();
        var pressed = false;
        if (current is not null)
        {
            for (var i = 0; i < current.Count; i++)
            {
                if (current[i] == value) { pressed = true; break; }
            }
        }

        List<string> next;
        if (Multiple)
        {
            next = current is null ? new List<string>() : new List<string>(current);
            if (pressed)
            {
                for (var i = next.Count - 1; i >= 0; i--)
                {
                    if (next[i] == value) next.RemoveAt(i);
                }
            }
            else
            {
                next.Add(value);
            }
        }
        else
        {
            next = new List<string>();
            if (!pressed) next.Add(value);
        }

        ValuesState.Set(next, OnValueChange);
    }

    /// <summary>Remembers <paramref name="element"/> as the tab stop (it was focused or clicked).</summary>
    /// <param name="element">The item's element.</param>
    public void NoteFocused(Element element)
    {
        var index = IndexOf(element);
        if (index >= 0) activeIndex.Value = index;
    }

    /// <summary>
    /// The roving-key path: moves focus (and the tab stop) from <paramref name="from"/> for
    /// <paramref name="key"/> — ArrowLeft/ArrowRight in a horizontal group,
    /// ArrowUp/ArrowDown in a vertical one, Home/End in both — wrapping around and skipping
    /// disabled items. Moving focus never changes the selection (clicking/Space/Enter does),
    /// as in the APG toolbar pattern Kobalte follows here.
    /// </summary>
    /// <param name="key">The <c>keydown</c> key.</param>
    /// <param name="from">The item the key was pressed on.</param>
    public void MoveFocus(string? key, Element from)
    {
        var to = RovingFocus.Move(key, IndexOf(from), Count, Vertical, false, IsDisabledAt);
        if (to >= 0)
        {
            activeIndex.Value = to;
            entries[to].Element.Focus();
        }
    }
}

/// <summary>
/// A group of toggle buttons of which one (or, with <see cref="Multiple"/>, several) may be
/// pressed at a time (modeled on Kobalte's <c>ToggleGroup.Root</c>): a
/// <c>&lt;div role="group"&gt;</c> providing the state its items share — the ownable value
/// list and the roving-tabindex registry — and rendering its items around it. Items are
/// <see cref="ToggleButton"/>s (or <see cref="ToggleGroupItem"/>s, the same button under the
/// item's slot name, each with a <see cref="ToggleButton.Value"/>).
/// </summary>
/// <remarks>
/// <para>
/// One item is in the tab order at a time (roving tabindex): the first enabled item, or the
/// last focused/moved-to one. ArrowLeft/ArrowRight (horizontal) or ArrowUp/ArrowDown
/// (vertical), Home and End move focus and the tab stop between the items in build order,
/// wrapping and skipping disabled ones; activating an item (click, Space, Enter) follows the
/// selection rules of <see cref="ToggleGroupState.Toggle(string)"/>.
/// </para>
/// <para>
/// Deviations from Kobalte: the value is always a list (<see cref="Value"/>/
/// <see cref="DefaultValue"/>/<see cref="OnValueChange"/> carry
/// <c>IReadOnlyList&lt;string&gt;</c> in both modes; a single-mode group holds zero or one
/// entries, where Kobalte's single mode is <c>string | null</c>), there is no
/// <c>selectionMode</c> enum (<see cref="Multiple"/> is the switch), selection changes on
/// click rather than on pointerdown (a native button's click is the platform activation,
/// Space/Enter included), arrow keys move focus only and never change the selection, items
/// are <see cref="ToggleButton"/>/<see cref="ToggleGroupItem"/> rather than a separate
/// selectable-item machinery, and there is no <c>as</c> polymorphism (library-wide v1
/// decision). The root publishes <c>data-disabled</c> while <see cref="Disabled"/> is set.
/// A <see cref="ToggleGroupItem"/> used outside a <see cref="ToggleGroup"/> throws the
/// context error (<c>No value provided for context
/// 'NetWasm.UI.BareComponents.ToggleGroup'</c>).
/// </para>
/// </remarks>
public sealed class ToggleGroup : Component
{
    /// <summary>Whether several items may be pressed at a time. False (the default) presses at most one and lets a click on the pressed item clear the selection.</summary>
    public bool Multiple { get; set; }

    /// <summary>The controlled value: the pressed items' values. When given, the caller owns the signal and writes it back (typically from <see cref="OnValueChange"/>); the component never writes it.</summary>
    /// <remarks>
    /// In both modes this is a list: in single mode (<see cref="Multiple"/> false) it holds
    /// zero or one entries — a deviation from Kobalte, whose single mode is
    /// <c>string | null</c> (see the class remarks).
    /// </remarks>
    public Signal<IReadOnlyList<string>>? Value { get; set; }

    /// <summary>The initial pressed values when uncontrolled (<see cref="Value"/> is null). Defaults to none pressed; copied at build time, so later mutation of the caller's list does not leak in.</summary>
    public IReadOnlyList<string>? DefaultValue { get; set; }

    /// <summary>Called with the new value list on user toggles only — never when the caller writes <see cref="Value"/>.</summary>
    /// <remarks>
    /// Deviation from Kobalte's naming: Kobalte calls this <c>onChange</c>; this library's
    /// convention is <c>OnValueChange</c> (see <c>AGENTS.md</c>).
    /// </remarks>
    public Action<IReadOnlyList<string>>? OnValueChange { get; set; }

    /// <summary>Whether the whole group is disabled. Publishes <c>data-disabled</c> on the root and disables every item (an item's own <c>Disabled</c> disables only it).</summary>
    public Prop<bool> Disabled { get; set; } = false;

    /// <summary>The axis the items align with: <c>"horizontal"</c> (the default) or <c>"vertical"</c>, published as <c>data-orientation</c> on the root and every item and selecting the arrow keys. Any other value counts as horizontal.</summary>
    public string Orientation { get; set; } = "horizontal";

    /// <summary>The group's items, typically <see cref="ToggleButton"/>s or <see cref="ToggleGroupItem"/>s with values.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var orientation = Orientation == "vertical" ? "vertical" : "horizontal";
        var initial = DefaultValue is null ? new List<string>() : new List<string>(DefaultValue);
        var state = new ToggleGroupState(
            new Controllable<IReadOnlyList<string>>(Value, initial),
            OnValueChange,
            Multiple,
            Disabled,
            orientation);
        Provide(ToggleGroupState.Context, state);
        return Div(
            Part.Slot("toggle-group"),
            Attr("role", "group"),
            Attr("data-orientation", orientation),
            DataState.Disabled(() => Disabled.Value),
            Splat(Attributes),
            ChildContent is null ? Spread() : ChildContent);
    }
}

/// <summary>
/// One item of a <see cref="ToggleGroup"/> (Kobalte's <c>ToggleGroup.Item</c>): the same
/// button as a <see cref="ToggleButton"/> in group mode — pressed from the group's values,
/// toggled through the group's <c>OnValueChange</c>, roving tabindex among the items —
/// published under <c>data-slot="toggle-group-item"</c> instead of
/// <c>"toggle-button"</c>, with <c>data-slot-value</c> carrying <see cref="Value"/>.
/// Must be used inside a <see cref="ToggleGroup"/> (using it outside throws the context
/// error).
/// </summary>
/// <remarks>
/// Decision (documented deviation): Kobalte has both a standalone <c>ToggleButton.Root</c>
/// and a separate <c>ToggleGroup.Item</c> built on a selectable-collection machinery; here
/// one component serves both — a <see cref="ToggleButton"/> inside a group is a group item —
/// and <see cref="ToggleGroupItem"/> is the thin named wrapper for callers who want Kobalte's
/// part name/slot. It carries no pressed-state props of its own: the group owns the state.
/// </remarks>
public sealed class ToggleGroupItem : Component
{
    /// <summary>The item's value in the group's value list. Every item in a group should use a unique value; an item without one toggles the empty value.</summary>
    public string? Value { get; set; }

    /// <summary>Whether this item is disabled (in addition to the group's <see cref="ToggleGroup.Disabled"/>). Publishing <c>data-disabled</c> and skipped by the arrow keys.</summary>
    public Prop<bool> Disabled { get; set; } = false;

    /// <summary>The item's content (its label/icon).</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        // Throws the context error outside a ToggleGroup, as every part does.
        _ = Use(ToggleGroupState.Context);
        var attributes = new Content[1 + Attributes.Length];
        attributes[0] = Part.Slot("toggle-group-item");
        Array.Copy(Attributes, 0, attributes, 1, Attributes.Length);
        return new ToggleButton
        {
            Value = Value,
            Disabled = Disabled,
            ChildContent = ChildContent,
            Attributes = attributes,
        }.Render();
    }
}
