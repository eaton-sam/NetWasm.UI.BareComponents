using System;
using System.Collections.Generic;
using NetWasm.UI;
using NetWasm.UI.BareComponents.Internal;
using NetWasm.UI.BareComponents.Color;
using NetWasm.UI.Dom;
using NetWasm.UI.Reactive;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents;

/// <summary>
/// One registered item of a <see cref="ColorSwatchPicker"/>: its color, its element (for
/// focus moves and grid rect reads) and whether it is currently disabled (the item's own
/// flag or the picker's). Internal: created by <see cref="ColorSwatchPickerItem"/> in
/// build order.
/// </summary>
internal sealed class ColorSwatchPickerEntry
{
    /// <summary>Creates one registered item.</summary>
    /// <param name="color">The item's color.</param>
    /// <param name="isDisabled">Reads the item's effective disabled state (own or picker's).</param>
    public ColorSwatchPickerEntry(ColorValue color, Func<bool> isDisabled)
    {
        Color = color;
        IsDisabled = isDisabled;
    }

    /// <summary>The item's color.</summary>
    public ColorValue Color { get; }

    /// <summary>Whether the item is currently disabled (own flag or the picker's). Read inside reactive lambdas and by the navigation skip check.</summary>
    public Func<bool> IsDisabled { get; }

    /// <summary>The item's root element, assigned by <see cref="ColorSwatchPickerItem"/> while it builds; the focus/grid-rect target.</summary>
    public Element? Element { get; set; }
}

/// <summary>
/// What the parts of a <see cref="ColorSwatchPicker"/> share: the shared
/// <see cref="ColorState"/> (the ownable color value and disabled flag, possibly bound to
/// an ancestor picker; see <see cref="ColorState"/>), the layout, and the roving-tabindex
/// registry of items in build order, the remembered tab stop and focused item, and
/// grid-aware focus movement (left/right through the build order crossing rows, up/down
/// to the closest item in the adjacent visual row measured from rects, no wrapping).
/// Internal: callers talk to the parts only, and a part used outside its root throws when
/// it reads this context. Modeled on Kobalte's <c>color-swatch-picker-context</c> +
/// <c>GridKeyboardDelegate</c>.
/// </summary>
internal sealed class ColorSwatchPickerState
{
    /// <summary>The context the <see cref="ColorSwatchPicker"/> root provides and its parts read.</summary>
    public static readonly Context<ColorSwatchPickerState> Context = new("NetWasm.UI.BareComponents.ColorSwatchPicker");

    private readonly List<ColorSwatchPickerEntry> entries = new();

    // Bumped when an item registers or leaves, so a tab stop chosen before all items were
    // built is chosen again (the same pattern as ToggleGroupState).
    private readonly Signal<int> registrations = new(0);

    // The remembered tab stop: an index into entries, -1 for "none yet" (then the selected
    // item, else the first enabled one, is the tab stop). Set when an item is focused,
    // clicked or moved to.
    private readonly Signal<int> activeIndex = new(-1);

    // The index of the item that currently has focus (-1 for none), for data-highlighted.
    private readonly Signal<int> focusedIndex = new(-1);

    /// <summary>
    /// Creates the shared state for one swatch picker.
    /// </summary>
    /// <param name="color">The shared color value/disabled state (owned here, or bound to an ancestor).</param>
    /// <param name="boundCallback">The root's own callback while bound to an ancestor color, or <see langword="null"/> standalone.</param>
    /// <param name="ownDisabled">This root's disabled flag, OR-ed with the shared state's (the two are the same prop standalone).</param>
    /// <param name="layout">The normalized layout: <c>"grid"</c> or <c>"stack"</c>.</param>
    /// <param name="picker">The enclosing color picker this picker is bound to (for <c>closeOnSelect</c>), or <see langword="null"/>.</param>
    public ColorSwatchPickerState(
        ColorState color,
        Action<ColorValue>? boundCallback,
        Prop<bool> ownDisabled,
        string layout,
        ColorPickerState? picker)
    {
        Color = color;
        BoundCallback = boundCallback;
        OwnDisabled = ownDisabled;
        Layout = layout;
        Picker = picker;
    }

    /// <summary>The shared color value/disabled state.</summary>
    public ColorState Color { get; }

    /// <summary>The root's own callback while bound to an ancestor color, or <see langword="null"/> standalone.</summary>
    public Action<ColorValue>? BoundCallback { get; }

    /// <summary>This root's disabled flag, OR-ed with the shared state's flag.</summary>
    public Prop<bool> OwnDisabled { get; }

    /// <summary>The normalized layout: <c>"grid"</c> (two-dimensional navigation) or <c>"stack"</c> (a single vertical list).</summary>
    public string Layout { get; }

    /// <summary>The enclosing color picker this picker is bound to, or <see langword="null"/> (standalone, bound to a non-picker color, or owning its own color).</summary>
    public ColorPickerState? Picker { get; }

    /// <summary>Whether the picker is effectively disabled (tracked): the shared flag or this root's own.</summary>
    public bool EffectiveDisabled() => Color.Disabled.Value || OwnDisabled.Value;

    /// <summary>The canonical key identifying a color independently of how it was produced: the eight-digit hex form (alpha byte included, so alpha 0.5 and 128/255 match, as Kobalte's <c>colorKey</c> does).</summary>
    /// <param name="color">The color.</param>
    /// <returns>The hex key.</returns>
    public static string ColorKey(ColorValue color) => color.ToHex(includeAlpha: true);

    /// <summary>Whether <paramref name="color"/> is the current value, across productions (tracked).</summary>
    /// <param name="color">The color to test.</param>
    /// <returns>Whether it matches the current color's key.</returns>
    public bool IsSelectedKey(ColorValue color) => ColorKey(color) == ColorKey(Color.Current());

    /// <summary>Records a built item (in build order). Called by the item while it builds; paired with <see cref="Unregister"/> on cleanup.</summary>
    /// <param name="entry">The item to record.</param>
    public void Register(ColorSwatchPickerEntry entry)
    {
        entries.Add(entry);
        registrations.Value = registrations.Peek() + 1;
    }

    /// <summary>Removes an item's registration (on cleanup) and forgets it as the tab stop/focused item.</summary>
    /// <param name="entry">The item to remove.</param>
    public void Unregister(ColorSwatchPickerEntry entry)
    {
        var index = IndexOf(entry);
        if (index < 0) return;
        entries.RemoveAt(index);
        var active = activeIndex.Peek();
        if (active == index) activeIndex.Value = -1;
        else if (active > index) activeIndex.Value = active - 1;
        var focused = focusedIndex.Peek();
        if (focused == index) focusedIndex.Value = -1;
        else if (focused > index) focusedIndex.Value = focused - 1;

        registrations.Value = registrations.Peek() + 1;
    }

    /// <summary>The build-order index of <paramref name="entry"/>, or -1 when it is not registered.</summary>
    /// <param name="entry">The item.</param>
    public int IndexOf(ColorSwatchPickerEntry entry)
    {
        for (var i = 0; i < entries.Count; i++)
        {
            if (ReferenceEquals(entries[i], entry)) return i;
        }

        return -1;
    }

    /// <summary>
    /// Whether <paramref name="entry"/> is the one tab stop (tracked): the remembered item
    /// while it is enabled, otherwise the selected item while enabled, otherwise the first
    /// enabled item, otherwise none. Read inside the item's reactive <c>tabindex</c> binding.
    /// </summary>
    /// <param name="entry">The item asking.</param>
    public bool IsTabStop(ColorSwatchPickerEntry entry)
    {
        _ = registrations.Value;
        var active = activeIndex.Value;
        if (active >= 0 && active < entries.Count && !entries[active].IsDisabled())
        {
            return ReferenceEquals(entries[active], entry);
        }

        for (var i = 0; i < entries.Count; i++)
        {
            if (!entries[i].IsDisabled() && IsSelectedKey(entries[i].Color))
            {
                return ReferenceEquals(entries[i], entry);
            }
        }

        for (var i = 0; i < entries.Count; i++)
        {
            if (!entries[i].IsDisabled())
            {
                return ReferenceEquals(entries[i], entry);
            }
        }

        return false;
    }

    /// <summary>Whether <paramref name="entry"/> currently has focus (tracked), for <c>data-highlighted</c>.</summary>
    /// <param name="entry">The item asking.</param>
    public bool IsHighlighted(ColorSwatchPickerEntry entry)
    {
        var focused = focusedIndex.Value;
        return focused >= 0 && focused == IndexOf(entry);
    }

    /// <summary>Remembers <paramref name="entry"/> as the tab stop and the focused item (it was focused).</summary>
    /// <param name="entry">The item that gained focus.</param>
    public void NoteFocused(ColorSwatchPickerEntry entry)
    {
        var index = IndexOf(entry);
        if (index < 0) return;
        activeIndex.Value = index;
        focusedIndex.Value = index;
    }

    /// <summary>Forgets <paramref name="entry"/> as the focused item (it lost focus).</summary>
    /// <param name="entry">The item that lost focus.</param>
    public void NoteBlurred(ColorSwatchPickerEntry entry)
    {
        if (focusedIndex.Peek() == IndexOf(entry))
        {
            focusedIndex.Value = -1;
        }
    }

    /// <summary>
    /// The user-selection path for one item: ignored while the item is disabled or its
    /// color is already the current value (the selection can never be emptied, so
    /// re-picking the selected swatch fires nothing); otherwise commits through
    /// <see cref="ColorState.SetByUser(ColorValue, Action{ColorValue})"/> and, when bound
    /// to a picker with <c>closeOnSelect</c>, closes the picker's popover.
    /// </summary>
    /// <param name="entry">The picked item.</param>
    /// <returns>Whether the color actually changed.</returns>
    public bool Select(ColorSwatchPickerEntry entry)
    {
        if (entry.IsDisabled()) return false;
        if (IsSelectedKey(entry.Color)) return false;
        var changed = Color.SetByUser(entry.Color, BoundCallback);
        if (changed && Picker is not null && Picker.CloseOnSelect)
        {
            Picker.ClosePopover();
        }

        return changed;
    }

    /// <summary>
    /// The keydown path on an item: Enter/Space select the item; ArrowLeft/ArrowRight move
    /// through the build order (grid only, crossing rows); ArrowUp/ArrowDown move through
    /// the build order in stack layout and to the closest item in the adjacent visual row
    /// in grid layout; Home/End jump to the first/last enabled item. Focus never wraps and
    /// disabled items are skipped; moving focus never selects. Escape is deliberately left
    /// unhandled, so an enclosing popover or dialog can close.
    /// </summary>
    /// <param name="entry">The item the key was pressed on.</param>
    /// <param name="e">The keydown event.</param>
    public void HandleKey(ColorSwatchPickerEntry entry, DomEvent e)
    {
        if (e.Key is null) return;
        switch (e.Key)
        {
            case "Enter":
            case " ":
                Select(entry);
                break;
            case "ArrowRight":
            case "Right":
                if (Layout != "stack") MoveLinear(IndexOf(entry), 1);
                break;
            case "ArrowLeft":
            case "Left":
                if (Layout != "stack") MoveLinear(IndexOf(entry), -1);
                break;
            case "ArrowDown":
            case "Down":
                MoveVertical(entry, 1);
                break;
            case "ArrowUp":
            case "Up":
                MoveVertical(entry, -1);
                break;
            case "Home":
                MoveToEdge(first: true);
                break;
            case "End":
                MoveToEdge(first: false);
                break;
        }
    }

    private void MoveVertical(ColorSwatchPickerEntry entry, int step)
    {
        var index = IndexOf(entry);
        if (index < 0) return;
        if (Layout == "stack")
        {
            MoveLinear(index, step);
            return;
        }

        var current = TryGetUsableRect(entry.Element);
        if (current is null)
        {
            // No measurable layout (e.g. unstyled/not yet laid out): fall back to the
            // build order rather than stranding keyboard users.
            MoveLinear(index, step);
            return;
        }

        var rect = current.Value;
        var tolerance = Math.Max(rect.Height / 2, 1);
        var rowTop = step > 0 ? double.PositiveInfinity : double.NegativeInfinity;
        var anyCandidate = false;
        for (var i = 0; i < entries.Count; i++)
        {
            if (i == index || entries[i].IsDisabled()) continue;
            var other = TryGetUsableRect(entries[i].Element);
            if (other is null) continue;
            var offset = (other.Value.Top - rect.Top) * step;
            if (offset <= tolerance) continue;
            anyCandidate = true;
            if (step > 0)
            {
                if (other.Value.Top < rowTop) rowTop = other.Value.Top;
            }
            else if (other.Value.Top > rowTop)
            {
                rowTop = other.Value.Top;
            }
        }

        if (!anyCandidate) return;
        var center = rect.Left + rect.Width / 2;
        var best = -1;
        var bestDistance = double.PositiveInfinity;
        for (var i = 0; i < entries.Count; i++)
        {
            if (i == index || entries[i].IsDisabled()) continue;
            var other = TryGetUsableRect(entries[i].Element);
            if (other is null) continue;
            if (Math.Abs(other.Value.Top - rowTop) > tolerance) continue;
            var otherCenter = other.Value.Left + other.Value.Width / 2;
            var distance = Math.Abs(otherCenter - center);
            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = i;
            }
        }

        if (best >= 0) FocusAt(best);
    }

    private void MoveLinear(int from, int step)
    {
        if (from < 0) return;
        for (var i = from + step; i >= 0 && i < entries.Count; i += step)
        {
            if (!entries[i].IsDisabled())
            {
                FocusAt(i);
                return;
            }
        }
    }

    private void MoveToEdge(bool first)
    {
        if (first)
        {
            for (var i = 0; i < entries.Count; i++)
            {
                if (!entries[i].IsDisabled())
                {
                    FocusAt(i);
                    return;
                }
            }
        }
        else
        {
            for (var i = entries.Count - 1; i >= 0; i--)
            {
                if (!entries[i].IsDisabled())
                {
                    FocusAt(i);
                    return;
                }
            }
        }
    }

    private void FocusAt(int index)
    {
        activeIndex.Value = index;
        entries[index].Element?.Focus();
    }

    private static Rect? TryGetRect(Element? element)
    {
        if (element is null) return null;
        try
        {
            return element.GetRect();
        }
        catch (NotSupportedException)
        {
            return null;
        }
    }

    /// <summary>The element's rect when it has a measurable size (either dimension positive), or <see langword="null"/>.</summary>
    /// <param name="element">The element to measure.</param>
    private static Rect? TryGetUsableRect(Element? element)
    {
        var rect = TryGetRect(element);
        if (rect is { } usable && (usable.Width > 0 || usable.Height > 0)) return usable;
        return null;
    }
}

/// <summary>
/// What the parts of one <see cref="ColorSwatchPickerItem"/> share: the enclosing picker
/// state, the item's registration entry (its color and disabled flag), and the derived
/// selected/disabled reads. Internal: callers talk to the parts only, and a part used
/// outside its item throws when it reads this context. Modeled on Kobalte's
/// <c>color-swatch-picker-item-context</c>.
/// </summary>
internal sealed class ColorSwatchPickerItemState
{
    /// <summary>The context the <see cref="ColorSwatchPickerItem"/> provides and its parts read.</summary>
    public static readonly Context<ColorSwatchPickerItemState> Context = new("NetWasm.UI.BareComponents.ColorSwatchPickerItem");

    /// <summary>
    /// Creates the shared state for one swatch picker item.
    /// </summary>
    /// <param name="picker">The enclosing swatch picker's shared state.</param>
    /// <param name="entry">The item's registration entry.</param>
    public ColorSwatchPickerItemState(ColorSwatchPickerState picker, ColorSwatchPickerEntry entry)
    {
        Picker = picker;
        Entry = entry;
    }

    /// <summary>The enclosing swatch picker's shared state.</summary>
    public ColorSwatchPickerState Picker { get; }

    /// <summary>The item's registration entry.</summary>
    public ColorSwatchPickerEntry Entry { get; }

    /// <summary>The item's color.</summary>
    public ColorValue Color => Entry.Color;

    /// <summary>Whether this item is the picker's selected color (tracked).</summary>
    public bool IsSelected() => Picker.IsSelectedKey(Entry.Color);

    /// <summary>Whether this item is effectively disabled (its own flag or the picker's).</summary>
    public bool EffectiveDisabled() => Entry.IsDisabled();
}

/// <summary>
/// A single-choice list of color swatches (modeled on Kobalte's
/// <c>ColorSwatchPicker.Root</c>): a <c>&lt;div role="listbox"&gt;</c> providing the state
/// its items share (the ownable color value, see <see cref="ColorState"/> for the binding
/// rule: inside a <see cref="ColorPicker"/> with no own <see cref="Value"/>, picking a
/// swatch selects the picker's color, and the roving-tabindex registry) and rendering
/// its <see cref="ColorSwatchPickerItem"/>s around it.
/// </summary>
/// <remarks>
/// <para>
/// One item is in the tab order at a time (roving tabindex): the last focused item, else
/// the selected one, else the first enabled one. In the default <c>grid</c>
/// <see cref="Layout"/>, ArrowLeft/ArrowRight move through the build order (crossing
/// rows) and ArrowUp/ArrowDown move to the enabled item in the adjacent visual row whose
/// horizontal center is closest (measured from the items' rects); in <c>stack</c> layout
/// only ArrowUp/ArrowDown move (through the build order) and the root publishes
/// <c>aria-orientation="vertical"</c>. Home/End jump to the first/last enabled item.
/// Focus never wraps and disabled items are skipped; moving focus never selects:
/// clicking an item, or Enter/Space on the focused one, selects it, and re-picking the
/// selected swatch fires nothing (the selection cannot be emptied). Items publish
/// <c>data-layout</c> on the root plus, per item, <c>aria-selected</c>, <c>data-selected</c>,
/// <c>data-disabled</c>, <c>data-highlighted</c> while focused, <c>data-color</c> (hex) and
/// the <c>--nwui-color-swatch-picker-item-color</c> custom property.
/// </para>
/// <para>
/// Deviations from Kobalte: the value is an ownable <see cref="ColorValue"/> triple
/// (<see cref="Value"/>/<see cref="DefaultValue"/>/<see cref="OnValueChange"/>), not
/// Kobalte's color-object value (an item's <see cref="ColorSwatchPickerItem.Color"/>
/// likewise); there are no generated Intl color names (the item's accessible name is its
/// <see cref="ColorSwatchPickerItem.ColorName"/>, else its CSS string; see the item); the
/// roving tabindex lives on the items only, where Kobalte makes the listbox container
/// tabbable first and moves focus into it (the same entry point, the selected or first
/// enabled item, but a different tab stop owner); there is no RTL flipping of the
/// horizontal arrows (there is no locale direction here), and when the items have no
/// measurable rect (an unstyled or not-yet-laid-out list) ArrowUp/ArrowDown fall back to
/// the build order instead of not moving (Kobalte's grid delegate moves nothing without
/// a rect); there is no <c>readOnly</c> or <c>validationState</c> (use
/// <see cref="Disabled"/>), no duplicate-color dev warning, and no form-control
/// label/description/error plumbing (give the root an accessible name with
/// <c>aria-label</c>/<c>aria-labelledby</c> attributes); there is no <c>as</c> polymorphism
/// (library-wide v1 decision): the root is always a <c>&lt;div&gt;</c>. A part used
/// outside a <see cref="ColorSwatchPicker"/> throws the context error (<c>No value
/// provided for context 'NetWasm.UI.BareComponents.ColorSwatchPicker'</c>).
/// </para>
/// </remarks>
public sealed class ColorSwatchPicker : Component
{
    /// <summary>The listbox element's id. Null (the default) generates one with <c>UseId("color-swatch-picker")</c>. A caller <c>id</c> attribute splatted on the root wins over it.</summary>
    public string? Id { get; set; }

    /// <summary>The controlled selected color. When given, the caller owns the signal and writes it back (typically from <see cref="OnValueChange"/>); the component never writes it. Giving one also opts out of binding to an ancestor <see cref="ColorState"/> (see <see cref="ColorState"/>).</summary>
    public Signal<ColorValue>? Value { get; set; }

    /// <summary>The initial selected color when uncontrolled (<see cref="Value"/> is null). Null (the default) starts from red (<c>hsl(0, 100%, 50%)</c>), the color widgets' default. Ignored while bound to an ancestor color.</summary>
    public ColorValue? DefaultValue { get; set; }

    /// <summary>Called with the picked color on user selections only (click, Enter, Space); never when the caller writes <see cref="Value"/> or moves focus.</summary>
    /// <remarks>
    /// Deviation from Kobalte's naming: Kobalte calls this <c>onChange</c>; this library's
    /// convention is <c>OnValueChange</c> (see <c>AGENTS.md</c>).
    /// </remarks>
    public Action<ColorValue>? OnValueChange { get; set; }

    /// <summary>How the swatches are laid out: <c>"grid"</c> (the default; two-dimensional arrows) or <c>"stack"</c> (a single vertical list; only ArrowUp/ArrowDown move). Any other value counts as grid. Read once at build time; published as <c>data-layout</c>.</summary>
    public string Layout { get; set; } = "grid";

    /// <summary>Whether the whole picker is disabled. Publishes <c>data-disabled</c>/<c>aria-disabled</c> on the root and every item and blocks selections (an item's own <see cref="ColorSwatchPickerItem.Disabled"/> disables only it).</summary>
    public Prop<bool> Disabled { get; set; } = false;

    /// <summary>The picker's items, typically <see cref="ColorSwatchPickerItem"/>s.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var hasAncestor = ColorState.Context.TryUse(out var ancestor);
        var bound = hasAncestor && Value is null;
        ColorPickerState? picker = null;
        if (bound && ColorPickerState.Context.TryUse(out var pickerState) && ReferenceEquals(ancestor, pickerState.Color))
        {
            picker = pickerState;
        }

        var colorState = bound
            ? ancestor!
            : new ColorState(new Controllable<ColorValue>(Value, DefaultValue ?? ColorState.DefaultColor), OnValueChange, Disabled);
        var layout = Layout == "stack" ? "stack" : "grid";
        var state = new ColorSwatchPickerState(colorState, bound ? OnValueChange : null, Disabled, layout, picker);
        Provide(ColorState.Context, colorState);
        Provide(ColorSwatchPickerState.Context, state);
        var explicitId = Id;
        var rootId = string.IsNullOrEmpty(explicitId) ? UseId("color-swatch-picker") : explicitId!;
        return Div(
            Id(rootId),
            Part.Slot("color-swatch-picker"),
            Attr("role", "listbox"),
            Attr("aria-orientation", () => layout == "stack" ? "vertical" : null),
            Attr("aria-disabled", () => state.EffectiveDisabled() ? "true" : null),
            Attr("data-layout", layout),
            Attr("data-color", () => ColorChannelDisplay.Hex(state.Color.Current())),
            DataState.Disabled(() => state.EffectiveDisabled()),
            Splat(Attributes),
            ChildContent is null ? Spread() : ChildContent);
    }
}

/// <summary>
/// One option of a <see cref="ColorSwatchPicker"/> (Kobalte's
/// <c>ColorSwatchPicker.Item</c>): a <c>&lt;div role="option"&gt;</c> carrying the item's
/// <see cref="Color"/> as <c>data-slot-value</c> (its hex key) and <c>data-color</c> plus
/// the <c>--nwui-color-swatch-picker-item-color</c> custom property, publishing
/// <c>aria-selected</c> (always present as <c>"true"</c>/<c>"false"</c>),
/// <c>data-selected</c>, <c>data-disabled</c> and <c>data-highlighted</c> while focused.
/// Clicking it, or Enter/Space while focused, selects its color (see
/// <see cref="ColorSwatchPickerState.Select(ColorSwatchPickerEntry)"/>); the arrow keys
/// rove focus between the items. Without content it renders a built-in
/// <see cref="ColorSwatch"/> in its color; with content it renders that instead (a nested
/// <see cref="ColorSwatch"/> with no <see cref="Color"/> of its own inherits this item's
/// color, and a <see cref="ColorSwatchPickerItemIndicator"/> marks the selection). Must be
/// used inside a <see cref="ColorSwatchPicker"/> (using it outside throws the context error).
/// </summary>
/// <remarks>
/// Deviations from Kobalte: the color is the <see cref="Color"/> prop (a
/// <see cref="ColorValue"/>), not Kobalte's <c>value</c> color-or-string; the accessible
/// name is <see cref="ColorName"/> when given, else the color's CSS string (<c>"transparent"</c>
/// while fully transparent); there are no Intl color names here, and a caller
/// <c>aria-label</c> attribute wins over both; there is no <c>as</c> polymorphism
/// (library-wide v1 decision): the item is always a <c>&lt;div&gt;</c>.
/// </remarks>
public sealed class ColorSwatchPickerItem : Component
{
    /// <summary>
    /// The item element's id. Null (the default) generates one with
    /// <c>UseId("color-swatch-picker-item")</c>. A caller <c>id</c> attribute splatted on
    /// the item wins over it.
    /// </summary>
    public string? Id { get; set; }

    /// <summary>The item's color (transparent black by default). Read once at build time; items should use unique colors (two items with the same color both read as selected).</summary>
    public ColorValue Color { get; set; }

    /// <summary>The accessible name of the color. Null (the default) names the item with its CSS string (<c>"rgb(255, 0, 0)"</c>), or <c>"transparent"</c> while the alpha is 0; there are no Intl color names here. A caller <c>aria-label</c> attribute wins over both.</summary>
    public string? ColorName { get; set; }

    /// <summary>Whether this item is disabled (in addition to the picker's <see cref="ColorSwatchPicker.Disabled"/>). Publishes <c>data-disabled</c>/<c>aria-disabled</c>, leaves the tab order, is skipped by the arrow keys, and cannot be selected.</summary>
    public Prop<bool> Disabled { get; set; } = false;

    /// <summary>The item's content (typically a nested <see cref="ColorSwatch"/> and/or a <see cref="ColorSwatchPickerItemIndicator"/>). Null renders the built-in swatch.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var picker = Use(ColorSwatchPickerState.Context);
        var itemColor = Color;
        var ownDisabled = Disabled;
        Func<bool> effectiveDisabled = () => ownDisabled.Value || picker.EffectiveDisabled();
        var entry = new ColorSwatchPickerEntry(itemColor, effectiveDisabled);
        var itemState = new ColorSwatchPickerItemState(picker, entry);
        Provide(ColorSwatchPickerItemState.Context, itemState);
        var explicitId = Id;
        var itemId = string.IsNullOrEmpty(explicitId) ? UseId("color-swatch-picker-item") : explicitId!;
        var colorName = ColorName;
        var defaultLabel = colorName ?? (itemColor.Alpha == 0 ? "transparent" : itemColor.ToCssString());
        var key = ColorChannelDisplay.Hex(itemColor);

        Content content;
        if (ChildContent is not null)
        {
            content = ChildContent;
        }
        else
        {
            content = new ColorSwatch
            {
                Color = (ColorValue?)itemColor,
                Checkerboard = itemColor.Alpha < 1.0,
            };
        }

        Element item = null!;
        item = Div(
            Id(itemId),
            Part.Slot("color-swatch-picker-item", key),
            Attr("role", "option"),
            Attr("tabindex", () => effectiveDisabled() ? "-1" : picker.IsTabStop(entry) ? "0" : "-1"),
            Attr("aria-selected", () => picker.IsSelectedKey(itemColor) ? "true" : "false"),
            Attr("aria-disabled", () => effectiveDisabled() ? "true" : null),
            Attr("aria-label", defaultLabel),
            Attr("data-color", key),
            Attr("data-selected", () => picker.IsSelectedKey(itemColor) ? "" : null),
            Attr("data-disabled", () => effectiveDisabled() ? "" : null),
            DataState.Highlighted(() => picker.IsHighlighted(entry)),
            Splat(new Content[]
            {
                Style("--nwui-color-swatch-picker-item-color:" + itemColor.ToCssString()),
                Splat(Attributes),
            }),
            OnClick(() =>
            {
                picker.Select(entry);
                picker.NoteFocused(entry);
                entry.Element?.Focus();
            }),
            OnKeyDown(e => picker.HandleKey(entry, e)),
            On("focusin", () => picker.NoteFocused(entry)),
            OnBlur(_ => picker.NoteBlurred(entry)),
            content);
        entry.Element = item;
        picker.Register(entry);
        OnCleanup(() => picker.Unregister(entry));
        return item;
    }
}

/// <summary>
/// Marks the selected swatch picker item (Kobalte's
/// <c>ColorSwatchPicker.ItemIndicator</c>): a <c>&lt;span aria-hidden="true"&gt;</c>
/// rendered only while its item is selected (or while <see cref="ForceMount"/> is set),
/// publishing <c>data-selected</c> while selected, for a checkmark or dot. Must be used
/// inside a <see cref="ColorSwatchPickerItem"/> (using it outside throws the context error).
/// </summary>
/// <remarks>
/// A component builds exactly one root node, so the indicator sits in a bare wrapper
/// <c>&lt;span&gt;</c> (no slot, no attributes of its own) that is always present; the
/// indicator (the part consumers style) appears and leaves with the selection. The
/// caller's attributes land on the indicator. Deviation from Kobalte: there is no
/// exit-animation hold before the indicator leaves; it leaves at once when the selection
/// moves away.
/// </remarks>
public sealed class ColorSwatchPickerItemIndicator : Component
{
    /// <summary>Whether to render the indicator even while the item is not selected (for exit animations or always-mounted styling hooks).</summary>
    public Prop<bool> ForceMount { get; set; } = false;

    /// <summary>The indicator's content (for example a checkmark).</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var state = Use(ColorSwatchPickerItemState.Context);
        var forceMount = ForceMount;
        return Span(
            When(
                () => forceMount.Value || state.IsSelected(),
                () => Span(
                    Part.Slot("color-swatch-picker-item-indicator"),
                    Attr("aria-hidden", "true"),
                    Attr("data-selected", () => state.IsSelected() ? "" : null),
                    Splat(Attributes),
                    ChildContent is null ? Spread() : ChildContent)));
    }
}
