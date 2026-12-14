using System;
using System.Collections.Generic;
using NetWasm.UI;
using NetWasm.UI.BareComponents.Internal;
using NetWasm.UI.Dom;
using NetWasm.UI.Primitives;
using NetWasm.UI.Reactive;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents;

/// <summary>
/// One registered item of a <see cref="NavigationMenu"/>: its value (the open-state key), the id
/// its content panel carries (so the trigger can point at it with <c>aria-controls</c>), the
/// trigger element recorded while the trigger builds (for roving focus and Escape focus
/// restore), and whether a trigger exists at all (a link-only item has none and is skipped by
/// the roving keys). Internal: created by <see cref="NavigationMenuItem"/> while it builds, in
/// build order.
/// </summary>
internal sealed class NavigationMenuEntry
{
    /// <summary>Creates one registered item.</summary>
    /// <param name="value">The item's value: the open item's key in the root's state.</param>
    /// <param name="contentId">The id the item's content panel carries.</param>
    public NavigationMenuEntry(string value, string contentId)
    {
        Value = value;
        ContentId = contentId;
    }

    /// <summary>The item's value.</summary>
    public string Value { get; }

    /// <summary>The id of the item's content panel.</summary>
    public string ContentId { get; }

    /// <summary>Whether the item has a trigger (set by <see cref="NavigationMenuTrigger"/> while it builds).</summary>
    public bool HasTrigger { get; set; }

    /// <summary>The trigger's button element, recorded by the trigger while it builds; null before it does (or after it leaves).</summary>
    public Element? TriggerElement { get; set; }

    /// <summary>The content panel's element, recorded by <see cref="NavigationMenuContent"/> while it is rendered; null while closed.</summary>
    public Element? ContentElement { get; set; }

    /// <summary>Whether the trigger is currently disabled (the trigger's own flag). Read by the roving skip check.</summary>
    public Func<bool> IsDisabledTrigger { get; set; } = () => false;

    /// <summary>
    /// Builds this item's content panel (set by <see cref="NavigationMenuContent"/> while it
    /// builds): invoked where the panel renders — inline in the item, or by the shared
    /// <see cref="NavigationMenuViewport"/> while one is present — so each rendering builds a
    /// fresh panel with fresh content, exactly like an inline re-opening. Null for an item with
    /// no content part.
    /// </summary>
    public Func<Node>? PanelFactory { get; set; }
}

/// <summary>
/// What the parts inside one <see cref="NavigationMenuItem"/> share: the navigation menu's
/// shared state and that item's registration entry. Internal: a part used outside its item
/// throws when it reads this context.
/// </summary>
internal sealed class NavigationMenuItemState
{
    /// <summary>The context the <see cref="NavigationMenuItem"/> provides and its parts read.</summary>
    public static readonly Context<NavigationMenuItemState> Context = new("NetWasm.UI.BareComponents.NavigationMenuItem");

    /// <summary>Creates the per-item state.</summary>
    /// <param name="state">The navigation menu's shared state.</param>
    /// <param name="entry">The item's registration entry in the menu.</param>
    public NavigationMenuItemState(NavigationMenuState state, NavigationMenuEntry entry)
    {
        State = state;
        Entry = entry;
    }

    /// <summary>The navigation menu's shared state.</summary>
    public NavigationMenuState State { get; }

    /// <summary>The item's registration entry.</summary>
    public NavigationMenuEntry Entry { get; }
}

/// <summary>
/// What the parts of a <see cref="NavigationMenu"/> share: the open item's value (the one
/// ownable state, with the caller's change callback), the hover intent delays and timers, the
/// item registry (in build order) and the roving trigger tab stop. Hover intent: resting the
/// pointer on a trigger schedules its item to open after <see cref="OpenDelay"/>; leaving the
/// trigger or the content schedules a close after <see cref="CloseDelay"/>; entering the
/// content (or another trigger) cancels a pending close. Only one item is open at a time —
/// opening one closes the previous. Escape closes the open item and returns focus to its
/// trigger; the orientation's arrow keys (plus Home/End) move between triggers with roving
/// tabindex, switching the open item while one is open. Internal: callers talk to the parts
/// only, and a navigation-menu part used outside a <see cref="NavigationMenu"/> throws when
/// it reads this context.
/// </summary>
internal sealed class NavigationMenuState
{
    /// <summary>The context the <see cref="NavigationMenu"/> root provides and its parts read.</summary>
    public static readonly Context<NavigationMenuState> Context = new("NetWasm.UI.BareComponents.NavigationMenu");

    private readonly Signal<string?> openValue;
    private readonly Action<string?>? onValueChange;
    private readonly List<NavigationMenuEntry> entries = new();

    // Bumped when an item registers, leaves or gains a trigger, so a tab stop chosen before
    // every item was built is chosen again (the same pattern as Menubar and ToggleGroup).
    private readonly Signal<int> registrations = new(0);

    // The remembered tab stop: an index into entries, -1 for "none yet" (the first enabled
    // trigger is the tab stop then). Set when a trigger is focused, clicked or moved to.
    private readonly Signal<int> activeIndex = new(-1);

    // Bumped when a content part registers or leaves, so the viewport (which may have been
    // built before the items) re-reads which panel factory is active.
    private readonly Signal<int> contentRegistrations = new(0);

    // Whether a NavigationMenuViewport is present (a count, so cleanup of one viewport cannot
    // clear the flag while another is still mounted). While true, item contents render in the
    // viewport instead of inline; when it goes false they render inline again.
    private readonly Signal<bool> viewportPresent = new(false);
    private int viewportCount;

    // The active trigger's measured geometry, relative to the root element, plus the active
    // panel's size; geometryVersion is bumped on every measure so the style bindings re-read.
    // Kept (not cleared) while closed, so the vars keep their last values with no item open.
    private readonly Signal<int> geometryVersion = new(0);
    private bool hasGeometry;
    private double geomLeft;
    private double geomTop;
    private double geomWidth;
    private double geomHeight;
    private double geomContentWidth;
    private double geomContentHeight;

    private IDisposable? openTimer;
    private IDisposable? closeTimer;

    // The item value whose trigger or content the pointer is on, or null. The delayed close
    // re-checks this when it fires, so moving between trigger and content keeps the menu open.
    private string? hoveredValue;

    /// <summary>
    /// Creates the shared navigation-menu state.
    /// </summary>
    /// <param name="openValue">The open item value signal: the caller's, or one seeded from <see cref="NavigationMenu.DefaultValue"/>.</param>
    /// <param name="onValueChange">The caller's change callback, fired only for user changes.</param>
    /// <param name="orientation">The normalized orientation: <c>"horizontal"</c> or <c>"vertical"</c>.</param>
    /// <param name="openDelay">How long the pointer rests on a trigger before its item opens, in milliseconds.</param>
    /// <param name="closeDelay">How long after the pointer leaves the trigger and content before the menu closes, in milliseconds.</param>
    public NavigationMenuState(Signal<string?> openValue, Action<string?>? onValueChange, string orientation, int openDelay, int closeDelay)
    {
        this.openValue = openValue;
        this.onValueChange = onValueChange;
        Orientation = orientation;
        OpenDelay = openDelay;
        CloseDelay = closeDelay;
    }

    /// <summary>The normalized orientation (<c>"horizontal"</c> or <c>"vertical"</c>).</summary>
    public string Orientation { get; }

    /// <summary>How long the pointer rests on a trigger before its item opens, in milliseconds.</summary>
    public int OpenDelay { get; }

    /// <summary>How long after the pointer leaves the trigger and content before the menu closes, in milliseconds.</summary>
    public int CloseDelay { get; }

    /// <summary>Whether the item at <paramref name="index"/> is skipped by roving navigation (no trigger, or a disabled trigger).</summary>
    /// <param name="index">The item index in build order.</param>
    public bool IsDisabledAt(int index) =>
        index < 0 || index >= entries.Count || !entries[index].HasTrigger || entries[index].IsDisabledTrigger();

    /// <summary>Whether <paramref name="value"/> is the open item (tracked read, for reactive bindings).</summary>
    /// <param name="value">The item value to test.</param>
    public bool IsOpen(string value) => openValue.Value == value;

    /// <summary>Whether any item is open (tracked read, for the root's published dataset).</summary>
    public bool IsAnyOpen() => openValue.Value is not null;

    /// <summary>The open item's value (tracked read), null for none. Published as <c>data-value</c> on the viewport and indicator.</summary>
    public string? OpenValue() => openValue.Value;

    /// <summary>The root element (set by <see cref="NavigationMenu"/> once it is built), or null before. Trigger geometry is published relative to it.</summary>
    public Element? RootElement { get; set; }

    /// <summary>Whether a <see cref="NavigationMenuViewport"/> is present (tracked read).</summary>
    public bool ViewportPresent() => viewportPresent.Value;

    /// <summary>Marks a viewport present or gone (called by <see cref="NavigationMenuViewport"/> while it builds and on cleanup).</summary>
    /// <param name="present">Whether it is present.</param>
    public void SetViewportPresent(bool present)
    {
        viewportCount += present ? 1 : -1;
        if (viewportCount < 0) viewportCount = 0;
        viewportPresent.Value = viewportCount > 0;
    }

    /// <summary>Records a built content part (its panel factory is on the entry): bumps the signal the viewport's panel list reads.</summary>
    /// <param name="entry">The item whose content registered.</param>
    public void RegisterContent(NavigationMenuEntry entry)
    {
        _ = entry;
        contentRegistrations.Value = contentRegistrations.Peek() + 1;
    }

    /// <summary>Forgets a content part's panel factory (on cleanup) and bumps the registration signal.</summary>
    /// <param name="entry">The item whose content is leaving.</param>
    /// <param name="factory">The factory it registered; cleared only if it is still the entry's.</param>
    public void UnregisterContent(NavigationMenuEntry entry, Func<Node> factory)
    {
        if (ReferenceEquals(entry.PanelFactory, factory)) entry.PanelFactory = null;
        contentRegistrations.Value = contentRegistrations.Peek() + 1;
    }

    /// <summary>The content-registration counter (tracked read, for re-measuring when a panel registers).</summary>
    public int ContentRegistrations() => contentRegistrations.Value;

    /// <summary>
    /// The entries the viewport renders (tracked): the open item's entry when it has a content
    /// panel, else empty. Read inside the viewport's keyed list, keyed by item value, so a
    /// switch of the open item builds the new panel and disposes the old one.
    /// </summary>
    public IReadOnlyList<NavigationMenuEntry> ActivePanels()
    {
        var value = openValue.Value;
        _ = contentRegistrations.Value;
        _ = registrations.Value;
        if (value is null) return Array.Empty<NavigationMenuEntry>();
        var entry = EntryForValue(value);
        return entry is null || entry.PanelFactory is null
            ? Array.Empty<NavigationMenuEntry>()
            : new[] { entry };
    }

    /// <summary>
    /// Measures the open item's trigger (and panel, when built) and publishes the geometry the
    /// viewport and indicator styles read: the trigger's left/top/width/height relative to the
    /// root element, clamped to the viewport (<see cref="Viewport"/>), plus the panel's
    /// width/height. A no-op while nothing is open or the rects cannot be read. Call from an
    /// event handler, a timer, <c>OnMount</c> or a resize callback — never while building or
    /// inside a reactive lambda (the same rule as <see cref="Element.GetRect"/>).
    /// </summary>
    public void MeasureActiveTrigger()
    {
        var open = openValue.Peek();
        if (open is null) return;
        var entry = EntryForValue(open);
        var trigger = entry?.TriggerElement;
        if (trigger is null) return;

        Rect t;
        Rect v;
        var root = default(Rect);
        var content = default(Rect);
        var hasContent = false;
        try
        {
            t = trigger.GetRect();
            v = Viewport();
            if (RootElement is { } rootElement) root = rootElement.GetRect();
            if (entry!.ContentElement is { } panel)
            {
                content = panel.GetRect();
                hasContent = true;
            }
        }
        catch (NotSupportedException)
        {
            return;
        }

        var left = t.X;
        var top = t.Y;
        var width = t.Width;
        var height = t.Height;
        if (v.Width > 0)
        {
            if (width > v.Width) width = v.Width;
            if (left < 0) left = 0;
            if (left + width > v.Width) left = Math.Max(0, v.Width - width);
        }

        if (v.Height > 0)
        {
            if (height > v.Height) height = v.Height;
            if (top < 0) top = 0;
            if (top + height > v.Height) top = Math.Max(0, v.Height - height);
        }

        geomLeft = left - root.X;
        geomTop = top - root.Y;
        geomWidth = width;
        geomHeight = height;
        geomContentWidth = hasContent ? content.Width : 0;
        geomContentHeight = hasContent ? content.Height : 0;
        hasGeometry = true;
        geometryVersion.Value = geometryVersion.Peek() + 1;
    }

    /// <summary>
    /// The viewport's functional style (tracked): the active trigger's geometry and the panel
    /// size as CSS custom properties — <c>--nwui-navigation-menu-viewport-left/-top/-width/-height</c>
    /// for the trigger (relative to the root, clamped to the viewport) and
    /// <c>…-content-width/-content-height</c> for the panel. Positioning from these values is
    /// functional (it tracks the active trigger), not visual styling; the consumer's CSS places
    /// the viewport with them. Empty until the first measure.
    /// </summary>
    public string ViewportStyleText()
    {
        _ = geometryVersion.Value;
        if (!hasGeometry) return "";
        return "--nwui-navigation-menu-viewport-left:" + Px(geomLeft)
            + ";--nwui-navigation-menu-viewport-top:" + Px(geomTop)
            + ";--nwui-navigation-menu-viewport-width:" + Px(geomWidth)
            + ";--nwui-navigation-menu-viewport-height:" + Px(geomHeight)
            + ";--nwui-navigation-menu-viewport-content-width:" + Px(geomContentWidth)
            + ";--nwui-navigation-menu-viewport-content-height:" + Px(geomContentHeight);
    }

    /// <summary>
    /// The indicator's functional style (tracked): the same trigger geometry as CSS custom
    /// properties — under the <c>--nwui-navigation-menu-indicator-*</c> prefix and, as aliases so
    /// one consumer rule can drive both parts, the <c>--nwui-navigation-menu-viewport-*</c> names
    /// (<c>-left/-top/-width/-height</c>). Empty until the first measure.
    /// </summary>
    public string IndicatorStyleText()
    {
        _ = geometryVersion.Value;
        if (!hasGeometry) return "";
        var left = Px(geomLeft);
        var top = Px(geomTop);
        var width = Px(geomWidth);
        var height = Px(geomHeight);
        return "--nwui-navigation-menu-indicator-left:" + left
            + ";--nwui-navigation-menu-indicator-top:" + top
            + ";--nwui-navigation-menu-indicator-width:" + width
            + ";--nwui-navigation-menu-indicator-height:" + height
            + ";--nwui-navigation-menu-viewport-left:" + left
            + ";--nwui-navigation-menu-viewport-top:" + top
            + ";--nwui-navigation-menu-viewport-width:" + width
            + ";--nwui-navigation-menu-viewport-height:" + height;
    }

    private static string Px(double value) => ((int)Math.Round(value)).ToString() + "px";

    /// <summary>Records a built item (in build order). Called by <see cref="NavigationMenuItem"/> while it builds; paired with <see cref="Unregister"/> on cleanup.</summary>
    /// <param name="entry">The item to record.</param>
    public void Register(NavigationMenuEntry entry)
    {
        entries.Add(entry);
        registrations.Value = registrations.Peek() + 1;
    }

    /// <summary>
    /// Removes an item's registration (on cleanup) and forgets it as the tab stop. If it was the
    /// open item, the open value is cleared directly (a teardown, not a user change, so no
    /// callback fires).
    /// </summary>
    /// <param name="entry">The item to remove.</param>
    public void Unregister(NavigationMenuEntry entry)
    {
        var index = IndexOf(entry);
        if (index < 0) return;
        entries.RemoveAt(index);
        var active = activeIndex.Peek();
        if (active == index) activeIndex.Value = -1;
        else if (active > index) activeIndex.Value = active - 1;
        if (openValue.Peek() == entry.Value) openValue.Value = null;
        registrations.Value = registrations.Peek() + 1;
    }

    /// <summary>Re-reads the tab stop (called by a trigger once it exists, so the first trigger can become the stop).</summary>
    public void BumpRegistrations() => registrations.Value = registrations.Peek() + 1;

    /// <summary>The build-order index of <paramref name="entry"/>, or -1 when it is not registered.</summary>
    /// <param name="entry">The menu entry.</param>
    public int IndexOf(NavigationMenuEntry entry)
    {
        for (var i = 0; i < entries.Count; i++)
        {
            if (ReferenceEquals(entries[i], entry)) return i;
        }

        return -1;
    }

    /// <summary>
    /// Whether <paramref name="entry"/>'s trigger is the one tab stop (tracked): the remembered
    /// trigger while it is enabled, otherwise the first enabled trigger, otherwise none. Read
    /// inside the trigger's reactive <c>tabindex</c> binding.
    /// </summary>
    /// <param name="entry">The item asking.</param>
    public bool IsTabStop(NavigationMenuEntry entry)
    {
        _ = registrations.Value;
        var active = activeIndex.Value;
        if (active >= 0 && active < entries.Count && !IsDisabledAt(active))
        {
            return ReferenceEquals(entries[active], entry);
        }

        for (var i = 0; i < entries.Count; i++)
        {
            if (!IsDisabledAt(i))
            {
                return ReferenceEquals(entries[i], entry);
            }
        }

        return false;
    }

    /// <summary>Remembers <paramref name="entry"/>'s trigger as the tab stop (it was focused or clicked).</summary>
    /// <param name="entry">The item whose trigger was focused or clicked.</param>
    public void NoteFocused(NavigationMenuEntry entry)
    {
        var index = IndexOf(entry);
        if (index >= 0) activeIndex.Value = index;
    }

    /// <summary>
    /// A user change of the open item: cancels pending hover timers, writes the signal (so
    /// <c>@bind-Value</c> tracks both directions) and reports through the callback, if it is a
    /// change. Null closes every item.
    /// </summary>
    /// <param name="value">The new open item value, or null for none.</param>
    public void SetOpen(string? value)
    {
        if (openValue.Peek() == value)
        {
            return;
        }

        CancelTimers();
        openValue.Value = value;
        onValueChange?.Invoke(value);
        // No measure here: the root's effect schedules one on mount after the new panel is
        // built (measuring inside this write's flush — e.g. the ArrowDown open key, which
        // focuses the panel on the next tick — flushes reentrantly and can corrupt the batch).
    }

    /// <summary>The pointer entered <paramref name="entry"/>'s trigger: cancel a pending close and schedule the delayed open (touch is filtered by the caller).</summary>
    /// <param name="entry">The item entered.</param>
    public void TriggerPointerEnter(NavigationMenuEntry entry)
    {
        hoveredValue = entry.Value;
        CancelCloseTimer();
        if (entry.IsDisabledTrigger() || IsOpen(entry.Value))
        {
            return;
        }

        ScheduleOpen(entry);
    }

    /// <summary>The pointer left <paramref name="entry"/>'s trigger: cancel its pending open and schedule the delayed close.</summary>
    /// <param name="entry">The item left.</param>
    public void TriggerPointerLeave(NavigationMenuEntry entry)
    {
        if (hoveredValue == entry.Value) hoveredValue = null;
        CancelOpenTimer();
        ScheduleClose();
    }

    /// <summary>The pointer entered <paramref name="entry"/>'s content: cancel any pending open or close, so the panel stays open under the pointer.</summary>
    /// <param name="entry">The item whose content was entered.</param>
    public void ContentPointerEnter(NavigationMenuEntry entry)
    {
        hoveredValue = entry.Value;
        CancelTimers();
    }

    /// <summary>The pointer left <paramref name="entry"/>'s content: schedule the delayed close.</summary>
    /// <param name="entry">The item whose content was left.</param>
    public void ContentPointerLeave(NavigationMenuEntry entry)
    {
        if (hoveredValue == entry.Value) hoveredValue = null;
        ScheduleClose();
    }

    /// <summary>
    /// The trigger was clicked: toggle its item at once (opening it closes any other item),
    /// superseding pending hover timers, and remember it as the tab stop.
    /// </summary>
    /// <param name="entry">The item clicked.</param>
    public void Toggle(NavigationMenuEntry entry)
    {
        if (entry.IsDisabledTrigger()) return;
        NoteFocused(entry);
        SetOpen(IsOpen(entry.Value) ? null : entry.Value);
    }

    /// <summary>Opens <paramref name="entry"/>'s item at once (the open key on a trigger), closing any other item.</summary>
    /// <param name="entry">The item to open.</param>
    public void OpenNow(NavigationMenuEntry entry)
    {
        if (entry.IsDisabledTrigger()) return;
        NoteFocused(entry);
        SetOpen(entry.Value);
    }

    /// <summary>
    /// Escape inside <paramref name="entry"/> (its trigger, content or a link in it): closes
    /// whichever item is open (normally this one) and returns focus to that item's trigger.
    /// A second Escape arriving by bubbling (through the trigger handler and the item handler)
    /// is a no-op because nothing is open any more.
    /// </summary>
    /// <param name="entry">The item the Escape was pressed in.</param>
    public void Escape(NavigationMenuEntry entry)
    {
        var open = openValue.Peek();
        if (open is null) return;
        var target = entry.Value == open ? entry : EntryForValue(open) ?? entry;
        SetOpen(null);
        target.TriggerElement?.Focus();
        NoteFocused(target);
    }

    /// <summary>Closes the menu after a pointer press outside the navigation menu (a user change: reported).</summary>
    public void CloseFromOutside()
    {
        CancelTimers();
        if (openValue.Peek() is not null)
        {
            openValue.Value = null;
            onValueChange?.Invoke(null);
        }
    }

    /// <summary>
    /// The trigger key path: Escape closes (see <see cref="Escape"/>); the orientation's open key
    /// (ArrowDown horizontal, ArrowRight vertical) opens the item and moves focus to its first
    /// focusable content link on the next tick (the panel has just been built); the other keys
    /// are roving navigation (<see cref="MoveTriggerFocus"/>).
    /// </summary>
    /// <param name="key">The <c>keydown</c> key.</param>
    /// <param name="from">The item whose trigger the key was pressed on.</param>
    public void TriggerKeyDown(string? key, NavigationMenuEntry from)
    {
        if (key == "Escape")
        {
            Escape(from);
            return;
        }

        var openKey = Orientation == "vertical" ? "ArrowRight" : "ArrowDown";
        if (key == openKey)
        {
            OpenNow(from);
            // The panel is built when the open write flushes, after this handler: read the
            // entry's element on the next tick, when it exists.
            _ = After(0, () => from.ContentElement?.FocusFirst());

            return;
        }

        MoveTriggerFocus(key, from);
    }

    /// <summary>
    /// The content key path: Escape closes (see <see cref="Escape"/>); the orientation's arrow
    /// keys (plus Home/End) move between triggers exactly as from a trigger, switching the open
    /// item while one is open.
    /// </summary>
    /// <param name="key">The <c>keydown</c> key.</param>
    /// <param name="from">The item whose content the key was pressed in.</param>
    public void ContentKeyDown(string? key, NavigationMenuEntry from)
    {
        if (key == "Escape")
        {
            Escape(from);
            return;
        }

        MoveTriggerFocus(key, from);
    }

    /// <summary>
    /// Moves focus (and the tab stop) from <paramref name="from"/>'s trigger for
    /// <paramref name="key"/> — the orientation's arrows and Home/End — wrapping and skipping
    /// link-only items and disabled triggers. While an item is open the move also opens the
    /// target item (closing the previous one); with none open it only moves focus.
    /// </summary>
    /// <param name="key">The <c>keydown</c> key.</param>
    /// <param name="from">The item whose trigger (or content) the key was pressed in.</param>
    public void MoveTriggerFocus(string? key, NavigationMenuEntry from)
    {
        var vertical = Orientation == "vertical";
        var to = RovingFocus.Move(key, IndexOf(from), entries.Count, vertical, false, IsDisabledAt, true);
        if (to < 0)
        {
            return;
        }

        activeIndex.Value = to;
        var target = entries[to];
        target.TriggerElement?.Focus();
        if (openValue.Peek() is not null)
        {
            SetOpen(target.Value);
        }
    }

    /// <summary>Cancels both pending timers (on teardown).</summary>
    public void CancelTimers()
    {
        CancelOpenTimer();
        CancelCloseTimer();
    }

    private NavigationMenuEntry? EntryForValue(string value)
    {
        for (var i = 0; i < entries.Count; i++)
        {
            if (entries[i].Value == value) return entries[i];
        }

        return null;
    }

    private void ScheduleOpen(NavigationMenuEntry entry)
    {
        CancelOpenTimer();
        if (OpenDelay <= 0)
        {
            SetOpen(entry.Value);
            return;
        }

        var value = entry.Value;
        openTimer = After(OpenDelay, () =>
        {
            openTimer = null;
            if (hoveredValue == value) SetOpen(value);
        });
    }

    private void ScheduleClose()
    {
        CancelCloseTimer();
        if (openValue.Peek() is null)
        {
            return;
        }

        if (CloseDelay <= 0)
        {
            if (hoveredValue is null) SetOpen(null);
            return;
        }

        closeTimer = After(CloseDelay, () =>
        {
            closeTimer = null;
            if (hoveredValue is null) SetOpen(null);
        });
    }

    private void CancelOpenTimer()
    {
        openTimer?.Dispose();
        openTimer = null;
    }

    private void CancelCloseTimer()
    {
        closeTimer?.Dispose();
        closeTimer = null;
    }
}

/// <summary>
/// The root of a navigation menu (modeled on Kobalte's <c>NavigationMenu.Root</c>, which is a
/// menubar under a <c>&lt;nav&gt;</c>): a <c>&lt;nav aria-label="Main"&gt;</c> providing the state
/// its parts share — the open item's value, the hover intent delays and timers, the item
/// registry and the roving trigger tab stop — and rendering a <see cref="NavigationMenuList"/>
/// of <see cref="NavigationMenuItem"/>s around it. One item is open at a time: resting the
/// pointer on a trigger opens its item after <see cref="OpenDelay"/>, leaving the trigger and
/// content closes the menu after <see cref="CloseDelay"/> (moving into the content cancels the
/// pending close), clicking a trigger toggles its item at once, and a press outside the
/// navigation menu closes it. Escape closes the open item and returns focus to its trigger;
/// the orientation's arrow keys (plus Home/End) move focus between triggers with roving
/// tabindex — wrapping, skipping disabled triggers and link-only items — switching the open
/// item while one is open, including from inside the open content. The orientation's open key
/// (ArrowDown, or ArrowRight when vertical) opens the focused trigger's item and focuses its
/// first link.
/// </summary>
/// <remarks>
/// <para>
/// State is published as <c>data-orientation</c> on the root (a <c>&lt;nav&gt;</c>, whose
/// <c>navigation</c> role does not support <c>aria-orientation</c>) and as
/// <c>aria-orientation</c>/<c>data-orientation</c> on the <see cref="NavigationMenuList"/>, plus
/// Kobalte's <c>data-expanded</c>/<c>data-closed</c> pair for whether an item is open; each
/// item, trigger and content publishes <c>data-state="open"|"closed"</c> (tracked).
/// </para>
/// <para>
/// Ownable state follows the library convention: <see cref="Value"/> is the open item's value
/// (null for none), <see cref="DefaultValue"/> seeds it when <see cref="Value"/> is not set, and
/// <see cref="OnValueChange"/> reports only changes the user made (hover intent, click, Escape,
/// roving, an outside press), never one the caller made by writing the signal. On a user change
/// the signal is written too, so <c>@bind-Value</c> tracks both directions.
/// </para>
/// <para>
/// Deviations from Kobalte: the content panel is a plain <c>&lt;div&gt;</c> rendered only while
/// its item is open (at once removed on close, so its <c>data-state</c> reads <c>"open"</c>
/// whenever it is present; the closed state is published on the item and trigger instead) —
/// the <c>NwUi.Primitives.Popover</c> primitive does not fit, because it keeps closed content
/// mounted in the top layer anchored to a single trigger and toggles/Escape-dismisses through
/// its own stack, which fights the one-open-value hover model with several triggers; placement
/// is therefore the consumer's CSS. Two placements share the one panel: with a
/// <see cref="NavigationMenuViewport"/> in the menu, the open item's panel renders in the
/// shared viewport at the root (positioned under the active trigger from the CSS custom
/// properties the viewport publishes — see <see cref="NavigationMenuViewport"/>); without one,
/// it renders inline inside its item (e.g. an absolutely positioned
/// <c>&lt;li class="relative"&gt;</c>). <see cref="NavigationMenuIndicator"/> works in both
/// modes. There is no animated viewport resizing/moving between panels and no exit animation
/// (the variables for the panel's size are published for a consumer to animate from, but the
/// panel itself leaves at once on switch/close, as Kobalte's does not). Kobalte's <c>Menu</c>,
/// <c>Portal</c>, submenu and checkbox/radio/group item parts
/// are not provided — an item's content holds <see cref="NavigationMenuLink"/>s and plain
/// markup. There is no <c>autoFocusMenu</c>, <c>forceMount</c>, <c>delayDuration</c> naming
/// (here: <see cref="OpenDelay"/>/<see cref="CloseDelay"/>, in milliseconds, read when the root
/// builds), <c>skipDelayDuration</c> warm-up window (hovering another trigger while open still
/// waits <see cref="OpenDelay"/> before switching), <c>loop</c> prop (arrows always wrap),
/// panel <c>data-motion</c>, or <c>as</c> polymorphism (library-wide v1 decision). A part used
/// outside a <see cref="NavigationMenu"/> throws (<c>No value provided for context
/// 'NetWasm.UI.BareComponents.NavigationMenu'</c>), and a trigger/content/link outside its
/// <see cref="NavigationMenuItem"/> throws the item context error.
/// </para>
/// </remarks>
public sealed class NavigationMenu : Component
{
    /// <summary>The open item's value, owned by the caller (null for none). Leave it null (the default) to let the navigation menu keep its own.</summary>
    public Signal<string?>? Value { get; set; }

    /// <summary>The initially open item's value when <see cref="Value"/> is not set. Null (the default) opens nothing.</summary>
    public string? DefaultValue { get; set; }

    /// <summary>Called with the new open item value when the user opens or closes an item (null when the menu closes) — never when the caller writes <see cref="Value"/>.</summary>
    public Action<string?>? OnValueChange { get; set; }

    /// <summary>The axis the triggers align with: <c>"horizontal"</c> (the default) or <c>"vertical"</c>, published as <c>data-orientation</c> on the root and <c>aria-orientation</c> on the list, and selecting the roving arrow keys. Any other value counts as horizontal.</summary>
    public string Orientation { get; set; } = "horizontal";

    /// <summary>How long the pointer rests on a trigger before its item opens, in milliseconds. 200 by default.</summary>
    public int OpenDelay { get; set; } = 200;

    /// <summary>How long after the pointer leaves the trigger and content before the menu closes, in milliseconds. 300 by default.</summary>
    public int CloseDelay { get; set; } = 300;

    /// <summary>The navigation menu's parts: a <see cref="NavigationMenuList"/> of items.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var orientation = Orientation == "vertical" ? "vertical" : "horizontal";
        var state = new NavigationMenuState(Value ?? new Signal<string?>(DefaultValue), OnValueChange, orientation, OpenDelay, CloseDelay);
        Provide(NavigationMenuState.Context, state);
        OnCleanup(state.CancelTimers);

        // Every open change (user or caller) and a content registering while an item is open
        // re-measures once the DOM is applied (the AnchoredPanel pattern: OnMount inside the
        // effect), so the viewport and indicator CSS variables follow without measuring
        // reentrantly inside the write's own flush.
        _ = new Effect(() =>
        {
            var open = state.OpenValue();
            _ = state.ContentRegistrations();
            if (open is not null)
            {
                OnMount(() => state.MeasureActiveTrigger());
            }
        });
        _ = OnWindow("resize", _ => state.MeasureActiveTrigger(), ListenerFlags.Passive);

        Element root = null!;
        root = Nav(
            Attr("aria-label", I18n.Translate(I18nKeys.NavigationMenuLabel, "Main")),
            Part.Slot("navigation-menu"),
            Attr("data-orientation", orientation),
            DataState.Expanded(() => state.IsAnyOpen()),
            Splat(Attributes),
            ChildContent is null ? Spread() : ChildContent);
        state.RootElement = root;
        _ = OnDocument("pointerdown", e =>
        {
            if (!e.Inside) state.CloseFromOutside();
        }, ListenerFlags.None, root);
        return root;
    }
}

/// <summary>
/// The ordered list of a navigation menu's items: a <c>&lt;ul&gt;</c> publishing the menu's
/// <c>aria-orientation</c> (the <c>&lt;nav&gt;</c> root's <c>navigation</c> role does not
/// support that property, so it lives here on the list container instead; the root keeps
/// <c>data-orientation</c>). Must be used inside a
/// <see cref="NavigationMenu"/> (using it outside throws the context error).
/// </summary>
public sealed class NavigationMenuList : Component
{
    /// <summary>The menu's items.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var state = Use(NavigationMenuState.Context);
        return Ul(
            Part.Slot("navigation-menu-list"),
            Attr("aria-orientation", state.Orientation),
            Attr("data-orientation", state.Orientation),
            Splat(Attributes),
            ChildContent is null ? Spread() : ChildContent);
    }
}

/// <summary>
/// One item of a <see cref="NavigationMenu"/>: an <c>&lt;li&gt;</c> identified by
/// <see cref="Value"/>, providing the per-item state its <see cref="NavigationMenuTrigger"/>,
/// <see cref="NavigationMenuContent"/> and <see cref="NavigationMenuLink"/> parts read.
/// Publishing <c>data-slot-value</c>, <c>data-state</c> and Kobalte's
/// <c>data-expanded</c>/<c>data-closed</c> pair. An item with a trigger holds a trigger and a
/// content panel; an item without one holds a single link. Escape pressed anywhere in the item
/// (trigger, panel or a link in it) closes the menu and returns focus to the trigger. Must be
/// used inside a <see cref="NavigationMenu"/> (using it outside throws the context error).
/// </summary>
/// <remarks>
/// Deviation from Kobalte: Kobalte has no standalone item part carrying a value like this —
/// its <c>Menu</c> carries the value and its <c>Item</c> is a link inside the content. Here the
/// <c>&lt;li&gt;</c> is the unit the root's open value names (one open item at a time), and the
/// links inside its content are <see cref="NavigationMenuLink"/>s. An empty <see cref="Value"/>
/// is replaced with a generated id (the caller cannot then control the item through the root's
/// value, so set it for trigger items).
/// </remarks>
public sealed class NavigationMenuItem : Component
{
    /// <summary>The item's value: the key the root's open value names while this item is open.</summary>
    public string Value { get; set; } = "";

    /// <summary>The item's parts: a <see cref="NavigationMenuTrigger"/> and a <see cref="NavigationMenuContent"/>, or a single <see cref="NavigationMenuLink"/>.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var state = Use(NavigationMenuState.Context);
        var value = string.IsNullOrEmpty(Value) ? UseId("navigation-menu-item") : Value;
        var entry = new NavigationMenuEntry(value, UseId("navigation-menu-content"));
        state.Register(entry);
        OnCleanup(() => state.Unregister(entry));
        Provide(NavigationMenuItemState.Context, new NavigationMenuItemState(state, entry));
        return Li(
            Part.Slot("navigation-menu-item", value),
            DataState.State(() => state.IsOpen(value)),
            DataState.Expanded(() => state.IsOpen(value)),
            OnKeyDown(e =>
            {
                if (e.Key == "Escape") state.Escape(entry);
            }),
            Splat(Attributes),
            ChildContent is null ? Spread() : ChildContent);
    }
}

/// <summary>
/// The button that opens and closes its item's <see cref="NavigationMenuContent"/>: a native
/// <c>&lt;button type="button"&gt;</c> with <c>aria-expanded</c> and <c>aria-controls</c> pointing
/// at the panel, roving <c>tabindex</c> (one trigger at a time is the tab stop), hover intent
/// (resting the pointer opens after the root's <c>OpenDelay</c>; touch pointers are ignored),
/// click toggling, the orientation's arrows/Home/End moving between triggers (switching the
/// open item while one is open), and the open key opening the panel with focus on its first
/// link. Publishing <c>data-state</c>, the expanded pair and <c>data-disabled</c>. Must be used
/// inside a <see cref="NavigationMenuItem"/> (using it outside throws the context error).
/// </summary>
public sealed class NavigationMenuTrigger : Component
{
    /// <summary>Whether this trigger is disabled: the native <c>disabled</c> attribute and <c>data-disabled</c> are published, it cannot be focused, opened or hover-opened, and the arrow keys skip it.</summary>
    public Prop<bool> Disabled { get; set; } = false;

    /// <summary>The trigger's content (its label).</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var item = Use(NavigationMenuItemState.Context);
        var state = item.State;
        var entry = item.Entry;
        var disabled = Disabled;
        entry.HasTrigger = true;
        entry.IsDisabledTrigger = () => disabled.Value;
        state.BumpRegistrations();
        Element button = null!;
        button = Html.Button(
            Attr("type", "button"),
            Part.Slot("navigation-menu-trigger", entry.Value),
            Attr("aria-expanded", () => state.IsOpen(entry.Value) ? "true" : "false"),
            Attr("aria-controls", entry.ContentId),
            Attr("tabindex", () => state.IsTabStop(entry) ? "0" : "-1"),
            Attr("disabled", () => disabled.Value ? "" : null),
            DataState.Disabled(() => disabled.Value),
            DataState.State(() => state.IsOpen(entry.Value)),
            DataState.Expanded(() => state.IsOpen(entry.Value)),
            On("pointerenter", e =>
            {
                if (e.PointerType == "touch") return;
                state.TriggerPointerEnter(entry);
            }),
            On("pointerleave", e =>
            {
                if (e.PointerType == "touch") return;
                state.TriggerPointerLeave(entry);
            }),
            On("focusin", () => state.NoteFocused(entry)),
            OnClick(() => state.Toggle(entry)),
            OnKeyDown(e => state.TriggerKeyDown(e.Key, entry)),
            Splat(Attributes),
            ChildContent is null ? Spread() : ChildContent);
        entry.TriggerElement = button;
        OnCleanup(() =>
        {
            if (ReferenceEquals(entry.TriggerElement, button)) entry.TriggerElement = null;
        });
        // A size change of any trigger re-measures the active one (a no-op while closed or
        // while another item is open), so the viewport and indicator variables stay current.
        _ = OnResize(button, _ => state.MeasureActiveTrigger());
        return button;
    }
}

/// <summary>
/// The open item's panel: a plain <c>&lt;div&gt;</c> rendered only while its item is open
/// (removed at once on close), carrying the <c>id</c> its trigger's <c>aria-controls</c> points
/// at and publishing <c>data-state</c> plus the expanded pair. Moving the pointer into it
/// cancels a pending close; leaving it schedules the close after the root's
/// <see cref="NavigationMenu.CloseDelay"/>. Escape inside it closes the menu and returns focus
/// to the trigger, and the orientation's arrow keys move between triggers from here too.
/// Must be used inside a <see cref="NavigationMenuItem"/> (using it outside throws the context
/// error).
/// </summary>
/// <remarks>
/// <para>
/// Where the panel renders is decided by presence, not by this part: while a
/// <see cref="NavigationMenuViewport"/> is present in the same <see cref="NavigationMenu"/>,
/// the panel renders there (the viewport renders the open item's panel in place of the
/// per-item one — see <see cref="NavigationMenuViewport"/>), and consumer CSS places the
/// viewport, not the panel. With no viewport in the menu the panel renders inline inside its
/// item, as before, and consumer CSS positions it there (e.g. an absolutely positioned panel
/// in a <c>relative</c> item). The rule is presence-based and tracked: adding or removing a
/// viewport while an item is open moves the panel.
/// </para>
/// <para>
/// Implementation: while building, this part registers a panel factory on its entry; whichever
/// branch renders it (the inline one below, or the viewport's keyed list) invokes the factory,
/// so each rendering builds a fresh panel with fresh content (a re-opened item's links are
/// rebuilt, in both modes). A component builds exactly one root node, so the inline branch sits
/// inside a bare <c>&lt;span&gt;</c> wrapper (no attributes of its own) that is always present;
/// the panel — the part consumers style — appears and leaves with the open state.
/// </para>
/// </remarks>
public sealed class NavigationMenuContent : Component
{
    /// <summary>The panel's content: typically <see cref="NavigationMenuLink"/>s and plain markup.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var item = Use(NavigationMenuItemState.Context);
        var state = item.State;
        var entry = item.Entry;
        var content = ChildContent;
        var attributes = Attributes;

        Node BuildPanel()
        {
            // The panel builds under this item's context wherever it renders: inline that is the
            // item's own provision, but in the viewport (outside the item) the factory provides
            // it on the rendering branch's scope, so parts inside the panel (links) still find
            // their item. The branch disposes the provision with the panel.
            Provide(NavigationMenuItemState.Context, item);
            Element panel = null!;
            panel = Div(
                Part.Slot("navigation-menu-content"),
                Id(entry.ContentId),
                DataState.State(() => state.IsOpen(entry.Value)),
                DataState.Expanded(() => state.IsOpen(entry.Value)),
                On("pointerenter", e =>
                {
                    if (e.PointerType == "touch") return;
                    state.ContentPointerEnter(entry);
                }),
                On("pointerleave", e =>
                {
                    if (e.PointerType == "touch") return;
                    state.ContentPointerLeave(entry);
                }),
                OnKeyDown(e => state.ContentKeyDown(e.Key, entry)),
                Splat(attributes),
                content is null ? Spread() : content);
            entry.ContentElement = panel;
            OnCleanup(() =>
            {
                if (ReferenceEquals(entry.ContentElement, panel)) entry.ContentElement = null;
            });
            // A size change of the panel (its content growing or shrinking) re-measures, so the
            // viewport's content-size variables stay current (the trigger has its own observer).
            _ = OnResize(panel, _ => state.MeasureActiveTrigger());
            return panel;
        }

        entry.PanelFactory = BuildPanel;
        state.RegisterContent(entry);
        OnCleanup(() => state.UnregisterContent(entry, BuildPanel));

        return Span(
            When(
                () => state.IsOpen(entry.Value) && !state.ViewportPresent(),
                () => BuildPanel()));
    }
}

/// <summary>
/// The shared panel of a <see cref="NavigationMenu"/> (modeled on Kobalte's
/// <c>NavigationMenu.Viewport</c>): a <c>&lt;div role="presentation"&gt;</c> at the root that
/// renders the currently open item's <see cref="NavigationMenuContent"/> panel instead of each
/// content rendering inline. While a viewport is present, every content in the menu renders
/// here (each content registers its panel with the root state while it builds; the viewport
/// renders only the active item's, keyed by value, so switching the open item builds the new
/// panel and disposes the old). While closed the viewport renders no panel and is
/// <c>hidden</c>. Publishing <c>data-state="open"|"closed"</c>, the expanded pair,
/// <c>data-value</c> (the open item's value; absent while closed) and <c>data-orientation</c>.
/// Must be used inside a <see cref="NavigationMenu"/> (using it outside throws the context
/// error). Place it after the <see cref="NavigationMenuList"/> (the usual Kobalte order); it
/// also works before it — registration is tracked either way.
/// </summary>
/// <remarks>
/// <para>
/// Positioning is functional, not visual styling, and is the consumer CSS's job from the values
/// this part publishes: the active trigger's geometry is measured with
/// <see cref="Element.GetRect"/> (clamped against <see cref="Viewport"/> so it stays on screen)
/// whenever the open value changes, a trigger or the panel resizes, or the window resizes, and
/// published on the viewport's <c>style</c> as the CSS custom properties
/// <c>--nwui-navigation-menu-viewport-left/-top/-width/-height</c> (the trigger's offset from
/// the root element and its size) and <c>…-content-width/-content-height</c> (the active
/// panel's size, the values Kobalte publishes for animating the viewport between panels). A
/// consumer places the viewport under its trigger with those vars, e.g.
/// <c>left:var(--nwui-navigation-menu-viewport-left); top:calc(var(--nwui-navigation-menu-viewport-top) + var(--nwui-navigation-menu-viewport-height) + 8px)</c>
/// on an absolutely positioned viewport inside a <c>relative</c> root. The caller's
/// <c>style</c> joins after those properties.
/// </para>
/// <para>
/// Deviations from Kobalte: its viewport is a Popper-positioned dismissable layer that stays
/// mounted through its exit animation and publishes the active menu's size for a resizing
/// animation; here placement is consumer CSS from the published variables (no Popper, no
/// top-layer rendering — the viewport renders in place inside the root, so the root's
/// outside-press dismissal covers it), and a closed viewport hides at once with no exit
/// animation (the open panel likewise leaves at once, as inline content always has). There is
/// no <c>forceMount</c> or outside-interaction callback prop: the one-open-value state machine
/// and Escape handling (on the panel itself) are unchanged. With no viewport in the menu,
/// contents render inline — see <see cref="NavigationMenuContent"/>.
/// </para>
/// </remarks>
public sealed class NavigationMenuViewport : Component
{
    // No ChildContent slot on purpose: the viewport renders the open item's NavigationMenuContent
    // panel from the root state (Kobalte's contents portal into it the same way).

    protected override Node Build()
    {
        var state = Use(NavigationMenuState.Context);
        state.SetViewportPresent(true);
        OnCleanup(() => state.SetViewportPresent(false));

        var splatItems = new Content[Attributes.Length + 1];
        splatItems[0] = Attr("style", () => state.ViewportStyleText());
        Array.Copy(Attributes, 0, splatItems, 1, Attributes.Length);

        return Div(
            Part.Slot("navigation-menu-viewport"),
            Attr("role", "presentation"),
            Attr("data-orientation", state.Orientation),
            DataState.State(() => state.IsAnyOpen()),
            DataState.Expanded(() => state.IsAnyOpen()),
            Attr("data-value", () => state.OpenValue()),
            Attr("hidden", () => state.IsAnyOpen() ? null : ""),
            Splat(splatItems),
            Each(
                () => state.ActivePanels(),
                entry => entry.Value,
                entry => entry.PanelFactory!()));
    }
}

/// <summary>
/// The marker under the active trigger (modeled on the indicator of other navigation-menu
/// toolkits; Kobalte's counterpart is its <c>Arrow</c>, which renders inside the viewport): a
/// decorative <c>&lt;div aria-hidden="true"&gt;</c> at the root, <c>hidden</c> while closed and
/// publishing <c>data-state="open"|"closed"</c>, the expanded pair and <c>data-value</c> (the
/// open item's value; absent while closed). Its <c>style</c> carries the same measured trigger
/// geometry as the <see cref="NavigationMenuViewport"/> — as
/// <c>--nwui-navigation-menu-indicator-left/-top/-width/-height</c> and, as aliases with the
/// same values, the <c>--nwui-navigation-menu-viewport-*</c> names — so consumer CSS can draw
/// the arrow or underline under the active trigger (e.g. <c>left:var(--nwui-navigation-menu-indicator-left); width:var(--nwui-navigation-menu-indicator-width)</c>).
/// That positioning is functional (it tracks the active trigger), not visual styling; the
/// caller supplies the marker's look through its attributes and content. Must be used inside a
/// <see cref="NavigationMenu"/> (using it outside throws the context error).
/// </summary>
/// <remarks>
/// Deviation from Kobalte: there is no separate indicator part — its <c>Arrow</c> is a
/// Popper arrow rendered inside the viewport, offset toward the trigger's centre by transform.
/// Here the indicator is its own part at the root (so it works with or without a viewport),
/// positioned purely by the published variables; consumer CSS centres the arrow head within the
/// trigger's width from <c>-width</c>/<c>-left</c>. It is <c>hidden</c> at once on close (no
/// exit animation), like the viewport.
/// </remarks>
public sealed class NavigationMenuIndicator : Component
{
    /// <summary>The marker's content (typically empty — consumer CSS draws the arrow — or an icon).</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var state = Use(NavigationMenuState.Context);

        var splatItems = new Content[Attributes.Length + 1];
        splatItems[0] = Attr("style", () => state.IndicatorStyleText());
        Array.Copy(Attributes, 0, splatItems, 1, Attributes.Length);

        return Div(
            Part.Slot("navigation-menu-indicator"),
            Attr("aria-hidden", "true"),
            DataState.State(() => state.IsAnyOpen()),
            DataState.Expanded(() => state.IsAnyOpen()),
            Attr("data-value", () => state.OpenValue()),
            Attr("hidden", () => state.IsAnyOpen() ? null : ""),
            Splat(splatItems),
            ChildContent is null ? Spread() : ChildContent);
    }
}

/// <summary>
/// A link of a navigation menu: a native <c>&lt;a&gt;</c> with <see cref="Href"/>, used inside
/// an item's <see cref="NavigationMenuContent"/> or as an item's only part. While
/// <see cref="Active"/> the link represents the current page: it publishes
/// <c>aria-current="page"</c> (unless the caller passes another <c>aria-current</c> attribute,
/// which wins through the splat) and <c>data-active=""</c>. Must be used inside a
/// <see cref="NavigationMenuItem"/> (using it outside throws the context error).
/// </summary>
/// <remarks>
/// Deviation from Kobalte: there is no separate link-trigger part — a link-only item is just an
/// item holding one of these, and activating it navigates (the browser leaves the page) rather
/// than opening a panel.
/// </remarks>
public sealed class NavigationMenuLink : Component
{
    /// <summary>The link's destination, published as <c>href</c>. Null publishes no <c>href</c>.</summary>
    public string? Href { get; set; }

    /// <summary>Whether this link is the current page (<c>aria-current="page"</c> and <c>data-active</c>).</summary>
    public Prop<bool> Active { get; set; } = false;

    /// <summary>The link's content.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        _ = Use(NavigationMenuItemState.Context);
        var active = Active;
        return A(
            Part.Slot("navigation-menu-link"),
            Attr("href", () => Href),
            Attr("aria-current", () => active.Value ? "page" : null),
            Attr("data-active", () => active.Value ? "" : null),
            Splat(Attributes),
            ChildContent is null ? Spread() : ChildContent);
    }
}
