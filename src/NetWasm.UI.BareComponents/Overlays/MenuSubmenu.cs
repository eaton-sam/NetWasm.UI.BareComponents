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
/// The submenus directly inside one menu content: the siblings that must not be open
/// together. Opening one closes the others; entering a plain item closes all of them;
/// entering a sub trigger closes all but its own. Internal: shared by the dropdown
/// menu, context menu and menubar submenu parts.
/// </summary>
internal sealed class SubmenuCoordinator
{
    private readonly List<MenuSubState> subs = new();

    /// <summary>Records a built submenu (paired with <see cref="Unregister"/> on cleanup).</summary>
    /// <param name="state">The submenu to record.</param>
    public void Register(MenuSubState state) => subs.Add(state);

    /// <summary>Removes a submenu's registration (on cleanup).</summary>
    /// <param name="state">The submenu to remove.</param>
    public void Unregister(MenuSubState state) => subs.Remove(state);

    /// <summary>Closes every registered submenu except <paramref name="except"/> (every one when it is null).</summary>
    /// <param name="except">The submenu to leave open, or null to close every submenu.</param>
    public void Entered(MenuSubState? except)
    {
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

    /// <summary>The id offered to the sub content panel. The 0.21 primitive regenerates the content element's id internally, so the panel does not adopt this one and no <c>aria-controls</c> is published on the sub trigger (see the sub content parts' remarks).</summary>
    public string ContentId { get; }

    /// <summary>The sub trigger row's element, recorded by the trigger while it builds; null before it does (or after it leaves).</summary>
    public Element? TriggerElement { get; set; }

    /// <summary>The nested content panel's element, recorded by the content while it builds; null when absent.</summary>
    public Element? ContentElement { get; set; }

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
    /// submenu inside, forwards the report once, and — for a Tab close, marked by the
    /// content's key handler — returns focus to the sub trigger while the parent stays open.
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

    /// <summary>A pointer leave on the sub trigger (mouse only): cancels a pending hover opening. An open submenu stays open (the pointer may be travelling into its content).</summary>
    /// <param name="e">The pointer event.</param>
    public void PointerLeave(DomEvent e)
    {
        if (e.PointerType == "mouse")
        {
            CancelHover();
        }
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
    /// <c>aria-controls</c>, because the primitive regenerates the content panel's id in 0.21 so
    /// any value published here would not resolve — the panel's <c>aria-labelledby</c> at this
    /// row still names it) and the open/hover/keyboard paths. Selecting the row sets
    /// <c>KeepOpen</c> on the primitive's select args (the parent must not close) and opens
    /// the submenu on its first item.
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
    /// providing the item registry and the child coordinator to the items inside. The
    /// panel's keydown stops propagation at the panel (keys inside a submenu are the
    /// nested menu's, and the parent panel is its DOM ancestor): ArrowLeft and Escape
    /// close the submenu and return focus to the trigger, Tab is left to the primitive
    /// (which closes the submenu; the focus return is marked), and any other key goes to
    /// <paramref name="contentKeyDown"/> when given (the menubar's next/previous menu
    ///switch from inside an open submenu). Placement is local: the primitive anchors its
    /// panel to its own trigger, which a sub trigger row is not, so the panel is placed
    /// next to the row from the trigger's and panel's rects (flipping on collision) and
    /// published through the joined style and <c>data-side</c>.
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
        }

        var own = new Content[]
        {
            Attr("style", () => styleSignal.Value),
            Attr("aria-labelledby", state.TriggerId),
            Attr("data-side", () => sideSignal.Value),
            Attr("data-align", align == "center" || align == "end" ? align : "start"),
            Id(state.ContentId),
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
    /// item does not take focus for touch either). With no coordinator in scope this is
    /// exactly <see cref="Part.WithSlot(string, Content[])"/>.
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
        merged[1] = On("focusin", () => coordinator.Entered(null));
        merged[2] = On("pointermove", e =>
        {
            if (e.PointerType != "touch")
            {
                coordinator.Entered(null);
            }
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
