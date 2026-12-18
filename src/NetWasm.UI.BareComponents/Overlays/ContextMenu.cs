using System;
using NetWasm.UI;
using NetWasm.UI.BareComponents.Internal;
using NetWasm.UI.Dom;
using NetWasm.UI.Reactive;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents;

/// <summary>
/// The point (in viewport pixels) the menu content is anchored at: the pointer position of the
/// right click or long press that opened it, or the visible trigger's top-left corner for a
/// keyboard opening. <see cref="HasValue"/> is false before any gesture (and between a
/// close and the next opening), when the anchor element sits at the viewport's top-left, the
/// same initial anchor Kobalte's popper uses. Internal.
/// </summary>
internal readonly struct ContextMenuAnchor
{
    /// <summary>Creates an anchor point.</summary>
    /// <param name="x">The point's left edge in viewport pixels.</param>
    /// <param name="y">The point's top edge in viewport pixels.</param>
    /// <param name="hasValue">Whether a gesture has set this point for the current opening.</param>
    public ContextMenuAnchor(double x, double y, bool hasValue)
    {
        X = x;
        Y = y;
        HasValue = hasValue;
    }

    /// <summary>The point's left edge in viewport pixels.</summary>
    public double X { get; }

    /// <summary>The point's top edge in viewport pixels.</summary>
    public double Y { get; }

    /// <summary>Whether a gesture has set this point for the current opening.</summary>
    public bool HasValue { get; }
}

/// <summary>
/// What the parts of a <see cref="ContextMenu"/> share: the open signal the menu primitive
/// drives, the caller's change callback (with the last reported value so a change is not
/// reported twice), the pending long-press timer, the anchor point the content is placed at (a
/// signal the invisible anchor element's style and the content's <c>data-anchor-x</c>/<c>data-anchor-y</c>
/// read), and the visible trigger and anchor elements (for reading the trigger's rect for a
/// keyboard opening and for returning focus to the visible trigger when the primitive restores
/// it to the anchor). Internal: callers talk to the parts only, and a context menu part used
/// outside a <see cref="ContextMenu"/> throws when it reads this context.
/// </summary>
internal sealed class ContextMenuState
{
    /// <summary>The context the <see cref="ContextMenu"/> root provides and its parts read.</summary>
    public static readonly Context<ContextMenuState> Context = new("NetWasm.UI.BareComponents.ContextMenu");

    /// <summary>How long a touch or pen press rests before it opens the menu, in milliseconds (the simple long-press timer; Kobalte waits 700&nbsp;ms).</summary>
    public const int LongPressMs = 500;

    private readonly Signal<bool> open;
    private readonly Action<bool>? onOpenChange;
    private IDisposable? longPressTimer;
    private bool lastReported;

    /// <summary>Creates the shared context-menu state.</summary>
    /// <param name="open">The open signal handed to the menu primitive (the caller's, or one seeded from <see cref="ContextMenu.DefaultOpen"/>).</param>
    /// <param name="onOpenChange">The caller's change callback, fired only for user changes.</param>
    public ContextMenuState(Signal<bool> open, Action<bool>? onOpenChange)
    {
        this.open = open;
        this.onOpenChange = onOpenChange;
        lastReported = open.Peek();
    }

    /// <summary>The open signal shared with the menu primitive.</summary>
    public Signal<bool> OpenSignal => open;

    /// <summary>The anchor point the invisible anchor element is positioned at and the content publishes as <c>data-anchor-x</c>/<c>data-anchor-y</c>.</summary>
    public Signal<ContextMenuAnchor> AnchorSignal { get; } = new(default);

    /// <summary>The visible trigger area's element, recorded by <see cref="ContextMenuTrigger"/> while it builds; null before it does (or after it leaves).</summary>
    public Element? VisibleTriggerElement { get; set; }

    /// <summary>The invisible zero-size anchor element, recorded by <see cref="ContextMenuTrigger"/> while it builds; null before it does (or after it leaves).</summary>
    public Element? AnchorElement { get; set; }

    /// <summary>The coordinator of the submenus directly inside the content.</summary>
    public SubmenuCoordinator Coordinator { get; } = new();

    /// <summary>An item selection inside a submenu: closes every submenu and then the whole menu (a user change, reported once).</summary>
    public void CloseTreeFromSubmenu() => SetOpen(false);

    /// <summary>
    /// A user change from the trigger (right click, the ContextMenu key or Shift+F10, a long
    /// press): sets the state and reports it, if it is a change. The primitive is not
    /// re-entered; it shares the signal, so its views follow.
    /// </summary>
    /// <param name="value">The new open state.</param>
    public void SetOpen(bool value)
    {
        if (open.Peek() == value)
        {
            return;
        }

        CancelLongPress();
        if (!value)
        {
            Coordinator.Entered(null);
            AnchorSignal.Value = default;
        }

        open.Value = value;
        Report(value);
    }

    /// <summary>
    /// Adopt a change the primitive already made and reported through its own callback (Escape,
    /// Tab, a light dismiss, an item selection): the signal is already written, so this only
    /// cancels any pending long press, clears the anchor on close, returns any focus the
    /// primitive restored to the invisible anchor to the visible trigger, and forwards the
    /// report to the caller unless it matches the last value already reported.
    /// </summary>
    /// <param name="value">The state the primitive just set.</param>
    public void PrimitiveChanged(bool value)
    {
        CancelLongPress();
        if (!value)
        {
            Coordinator.Entered(null);
            AnchorSignal.Value = default;
            RestoreTriggerFocusIfAnchored();
        }

        Report(value);
    }

    /// <summary>The trigger got its <c>contextmenu</c> event: cancel any long press, anchor the menu at the event's pointer position and open the menu (when already open, only the anchor moves; see <see cref="ContextMenu"/>).</summary>
    /// <param name="clientX">The event's <c>clientX</c>, in viewport pixels.</param>
    /// <param name="clientY">The event's <c>clientY</c>, in viewport pixels.</param>
    public void ContextMenuOpened(double clientX, double clientY)
    {
        CancelLongPress();
        AnchorSignal.Value = new ContextMenuAnchor(clientX, clientY, true);
        SetOpen(true);
    }

    /// <summary>
    /// A pointer press on the trigger: for touch or pen anchors the menu at the press point and
    /// starts the <see cref="LongPressMs"/> timer that opens it there. Mouse presses start no
    /// timer (a mouse opens with the right click's <c>contextmenu</c> event instead) and set no
    /// anchor.
    /// </summary>
    /// <param name="isTouchOrPen">Whether the press is a touch or pen press.</param>
    /// <param name="disabled">Whether the trigger is disabled.</param>
    /// <param name="clientX">The press's <c>clientX</c>, in viewport pixels.</param>
    /// <param name="clientY">The press's <c>clientY</c>, in viewport pixels.</param>
    public void PointerDown(bool isTouchOrPen, bool disabled, double clientX, double clientY)
    {
        if (disabled || !isTouchOrPen)
        {
            return;
        }

        CancelLongPress();
        AnchorSignal.Value = new ContextMenuAnchor(clientX, clientY, true);
        longPressTimer = After(LongPressMs, () =>
        {
            longPressTimer = null;
            SetOpen(true);
        });
    }

    /// <summary>The pointer was released, cancelled or left the trigger: cancel the pending long press, and clear its anchor while the menu stayed closed (so a later keyboard opening anchors at the trigger, not at a press that never opened).</summary>
    public void PointerReleased()
    {
        CancelLongPress();
        if (!open.Peek())
        {
            AnchorSignal.Value = default;
        }
    }

    /// <summary>
    /// Anchors the menu at the visible trigger's top-left corner for a keyboard opening (the
    /// ContextMenu key and Shift+F10). A no-op when the trigger's rect cannot be read.
    /// </summary>
    public void AnchorFromVisibleTrigger()
    {
        var visible = VisibleTriggerElement;
        if (visible is null)
        {
            return;
        }

        Rect rect;
        try
        {
            rect = visible.GetRect();
        }
        catch (NotSupportedException)
        {
            return;
        }

        AnchorSignal.Value = new ContextMenuAnchor(rect.X, rect.Y, true);
    }

    /// <summary>The anchor element's functional positioning style (fixed at the anchor point, zero-size, unclickable): positioning for the primitive's placement engine, not visual styling. Reads the anchor reactively, so the anchor element follows the point.</summary>
    /// <returns>The style text for the anchor element.</returns>
    public string AnchorStyle()
    {
        var anchor = AnchorSignal.Value;
        return "position:fixed;left:" + Px(anchor.X) + ";top:" + Px(anchor.Y)
            + ";width:0;height:0;padding:0;margin:0;border:0;overflow:hidden;pointer-events:none";
    }

    /// <summary>The anchor point's x as published by the content's <c>data-anchor-x</c>, or null when no gesture has anchored this opening.</summary>
    /// <returns>The x text, or null.</returns>
    public string? AnchorXText()
    {
        var anchor = AnchorSignal.Value;
        return anchor.HasValue ? ((int)Math.Round(anchor.X)).ToString() : null;
    }

    /// <summary>The anchor point's y as published by the content's <c>data-anchor-y</c>, or null when no gesture has anchored this opening.</summary>
    /// <returns>The y text, or null.</returns>
    public string? AnchorYText()
    {
        var anchor = AnchorSignal.Value;
        return anchor.HasValue ? ((int)Math.Round(anchor.Y)).ToString() : null;
    }

    /// <summary>
    /// When the primitive has just restored focus to the invisible anchor element (its panel
    /// gives focus back to its anchor on close, and the anchor is the element it places from),
    /// moves that focus on to the visible trigger. A no-op while focus is anywhere else (for
    /// example a light dismiss that left focus on the element clicked outside).
    /// </summary>
    public void RestoreTriggerFocusIfAnchored()
    {
        var anchor = AnchorElement;
        var visible = VisibleTriggerElement;
        if (anchor is null || visible is null)
        {
            return;
        }

        bool focused;
        try
        {
            focused = anchor.HasFocus();
        }
        catch (NotSupportedException)
        {
            return;
        }

        if (focused)
        {
            visible.Focus();
        }
    }

    /// <summary>
    /// A keydown on the trigger: only the ContextMenu key and Shift+F10 anchor at the trigger's
    /// top-left corner and open the menu (when not disabled). Other keys do nothing; the
    /// trigger suppresses the native button click and the primitive menu trigger's dropdown
    /// key bindings, so Enter/Space and ArrowDown/ArrowUp never open a context menu (see
    /// <see cref="ContextMenuTrigger"/>).
    /// </summary>
    /// <param name="key">The <c>keydown</c> key.</param>
    /// <param name="shift">Whether Shift was held.</param>
    /// <param name="disabled">Whether the trigger is disabled.</param>
    public void KeyDown(string? key, bool shift, bool disabled)
    {
        if (disabled)
        {
            return;
        }

        if (key == "ContextMenu" || (key == "F10" && shift))
        {
            AnchorFromVisibleTrigger();
            SetOpen(true);
        }
    }

    /// <summary>Cancels the pending long-press timer (on release, on a <c>contextmenu</c>, and on teardown).</summary>
    public void CancelLongPress()
    {
        longPressTimer?.Dispose();
        longPressTimer = null;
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

    private static string Px(double value) => ((int)Math.Round(value)).ToString() + "px";
}

/// <summary>
/// The root of a compound context menu (modeled on Kobalte's <c>ContextMenu.Root</c>): a menu
/// opened by right-clicking, long-pressing or using the keyboard on its trigger area, built on
/// the <c>NwUi.Primitives.Menu</c> root; it wraps that root, wires the open state through it
/// (the trigger writes the shared signal through <see cref="ContextMenuState"/>; changes the
/// primitive makes are adopted and reported once) and renders the trigger and content around it.
/// Once open it behaves exactly like a <see cref="DropdownMenu"/>: roving tabindex, typeahead,
/// Escape/Tab/outside-click dismissal and focus back to the trigger on close.
/// </summary>
/// <remarks>
/// <para>
/// Controlled and uncontrolled follow the library's ownable-state convention: <see cref="Open"/>
/// is the caller's signal when given one, otherwise the menu keeps its own state seeded from
/// <see cref="DefaultOpen"/>; <see cref="OnOpenChange"/> reports only changes the user made,
/// never one the caller made by writing the signal. On a user change the signal is written too,
/// so <c>@bind-Open</c> tracks both directions. State is published as <c>data-state</c> on the
/// root, trigger and content (not Kobalte's <c>data-expanded</c>/<c>data-closed</c> pair).
/// </para>
/// <para>
/// Deviations from Kobalte: the menu is anchored at a point through an invisible zero-size
/// anchor element (see <see cref="ContextMenuTrigger"/>) rather than Kobalte's virtual anchor
/// rect: the placement, collision handling, dismissal and focus behavior are the primitive's,
/// unchanged; a programmatic opening (the caller writing <see cref="Open"/>, or
/// <see cref="DefaultOpen"/>) sets no gesture, so it anchors at the viewport's top-left like
/// Kobalte's initial anchor rect, and a second right-click while open updates the anchor (and
/// the content's <c>data-anchor-x</c>/<c>data-anchor-y</c>) but the panel only moves on the
/// primitive's next reposition (a resize or scroll); the trigger is the primitive's
/// <c>&lt;button&gt;</c> (see <see cref="ContextMenuTrigger"/>), where Kobalte uses a
/// <c>&lt;div&gt;</c>: both swallow plain clicks so only the context-menu gestures (right click,
/// long press, the ContextMenu key and Shift+F10) open the menu, and the button's native click
/// (including Enter/Space) and the primitive trigger's ArrowDown/ArrowUp dropdown keys are
/// suppressed; the
/// long press waits <see cref="ContextMenuState.LongPressMs"/> (500&nbsp;ms) and is cancelled
/// by pointerup/pointercancel/pointerleave only; Kobalte also cancels on pointer movement;
/// the right-click handler always prevents the browser menu (there is no consumer handler to
/// opt out through <c>preventDefault</c>); submenu placement is as on
/// <see cref="DropdownMenu"/> and the submenu pointer grace area is ported (see
/// <see cref="SubmenuCoordinator.GraceMs"/>), while sub triggers omit <c>aria-controls</c>
/// because the nested primitive's content id cannot be read or set; <c>Portal</c>,
/// <c>Arrow</c>, item label/description/icon parts, <c>modal</c> and indeterminate checkbox
/// items are deferred as on <see cref="DropdownMenu"/>, and there is no <c>as</c> polymorphism
/// (library-wide v1 decision). A part used outside a <see cref="ContextMenu"/> throws this
/// context's error (<c>No value provided for context 'NetWasm.UI.BareComponents.ContextMenu'</c>).
/// </para>
/// </remarks>
public sealed class ContextMenu : Component
{
    /// <summary>The controlled open state, owned by the caller. Leave it null (the default) to let the menu keep its own.</summary>
    public Signal<bool>? Open { get; set; }

    /// <summary>The initial open state when <see cref="Open"/> is not set.</summary>
    public bool DefaultOpen { get; set; }

    /// <summary>Called with the new state when the user opens or closes the menu; never when the caller writes <see cref="Open"/>.</summary>
    public Action<bool>? OnOpenChange { get; set; }

    /// <summary>The menu's parts: a <see cref="ContextMenuTrigger"/> and a <see cref="ContextMenuContent"/>.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var state = new ContextMenuState(Open ?? new Signal<bool>(DefaultOpen), OnOpenChange);
        Provide(ContextMenuState.Context, state);
        OnCleanup(state.CancelLongPress);
        return new NetWasm.UI.Primitives.Menu
        {
            // The shared signal is passed as Open, so DefaultOpen is already reflected in it;
            // the primitive's own callback re-enters through PrimitiveChanged (adopt and report once).
            Open = state.OpenSignal,
            OnOpenChange = state.PrimitiveChanged,
            Attributes = Part.WithSlot("context-menu", Attributes),
            ChildContent = ChildContent,
        }.Render();
    }
}

/// <summary>
/// The area that opens the <see cref="ContextMenu"/>: the menu primitive's trigger button with
/// the context-menu gestures added through its forwarded attributes: <c>contextmenu</c> (right
/// click) anchors the menu at the event's <c>clientX</c>/<c>clientY</c>, opens it and prevents
/// the browser menu where possible; the ContextMenu key and Shift+F10 anchor it at this area's
/// top-left corner and open it; a touch or pen press anchors it at the press point and opens it
/// after <see cref="ContextMenuState.LongPressMs"/>, cancelled by releasing, cancelling or
/// leaving the trigger. Plain clicks are swallowed: the click's default action (the button's
/// native <c>popovertarget</c> toggle) is prevented and it never reaches the primitive menu
/// trigger's click handler, so neither a plain left click nor the click that follows a
/// right-click, long-press, Enter/Space activation or the trigger's other keys opens or closes
/// the menu. Caller handlers for <c>contextmenu</c> and pointer events still run alongside the
/// part's listeners: both are attached. The trigger's capture-phase click and keydown
/// suppression stops the event's bubble path, so delegated handlers for those two events
/// (including the primitive menu trigger's and a caller's click/keydown handler on the
/// trigger) do not run. Must be used inside a <see cref="ContextMenu"/>
/// (using it outside throws the context error).
/// </summary>
/// <remarks>
/// <para>
/// Point anchoring (Kobalte's virtual anchor rect, ported): the primitive places its panel next
/// to its trigger element's rect and that rect is all it will read, so beside the visible trigger
/// button this part renders a second, invisible primitive trigger button
/// (<c>data-slot="context-menu-anchor"</c>) as a zero-size element fixed at the anchor point.
/// Its inline style is functional positioning for the primitive's placement engine (the same
/// reason the primitive's own panels are placed by style), not visual styling: it has no size,
/// no pointer events, <c>aria-hidden="true"</c> and <c>tabindex="-1"</c>, and the visible button
/// keeps every gesture, ARIA attribute and the caller's attributes. The primitive gives both
/// buttons the same trigger id; the visible one comes first in the document, so the content's
/// <c>aria-labelledby</c> still resolves to it. Because the primitive restores focus to its
/// anchor on close, <see cref="ContextMenuState.RestoreTriggerFocusIfAnchored"/> moves that
/// focus on to the visible trigger, so focus never lands on the invisible element.
/// </para>
/// <para>
/// Deviations from Kobalte: Kobalte's trigger is a <c>&lt;div&gt;</c> whose left click does
/// nothing; the primitive's fixed element is a <c>&lt;button&gt;</c>, so the trigger installs a
/// capture-phase <c>click</c> listener that calls <c>preventDefault()</c> and stops the click
/// from bubbling (preventing the button's native <c>popovertarget</c> toggle and the
/// primitive menu trigger's click toggle) and a capture-phase <c>keydown</c> handler that
/// stops the primitive trigger's ArrowDown/ArrowUp/Enter/Space menu keys. Only right click
/// (<c>contextmenu</c>), a touch/pen long press, the ContextMenu key and Shift+F10 open the
/// menu, as in Kobalte. <see cref="Disabled"/> sets the native <c>disabled</c> attribute and
/// <c>data-disabled</c>: while disabled the gestures are inert and the browser's own context
/// menu is left alone. There is no consumer <c>contextmenu</c> handler prop and no
/// <c>-webkit-touch-callout</c> suppression (the long-press timer is the simple version
/// described on <see cref="ContextMenu"/>).
/// </para>
/// </remarks>
public sealed class ContextMenuTrigger : Component
{
    /// <summary>Whether the trigger is disabled: the native <c>disabled</c> attribute and <c>data-disabled</c> are published, and right-click, keyboard and long-press opening are inert.</summary>
    public Prop<bool> Disabled { get; set; } = false;

    /// <summary>The trigger area's content.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var state = Use(ContextMenuState.Context);
        var disabled = Disabled;
        var own = new Content[]
        {
            Attr("disabled", () => disabled.Value ? "" : null),
            DataState.Disabled(() => disabled.Value),
            On("contextmenu", e =>
            {
                if (!disabled.Value)
                {
                    state.ContextMenuOpened(e.ClientX, e.ClientY);
                }
            }, ListenerFlags.PreventDefault),
            On("pointerdown", e => state.PointerDown(e.PointerType == "touch" || e.PointerType == "pen", disabled.Value, e.ClientX, e.ClientY)),
            On("pointerup", () => state.PointerReleased()),
            On("pointercancel", () => state.PointerReleased()),
            On("pointerleave", () => state.PointerReleased()),

            // Swallow every click before the primitive menu trigger's delegated click handler
            // sees it: preventDefault cancels the button's native popovertarget toggle and
            // stopping propagation keeps the primitive from toggling the menu, so a plain left
            // click (and the synthetic click from Enter/Space, or the click that follows a
            // right-click/long press) does nothing.
            On("click", () => { }, ListenerFlags.Capture | ListenerFlags.PreventDefault | ListenerFlags.StopPropagation),

            // Handle only the context-menu keys and stop the primitive menu trigger's delegated
            // keydown handler from opening on ArrowDown/ArrowUp/Enter/Space.
            On("keydown", e => state.KeyDown(e.Key, e.Shift, disabled.Value), ListenerFlags.Capture | ListenerFlags.StopPropagation),
        };
        var merged = new Content[own.Length + Attributes.Length + 1];
        merged[0] = Part.Slot("context-menu-trigger");
        Array.Copy(own, 0, merged, 1, own.Length);
        Array.Copy(Attributes, 0, merged, 1 + own.Length, Attributes.Length);
        var visible = new NetWasm.UI.Primitives.MenuTrigger
        {
            Attributes = merged,
            ChildContent = ChildContent,
        }.Render();
        if (visible is Element visibleElement)
        {
            state.VisibleTriggerElement = visibleElement;
            OnCleanup(() =>
            {
                if (ReferenceEquals(state.VisibleTriggerElement, visibleElement))
                {
                    state.VisibleTriggerElement = null;
                }
            });
        }

        // The invisible anchor the primitive places its panel from: a second primitive trigger
        // button, zero-size and fixed at the anchor point (see the class remarks). It is built
        // second, so it is the element the primitive's state records as its trigger; it receives
        // no gestures (pointer-events:none, not tabbable, hidden from assistive technology).
        var anchor = new NetWasm.UI.Primitives.MenuTrigger
        {
            Attributes =
            [
                Part.Slot("context-menu-anchor"),
                Attr("aria-hidden", "true"),
                Attr("tabindex", "-1"),
                Attr("style", () => state.AnchorStyle()),
            ],
        }.Render();
        if (anchor is Element anchorElement)
        {
            state.AnchorElement = anchorElement;
            OnCleanup(() =>
            {
                if (ReferenceEquals(state.AnchorElement, anchorElement))
                {
                    state.AnchorElement = null;
                }
            });
        }

        // display:contents, like the menu primitive's own root: the wrapper adds no layout box,
        // so the visible area lays out exactly as the caller's classes say.
        return Div(
            Attr("style", "display:contents"),
            (Content)visible,
            (Content)anchor);
    }
}

/// <summary>
/// The menu (<c>role="menu"</c>), labelled by the <see cref="ContextMenuTrigger"/>: a native
/// <c>popover="auto"</c> element placed at the anchor point (the pointer, or the trigger's
/// top-left corner for a keyboard opening; see <see cref="ContextMenuTrigger"/>) according to
/// the placement props below, publishing <c>data-state="open"|"closed"</c>,
/// <c>data-side</c>/<c>data-align</c> (where the primitive's collision handling put it) and
/// <c>data-anchor-x</c>/<c>data-anchor-y</c> (the anchor point in viewport pixels; absent until
/// a gesture anchors an opening). It stays in the DOM while closed (hidden by the browser as a
/// closed popover). Must be used inside a <see cref="ContextMenu"/> (using it outside throws
/// the context error).
/// </summary>
/// <remarks>
/// Deviations from Kobalte: the placement props are separate <c>Side</c>/<c>Align</c> strings
/// (the primitive's) instead of Kobalte's <c>placement</c> string, with the same defaults
/// Kobalte merges in (<c>right-start</c>, <c>gutter</c> 2 as <see cref="SideOffset"/> and
/// <c>shift</c> 2 as <see cref="AlignOffset"/>); its <c>id</c> is generated by the primitive so
/// the trigger can point at it, and there are no
/// <c>onOpenAutoFocus</c>/<c>onCloseAutoFocus</c>/<c>onInteractOutside</c>/<c>onEscapeKeyDown</c>
/// handler props.
/// </remarks>
public sealed class ContextMenuContent : Component
{
    /// <summary>The side of the anchor point to place the menu on: <c>right</c> (default, as in Kobalte), <c>bottom</c>, <c>top</c> or <c>left</c>.</summary>
    public string Side { get; set; } = "right";

    /// <summary>How to line the menu up with the anchor point along that side: <c>start</c> (default; left or top edges), <c>center</c> or <c>end</c> (right or bottom edges).</summary>
    public string Align { get; set; } = "start";

    /// <summary>The gap between the anchor point and the menu, in pixels (Kobalte's <c>gutter</c>; default 2).</summary>
    public double SideOffset { get; set; } = 2;

    /// <summary>Moves the menu along the side, in pixels, away from the aligned edge (Kobalte's <c>shift</c>; default 2).</summary>
    public double AlignOffset { get; set; } = 2;

    /// <summary>The distance to keep from the viewport edges when avoiding collisions, in pixels.</summary>
    public double CollisionPadding { get; set; }

    /// <summary>Flips the menu to the other side and shifts it to stay in the viewport. On by default.</summary>
    public bool AvoidCollisions { get; set; } = true;

    /// <summary>The menu's items: <see cref="ContextMenuItem"/>s, <see cref="ContextMenuSub"/>s, checkbox and radio items, labels, groups and separators.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var state = Use(ContextMenuState.Context);
        Provide(MenuSubState.CoordinatorContext, state.Coordinator);
        OnCleanup(state.Coordinator.ClearGrace);
        var own = new Content[]
        {
            Attr("data-anchor-x", () => state.AnchorXText()),
            Attr("data-anchor-y", () => state.AnchorYText()),
            On("pointermove", e => state.Coordinator.TrackPointerMove(e)),

            // The primitive's panel restores focus to its (invisible) anchor when the browser
            // closes it; its own beforetoggle handler runs first (it is registered on the panel
            // before these attributes), so this moves that focus on to the visible trigger.
            On("beforetoggle", e =>
            {
                if (e.NewState == "closed")
                {
                    state.RestoreTriggerFocusIfAnchored();
                }
            }),
        };
        var merged = new Content[own.Length + Attributes.Length + 1];
        Array.Copy(own, 0, merged, 0, own.Length);
        merged[own.Length] = Part.Slot("context-menu-content");
        Array.Copy(Attributes, 0, merged, own.Length + 1, Attributes.Length);
        return new NetWasm.UI.Primitives.MenuContent
        {
            Side = Side,
            Align = Align,
            SideOffset = SideOffset,
            AlignOffset = AlignOffset,
            CollisionPadding = CollisionPadding,
            AvoidCollisions = AvoidCollisions,
            Attributes = merged,
            ChildContent = ChildContent,
        }.Render();
    }
}

/// <summary>
/// A submenu of the context menu (Kobalte's <c>ContextMenu.Sub</c>, ported from its
/// <c>Menu.Sub</c>): it contains a <see cref="ContextMenuSubTrigger"/> row of the parent
/// menu and a <see cref="ContextMenuSubContent"/> panel that opens next to that row. Only
/// one submenu of a content is open at a time; closing the parent closes it; a selection
/// inside it closes the whole menu tree unless the item sets <c>KeepOpen</c>. Must be used
/// inside a <see cref="ContextMenuContent"/> (using it outside throws).
/// </summary>
/// <remarks>
/// Controlled and uncontrolled follow the library's ownable-state convention: <see cref="Open"/>
/// is the caller's signal when given one, otherwise the submenu keeps its own state seeded
/// from <see cref="DefaultOpen"/>; <see cref="OnOpenChange"/> reports only user changes,
/// never one the caller made by writing the signal. State is published as <c>data-state</c>
/// plus Kobalte's <c>data-expanded</c>/<c>data-closed</c> pair on the wrapper element.
/// </remarks>
public sealed class ContextMenuSub : Component
{
    /// <summary>The controlled open state, owned by the caller. Leave it null (the default) to let the submenu keep its own.</summary>
    public Signal<bool>? Open { get; set; }

    /// <summary>The initial open state when <see cref="Open"/> is not set.</summary>
    public bool DefaultOpen { get; set; }

    /// <summary>Called with the new state when the user opens or closes the submenu; never when the caller writes <see cref="Open"/>.</summary>
    public Action<bool>? OnOpenChange { get; set; }

    /// <summary>The submenu's parts: a <see cref="ContextMenuSubTrigger"/> and a <see cref="ContextMenuSubContent"/>.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var flavour = Use(ContextMenuState.Context);
        var state = MenuSubmenu.CreateState(
            Open ?? new Signal<bool>(DefaultOpen),
            OnOpenChange,
            MenuSubState.CoordinatorContext.Use(),
            () => flavour.OpenSignal.Value,
            flavour.CloseTreeFromSubmenu);
        return Div(
            Part.Slot("context-menu-sub"),
            DataState.State(() => state.OpenSignal.Value),
            DataState.Expanded(() => state.OpenSignal.Value),
            Splat(Attributes, baseStyle: "display:contents"),
            ChildContent is null ? Spread() : ChildContent);
    }
}

/// <summary>
/// The row of the parent menu that opens a <see cref="ContextMenuSub"/> (Kobalte's
/// <c>ContextMenu.SubTrigger</c>): the parent menu's primitive item, so it takes part in
/// the parent's arrow navigation, highlight and <see cref="TextValue"/> typeahead, carrying
/// <c>aria-haspopup="menu"</c>, reactive <c>aria-expanded</c> and <c>data-state="open"|"closed"</c>.
/// Click, Enter/Space and ArrowRight open the submenu on its first enabled item; hovering with
/// the mouse opens it after <see cref="MenuSubState.HoverOpenMs"/> without moving focus into
/// it; moving focus or the pointer to another parent item closes it unless the pointer is in
/// the grace area while travelling diagonally from this trigger to the open submenu panel
/// (Kobalte's pointer grace area, ported). Must be used inside a
/// <see cref="ContextMenuSub"/> (using it outside throws).
/// </summary>
/// <remarks>
/// Deviations from Kobalte: the sub trigger omits <c>aria-controls</c> because the nested
/// primitive overwrites the content panel's generated id and the core cannot read or set it
/// (the panel's <c>aria-labelledby</c> at the trigger still names it); placement is local as
/// on <see cref="DropdownMenuSubTrigger"/>.
/// </remarks>
public sealed class ContextMenuSubTrigger : Component
{
    /// <summary>Disables the trigger: it cannot open the submenu, and the parent's arrow keys and typeahead skip it (<c>aria-disabled</c>, <c>data-disabled</c>).</summary>
    public Prop<bool> Disabled { get; set; } = false;

    /// <summary>The trigger's text for the parent menu's typeahead.</summary>
    public string? TextValue { get; set; }

    /// <summary>The trigger's content (its label, and any chevron or shortcut hint as plain markup).</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        _ = Use(ContextMenuState.Context);
        var state = Use(MenuSubState.Context);
        return MenuSubmenu.RenderTrigger(state, Disabled, TextValue, "context-menu-sub-trigger", Attributes, ChildContent, registerTopItem: null);
    }
}

/// <summary>
/// The submenu panel (<c>role="menu"</c>, labelled by the <see cref="ContextMenuSubTrigger"/>):
/// a nested menu primitive content placed next to the sub trigger row according to the
/// placement props (right/start by default, as in Kobalte), publishing
/// <c>data-state="open"|"closed"</c> plus <c>data-side</c>/<c>data-align</c>. It stays in
/// the DOM while closed (hidden by the browser as a closed popover). ArrowUp/ArrowDown,
/// Home/End, typeahead and selection run through the nested primitive; ArrowLeft and
/// Escape close it and return focus to the trigger (Escape again then closes the parent);
/// a selection closes the whole tree unless the item sets <c>KeepOpen</c>. Must be used
/// inside a <see cref="ContextMenuSub"/> (using it outside throws).
/// </summary>
/// <remarks>
/// Deviations from Kobalte: as on <see cref="DropdownMenuSubContent"/>: placement is
/// computed locally next to the trigger row (the primitive cannot anchor to a row),
/// the props are separate <c>Side</c>/<c>Align</c> strings, and the primitive-generated
/// content <c>id</c> cannot be read or set, so the sub trigger omits <c>aria-controls</c>.
/// </remarks>
public sealed class ContextMenuSubContent : Component
{
    /// <summary>The side of the sub trigger row to place the submenu on: <c>right</c> (default), <c>left</c>, <c>top</c> or <c>bottom</c>.</summary>
    public string Side { get; set; } = "right";

    /// <summary>How to line the submenu up with the row along that side: <c>start</c> (default), <c>center</c> or <c>end</c>.</summary>
    public string Align { get; set; } = "start";

    /// <summary>The gap between the row and the submenu, in pixels.</summary>
    public double SideOffset { get; set; }

    /// <summary>Moves the submenu along the side, in pixels, away from the aligned edge.</summary>
    public double AlignOffset { get; set; }

    /// <summary>The distance to keep from the viewport edges when avoiding collisions, in pixels.</summary>
    public double CollisionPadding { get; set; }

    /// <summary>Flips the submenu to the other side and shifts it to stay in the viewport. On by default.</summary>
    public bool AvoidCollisions { get; set; } = true;

    /// <summary>The submenu's items.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        _ = Use(ContextMenuState.Context);
        var state = Use(MenuSubState.Context);
        return MenuSubmenu.RenderContent(state, "context-menu-sub-content", Side, Align, SideOffset, AlignOffset, CollisionPadding, AvoidCollisions, Attributes, ChildContent, contentKeyDown: null);
    }
}

/// <summary>
/// An item of the menu (<c>role="menuitem"</c>). Selected with a click, Enter or Space: it calls
/// <see cref="OnSelect"/> and closes the menu, unless <see cref="OnSelect"/> sets
/// <c>KeepOpen</c> on its argument. A disabled item cannot be selected and is skipped by the
/// arrow keys and typeahead. Must be used inside a <see cref="ContextMenu"/> (using it outside
/// throws the context error).
/// </summary>
/// <remarks>Deviation from Kobalte: the <c>closeOnSelect</c> prop is not exposed: the primitive always closes on selection unless <c>KeepOpen</c> is set.</remarks>
public sealed class ContextMenuItem : Component
{
    /// <summary>Called when the user selects the item. Set <c>KeepOpen</c> on the argument to keep the menu open after this selection.</summary>
    public Action<NetWasm.UI.Primitives.MenuSelectEventArgs>? OnSelect { get; set; }

    /// <summary>Disables the item: it cannot be selected, and the arrow keys and typeahead skip it (<c>aria-disabled</c>, <c>data-disabled</c>).</summary>
    public Prop<bool> Disabled { get; set; } = false;

    /// <summary>The item's text for typeahead: typing moves to the next item whose text starts with what was typed (ASCII case and leading white space ignored). Items without it are skipped by typeahead.</summary>
    public string? TextValue { get; set; }

    /// <summary>The item's content (its label, an optional <see cref="ContextMenuShortcut"/> and any icons or descriptions as plain markup).</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        _ = Use(ContextMenuState.Context);
        var sub = MenuSubState.ItemRegistryContext.Use();
        var disabled = Disabled;
        var node = new NetWasm.UI.Primitives.MenuItem
        {
            OnSelect = MenuSubmenu.WrapSelect(OnSelect, sub),
            Disabled = Disabled,
            TextValue = TextValue,
            Attributes = MenuSubmenu.ItemAttributes("context-menu-item", Attributes, MenuSubState.CoordinatorContext.Use()),
            ChildContent = ChildContent,
        }.Render();
        if (node is Element element)
        {
            MenuSubmenu.RegisterItem(sub, element, () => disabled.Value);
        }

        return node;
    }
}

/// <summary>
/// An item that toggles (<c>role="menuitemcheckbox"</c>, <c>aria-checked</c>,
/// <c>data-state="checked"</c> or <c>"unchecked"</c>). Selecting it toggles it and closes the
/// menu, unless <see cref="OnSelect"/> sets <c>KeepOpen</c>. Show the check with a
/// <see cref="ContextMenuItemIndicator"/> or with the published state. Must be used inside a
/// <see cref="ContextMenu"/> (using it outside throws the context error).
/// </summary>
/// <remarks>
/// Deviations from Kobalte: Kobalte's checkbox item stays open on selection by default; here
/// the primitive closes it, so set <c>KeepOpen</c> in <see cref="OnSelect"/> to keep the menu
/// open, and there is no indeterminate state.
/// </remarks>
public sealed class ContextMenuCheckboxItem : Component
{
    /// <summary>The checked state, owned by the caller. Leave it null (the default) to let the item keep its own.</summary>
    public Signal<bool>? Checked { get; set; }

    /// <summary>The initial checked state when <see cref="Checked"/> is not set.</summary>
    public bool DefaultChecked { get; set; }

    /// <summary>Called with the new state when the user toggles the item; never when the caller writes <see cref="Checked"/>.</summary>
    public Action<bool>? OnCheckedChange { get; set; }

    /// <summary>Called when the user selects the item, before it toggles. Set <c>KeepOpen</c> on the argument to keep the menu open after this selection.</summary>
    public Action<NetWasm.UI.Primitives.MenuSelectEventArgs>? OnSelect { get; set; }

    /// <summary>Disables the item: it cannot be selected, and the arrow keys and typeahead skip it (<c>aria-disabled</c>, <c>data-disabled</c>).</summary>
    public Prop<bool> Disabled { get; set; } = false;

    /// <summary>The item's text for typeahead: typing moves to the next item whose text starts with what was typed (ASCII case and leading white space ignored). Items without it are skipped by typeahead.</summary>
    public string? TextValue { get; set; }

    /// <summary>The item's content (label, a <see cref="ContextMenuItemIndicator"/> and any icons as plain markup).</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        _ = Use(ContextMenuState.Context);
        var sub = MenuSubState.ItemRegistryContext.Use();
        var disabled = Disabled;
        var node = new NetWasm.UI.Primitives.MenuCheckboxItem
        {
            Checked = Checked,
            DefaultChecked = DefaultChecked,
            OnCheckedChange = OnCheckedChange,
            OnSelect = MenuSubmenu.WrapSelect(OnSelect, sub),
            Disabled = Disabled,
            TextValue = TextValue,
            Attributes = MenuSubmenu.ItemAttributes("context-menu-checkbox-item", Attributes, MenuSubState.CoordinatorContext.Use()),
            ChildContent = ChildContent,
        }.Render();
        if (node is Element element)
        {
            MenuSubmenu.RegisterItem(sub, element, () => disabled.Value);
        }

        return node;
    }
}

/// <summary>
/// A group of <see cref="ContextMenuRadioItem"/>s (<c>role="group"</c>) of which one is checked.
/// Give it an accessible name with <c>aria-label</c> or <c>aria-labelledby</c> when the menu has
/// more than one group. Must be used inside a <see cref="ContextMenu"/> (using it outside throws
/// the context error).
/// </summary>
/// <remarks>Deviation from Kobalte: the group's <c>disabled</c> prop is not exposed; disable individual items instead.</remarks>
public sealed class ContextMenuRadioGroup : Component
{
    /// <summary>The checked item's value, owned by the caller. Leave it null (the default) to let the group keep its own.</summary>
    public Signal<string>? Value { get; set; }

    /// <summary>The initially checked value when <see cref="Value"/> is not set. Empty for none.</summary>
    public string DefaultValue { get; set; } = "";

    /// <summary>Called with the new value when the user checks another item; never when the caller writes <see cref="Value"/>, and not when the already-checked item is selected again.</summary>
    public Action<string>? OnValueChange { get; set; }

    /// <summary>The group's radio items.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        _ = Use(ContextMenuState.Context);
        return new NetWasm.UI.Primitives.MenuRadioGroup
        {
            Value = Value,
            DefaultValue = DefaultValue,
            OnValueChange = OnValueChange,
            Attributes = Part.WithSlot("context-menu-radio-group", Attributes),
            ChildContent = ChildContent,
        }.Render();
    }
}

/// <summary>
/// An item of a <see cref="ContextMenuRadioGroup"/> (<c>role="menuitemradio"</c>,
/// <c>aria-checked</c>, <c>data-state="checked"</c> or <c>"unchecked"</c>). Selecting it checks it
/// and closes the menu, unless <see cref="OnSelect"/> sets <c>KeepOpen</c>. Must be used inside
/// a <see cref="ContextMenuRadioGroup"/> (using it outside one throws the primitive's context
/// error).
/// </summary>
/// <remarks>Deviation from Kobalte: Kobalte's radio item stays open on selection by default; here the primitive closes it, so set <c>KeepOpen</c> in <see cref="OnSelect"/>.</remarks>
public sealed class ContextMenuRadioItem : Component
{
    /// <summary>The value the group gets when this item is checked.</summary>
    public string Value { get; set; } = "";

    /// <summary>Called when the user selects the item, before it is checked. Set <c>KeepOpen</c> on the argument to keep the menu open after this selection.</summary>
    public Action<NetWasm.UI.Primitives.MenuSelectEventArgs>? OnSelect { get; set; }

    /// <summary>Disables the item: it cannot be selected, and the arrow keys and typeahead skip it (<c>aria-disabled</c>, <c>data-disabled</c>).</summary>
    public Prop<bool> Disabled { get; set; } = false;

    /// <summary>The item's text for typeahead: typing moves to the next item whose text starts with what was typed (ASCII case and leading white space ignored). Items without it are skipped by typeahead.</summary>
    public string? TextValue { get; set; }

    /// <summary>The item's content (label and a <see cref="ContextMenuItemIndicator"/>).</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        _ = Use(ContextMenuState.Context);
        var sub = MenuSubState.ItemRegistryContext.Use();
        var disabled = Disabled;
        var node = new NetWasm.UI.Primitives.MenuRadioItem
        {
            Value = Value,
            OnSelect = MenuSubmenu.WrapSelect(OnSelect, sub),
            Disabled = Disabled,
            TextValue = TextValue,
            Attributes = MenuSubmenu.ItemAttributes("context-menu-radio-item", Attributes, MenuSubState.CoordinatorContext.Use()),
            ChildContent = ChildContent,
        }.Render();
        if (node is Element element)
        {
            MenuSubmenu.RegisterItem(sub, element, () => disabled.Value);
        }

        return node;
    }
}

/// <summary>
/// Shows its content only while the <see cref="ContextMenuCheckboxItem"/> or
/// <see cref="ContextMenuRadioItem"/> it is in is checked: a <c>span</c> with
/// <c>aria-hidden="true"</c> (the item's <c>aria-checked</c> already tells assistive technology)
/// and <c>data-state</c>, hidden while unchecked. Must be used inside a checked-state item
/// (using it outside one throws the primitive's context error).
/// </summary>
public sealed class ContextMenuItemIndicator : Component
{
    /// <summary>The indicator's content (the check mark glyph).</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        _ = Use(ContextMenuState.Context);
        return new NetWasm.UI.Primitives.MenuItemIndicator
        {
            Attributes = Part.WithSlot("context-menu-item-indicator", Attributes),
            ChildContent = ChildContent,
        }.Render();
    }
}

/// <summary>
/// A label for a part of the menu. Not focusable; to name a <see cref="ContextMenuGroup"/>,
/// give the label an <c>id</c> attribute and the group <c>aria-labelledby</c>. Must be used
/// inside a <see cref="ContextMenu"/> (using it outside throws the context error).
/// </summary>
public sealed class ContextMenuLabel : Component
{
    /// <summary>The label's text/content.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        _ = Use(ContextMenuState.Context);
        return new NetWasm.UI.Primitives.MenuLabel
        {
            Attributes = Part.WithSlot("context-menu-label", Attributes),
            ChildContent = ChildContent,
        }.Render();
    }
}

/// <summary>
/// Groups related items (<c>role="group"</c>). Must be used inside a <see cref="ContextMenu"/>
/// (using it outside throws the context error).
/// </summary>
public sealed class ContextMenuGroup : Component
{
    /// <summary>The grouped items.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        _ = Use(ContextMenuState.Context);
        return new NetWasm.UI.Primitives.MenuGroup
        {
            Attributes = Part.WithSlot("context-menu-group", Attributes),
            ChildContent = ChildContent,
        }.Render();
    }
}

/// <summary>
/// A line between items (<c>role="separator"</c>, <c>aria-orientation="horizontal"</c>). Must be
/// used inside a <see cref="ContextMenu"/> (using it outside throws the context error).
/// </summary>
public sealed class ContextMenuSeparator : Component
{
    protected override Node Build()
    {
        _ = Use(ContextMenuState.Context);
        return new NetWasm.UI.Primitives.MenuSeparator
        {
            Attributes = Part.WithSlot("context-menu-separator", Attributes),
        }.Render();
    }
}

/// <summary>
/// A keyboard-shortcut hint inside an item: a plain <c>span</c> with
/// <c>aria-hidden="true"</c>: the hint is visual only, and the item's own label is what
/// assistive technology reads. The primitive has no shortcut part, so this is markup only, with
/// no behavior. Must be used inside a <see cref="ContextMenu"/> (using it outside throws the
/// context error).
/// </summary>
public sealed class ContextMenuShortcut : Component
{
    /// <summary>The shortcut hint (for example <c>⌘N</c> or <c>Ctrl+S</c>).</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        _ = Use(ContextMenuState.Context);
        return Span(
            Attr("aria-hidden", "true"),
            Part.Slot("context-menu-shortcut"),
            Splat(Attributes),
            ChildContent is null ? Spread() : ChildContent);
    }
}
