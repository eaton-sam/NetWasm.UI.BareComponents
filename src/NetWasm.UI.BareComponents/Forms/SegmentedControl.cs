using System;
using System.Collections.Generic;
using NetWasm.UI;
using NetWasm.UI.BareComponents.Internal;
using NetWasm.UI.Primitives;
using NetWasm.UI.Reactive;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents.Forms;

/// <summary>
/// One registered item of a <see cref="SegmentedControl"/>: its value, its element (for focus
/// moves) and whether it is currently disabled (the item's own flag or the group's). Internal:
/// created by <see cref="SegmentedControlItem"/> while it builds, in build order.
/// </summary>
internal sealed class SegmentedControlEntry
{
    /// <summary>Creates one registered item.</summary>
    /// <param name="value">The item's value in the group.</param>
    /// <param name="element">The item's button element.</param>
    /// <param name="isDisabled">Reads the item's effective disabled state (own or group's).</param>
    public SegmentedControlEntry(string value, Element element, Func<bool> isDisabled)
    {
        Value = value;
        Element = element;
        IsDisabled = isDisabled;
    }

    /// <summary>The item's value in the group.</summary>
    public string Value { get; }

    /// <summary>The item's button element, for focus moves.</summary>
    public Element Element { get; }

    /// <summary>Whether the item is currently disabled (own flag or the group's). Read inside reactive lambdas and by the roving-focus skip check.</summary>
    public Func<bool> IsDisabled { get; }
}

/// <summary>
/// What the items of a <see cref="SegmentedControl"/> share: the ownable selected value (see
/// <see cref="Internal.Controllable{T}"/>), the group's disabled flag and orientation, and the
/// roving-tabindex registry — items in build order and the remembered tab stop — with focus
/// moves and selection through <see cref="RovingFocus.Move(string?, int, int, bool, bool, Func{int, bool}?, bool)"/>
/// (the same helper <c>NwUi.Primitives.Tabs</c> and <see cref="ToggleGroup"/> use). Internal:
/// callers talk to the parts only, and a <see cref="SegmentedControlItem"/> used outside its
/// root throws when it reads this context.
/// </summary>
internal sealed class SegmentedControlState
{
    /// <summary>The context the <see cref="SegmentedControl"/> root provides and its items read.</summary>
    public static readonly Context<SegmentedControlState> Context = new("NetWasm.UI.BareComponents.SegmentedControl");

    private readonly List<SegmentedControlEntry> entries = new();

    // Bumped when an item registers or leaves, so a tab stop chosen before all items were
    // built is chosen again (the same pattern as ToggleGroupState).
    private readonly Signal<int> registrations = new(0);

    // The remembered tab stop for the no-selection case: an index into entries, -1 for "none
    // yet" (the first enabled item is the tab stop then). Set when an item is focused, clicked
    // or moved to. While a value is selected the selected item is the tab stop regardless (the
    // APG radio pattern Kobalte's segmented control inherits from its radio group).
    private readonly Signal<int> activeIndex = new(-1);

    /// <summary>
    /// Creates the shared state for one segmented control.
    /// </summary>
    /// <param name="value">The ownable selected value.</param>
    /// <param name="onValueChange">Called with the new value on user selections only, or <see langword="null"/>.</param>
    /// <param name="disabled">Whether the whole control is disabled (reactive).</param>
    /// <param name="orientation">The normalized orientation: <c>"horizontal"</c> or <c>"vertical"</c>.</param>
    public SegmentedControlState(
        Controllable<string?> value,
        Action<string?>? onValueChange,
        Prop<bool> disabled,
        string orientation)
    {
        ValueState = value;
        OnValueChange = onValueChange;
        Disabled = disabled;
        Orientation = orientation;
    }

    /// <summary>The ownable selected value (controlled signal or one seeded from the default).</summary>
    public Controllable<string?> ValueState { get; }

    /// <summary>The value-change callback, fired only for user selections.</summary>
    public Action<string?>? OnValueChange { get; }

    /// <summary>Whether the whole control is disabled. Read inside a reactive lambda to follow the root's prop.</summary>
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
    public void Register(SegmentedControlEntry entry)
    {
        entries.Add(entry);
        registrations.Value = registrations.Peek() + 1;
    }

    /// <summary>Removes an item's registration (on cleanup) and forgets it as the tab stop.</summary>
    /// <param name="entry">The item to remove.</param>
    public void Unregister(SegmentedControlEntry entry)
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
    /// Whether <paramref name="element"/> is the one tab stop (tracked): the selected item
    /// while it is enabled, otherwise the remembered item while it is enabled, otherwise the
    /// first enabled item, otherwise none. Read inside the item's reactive <c>tabindex</c> binding.
    /// </summary>
    /// <param name="element">The item asking.</param>
    public bool IsTabStop(Element element)
    {
        _ = registrations.Value;
        var active = activeIndex.Value;
        var selected = ValueState.Value;
        SegmentedControlEntry? tabStop = null;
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

        if (tabStop is null && active >= 0 && active < entries.Count && !entries[active].IsDisabled())
        {
            tabStop = entries[active];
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

        return tabStop is not null && ReferenceEquals(tabStop.Element, element);
    }

    /// <summary>Whether <paramref name="value"/> is the control's selected value (tracked).</summary>
    /// <param name="value">The item's value.</param>
    public bool IsSelected(string value) => ValueState.Value == value;

    /// <summary>
    /// The user-selection path: writes the uncontrolled signal and fires
    /// <see cref="OnValueChange"/> through <see cref="Internal.Controllable{T}.Set(T, Action{T})"/>
    /// (selecting the already-selected value fires nothing, and a selected item cannot be
    /// cleared by re-clicking it — a segmented control always holds at most one value, and
    /// once set it stays set until another item is chosen). Disabled checks are the item's job
    /// (the button is disabled and its click handler guards).
    /// </summary>
    /// <param name="value">The newly selected value.</param>
    public void Select(string? value) => ValueState.Set(value, OnValueChange);

    /// <summary>Remembers <paramref name="element"/> as the tab stop (it was focused or clicked).</summary>
    /// <param name="element">The item's element.</param>
    public void NoteFocused(Element element)
    {
        var index = IndexOf(element);
        if (index >= 0) activeIndex.Value = index;
    }

    /// <summary>
    /// The roving-key path: moves focus (and the tab stop) from <paramref name="from"/> for
    /// <paramref name="key"/> — ArrowLeft/ArrowRight in a horizontal control,
    /// ArrowUp/ArrowDown in a vertical one, Home/End in both — wrapping around and skipping
    /// disabled items, and <em>selects</em> the item it lands on. Unlike <see cref="ToggleGroup"/>,
    /// whose arrows only move focus, a segmented control follows the radio pattern it inherits
    /// from Kobalte (which builds it on its radio group): moving selects.
    /// </summary>
    /// <param name="key">The <c>keydown</c> key.</param>
    /// <param name="from">The item the key was pressed on.</param>
    public void MoveAndSelect(string? key, Element from)
    {
        var to = RovingFocus.Move(key, IndexOf(from), Count, Vertical, false, IsDisabledAt);
        if (to >= 0)
        {
            activeIndex.Value = to;
            Select(entries[to].Value);
            entries[to].Element.Focus();
        }
    }
}

/// <summary>
/// A segmented control: a single-selection group of segments (modeled on Kobalte's
/// <c>SegmentedControl.Root</c>, which is a radio group): a <c>&lt;div role="radiogroup"&gt;</c>
/// (Kobalte's role for its segmented root, inherited from the radio group it wraps) providing
/// the state its items share — the ownable selected value and the roving-tabindex registry —
/// and rendering its <see cref="SegmentedControlItem"/>s around it.
/// </summary>
/// <remarks>
/// <para>
/// One item is in the tab order at a time (roving tabindex): the selected item, else the last
/// focused/moved-to one, else the first enabled. ArrowLeft/ArrowRight (horizontal) or
/// ArrowUp/ArrowDown (vertical), Home and End move focus and the tab stop between the items in
/// build order, wrapping and skipping disabled ones, and select the item they land on.
/// Clicking (or Space/Enter on the native button) selects; clicking the selected item again
/// changes nothing. The selected item publishes <c>data-state="active"</c> (others
/// <c>"inactive"</c>), <c>data-checked</c> and <c>aria-checked="true"</c>; the root publishes
/// <c>data-orientation</c> and <c>data-disabled</c>. The <c>role="radiogroup"</c> root also
/// carries a default accessible name resolved through the nearest <see cref="I18nProvider"/>
/// under <see cref="I18nKeys.SegmentedControlLabel"/> (English <c>"Options"</c> by default),
/// so the group is never unnamed; a caller <c>aria-label</c> attribute (or an
/// <c>aria-labelledby</c> at a caller-rendered label) splatted on the root wins over it.
/// </para>
/// <para>
/// Deviations from Kobalte (deliberate, matching this project's simplified single-button item):
/// Kobalte's segmented control is a full radio-group compound — each <c>Item</c> is a
/// <c>&lt;div role="group"&gt;</c> wrapping a visually hidden native radio input with separate
/// control/indicator/label parts, a sliding <c>Indicator</c> part tracks the selected item, the
/// root takes the radio group's name/required/label/description/error form props, and the
/// selected value submits with a form. Here each <see cref="SegmentedControlItem"/> is a single
/// native <c>&lt;button role="radio"&gt;</c> (so Space/Enter activation and disabled focus
/// behavior are the platform's), there is no indicator part and no separate item sub-parts, and
/// nothing submits with a form — the button <em>is</em> the widget, described by its content
/// (wrap a visually hidden text in the item for an accessible name beyond its visible content
/// if needed). The selected value is <c>string | null</c> as in Kobalte's radio group (the
/// task's API), not <see cref="ToggleGroup"/>'s list. Arrow keys select as they move (Kobalte's
/// radio semantics), unlike <see cref="ToggleGroup"/> where they only move focus. There is no
/// <c>as</c> polymorphism (library-wide v1 decision). A <see cref="SegmentedControlItem"/> used
/// outside a <see cref="SegmentedControl"/> throws the context error (<c>No value provided for
/// context 'NetWasm.UI.BareComponents.SegmentedControl'</c>).
/// </para>
/// </remarks>
public sealed class SegmentedControl : Component
{
    /// <summary>The group element's id. Null (the default) generates one with <c>UseId("segmented-control")</c>.</summary>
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

    /// <summary>Whether the whole control is disabled. Publishes <c>data-disabled</c> on the root and disables every item (an item's own <see cref="SegmentedControlItem.Disabled"/> disables only it).</summary>
    public Prop<bool> Disabled { get; set; } = false;

    /// <summary>The axis the items align with: <c>"horizontal"</c> (the default) or <c>"vertical"</c>, published as <c>aria-orientation</c> and <c>data-orientation</c> on the root and every item and selecting the arrow keys. Any value other than <c>"vertical"</c> counts as horizontal.</summary>
    public string Orientation { get; set; } = "horizontal";

    /// <summary>The control's items, typically <see cref="SegmentedControlItem"/>s with values.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var orientation = Orientation == "vertical" ? "vertical" : "horizontal";
        var explicitId = Id;
        var groupId = string.IsNullOrEmpty(explicitId) ? UseId("segmented-control") : explicitId!;
        var state = new SegmentedControlState(
            new Controllable<string?>(Value, DefaultValue),
            OnValueChange,
            Disabled,
            orientation);
        Provide(SegmentedControlState.Context, state);
        return Div(
            Id(groupId),
            Part.Slot("segmented-control"),
            Attr("role", "radiogroup"),
            Attr("aria-label", I18n.Translate(I18nKeys.SegmentedControlLabel, "Options")),
            Attr("aria-orientation", orientation),
            DataState.Orientation(orientation),
            DataState.Disabled(() => Disabled.Value),
            Splat(Attributes),
            ChildContent is null ? Spread() : ChildContent);
    }
}

/// <summary>
/// One segment of a <see cref="SegmentedControl"/>: a native <c>&lt;button type="button"
/// role="radio"&gt;</c> with a <see cref="Value"/>, <c>aria-checked</c>, <c>data-state</c>
/// (<c>"active"</c> while selected, <c>"inactive"</c> otherwise), <c>data-checked</c> while
/// selected and <c>data-disabled</c> while effectively disabled, roving tabindex among the
/// segments, and click selection through the group's <see cref="SegmentedControl.OnValueChange"/>.
/// Must be used inside a <see cref="SegmentedControl"/> (using it outside throws the context error).
/// </summary>
/// <remarks>
/// The button element keeps the platform's Space/Enter activation (which fires click); the
/// arrow keys are handled explicitly (move <em>and</em> select, see
/// <see cref="SegmentedControlState.MoveAndSelect"/>). <c>role="radio"</c> on the button is
/// deliberate: it is Kobalte's semantics for a segmented item (its radio input), and the
/// radiogroup root above pairs with it. Every item should use a unique <see cref="Value"/>; an
/// item without one selects the empty value.
/// </remarks>
public sealed class SegmentedControlItem : Component
{
    /// <summary>The item's value in the group, published as <c>data-slot-value</c> whenever set.</summary>
    public string? Value { get; set; }

    /// <summary>Whether this item is disabled (in addition to the group's <see cref="SegmentedControl.Disabled"/>). Publishes <c>data-disabled</c>, disables the button, is skipped by the arrow keys, and cannot be selected.</summary>
    public Prop<bool> Disabled { get; set; } = false;

    /// <summary>The item's content (its label/icon).</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var group = Use(SegmentedControlState.Context);
        var value = Value ?? "";
        var ownDisabled = Disabled;

        bool EffectiveDisabled() => ownDisabled.Value || group.Disabled.Value;
        bool IsSelected() => group.IsSelected(value);

        Element button = null!;
        button = Html.Button(
            Attr("type", "button"),
            Attr("role", "radio"),
            string.IsNullOrEmpty(value) ? Part.Slot("segmented-control-item") : Part.Slot("segmented-control-item", value),
            Attr("aria-checked", () => IsSelected() ? "true" : "false"),
            Attr("data-state", () => IsSelected() ? "active" : "inactive"),
            Attr("data-checked", () => IsSelected() ? "" : null),
            Attr("data-orientation", group.Orientation),
            DataState.Disabled(() => EffectiveDisabled()),
            Attr("disabled", () => EffectiveDisabled() ? "" : null),
            Attr("tabindex", () => group.IsTabStop(button) ? "0" : "-1"),
            Splat(Attributes),
            OnClick(() =>
            {
                if (EffectiveDisabled()) return;
                group.NoteFocused(button);
                group.Select(value);
            }),
            On("focusin", () => group.NoteFocused(button)),
            OnKeyDown(e => group.MoveAndSelect(e.Key, button)),
            ChildContent is null ? Spread() : ChildContent);

        var entry = new SegmentedControlEntry(value, button, () => EffectiveDisabled());
        group.Register(entry);
        OnCleanup(() => group.Unregister(entry));

        return button;
    }
}
