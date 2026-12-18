using System;
using System.Collections.Generic;
using NetWasm.UI;
using NetWasm.UI.BareComponents.Internal;
using NetWasm.UI.Dom;
using NetWasm.UI.Reactive;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents;

/// <summary>
/// The root of a compound tabs component (modeled on Kobalte's <c>Tabs.Root</c>, the WAI-ARIA
/// tabs pattern): a <c>&lt;div&gt;</c> providing the selected value its <see cref="TabList"/>,
/// <see cref="Tab"/>, <see cref="TabsIndicator"/> and <see cref="TabPanel"/> parts share,
/// publishing <c>data-orientation</c> and <c>data-disabled</c>. Only one tab is in the tab order
/// (roving tabindex): the selected tab, or the first enabled tab while the selected one is
/// disabled or missing. The arrow keys along <see cref="Orientation"/> (plus Home and End) move
/// the roving focus between the tabs in build order, wrapping and skipping disabled tabs; in
/// automatic mode they also select the focused tab. Panels other than the selected one are
/// <c>hidden</c> while staying mounted.
/// </summary>
/// <remarks>
/// <para>
/// Controlled and uncontrolled follow the library's ownable-state convention: <see cref="Value"/>
/// is the caller's signal when given one, otherwise the tabs keep their own state seeded from
/// <see cref="DefaultValue"/> (empty selects the first enabled tab as it registers);
/// <see cref="OnValueChange"/> reports only changes the user made (clicking a tab, or moving to
/// it with the arrow keys in automatic mode), never one the caller made by writing the signal.
/// In controlled mode the component never writes the caller's signal: the caller writes it back
/// from the callback (for example through <c>@bind-Value</c> plus an <c>OnValueChange</c>
/// handler). <see cref="Orientation"/> is <c>"horizontal"</c> (the default) or <c>"vertical"</c>
/// (any other value counts as horizontal), published as <c>data-orientation</c> on the root,
/// list, tabs, indicator and panels and as <c>aria-orientation</c> on the list.
/// <see cref="ActivationMode"/> is <c>"automatic"</c> (the default: arrow/Home/End movement
/// selects) or <c>"manual"</c> (arrows/Home/End only move focus; Enter, Space or a click select;
/// any other value counts as automatic). <see cref="Disabled"/> disables every tab on top of the
/// per-tab <see cref="Tab.Disabled"/>, publishing <c>data-disabled</c> on the root and each tab,
/// the native <c>disabled</c> attribute on the button and skipping them in the keyboard path.
/// <see cref="Dir"/> renders <c>dir</c> on the root; with <c>"rtl"</c> a horizontal tab list
/// swaps ArrowLeft and ArrowRight (vertical tabs ignore it).
/// </para>
/// <para>
/// All ids derive from one root id, generated once with <c>UseId("tabs")</c> (or taken from
/// <see cref="Id"/>): a tab's id is <c>&lt;id&gt;-trigger-&lt;value&gt;</c> and its panel's is
/// <c>&lt;id&gt;-content-&lt;value&gt;</c>. Because <see cref="Tab.Value"/> is part of those
/// ids, keep it id-safe. A caller <c>id</c> attribute splatted on the root wins over the root id
/// (and then no longer matches the derived ids).
/// </para>
/// <para>
/// Deviations from Kobalte: this is a local implementation replacing the earlier wrapper of
/// <c>NwUi.Primitives.Tabs</c> (with no dependency on <c>NwUi.Primitives</c>). Breaking changes
/// from that wrapper: <see cref="Orientation"/> (the string <c>"horizontal"</c>/<c>"vertical"</c>)
/// replaces the primitive's <c>Vertical</c> boolean; controlled mode no longer writes the
/// caller's <see cref="Value"/> signal; ids use <c>-trigger-</c>/<c>-content-</c> (Kobalte's shape)
/// instead of the primitive's <c>-tab-</c>/<c>-panel-</c>; and a tab carries
/// <c>data-orientation</c>/<c>data-selected</c> in addition to <c>data-state</c>. There is no
/// <c>as</c> polymorphism (library-wide v1 decision), no <c>forceMount</c> (inactive panels stay
/// mounted with <c>hidden</c>; in Kobalte they are unmounted unless <c>forceMount</c>), and no
/// <c>loop</c> prop (the keys always wrap). Every tab always publishes <c>aria-controls</c>
/// (Kobalte sets it only on the selected trigger). Clicking the already selected tab does not
/// fire <see cref="OnValueChange"/> (Kobalte's <c>onChange</c> fires on that click). A controlled
/// value that matches no tab leaves every tab and panel unselected without reporting a fallback
/// through <see cref="OnValueChange"/> (Kobalte reports the first enabled tab to the parent); the
/// roving tab stop still falls back to the first enabled tab. Kobalte reads the layout direction
/// from its locale context and the <c>dir</c> attribute of ancestors; here <see cref="Dir"/> is
/// the only direction source. A part used outside a <see cref="Tabs"/> throws the context error
/// (<c>No value provided for context 'NetWasm.UI.BareComponents.Tabs'</c>).
/// </para>
/// </remarks>
public sealed class Tabs : Component
{
    /// <summary>The selected tab's value, owned by the caller. Leave it null (the default) to let the tabs keep their own.</summary>
    public Signal<string>? Value { get; set; }

    /// <summary>The initially selected value when <see cref="Value"/> is not set. Empty selects the first enabled tab.</summary>
    public string DefaultValue { get; set; } = "";

    /// <summary>Called with the new value when the user selects a tab; never when the caller writes <see cref="Value"/>.</summary>
    public Action<string>? OnValueChange { get; set; }

    /// <summary>
    /// The tabs' orientation: <c>"horizontal"</c> (the default) or <c>"vertical"</c> (any other
    /// value counts as horizontal). Published as <c>data-orientation</c> on the root and every
    /// part and <c>aria-orientation</c> on the list. Horizontal tabs use ArrowLeft/ArrowRight;
    /// vertical tabs use ArrowUp/ArrowDown (and their indicator publishes <c>-top</c>/<c>-height</c>
    /// variables instead of <c>-left</c>/<c>-width</c>). Breaking change from the earlier primitive
    /// wrapper: this replaces its <c>Vertical</c> boolean (<c>Vertical="true"</c> becomes
    /// <c>Orientation="vertical"</c>).
    /// </summary>
    public string Orientation { get; set; } = "horizontal";

    /// <summary>
    /// How the tabs activate: <c>"automatic"</c> (the default) selects a tab as the arrow keys,
    /// Home or End move focus to it; <c>"manual"</c> moves focus only and selects on Enter, Space
    /// or a click. Any other value counts as automatic. Kobalte's <c>activationMode</c> prop.
    /// </summary>
    public string ActivationMode { get; set; } = "automatic";

    /// <summary>
    /// Disables every tab (in addition to each tab's own <see cref="Tab.Disabled"/>): no tab can
    /// be selected or reached, and <c>data-disabled</c> is published on the root and each tab.
    /// Follows a signal reactively.
    /// </summary>
    public Prop<bool> Disabled { get; set; } = false;

    /// <summary>
    /// The reading direction, <c>"ltr"</c> or <c>"rtl"</c>, rendered as <c>dir</c> on the root.
    /// With <c>"rtl"</c>, ArrowLeft moves to the next horizontal tab and ArrowRight to the previous
    /// one. Null (the default) renders no <c>dir</c> and uses left-to-right keys. (Kobalte takes
    /// its direction from the locale context and ancestor <c>dir</c> instead of a prop.)
    /// </summary>
    public Prop<string?> Dir { get; set; }

    /// <summary>
    /// The root element's id. Null (the default) generates one with <c>UseId("tabs")</c>; the tab
    /// and panel ids derive from it as <c>&lt;id&gt;-trigger-&lt;value&gt;</c> and
    /// <c>&lt;id&gt;-content-&lt;value&gt;</c>. A caller <c>id</c> attribute splatted on the root
    /// wins over it (and then no longer matches the derived ids).
    /// </summary>
    public string? Id { get; set; }

    /// <summary>The tabs' parts: a <see cref="TabList"/> (with <see cref="Tab"/>s and an optional <see cref="TabsIndicator"/>) and the <see cref="TabPanel"/>s.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var orientation = Orientation == "vertical" ? "vertical" : "horizontal";
        var activationMode = ActivationMode == "manual" ? "manual" : "automatic";
        var explicitId = Id;
        var id = string.IsNullOrEmpty(explicitId) ? UseId("tabs") : explicitId!;
        var dir = Dir;
        var disabled = Disabled;
        var selected = new Controllable<string>(Value, DefaultValue);
        var state = new TabsState(id, selected, OnValueChange, orientation, activationMode, dir, disabled);
        Provide(TabsState.Context, state);

        // Re-measure the indicator after every selection or registration change once the DOM has
        // applied it (the NavigationMenu pattern), and on window resizes.
        _ = new Effect(() =>
        {
            _ = state.SelectedValue();
            _ = state.Registrations();
            OnMount(() => state.MeasureSelectedTab());
        });
        _ = OnWindow("resize", _ => state.MeasureSelectedTab(), ListenerFlags.Passive);

        return Div(
            Html.Id(state.Id),
            Part.Slot("tabs"),
            DataState.Orientation(state.Orientation),
            Attr("dir", () => dir.Value),
            DataState.Disabled(() => state.RootDisabled()),
            Splat(Attributes),
            ChildContent is null ? Spread() : ChildContent);
    }
}

/// <summary>
/// The row of tabs (Kobalte's <c>Tabs.List</c>): a <c>&lt;div role="tablist"&gt;</c> publishing
/// <c>aria-orientation</c> and <c>data-orientation</c>, with the caller's attributes (for example
/// <c>aria-label</c>) splatted onto it. It owns the keyboard navigation for the tabs inside it:
/// ArrowLeft/ArrowRight (horizontal) or ArrowUp/ArrowDown (vertical), Home and End move the
/// roving focus, wrapping around and skipping disabled tabs; in automatic mode they also select
/// the tab, while in manual mode they move focus only and Enter/Space select. RTL swaps the
/// horizontal arrows. Tab is not handled and leaves the list normally. Must be used inside a
/// <see cref="Tabs"/> (using it outside throws the context error).
/// </summary>
public sealed class TabList : Component
{
    /// <summary>The list's tabs: <see cref="Tab"/> parts and an optional <see cref="TabsIndicator"/>.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var state = Use(TabsState.Context);
        Element list = null!;
        list = Div(
            Part.Slot("tabs-list"),
            Attr("role", "tablist"),
            Attr("aria-orientation", state.Orientation),
            DataState.Orientation(state.Orientation),
            Splat(Attributes),
            OnKeyDown(e => state.HandleListKeyDown(e)),
            ChildContent is null ? Spread() : ChildContent);
        state.ListElement = list;
        OnCleanup(() =>
        {
            if (ReferenceEquals(state.ListElement, list)) state.ListElement = null;
        });
        _ = OnResize(list, _ => state.MeasureSelectedTab());
        return list;
    }
}

/// <summary>
/// A tab button (Kobalte's <c>Tabs.Trigger</c>): a native <c>&lt;button type="button" role="tab"&gt;</c>
/// with a roving tabindex (only the selected tab, or the first enabled tab while the selected one
/// is disabled or missing, is in the tab order), <c>aria-selected</c>, <c>aria-controls</c>
/// pointing at its <see cref="TabPanel"/>, <c>data-state="active"|"inactive"</c>,
/// <c>data-selected</c>, <c>data-orientation</c> and <c>data-disabled</c>. Clicking it selects it;
/// the keyboard path is handled by its <see cref="TabList"/>. Must be used inside a
/// <see cref="Tabs"/> (using it outside throws the context error).
/// </summary>
/// <remarks>
/// The tab's <see cref="Value"/> is also published as <c>data-slot-value</c> (when set) so
/// consumer CSS can target a specific tab. <see cref="Disabled"/> follows a signal reactively:
/// the native <c>disabled</c> attribute, <c>aria-disabled</c> and <c>data-disabled</c> follow
/// the tab's own flag combined with the root's <see cref="Tabs.Disabled"/>, and a disabled tab
/// cannot be clicked or moved to with the keyboard.
/// </remarks>
public sealed class Tab : Component
{
    /// <summary>Identifies the tab and its <see cref="TabPanel"/>. Used in element ids, so keep it id-safe.</summary>
    public string Value { get; set; } = "";

    /// <summary>Disables the tab: it cannot be selected, and the arrow keys, Home and End skip it.</summary>
    public Prop<bool> Disabled { get; set; } = false;

    /// <summary>The tab's content (its label).</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var state = Use(TabsState.Context);
        var value = Value;
        var disabled = Disabled;
        bool IsDisabled() => disabled.Value || state.RootDisabled();

        var slot = string.IsNullOrEmpty(value)
            ? Part.Slot("tabs-trigger")
            : Part.Slot("tabs-trigger", value);

        Element button = null!;
        button = Button(
            Attr("type", "button"),
            Html.Id(state.TabId(value)),
            slot,
            Attr("role", "tab"),
            Attr("aria-selected", () => state.IsActive(value) ? "true" : "false"),
            Attr("aria-controls", state.PanelId(value)),
            Attr("tabindex", () => state.IsTabStop(value) ? "0" : "-1"),
            Attr("data-state", () => state.IsActive(value) ? "active" : "inactive"),
            Attr("data-selected", () => state.IsActive(value) ? "" : null),
            DataState.Orientation(state.Orientation),
            Attr("disabled", () => IsDisabled() ? "" : null),
            Attr("aria-disabled", () => IsDisabled() ? "true" : null),
            DataState.Disabled(IsDisabled),
            Splat(Attributes),
            OnClick(() => state.Select(value)),
            ChildContent is null ? Spread() : ChildContent);

        var entry = new TabsEntry(value, button, IsDisabled);
        state.Register(entry);
        OnCleanup(() => state.Unregister(entry));
        _ = OnResize(button, _ => state.MeasureSelectedTab());
        return button;
    }
}

/// <summary>
/// The content for the <see cref="Tab"/> with the same <see cref="Value"/> (Kobalte's
/// <c>Tabs.Content</c>): a <c>&lt;div role="tabpanel" tabindex="0"&gt;</c> labelled by its tab
/// (<c>aria-labelledby</c>), <c>hidden</c> while another tab is selected, and publishing
/// <c>data-state="active"|"inactive"</c>, <c>data-selected</c> and <c>data-orientation</c>. It
/// stays in the DOM while inactive. Must be used inside a <see cref="Tabs"/> (using it outside
/// throws the context error).
/// </summary>
/// <remarks>
/// Deviation from Kobalte: the panel always carries <c>tabindex="0"</c> (Kobalte sets it only
/// when the panel contains no focusable element, which cannot be detected here), and it stays
/// mounted with <c>hidden</c> while inactive instead of unmounting (there is no
/// <c>forceMount</c>). An empty <see cref="Value"/> matches the root's empty selection.
/// </remarks>
public sealed class TabPanel : Component
{
    /// <summary>The value of the <see cref="Tab"/> this panel belongs to. Used in element ids, so keep it id-safe.</summary>
    public string Value { get; set; } = "";

    /// <summary>The panel's content.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var state = Use(TabsState.Context);
        var value = Value;
        return Div(
            Html.Id(state.PanelId(value)),
            Part.Slot("tabs-content"),
            Attr("role", "tabpanel"),
            Attr("aria-labelledby", state.TabId(value)),
            Attr("tabindex", "0"),
            Attr("data-state", () => state.IsActive(value) ? "active" : "inactive"),
            Attr("data-selected", () => state.IsActive(value) ? "" : null),
            DataState.Orientation(state.Orientation),
            Attr("hidden", () => state.IsActive(value) ? null : ""),
            Splat(Attributes),
            ChildContent is null ? Spread() : ChildContent);
    }
}

/// <summary>
/// The decorative marker for the selected tab (modeled on Kobalte's <c>Tabs.Indicator</c>): a
/// <c>&lt;span aria-hidden="true"&gt;</c> placed inside the <see cref="TabList"/> that publishes
/// the selected tab's measured geometry as CSS custom properties on its inline <c>style</c>:
/// <c>--nwui-tabs-indicator-left</c> and <c>--nwui-tabs-indicator-width</c> for horizontal tabs,
/// or <c>--nwui-tabs-indicator-top</c> and <c>--nwui-tabs-indicator-height</c> for vertical tabs
/// (pixels relative to the tab list). Publishing <c>data-state="active"|"inactive"</c>,
/// <c>data-value</c> (the selected tab's value while there is one), <c>data-orientation</c> and
/// <c>data-slot="tabs-indicator"</c>. Must be used inside a <see cref="Tabs"/> (using it outside
/// throws the context error).
/// </summary>
/// <remarks>
/// <para>
/// The positioning is functional (the variables track the selected tab), not visual styling: the
/// library ships no CSS and sets no position, size or colors itself; the caller's CSS places and
/// paints the marker from the variables, for example
/// <c>position:absolute; left:var(--nwui-tabs-indicator-left); width:var(--nwui-tabs-indicator-width)</c>
/// on a marker inside a <c>position:relative</c> tab list. The geometry is measured with
/// <see cref="Element.GetRect"/> after the selection changes (relative to the tab list's rect)
/// and refreshed whenever a tab, the list or the window resizes; the caller's <c>style</c> joins
/// after the variables.
/// </para>
/// <para>
/// Deviations from Kobalte: Kobalte's indicator is a plain <c>&lt;div role="presentation"&gt;</c>
/// that sets inline <c>transform</c>/<c>width</c> (or <c>height</c>) itself from
/// <c>offsetLeft</c>/<c>offsetTop</c> and toggles <c>data-resizing</c>; here it is a
/// <c>&lt;span&gt;</c> with <c>aria-hidden="true"</c> publishing variables instead (the
/// NavigationMenu indicator pattern), with no <c>data-resizing</c>. It belongs inside
/// <see cref="TabList"/> (where the caller's CSS positions it); placing it elsewhere still
/// measures the selected tab against the viewport.
/// </para>
/// </remarks>
public sealed class TabsIndicator : Component
{
    /// <summary>The marker's content (usually none; consumer CSS draws the marker, or an icon).</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var state = Use(TabsState.Context);
        var splatItems = new Content[(Attributes?.Length ?? 0) + 1];
        splatItems[0] = Style(() => state.IndicatorStyle());
        Attributes?.CopyTo(splatItems, 1);
        return Span(
            Part.Slot("tabs-indicator"),
            Attr("aria-hidden", "true"),
            Attr("data-state", () => state.HasSelectedTab() ? "active" : "inactive"),
            Attr("data-value", () => state.ActiveValue()),
            DataState.Orientation(state.Orientation),
            Splat(splatItems),
            ChildContent is null ? Spread() : ChildContent);
    }
}

/// <summary>
/// One registered tab of a <see cref="Tabs"/>: its value, its button element (for roving focus
/// and target lookup) and whether it is currently disabled (its own flag or the root's).
/// Internal: created by <see cref="Tab"/> while it builds, in build order.
/// </summary>
internal sealed class TabsEntry
{
    /// <summary>Creates one registered tab.</summary>
    /// <param name="value">The tab's value in the root's selection state.</param>
    /// <param name="element">The tab's button element.</param>
    /// <param name="isDisabled">Reads the tab's effective disabled state (own flag or root's).</param>
    public TabsEntry(string value, Element element, Func<bool> isDisabled)
    {
        Value = value;
        Element = element;
        IsDisabled = isDisabled;
    }

    /// <summary>The tab's value.</summary>
    public string Value { get; }

    /// <summary>The tab's button element, for focus moves and keydown target lookup.</summary>
    public Element Element { get; }

    /// <summary>Whether the tab is currently disabled (own flag or root's), read reactively.</summary>
    public Func<bool> IsDisabled { get; }
}

/// <summary>
/// What the parts of a <see cref="Tabs"/> share: the ownable selected value, the orientation
/// and activation mode, the root's disabled and direction props, the tab registry (in build
/// order) with the roving tabindex helpers, and the selected tab's measured geometry for
/// <see cref="TabsIndicator"/>. Internal: callers talk to the parts only, and a part used outside
/// its root throws when it reads this context. Modeled on Kobalte's <c>tabs-context</c>.
/// </summary>
internal sealed class TabsState
{
    /// <summary>The context the <see cref="Tabs"/> root provides and its parts read.</summary>
    public static readonly Context<TabsState> Context = new("NetWasm.UI.BareComponents.Tabs");

    private readonly Controllable<string> selected;
    private readonly Action<string>? onValueChange;
    private readonly Prop<string?> dir;
    private readonly List<TabsEntry> entries = new();

    // Bumped when a tab registers or leaves, so a tab stop chosen before all tabs were built is
    // chosen again (the same pattern as ToggleGroup and Menubar).
    private readonly Signal<int> registrations = new(0);

    // Bumped on every measurement so the indicator style binding re-reads.
    private readonly Signal<int> geometryVersion = new(0);
    private bool hasGeometry;
    private double geomLeft;
    private double geomTop;
    private double geomWidth;
    private double geomHeight;

    /// <summary>Creates the shared state for one tabs root.</summary>
    /// <param name="id">The base element id; tab and panel ids derive from it.</param>
    /// <param name="selected">The ownable selected value (controlled signal or one seeded from the default).</param>
    /// <param name="onValueChange">Called with the new value on user changes only, or <see langword="null"/>.</param>
    /// <param name="orientation">The normalized orientation: <c>"horizontal"</c> or <c>"vertical"</c>.</param>
    /// <param name="activationMode">The normalized activation mode: <c>"automatic"</c> or <c>"manual"</c>.</param>
    /// <param name="dir">The reading direction prop, rendered as <c>dir</c> on the root and read for RTL arrows.</param>
    /// <param name="disabled">Whether the whole tabs root is disabled (reactive).</param>
    public TabsState(
        string id,
        Controllable<string> selected,
        Action<string>? onValueChange,
        string orientation,
        string activationMode,
        Prop<string?> dir,
        Prop<bool> disabled)
    {
        Id = id;
        this.selected = selected;
        this.onValueChange = onValueChange;
        Orientation = orientation;
        ActivationMode = activationMode;
        this.dir = dir;
        Disabled = disabled;
    }

    /// <summary>The root element's id.</summary>
    public string Id { get; }

    /// <summary>The normalized orientation (<c>"horizontal"</c> or <c>"vertical"</c>).</summary>
    public string Orientation { get; }

    /// <summary>Whether the tabs are vertical (ArrowUp/ArrowDown and the top/height indicator variables).</summary>
    public bool Vertical => Orientation == "vertical";

    /// <summary>The normalized activation mode (<c>"automatic"</c> or <c>"manual"</c>).</summary>
    public string ActivationMode { get; }

    /// <summary>Whether arrow/Home/End focus moves also select the focused tab.</summary>
    public bool Automatic => ActivationMode != "manual";

    /// <summary>Whether the whole tabs root is disabled. Read inside reactive lambdas to follow the root's prop.</summary>
    public Prop<bool> Disabled { get; }

    /// <summary>The tab list element (recorded by <see cref="TabList"/> while it builds); indicator geometry is measured relative to it.</summary>
    public Element? ListElement { get; set; }

    /// <summary>The root's disabled state (tracked read).</summary>
    public bool RootDisabled() => Disabled.Value;

    /// <summary>The reading direction is right to left (read from <see cref="Tabs.Dir"/> when a key is pressed).</summary>
    public bool Rtl => dir.Value == "rtl";

    /// <summary>The tab button's id for <paramref name="value"/>: <see cref="Id"/> plus <c>-trigger-</c> and the value.</summary>
    /// <param name="value">The tab's value.</param>
    public string TabId(string value) => Id + "-trigger-" + value;

    /// <summary>The panel's id for <paramref name="value"/>: <see cref="Id"/> plus <c>-content-</c> and the value.</summary>
    /// <param name="value">The tab's value.</param>
    public string PanelId(string value) => Id + "-content-" + value;

    /// <summary>The selected value (tracked read). Read inside reactive lambdas.</summary>
    public string SelectedValue() => selected.Value;

    /// <summary>The registration counter (tracked read, for re-measuring and tab-stop bindings).</summary>
    public int Registrations() => registrations.Value;

    /// <summary>Whether <paramref name="value"/> is the selected tab (tracked read).</summary>
    /// <param name="value">The tab or panel value to test.</param>
    public bool IsActive(string value) => selected.Value == value;

    /// <summary>Whether the selected value matches a registered tab (tracked read).</summary>
    public bool HasSelectedTab()
    {
        _ = registrations.Value;
        var value = selected.Value;
        return value.Length > 0 && IndexOf(value) >= 0;
    }

    /// <summary>The selected tab's value when it matches a registered tab, else null (tracked read).</summary>
    public string? ActiveValue()
    {
        _ = registrations.Value;
        var value = selected.Value;
        return value.Length > 0 && IndexOf(value) >= 0 ? value : null;
    }

    /// <summary>Whether the tab at <paramref name="index"/> is disabled (own flag or root's), for the roving skip check.</summary>
    /// <param name="index">The tab index in build order.</param>
    public bool IsDisabledAt(int index) =>
        index < 0 || index >= entries.Count || entries[index].IsDisabled();

    /// <summary>Records a built tab (in build order). Called by <see cref="Tab"/> while it builds; paired with <see cref="Unregister"/> on cleanup.</summary>
    /// <param name="entry">The tab to record.</param>
    public void Register(TabsEntry entry)
    {
        entries.Add(entry);
        // An empty uncontrolled default selects the first enabled tab as it registers. Never
        // writes a caller-owned signal.
        if (!selected.IsControlled && selected.Signal.Peek().Length == 0 && !entry.IsDisabled())
        {
            selected.Signal.Value = entry.Value;
        }

        registrations.Value = registrations.Peek() + 1;
    }

    /// <summary>Removes a tab's registration (on cleanup) and bumps the registration signal.</summary>
    /// <param name="entry">The tab to remove.</param>
    public void Unregister(TabsEntry entry)
    {
        for (var i = 0; i < entries.Count; i++)
        {
            if (ReferenceEquals(entries[i], entry))
            {
                entries.RemoveAt(i);
                break;
            }
        }

        registrations.Value = registrations.Peek() + 1;
    }

    /// <summary>The build-order index of <paramref name="value"/> among the registered tabs, or -1 when not registered.</summary>
    /// <param name="value">The tab value to find.</param>
    public int IndexOf(string value)
    {
        for (var i = 0; i < entries.Count; i++)
        {
            if (entries[i].Value == value) return i;
        }

        return -1;
    }

    /// <summary>
    /// Whether <paramref name="value"/> is the tab in the tab order (tracked): the selected tab
    /// while it exists and is enabled, otherwise the first enabled tab, otherwise none. Read
    /// inside the tab's reactive <c>tabindex</c> binding.
    /// </summary>
    /// <param name="value">The tab asking.</param>
    public bool IsTabStop(string value)
    {
        _ = registrations.Value;
        var current = selected.Value;
        var index = IndexOf(current);
        if (index >= 0 && !entries[index].IsDisabled())
        {
            return current == value;
        }

        for (var i = 0; i < entries.Count; i++)
        {
            if (!entries[i].IsDisabled())
            {
                return entries[i].Value == value;
            }
        }

        return false;
    }

    /// <summary>
    /// The user-select path for the tab named <paramref name="value"/> (a click): looks up the
    /// tab, ignores it while disabled and otherwise writes the uncontrolled signal and reports
    /// through the root's callback via <see cref="Controllable{T}.Set(T, Action{T})"/> (in
    /// controlled mode it never writes the caller's signal).
    /// </summary>
    /// <param name="value">The tab's value.</param>
    public void Select(string value)
    {
        var index = IndexOf(value);
        if (index < 0 || entries[index].IsDisabled()) return;
        selected.Set(value, onValueChange);
    }

    /// <summary>
    /// The tab list's key path: Enter/Space select the focused tab; the orientation's arrows
    /// (swapped in RTL for horizontal tabs) and Home/End move the roving focus to the next
    /// enabled tab, wrapping around, and in automatic mode also select it. Tab and other keys
    /// are left alone.
    /// </summary>
    /// <param name="e">The <c>keydown</c> event on the list.</param>
    public void HandleListKeyDown(DomEvent e)
    {
        var from = EntryForTarget(e);
        if (from is null) return;
        var key = e.Key;
        if (key == "Enter" || key == " ")
        {
            if (!e.Repeat) Select(from.Value);
            return;
        }

        var to = Move(key, IndexOf(from.Value));
        if (to < 0) return;
        var target = entries[to];
        if (Automatic)
        {
            selected.Set(target.Value, onValueChange);
        }

        target.Element.Focus();
    }

    private TabsEntry? EntryForTarget(DomEvent e)
    {
        for (var i = 0; i < entries.Count; i++)
        {
            if (e.IsTarget(entries[i].Element)) return entries[i];
        }

        return null;
    }

    /// <summary>
    /// The index to move to for <paramref name="key"/> from <paramref name="from"/>: the
    /// orientation's arrows and Home/End, wrapping for the arrows, skipping disabled tabs (the
    /// same rules as <c>NwUi.Primitives.RovingFocus.Move</c>, implemented locally so this file
    /// does not depend on the primitives package).
    /// </summary>
    private int Move(string? key, int from)
    {
        if (entries.Count == 0) return -1;
        var inRange = from >= 0 && from < entries.Count;
        var next = Vertical ? "ArrowDown" : Rtl ? "ArrowLeft" : "ArrowRight";
        var previous = Vertical ? "ArrowUp" : Rtl ? "ArrowRight" : "ArrowLeft";
        if (key == next) return FindEnabled(inRange ? from + 1 : 0, 1, loop: true);
        if (key == previous) return FindEnabled(inRange ? from - 1 : entries.Count - 1, -1, loop: true);
        if (key == "Home") return FindEnabled(0, 1, loop: false);
        if (key == "End") return FindEnabled(entries.Count - 1, -1, loop: false);
        return -1;
    }

    private int FindEnabled(int start, int step, bool loop)
    {
        var index = start;
        for (var i = 0; i < entries.Count; i++, index += step)
        {
            if (index < 0 || index >= entries.Count)
            {
                if (!loop) return -1;
                index = index < 0 ? entries.Count - 1 : 0;
            }

            if (!IsDisabledAt(index)) return index;
        }

        return -1;
    }

    /// <summary>
    /// Measures the selected tab and publishes its geometry for <see cref="TabsIndicator"/>:
    /// left/top relative to the tab list (or the viewport when no list is mounted), plus
    /// width/height. Clears the published values when no registered tab is selected or the rects
    /// cannot be read. Call from <c>OnMount</c>, a resize callback or an event handler; never
    /// while building or inside a reactive lambda (the same rule as <see cref="Element.GetRect"/>).
    /// </summary>
    public void MeasureSelectedTab()
    {
        var value = selected.Signal.Peek();
        var index = value.Length > 0 ? IndexOf(value) : -1;
        var element = index >= 0 ? entries[index].Element : null;
        if (element is null)
        {
            ClearGeometry();
            return;
        }

        Rect tabRect;
        var listRect = default(Rect);
        try
        {
            tabRect = element.GetRect();
            if (ListElement is { } list) listRect = list.GetRect();
        }
        catch (NotSupportedException)
        {
            return;
        }

        geomLeft = tabRect.X - listRect.X;
        geomTop = tabRect.Y - listRect.Y;
        geomWidth = tabRect.Width;
        geomHeight = tabRect.Height;
        hasGeometry = true;
        geometryVersion.Value = geometryVersion.Peek() + 1;
    }

    private void ClearGeometry()
    {
        if (!hasGeometry) return;
        hasGeometry = false;
        geometryVersion.Value = geometryVersion.Peek() + 1;
    }

    /// <summary>
    /// The indicator's functional style (tracked): the selected tab's geometry as CSS custom
    /// properties, <c>--nwui-tabs-indicator-left</c>/<c>-width</c> for horizontal tabs or
    /// <c>--nwui-tabs-indicator-top</c>/<c>-height</c> for vertical tabs (pixels, relative to the
    /// tab list). Empty until the first measurement or when no tab is selected.
    /// </summary>
    public string IndicatorStyle()
    {
        _ = geometryVersion.Value;
        if (!hasGeometry) return "";
        return Vertical
            ? "--nwui-tabs-indicator-top:" + Px(geomTop) + ";--nwui-tabs-indicator-height:" + Px(geomHeight)
            : "--nwui-tabs-indicator-left:" + Px(geomLeft) + ";--nwui-tabs-indicator-width:" + Px(geomWidth);
    }

    private static string Px(double value) => ((int)Math.Round(value)).ToString() + "px";
}
