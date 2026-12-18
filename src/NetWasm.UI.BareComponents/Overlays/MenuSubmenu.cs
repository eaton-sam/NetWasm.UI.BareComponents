using System;
using System.Collections.Generic;
using NetWasm.UI;
using NetWasm.UI.BareComponents.Internal;
using NetWasm.UI.Dom;
using NetWasm.UI.Reactive;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents;

/// <summary>One item registered inside a submenu (for the focus-first-item move when it opens). Internal.</summary>
internal sealed class MenuSubItemEntry
{
    /// <summary>Creates one registered submenu item.</summary>
    /// <param name="element">The item's element.</param>
    /// <param name="isDisabled">Reads the item's disabled state (reactive prop).</param>
    public MenuSubItemEntry(Element element, Func<bool> isDisabled)
    {
        Element = element;
        IsDisabled = isDisabled;
    }

    /// <summary>The item's element, for focus moves.</summary>
    public Element Element { get; }

    /// <summary>Whether the item is currently disabled.</summary>
    public Func<bool> IsDisabled { get; }
}

/// <summary>
/// The safe polygon Kobalte (ported from Radix) builds from the sub trigger's pointer-leave
/// point and the open sub content's rect, so a pointer moving diagonally from the trigger to
/// the submenu does not close it when it crosses another parent item. Internal.
/// </summary>
internal sealed class PointerGraceArea
{
    private readonly double[] xs;
    private readonly double[] ys;

    private PointerGraceArea(string side, double[] xs, double[] ys)
    {
        Side = side;
        this.xs = xs;
        this.ys = ys;
    }

    /// <summary>The base placement side the submenu opened on: <c>left</c>, <c>right</c>, <c>top</c> or <c>bottom</c>.</summary>
    public string Side { get; }

    /// <summary>
    /// Builds the polygon Kobalte's <c>getPointerGraceArea</c> builds: the pointer's position
    /// (extended 5px towards the trigger side) and the content rect's corners in the rotation
    /// for <paramref name="side"/>.
    /// </summary>
    /// <param name="side">The placement side the submenu opened on.</param>
    /// <param name="pointerX">The pointer's <c>clientX</c> when it left the trigger.</param>
    /// <param name="pointerY">The pointer's <c>clientY</c> when it left the trigger.</param>
    /// <param name="content">The open sub content's rect.</param>
    /// <returns>The grace polygon.</returns>
    public static PointerGraceArea Create(string side, double pointerX, double pointerY, Rect content)
    {
        var xs = new double[5];
        var ys = new double[5];
        var left = content.Left;
        var top = content.Top;
        var right = content.Right;
        var bottom = content.Bottom;
        if (side == "top")
        {
            xs[0] = pointerX; ys[0] = pointerY + 5;
            xs[1] = left; ys[1] = bottom;
            xs[2] = left; ys[2] = top;
            xs[3] = right; ys[3] = top;
            xs[4] = right; ys[4] = bottom;
        }
        else if (side == "bottom")
        {
            xs[0] = pointerX; ys[0] = pointerY - 5;
            xs[1] = right; ys[1] = top;
            xs[2] = right; ys[2] = bottom;
            xs[3] = left; ys[3] = bottom;
            xs[4] = left; ys[4] = top;
        }
        else if (side == "left")
        {
            xs[0] = pointerX + 5; ys[0] = pointerY;
            xs[1] = right; ys[1] = bottom;
            xs[2] = left; ys[2] = bottom;
            xs[3] = left; ys[3] = top;
            xs[4] = right; ys[4] = top;
        }
        else
        {
            xs[0] = pointerX - 5; ys[0] = pointerY;
            xs[1] = left; ys[1] = top;
            xs[2] = right; ys[2] = top;
            xs[3] = right; ys[3] = bottom;
            xs[4] = left; ys[4] = bottom;
        }

        return new PointerGraceArea(side, xs, ys);
    }

    /// <summary>
    /// Whether <paramref name="x"/>,<paramref name="y"/> is inside this polygon or on its edge
    /// (the even-odd ray test Kobalte's <c>isPointInPolygon</c> uses, with a point on an edge
    /// counting as inside).
    /// </summary>
    /// <param name="x">The point's x coordinate.</param>
    /// <param name="y">The point's y coordinate.</param>
    /// <returns>True when the point is in the grace area.</returns>
    public bool Contains(double x, double y)
    {
        var inside = false;
        for (int i = 0, j = xs.Length - 1; i < xs.Length; j = i++)
        {
            var xi = xs[i];
            var yi = ys[i];
            var xj = xs[j];
            var yj = ys[j];
            var where = (xj - xi) * (y - yi) - (yj - yi) * (x - xi);
            if (where == 0
                && x >= Math.Min(xi, xj) && x <= Math.Max(xi, xj)
                && y >= Math.Min(yi, yj) && y <= Math.Max(yi, yj))
            {
                return true;
            }

            if ((yi > y) != (yj > y) && x < ((xj - xi) * (y - yi)) / (yj - yi) + xi)
            {
                inside = !inside;
            }
        }

        return inside;
    }
}

/// <summary>
/// The submenus directly inside one menu content: the siblings that must not be open
/// together. Opening one closes the others; entering a plain item closes all of them;
/// entering a sub trigger closes all but its own. It also carries Kobalte's pointer grace
/// state for the content: the last horizontal pointer direction and the safe polygon set
/// when the pointer leaves an open sub trigger (cleared after
/// <see cref="GraceMs"/>), which keeps a plain parent item from closing the submenu while
/// the pointer travels diagonally into the submenu panel. Internal: shared by the dropdown
/// menu, context menu and menubar submenu parts.
/// </summary>
internal sealed class SubmenuCoordinator
{
    /// <summary>How long a pointer grace area stays valid after the pointer leaves an open sub trigger, in milliseconds (Kobalte's 300&nbsp;ms).</summary>
    public const int GraceMs = 300;

    private readonly List<MenuSubState> subs = new();
    private string pointerDirection = "right";
    private double lastPointerX;
    private PointerGraceArea? grace;
    private IDisposable? graceTimer;
    private bool suppressNextFocusClose;

    /// <summary>Records a built submenu (paired with <see cref="Unregister"/> on cleanup).</summary>
    /// <param name="state">The submenu to record.</param>
    public void Register(MenuSubState state) => subs.Add(state);

    /// <summary>Removes a submenu's registration (on cleanup).</summary>
    /// <param name="state">The submenu to remove.</param>
    public void Unregister(MenuSubState state) => subs.Remove(state);

    /// <summary>
    /// Tracks the horizontal pointer direction for the grace test (Kobalte's content
    /// <c>pointermove</c> tracking): a mouse move that changes <c>clientX</c> sets the
    /// direction to <c>"right"</c> or <c>"left"</c>. Touch and pen moves are ignored.
    /// </summary>
    /// <param name="e">The pointer event.</param>
    public void TrackPointerMove(DomEvent e)
    {
        if (e.PointerType != "mouse")
        {
            return;
        }

        if (e.ClientX != lastPointerX)
        {
            pointerDirection = e.ClientX > lastPointerX ? "right" : "left";
            lastPointerX = e.ClientX;
        }
    }

    /// <summary>Whether <paramref name="e"/> is moving towards the open submenu inside the grace area (Kobalte's <c>isPointerMovingToSubmenu</c>).</summary>
    /// <param name="e">The pointer event carrying the current pointer point.</param>
    /// <returns>True while the direction matches the grace side and the point is inside the polygon.</returns>
    public bool IsPointerMovingToSubmenu(DomEvent e) =>
        grace is not null && pointerDirection == grace.Side && grace.Contains(e.ClientX, e.ClientY);

    /// <summary>Marks the next <c>focusin</c> from the primitive's pointer-driven item focus as one that must not close submenus (Kobalte's <c>onItemEnter</c> preventDefault); cleared on the next tick.</summary>
    public void SuppressNextFocusClose()
    {
        suppressNextFocusClose = true;
        _ = After(0, () => suppressNextFocusClose = false);
    }

    /// <summary>Consumes the suppression flag: true when the pending <c>focusin</c> came from a pointer move inside the grace area.</summary>
    /// <returns>True to skip closing submenus for this focusin.</returns>
    public bool ConsumeFocusCloseSuppression()
    {
        if (!suppressNextFocusClose)
        {
            return false;
        }

        suppressNextFocusClose = false;
        return true;
    }

    /// <summary>Sets the grace area and starts the <see cref="GraceMs"/> timer that clears it (replacing any earlier area and timer).</summary>
    /// <param name="area">The safe polygon.</param>
    public void SetGrace(PointerGraceArea area)
    {
        ClearGrace();
        grace = area;
        graceTimer = After(GraceMs, () =>
        {
            grace = null;
            graceTimer = null;
        });
    }

    /// <summary>Clears the grace area and its timer (on leave without an open submenu, on the next item/trigger entry, and on cleanup).</summary>
    public void ClearGrace()
    {
        graceTimer?.Dispose();
        graceTimer = null;
        grace = null;
        suppressNextFocusClose = false;
    }

    /// <summary>Closes every registered submenu except <paramref name="except"/> (every one when it is null).</summary>
    /// <param name="except">The submenu to leave open, or null to close every submenu.</param>
    public void Entered(MenuSubState? except)
    {
        ClearGrace();

        // Copy: closing a submenu reports through callbacks that may unregister subs.
        var copy = subs.ToArray();
        for (var i = 0; i < copy.Length; i++)
        {
            if (!ReferenceEquals(copy[i], except))
            {
                copy[i].RequestClose();
            }
        }
    }

    /// <summary>True when <paramref name="e"/>'s target is one of the registered sub triggers (the menubar uses it to let a sub trigger's ArrowRight open its submenu instead of switching menus).</summary>
    /// <param name="e">The event to test.</param>
    public bool IsSubTriggerTarget(DomEvent e)
    {
        for (var i = 0; i < subs.Count; i++)
        {
            if (subs[i].TriggerElement is { } trigger && e.IsTarget(trigger))
            {
                return true;
            }
        }

        return false;
    }
}

/// <summary>
/// What one submenu (a <c>Sub</c> root) shares between its trigger and content parts: the
/// nested menu primitive's open signal and its user-change reporting, the sibling
/// coordinator of the content it sits in, the coordinator for submenus inside its own
/// content, its trigger/content elements and registered items, and the paths to close
/// the whole menu tree (an item selection inside the submenu closes every ancestor).
/// Internal: callers talk to the flavour's <c>*Sub</c>/<c>*SubTrigger</c>/<c>*SubContent</c> parts only.
/// </summary>
internal sealed class MenuSubState
{
    /// <summary>The context a <c>Sub</c> root provides and its trigger/content read (throwing: a part outside its <c>Sub</c> throws).</summary>
    public static readonly Context<MenuSubState> Context = new("NetWasm.UI.BareComponents.MenuSub");

    /// <summary>
    /// The nearest enclosing submenu content's item registry, or null outside any submenu
    /// content: an item part reads it while building to register itself for the
    /// focus-first-item move and to close the tree when selected. The default null keeps
    /// plain top-level items' behavior unchanged.
    /// </summary>
    public static readonly Context<MenuSubState?> ItemRegistryContext = new("NetWasm.UI.BareComponents.MenuSubItems", null);

    /// <summary>
    /// The coordinator of the nearest enclosing menu content (the flavour content's, or a
    /// submenu content's), or null outside any content: a <c>Sub</c> root registers with it
    /// and throws when there is none.
    /// </summary>
    public static readonly Context<SubmenuCoordinator?> CoordinatorContext = new("NetWasm.UI.BareComponents.MenuSubCoordinator", null);

    /// <summary>How long the pointer rests on a sub trigger before the submenu opens on hover, in milliseconds (Kobalte's delay).</summary>
    public const int HoverOpenMs = 100;

    private readonly Action<bool>? onOpenChange;
    private readonly Func<bool> isParentOpen;
    private readonly MenuSubState? parentSub;
    private readonly Action? topCloseTree;
    private readonly List<MenuSubItemEntry> items = new();
    private IDisposable? hoverTimer;
    private bool lastReported;
    private bool pendingFocusRestore;

    /// <summary>Creates one submenu's shared state.</summary>
    /// <param name="open">The open signal handed to the nested menu primitive (the caller's, or one seeded from the sub's default).</param>
    /// <param name="onOpenChange">The sub's change callback, fired only for user changes.</param>
    /// <param name="parentCoordinator">The coordinator of the content this submenu sits in (its siblings).</param>
    /// <param name="isParentOpen">Reads whether the parent menu (or outer submenu) is open; tracked inside the cascade effect.</param>
    /// <param name="parentSub">The enclosing submenu when this one is nested inside its content, or null at the top level.</param>
    /// <param name="topCloseTree">Closes the whole menu tree at the top level (unused when nested; the outer submenu's close recurses up).</param>
    public MenuSubState(
        Signal<bool> open,
        Action<bool>? onOpenChange,
        SubmenuCoordinator parentCoordinator,
        Func<bool> isParentOpen,
        MenuSubState? parentSub,
        Action? topCloseTree)
    {
        OpenSignal = open;
        this.onOpenChange = onOpenChange;
        ParentCoordinator = parentCoordinator;
        this.isParentOpen = isParentOpen;
        this.parentSub = parentSub;
        this.topCloseTree = topCloseTree;
        TriggerId = UseId("menu-sub-trigger");
        ContentId = UseId("menu-sub-content");
        lastReported = open.Peek();
    }

    /// <summary>The open signal shared with the nested menu primitive.</summary>
    public Signal<bool> OpenSignal { get; }

    /// <summary>The coordinator of the content this submenu sits in.</summary>
    public SubmenuCoordinator ParentCoordinator { get; }

    /// <summary>The coordinator for submenus directly inside this submenu's content.</summary>
    public SubmenuCoordinator OwnCoordinator { get; } = new();

    /// <summary>The id the sub trigger's row carries (and the nested content's <c>aria-labelledby</c> points at).</summary>
    public string TriggerId { get; }

    /// <summary>The id offered to the sub content panel. The primitive regenerates the content element's id internally (its <c>Id</c> is applied after the caller attributes and the core offers no attribute read), so the panel does not adopt this one and the sub trigger omits <c>aria-controls</c> (the panel's <c>aria-labelledby</c> at the trigger row still names it).</summary>
    public string ContentId { get; }

    /// <summary>The sub trigger row's element, recorded by the trigger while it builds; null before it does (or after it leaves).</summary>
    public Element? TriggerElement { get; set; }

    /// <summary>The nested content panel's element, recorded by the content while it builds; null when absent.</summary>
    public Element? ContentElement { get; set; }

    /// <summary>The submenu panel's current placement side (<c>left</c>, <c>right</c>, <c>top</c> or <c>bottom</c>), used to build the pointer grace area on trigger leave.</summary>
    public string CurrentSide { get; set; } = "right";

    /// <summary>Whether the parent menu (or outer submenu) is currently open.</summary>
    public bool IsParentOpen() => isParentOpen();

    /// <summary>Records a built item of this submenu's content (in build order).</summary>
    /// <param name="entry">The item to record.</param>
    public void RegisterItem(MenuSubItemEntry entry) => items.Add(entry);

    /// <summary>Removes an item's registration (on cleanup).</summary>
    /// <param name="entry">The item to remove.</summary>
    public void UnregisterItem(MenuSubItemEntry entry) => items.Remove(entry);

    /// <summary>The first enabled item's element, or null when there is none.</summary>
    public Element? FirstEnabledItem()
    {
        for (var i = 0; i < items.Count; i++)
        {
            if (!items[i].IsDisabled())
            {
                return items[i].Element;
            }
        }

        return null;
    }

    /// <summary>
    /// Opens the submenu (a user change: closes sibling submenus, writes the signal and
    /// reports). With <paramref name="focusFirst"/> focus moves to the first enabled item
    /// on the next tick, after the nested panel's own opening focus; without it (hover)
    /// focus is put back on the sub trigger on the next tick so the panel's opening
    /// focus does not steal it.
    /// </summary>
    /// <param name="focusFirst">Whether to focus the first enabled item (keyboard and click), rather than leaving focus on the trigger (hover).</param>
    public void RequestOpen(bool focusFirst)
    {
        CancelHover();
        ParentCoordinator.Entered(this);
        if (!OpenSignal.Peek())
        {
            OpenSignal.Value = true;
            Report(true);
        }

        if (focusFirst)
        {
            _ = After(0, () =>
            {
                if (OpenSignal.Peek())
                {
                    FirstEnabledItem()?.Focus();
                }
            });
        }
        else
        {
            _ = After(0, () =>
            {
                if (OpenSignal.Peek())
                {
                    TriggerElement?.Focus();
                }
            });
        }
    }

    /// <summary>Closes the submenu and any submenu inside it (a user change: written and reported, if it was open).</summary>
    public void RequestClose()
    {
        CancelHover();
        OwnCoordinator.Entered(null);
        if (OpenSignal.Peek())
        {
            OpenSignal.Value = false;
            Report(false);
        }
    }

    /// <summary>
    /// An item inside this submenu was selected without <c>KeepOpen</c>: close this
    /// submenu, every submenu inside it, every outer submenu and finally the whole menu
    /// (Kobalte closes the tree on selection). Called from the wrapped item <c>OnSelect</c>,
    /// before the nested primitive's own close runs (which then no-ops).
    /// </summary>
    public void CloseTreeFromSelection()
    {
        OwnCoordinator.Entered(null);
        RequestClose();
        if (parentSub is not null)
        {
            parentSub.CloseTreeFromSelection();
        }
        else
        {
            topCloseTree?.Invoke();
        }
    }

    /// <summary>
    /// Adopt a change the nested primitive already made and reported through its callback
    /// (Escape through the dismiss-layer stack, Tab, a light dismiss, an item selection
    /// the primitive closes itself): the signal is already written, so this closes any
    /// submenu inside, forwards the report once, and for a Tab close (marked by the
    /// content's key handler) returns focus to the sub trigger while the parent stays open.
    /// </summary>
    /// <param name="value">The state the primitive just set.</param>
    public void PrimitiveChanged(bool value)
    {
        if (value)
        {
            ParentCoordinator.Entered(this);
            Report(true);
            return;
        }

        CancelHover();
        OwnCoordinator.Entered(null);
        var restore = pendingFocusRestore;
        pendingFocusRestore = false;
        Report(false);
        if (restore && IsParentOpen())
        {
            TriggerElement?.Focus();
        }
    }

    /// <summary>Marks the primitive's imminent Tab close as one that returns focus to the sub trigger (set by the content's key handler, which runs first).</summary>
    public void NoteTabClose() => pendingFocusRestore = true;

    /// <summary>Moves focus to the sub trigger row (ArrowLeft/Escape leaving the submenu).</summary>
    public void FocusTrigger() => TriggerElement?.Focus();

    /// <summary>
    /// A pointer move on the sub trigger (mouse only, as in Kobalte): closes sibling
    /// submenus and, while closed and enabled, starts the hover timer that opens this
    /// submenu without moving focus into it.
    /// </summary>
    /// <param name="e">The pointer event.</param>
    /// <param name="disabled">Whether the trigger is disabled.</param>
    public void PointerMove(DomEvent e, bool disabled)
    {
        if (e.PointerType != "mouse")
        {
            return;
        }

        ParentCoordinator.Entered(this);
        if (disabled || OpenSignal.Peek())
        {
            return;
        }

        CancelHover();
        hoverTimer = After(HoverOpenMs, () =>
        {
            hoverTimer = null;
            if (!OpenSignal.Peek() && IsParentOpen())
            {
                RequestOpen(focusFirst: false);
            }
        });
    }

    /// <summary>
    /// A pointer leave on the sub trigger (mouse only): cancels a pending hover opening and,
    /// when the submenu is open and its panel rect can be read, sets the parent content's
    /// pointer grace area (Kobalte's <c>getPointerGraceArea</c> on the pointer-leave point and
    /// the open panel's rect) so crossing another parent item towards the submenu does not
    /// close it for <see cref="SubmenuCoordinator.GraceMs"/>; leaving while closed clears any
    /// grace area instead. An open submenu stays open (the pointer may be travelling into its
    /// content); the timed clear cancels the area when the pointer stops or leaves it.
    /// </summary>
    /// <param name="e">The pointer event (its <c>clientX</c>/<c>clientY</c> are the leave point).</param>
    public void PointerLeave(DomEvent e)
    {
        if (e.PointerType != "mouse")
        {
            return;
        }

        CancelHover();
        var panel = ContentElement;
        if (!OpenSignal.Peek() || panel is null)
        {
            ParentCoordinator.ClearGrace();
            return;
        }

        Rect rect;
        try
        {
            rect = panel.GetRect();
        }
        catch (NotSupportedException)
        {
            ParentCoordinator.ClearGrace();
            return;
        }

        ParentCoordinator.SetGrace(PointerGraceArea.Create(CurrentSide, e.ClientX, e.ClientY, rect));
    }

    /// <summary>
    /// A keydown on the sub trigger: ArrowRight, Enter and Space open the submenu on its
    /// first enabled item; the parent navigation keys (ArrowUp/ArrowDown/Home/End) and
    /// typeahead characters close a hover-opened submenu as focus leaves the trigger row
    /// the primitive way. Repeats are ignored (Kobalte waits for a fresh press).
    /// </summary>
    /// <param name="e">The keydown event.</param>
    /// <param name="disabled">Whether the trigger is disabled.</param>
    public void KeyDown(DomEvent e, bool disabled)
    {
        if (e.Repeat || disabled)
        {
            return;
        }

        switch (e.Key)
        {
            case "ArrowRight":
            case "Enter":
            case " ":
                RequestOpen(focusFirst: true);
                return;
            case "ArrowDown":
            case "ArrowUp":
            case "Home":
            case "End":
                RequestClose();
                return;
        }

        if (e.Key is { Length: 1 } && !e.Ctrl && !e.Alt && !e.Meta)
        {
            RequestClose();
        }
    }

    /// <summary>Cancels a pending hover opening (on leave, on any open/close, and on teardown).</summary>
    public void CancelHover()
    {
        hoverTimer?.Dispose();
        hoverTimer = null;
    }

    private void Report(bool value)
    {
        if (value == lastReported)
        {
            return;
        }

        lastReported = value;
        onOpenChange?.Invoke(value);
    }
}

/// <summary>
/// The shared builders behind the dropdown menu, context menu and menubar
/// <c>*Sub</c>/<c>*SubTrigger</c>/<c>*SubContent</c> parts. The composition they implement:
/// the <c>Sub</c> root is a plain <c>display:contents</c> wrapper providing
/// <see cref="MenuSubState"/> (so the sub trigger's primitive item registers in the
/// <em>parent</em> menu), and the <c>SubContent</c> hosts the nested menu primitive root
/// around its content (so items inside register in the nested menu). Internal.
/// </summary>
internal static class MenuSubmenu
{
    /// <summary>
    /// Creates, provides and registers one submenu's state from a <c>Sub</c> root's build:
    /// reads the enclosing submenu (when nested) and the nearest content coordinator
    /// (throwing when there is none), provides the state to the trigger/content, registers
    /// with the coordinator, and cascades a parent close into this submenu.
    /// </summary>
    /// <param name="open">The open signal for the nested primitive (the caller's, or seeded from the sub's default).</param>
    /// <param name="onOpenChange">The sub's change callback.</param>
    /// <param name="coordinator">The nearest content's coordinator, or null outside any content.</param>
    /// <param name="topIsParentOpen">Reads the top-level parent menu's open signal (tracked; ignored when nested).</param>
    /// <param name="topCloseTree">Closes the top-level menu tree (ignored when nested).</param>
    /// <returns>The created state.</returns>
    public static MenuSubState CreateState(
        Signal<bool> open,
        Action<bool>? onOpenChange,
        SubmenuCoordinator? coordinator,
        Func<bool> topIsParentOpen,
        Action? topCloseTree)
    {
        if (coordinator is null)
        {
            throw new InvalidOperationException(
                "A menu Sub must be used inside a menu content (no submenu coordinator in scope).");
        }

        MenuSubState? parentSub = null;
        if (MenuSubState.Context.TryUse(out var found))
        {
            parentSub = found;
        }

        var state = new MenuSubState(
            open,
            onOpenChange,
            coordinator,
            parentSub is null ? topIsParentOpen : () => parentSub.OpenSignal.Value,
            parentSub,
            topCloseTree);
        MenuSubState.Context.Provide(state);
        coordinator.Register(state);
        OnCleanup(() =>
        {
            coordinator.Unregister(state);
            state.CancelHover();
        });

        // The parent closing (however it happened) closes this submenu too.
        _ = new Effect(() =>
        {
            if (!state.IsParentOpen())
            {
                state.RequestClose();
            }
        });
        return state;
    }

    /// <summary>
    /// Builds a sub trigger row: the parent menu's primitive item (so it takes part in the
    /// parent's roving focus, highlight and typeahead) carrying the submenu's ARIA
    /// (<c>aria-haspopup="menu"</c>, reactive <c>aria-expanded</c> and <c>data-state</c>; no
    /// <c>aria-controls</c>, because the primitive overwrites the content panel's id and the
    /// core has no attribute read to discover it, so any published reference would not resolve:
    /// the panel's <c>aria-labelledby</c> at this row still names it) and the open/hover/keyboard
    /// paths. Selecting the row sets <c>KeepOpen</c> on the primitive's select args (the parent
    /// must not close) and opens the submenu on its first item.
    /// </summary>
    /// <param name="state">The enclosing submenu's state.</param>
    /// <param name="disabled">Whether the trigger is disabled.</param>
    /// <param name="textValue">The text for the parent menu's typeahead.</param>
    /// <param name="slotName">The part's <c>data-slot</c> name.</param>
    /// <param name="attributes">The caller's attributes (after the part's own, before its id).</param>
    /// <param name="childContent">The trigger's content.</param>
    /// <param name="registerTopItem">Records the row as a top-level item of its parent menu (menubar only), invoked only when the row is not itself inside a submenu content; null for the other flavours.</param>
    /// <returns>The row node.</returns>
    public static Node RenderTrigger(
        MenuSubState state,
        Prop<bool> disabled,
        string? textValue,
        string slotName,
        Content[] attributes,
        Slot? childContent,
        Action<Element>? registerTopItem)
    {
        var registry = MenuSubState.ItemRegistryContext.Use();
        var own = new Content[]
        {
            Attr("aria-haspopup", "menu"),
            Attr("aria-expanded", () => state.OpenSignal.Value ? "true" : "false"),
            Attr("data-state", () => state.OpenSignal.Value ? "open" : "closed"),
            DataState.Expanded(() => state.OpenSignal.Value),
            On("focusin", () => state.ParentCoordinator.Entered(state)),
            On("pointermove", e => state.PointerMove(e, disabled.Value)),
            On("pointerleave", e => state.PointerLeave(e)),
            OnKeyDown(e => state.KeyDown(e, disabled.Value)),
        };
        var merged = new Content[own.Length + attributes.Length + 2];
        merged[0] = Part.Slot(slotName);
        Array.Copy(own, 0, merged, 1, own.Length);
        Array.Copy(attributes, 0, merged, 1 + own.Length, attributes.Length);
        // Labelling the nested content: the row carries the id its aria-labelledby points at.
        merged[merged.Length - 1] = Id(state.TriggerId);
        var node = new NetWasm.UI.Primitives.MenuItem
        {
            OnSelect = e =>
            {
                e.KeepOpen = true;
                if (!disabled.Value)
                {
                    state.RequestOpen(focusFirst: true);
                }
            },
            Disabled = disabled,
            TextValue = textValue,
            Attributes = merged,
            ChildContent = childContent,
        }.Render();

        if (node is Element element)
        {
            state.TriggerElement = element;
            OnCleanup(() =>
            {
                if (ReferenceEquals(state.TriggerElement, element))
                {
                    state.TriggerElement = null;
                }
            });

            if (registry is not null)
            {
                RegisterItem(registry, element, () => disabled.Value);
            }
            else
            {
                registerTopItem?.Invoke(element);
            }
        }

        return node;
    }

    /// <summary>
    /// Builds a sub content: the nested menu primitive root around its content panel,
    /// providing the item registry and the child coordinator to the items inside. Its own
    /// <c>pointermove</c> tracks the pointer direction for nested submenu grace and stops
    /// propagation so the parent content's direction/grace tracking does not see moves inside
    /// the submenu. The panel's keydown stops propagation at the panel (keys inside a submenu
    /// are the nested menu's, and the parent panel is its DOM ancestor): ArrowLeft and Escape
    /// close the submenu and return focus to the trigger, Tab is left to the primitive (which
    /// closes the submenu; the focus return is marked), and any other key goes to
    /// <paramref name="contentKeyDown"/> when given (the menubar's next/previous menu switch
    /// from inside an open submenu). Placement is local: the primitive anchors its panel to
    /// its own trigger, which a sub trigger row is not, so the panel is placed next to the row
    /// from the trigger's and panel's rects (flipping on collision) and published through the
    /// joined style and <c>data-side</c>; the resulting side is recorded on the state for the
    /// pointer grace area. The primitive-generated panel id still overwrites the submenu's
    /// offered <see cref="MenuSubState.ContentId"/>, so the trigger omits <c>aria-controls</c>.
    /// </summary>
    /// <param name="state">The enclosing submenu's state.</param>
    /// <param name="slotName">The part's <c>data-slot</c> name.</param>
    /// <param name="side">The side of the trigger row to place the submenu on.</param>
    /// <param name="align">How to align it along that side.</param>
    /// <param name="sideOffset">The gap between the row and the submenu, in pixels.</param>
    /// <param name="alignOffset">The shift along the side, in pixels.</param>
    /// <param name="collisionPadding">The viewport-edge distance kept when avoiding collisions, in pixels.</param>
    /// <param name="avoidCollisions">Whether to flip/shift to stay in the viewport.</param>
    /// <param name="attributes">The caller's attributes for the panel.</param>
    /// <param name="childContent">The submenu's items.</param>
    /// <param name="contentKeyDown">Handles keys this part does not (menubar only), or null.</param>
    /// <returns>The nested menu root node.</returns>
    public static Node RenderContent(
        MenuSubState state,
        string slotName,
        string side,
        string align,
        double sideOffset,
        double alignOffset,
        double collisionPadding,
        bool avoidCollisions,
        Content[] attributes,
        Slot? childContent,
        Action<string?>? contentKeyDown)
    {
        MenuSubState.ItemRegistryContext.Provide(state);
        MenuSubState.CoordinatorContext.Provide(state.OwnCoordinator);

        var styleSignal = new Signal<string>("");
        var initialSide = side == "left" || side == "top" || side == "bottom" ? side : "right";
        var sideSignal = new Signal<string>(initialSide);
        state.CurrentSide = initialSide;
        Element? panelElement = null;

        void Position()
        {
            if (!state.OpenSignal.Peek())
            {
                return;
            }

            var anchor = state.TriggerElement;
            var panel = panelElement;
            if (anchor is null || panel is null)
            {
                return;
            }

            Rect a;
            Rect p;
            Rect v;
            try
            {
                a = anchor.GetRect();
                p = panel.GetRect();
                v = Viewport();
            }
            catch (NotSupportedException)
            {
                return;
            }

            var inset = collisionPadding;
            double x;
            double y;
            string actualSide;
            if (side == "left" || side == "top" || side == "bottom")
            {
                actualSide = side;
            }
            else
            {
                actualSide = "right";
            }

            if (actualSide == "left")
            {
                x = a.X - sideOffset - p.Width;
                y = AlignCoord(a.Y, a.Height, p.Height, align) + alignOffset;
                if (avoidCollisions && x < inset)
                {
                    x = a.X + a.Width + sideOffset;
                    actualSide = "right";
                }
            }
            else if (actualSide == "top")
            {
                y = a.Y - sideOffset - p.Height;
                x = AlignCoord(a.X, a.Width, p.Width, align) + alignOffset;
                if (avoidCollisions && y < inset)
                {
                    y = a.Y + a.Height + sideOffset;
                    actualSide = "bottom";
                }
            }
            else if (actualSide == "bottom")
            {
                y = a.Y + a.Height + sideOffset;
                x = AlignCoord(a.X, a.Width, p.Width, align) + alignOffset;
                if (avoidCollisions && y + p.Height > v.Height - inset)
                {
                    y = a.Y - sideOffset - p.Height;
                    actualSide = "top";
                }
            }
            else
            {
                x = a.X + a.Width + sideOffset;
                y = AlignCoord(a.Y, a.Height, p.Height, align) + alignOffset;
                if (avoidCollisions && x + p.Width > v.Width - inset)
                {
                    if (a.X - sideOffset - p.Width >= inset)
                    {
                        x = a.X - sideOffset - p.Width;
                        actualSide = "left";
                    }
                    else
                    {
                        x = Math.Max(inset, v.Width - inset - p.Width);
                    }
                }
            }

            if (avoidCollisions)
            {
                if (x < inset)
                {
                    x = inset;
                }

                if (y < inset)
                {
                    y = inset;
                }

                if (x + p.Width > v.Width - inset)
                {
                    x = Math.Max(inset, v.Width - inset - p.Width);
                }

                if (y + p.Height > v.Height - inset)
                {
                    y = Math.Max(inset, v.Height - inset - p.Height);
                }
            }

            styleSignal.Value = "top:" + Px(y) + ";left:" + Px(x);
            sideSignal.Value = actualSide;
            state.CurrentSide = actualSide;
        }

        var own = new Content[]
        {
            Attr("style", () => styleSignal.Value),
            Attr("aria-labelledby", state.TriggerId),
            Attr("data-side", () => sideSignal.Value),
            Attr("data-align", align == "center" || align == "end" ? align : "start"),
            Id(state.ContentId),
            On("pointermove", e => state.OwnCoordinator.TrackPointerMove(e), ListenerFlags.StopPropagation),
            On("keydown", e =>
            {
                if (e.Key == "Escape" || e.Key == "ArrowLeft")
                {
                    state.RequestClose();
                    state.FocusTrigger();
                    return;
                }

                if (e.Key == "Tab")
                {
                    state.NoteTabClose();
                    return;
                }

                contentKeyDown?.Invoke(e.Key);
            }, ListenerFlags.StopPropagation),
        };
        var combined = new Content[own.Length + attributes.Length];
        Array.Copy(own, 0, combined, 0, own.Length);
        Array.Copy(attributes, 0, combined, own.Length, attributes.Length);

        var menuContent = new NetWasm.UI.Primitives.MenuContent
        {
            Side = side,
            Align = align,
            SideOffset = sideOffset,
            AlignOffset = alignOffset,
            CollisionPadding = collisionPadding,
            AvoidCollisions = avoidCollisions,
            Attributes = Part.WithSlot(slotName, combined),
            ChildContent = childContent,
        };
        var node = new NetWasm.UI.Primitives.Menu
        {
            Open = state.OpenSignal,
            OnOpenChange = state.PrimitiveChanged,
            ChildContent = new Slot(() =>
            {
                var content = menuContent.Render();
                if (content is Element element)
                {
                    panelElement = element;
                    state.ContentElement = element;
                }

                return (Content)content;
            }),
        }.Render();
        OnCleanup(() =>
        {
            state.OwnCoordinator.ClearGrace();
            if (ReferenceEquals(state.ContentElement, panelElement))
            {
                state.ContentElement = null;
            }

            panelElement = null;
        });

        _ = new Effect(() =>
        {
            if (state.OpenSignal.Value)
            {
                _ = After(0, Position);
            }
            else
            {
                styleSignal.Value = "";
                sideSignal.Value = initialSide;
                state.CurrentSide = initialSide;
            }
        });
        OnWindow("resize", _ => Position(), ListenerFlags.Passive);
        OnWindow("scroll", _ => Position(), ListenerFlags.Capture | ListenerFlags.Passive);
        return node;
    }

    /// <summary>
    /// A plain item part's attributes with the submenu coordination added: entering the
    /// item (focus, pointer move or click) closes the submenus of its content (the
    /// nearest coordinator), except that a touch pointer move does not (the primitive
    /// item does not take focus for touch either), and a mouse move that stays inside the
    /// open submenu's pointer grace area (travelling towards the submenu) does not close it
    /// (the primitive's focus call on that move is also kept from closing it through the
    /// focus suppression flag). With no coordinator in scope this is exactly
    /// <see cref="Part.WithSlot(string, Content[])"/>.
    /// </summary>
    /// <param name="slotName">The part's <c>data-slot</c> name.</param>
    /// <param name="attributes">The caller's attributes.</param>
    /// <param name="coordinator">The nearest content's coordinator, or null outside any content.</param>
    /// <returns>The merged attributes.</returns>
    public static Content[] ItemAttributes(string slotName, Content[] attributes, SubmenuCoordinator? coordinator)
    {
        if (coordinator is null)
        {
            return Part.WithSlot(slotName, attributes);
        }

        var merged = new Content[attributes.Length + 4];
        merged[0] = Part.Slot(slotName);
        merged[1] = On("focusin", () =>
        {
            if (!coordinator.ConsumeFocusCloseSuppression())
            {
                coordinator.Entered(null);
            }
        });
        merged[2] = On("pointermove", e =>
        {
            if (e.PointerType == "touch")
            {
                return;
            }

            if (coordinator.IsPointerMovingToSubmenu(e))
            {
                coordinator.SuppressNextFocusClose();
                return;
            }

            coordinator.Entered(null);
        });
        merged[3] = On("click", () => coordinator.Entered(null));
        Array.Copy(attributes, 0, merged, 4, attributes.Length);
        return merged;
    }

    /// <summary>
    /// Wraps an item part's <c>OnSelect</c> for use inside a submenu: the caller's handler
    /// runs first, and unless it set <c>KeepOpen</c> the whole menu tree closes (before the
    /// primitive's toggle/close runs, which then no-ops on the already-closed signal).
    /// Outside a submenu content the handler is returned unchanged.
    /// </summary>
    /// <param name="inner">The caller's select handler, or null.</param>
    /// <param name="sub">The enclosing submenu, or null at the top level.</param>
    /// <returns>The wrapped handler.</returns>
    public static Action<NetWasm.UI.Primitives.MenuSelectEventArgs>? WrapSelect(
        Action<NetWasm.UI.Primitives.MenuSelectEventArgs>? inner,
        MenuSubState? sub)
    {
        if (sub is null)
        {
            return inner;
        }

        return e =>
        {
            inner?.Invoke(e);
            if (!e.KeepOpen)
            {
                sub.CloseTreeFromSelection();
            }
        };
    }

    /// <summary>Records a built item in its enclosing submenu (for the focus-first-item move), unregistering on cleanup. A no-op outside a submenu content.</summary>
    /// <param name="sub">The enclosing submenu, or null at the top level.</param>
    /// <param name="element">The item's element.</param>
    /// <param name="isDisabled">Reads the item's disabled state.</param>
    public static void RegisterItem(MenuSubState? sub, Element element, Func<bool> isDisabled)
    {
        if (sub is null)
        {
            return;
        }

        var entry = new MenuSubItemEntry(element, isDisabled);
        sub.RegisterItem(entry);
        OnCleanup(() => sub.UnregisterItem(entry));
    }

    private static double AlignCoord(double start, double anchorSize, double panelSize, string align)
    {
        if (align == "center")
        {
            return start + (anchorSize - panelSize) / 2;
        }

        if (align == "end")
        {
            return start + anchorSize - panelSize;
        }

        return start;
    }

    private static string Px(double value) => ((int)Math.Round(value)).ToString() + "px";
}
