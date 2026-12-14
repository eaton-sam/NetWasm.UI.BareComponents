using System;
using NetWasm.UI;
using NetWasm.UI.BareComponents.Internal;
using NetWasm.UI.Reactive;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents;

/// <summary>
/// What the parts of a <see cref="HoverCard"/> share: the open signal the popover primitive
/// drives, the caller's change callback, the open/close delays and the pending hover timers.
/// Internal: callers talk to the parts only, and a hover-card part used outside a
/// <see cref="HoverCard"/> throws when it reads this context.
/// </summary>
internal sealed class HoverCardState
{
    /// <summary>The context the <see cref="HoverCard"/> root provides and its parts read.</summary>
    public static readonly Context<HoverCardState> Context = new("NetWasm.UI.BareComponents.HoverCard");

    private readonly Signal<bool> open;
    private readonly Action<bool>? onOpenChange;
    private IDisposable? openTimer;
    private IDisposable? closeTimer;
    private bool pointerOnTrigger;
    private bool pointerOnContent;
    private bool focusedTrigger;
    private bool focusedContent;

    /// <summary>Creates the shared hover-card state.</summary>
    /// <param name="open">The open signal handed to the popover primitive (the caller's, or one seeded from <see cref="HoverCard.DefaultOpen"/>).</param>
    /// <param name="onOpenChange">The caller's change callback, fired only for user changes.</param>
    /// <param name="openDelay">How long the pointer rests on the trigger before the card opens, in milliseconds.</param>
    /// <param name="closeDelay">How long after the pointer and focus leave the trigger and content before the card closes, in milliseconds.</param>
    public HoverCardState(Signal<bool> open, Action<bool>? onOpenChange, int openDelay, int closeDelay)
    {
        this.open = open;
        this.onOpenChange = onOpenChange;
        OpenDelay = openDelay;
        CloseDelay = closeDelay;
    }

    /// <summary>How long the pointer rests on the trigger before the card opens, in milliseconds.</summary>
    public int OpenDelay { get; }

    /// <summary>How long after the pointer and focus leave the trigger and content before the card closes, in milliseconds.</summary>
    public int CloseDelay { get; }

    /// <summary>Whether the card is open (an untracked read, for event handlers).</summary>
    public bool IsOpen => open.Peek();

    /// <summary>The open signal shared with the popover primitive.</summary>
    public Signal<bool> OpenSignal => open;

    /// <summary>
    /// A user change from the hover intent logic: sets the state and reports it, if it is a
    /// change. The primitive is not re-entered — it shares the signal, so its views follow.
    /// </summary>
    /// <param name="value">The new open state.</param>
    public void SetOpen(bool value)
    {
        if (open.Peek() == value)
        {
            return;
        }

        CancelTimers();
        open.Value = value;
        onOpenChange?.Invoke(value);
    }

    /// <summary>
    /// Adopt a change the primitive already made and reported through its own callback (the
    /// trigger's click toggle, Escape or a light dismiss): the signal is already written, so
    /// this only cancels any pending hover timers and forwards the report to the caller.
    /// </summary>
    /// <param name="value">The state the primitive just set.</param>
    public void PrimitiveChanged(bool value)
    {
        CancelTimers();
        onOpenChange?.Invoke(value);
    }

    /// <summary>The pointer entered the trigger: cancel a pending close and schedule the delayed open.</summary>
    public void TriggerPointerEnter()
    {
        pointerOnTrigger = true;
        CancelCloseTimer();
        ScheduleOpenTimer();
    }

    /// <summary>The pointer left the trigger: cancel a pending open, and close once nothing else holds the card open.</summary>
    public void TriggerPointerLeave()
    {
        pointerOnTrigger = false;
        CancelOpenTimer();
        ScheduleCloseIfOutside();
    }

    /// <summary>The trigger got focus: open at once (no delay), superseding any pending timers.</summary>
    public void TriggerFocusIn()
    {
        focusedTrigger = true;
        CancelTimers();
        SetOpen(true);
    }

    /// <summary>The trigger lost focus: cancel a pending open, and close once nothing else holds the card open.</summary>
    public void TriggerFocusOut()
    {
        focusedTrigger = false;
        CancelOpenTimer();
        ScheduleCloseIfOutside();
    }

    /// <summary>The pointer entered the content: cancel a pending close, so the card stays open under the pointer.</summary>
    public void ContentPointerEnter()
    {
        pointerOnContent = true;
        CancelCloseTimer();
    }

    /// <summary>The pointer left the content: close once nothing else holds the card open.</summary>
    public void ContentPointerLeave()
    {
        pointerOnContent = false;
        ScheduleCloseIfOutside();
    }

    /// <summary>Focus moved into the content: cancel a pending close.</summary>
    public void ContentFocusIn()
    {
        focusedContent = true;
        CancelCloseTimer();
    }

    /// <summary>Focus left the content: close once nothing else holds the card open.</summary>
    public void ContentFocusOut()
    {
        focusedContent = false;
        ScheduleCloseIfOutside();
    }

    /// <summary>Cancels both pending timers (on teardown, and when the primitive itself changes the state).</summary>
    public void CancelTimers()
    {
        CancelOpenTimer();
        CancelCloseTimer();
    }

    private void ScheduleOpenTimer()
    {
        if (IsOpen || openTimer is not null)
        {
            return;
        }

        if (OpenDelay <= 0)
        {
            SetOpen(true);
            return;
        }

        openTimer = After(OpenDelay, () =>
        {
            openTimer = null;
            SetOpen(true);
        });
    }

    private void ScheduleCloseIfOutside()
    {
        if (pointerOnTrigger || pointerOnContent || focusedTrigger || focusedContent)
        {
            return;
        }

        CancelOpenTimer();
        if (!IsOpen || closeTimer is not null)
        {
            return;
        }

        if (CloseDelay <= 0)
        {
            SetOpen(false);
            return;
        }

        closeTimer = After(CloseDelay, () =>
        {
            closeTimer = null;
            SetOpen(false);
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
/// The root of a hover card (modeled on Kobalte's <c>HoverCard.Root</c>): a preview panel
/// anchored to its trigger, shown while the pointer rests on the trigger or the trigger has
/// focus. It is built on the <c>NwUi.Primitives.Popover</c> root — placement, top-layer
/// dismissal (Escape, outside click) and the dismiss-layer Escape stack all come from that
/// primitive; this root only adds the hover intent: <see cref="OpenDelay"/> before a hover
/// opens, <see cref="CloseDelay"/> after the pointer and focus have left both the trigger
/// and the content before it closes, and an immediate open on focus.
/// </summary>
/// <remarks>
/// <para>
/// Controlled and uncontrolled follow the library's ownable-state convention: <see cref="Open"/>
/// is the caller's signal when given one, otherwise the card keeps its own state seeded from
/// <see cref="DefaultOpen"/>; <see cref="OnOpenChange"/> reports only changes the user made
/// (hover intent, focus, the trigger's click toggle, Escape, an outside click), never one the
/// caller made by writing the signal. On a user change the signal is written too, so
/// <c>@bind-Open</c> tracks both directions. The delays are plain values read when the root
/// builds. Touch pointers are ignored by the hover intent (a tap still toggles through the
/// trigger's click, from the primitive).
/// </para>
/// <para>
/// Deviations from Kobalte: the trigger is the popover primitive's <c>&lt;button&gt;</c>
/// (<see cref="HoverCardTrigger"/>), not Kobalte's link — clicking it therefore toggles the
/// card (usually unreachable while the card is being hovered) instead of following a href;
/// focus opens immediately rather than after <c>openDelay</c> as in Kobalte; there is no
/// pointer safe-area polygon between trigger and content — leaving both schedules the close
/// after <see cref="CloseDelay"/>, and entering the content (or taking focus in it) cancels
/// that pending close, so moving slowly across a wide gap can still close the card; there is
/// no <c>Portal</c>, <c>forceMount</c> or <c>id</c> prop, and the placement props live on
/// <see cref="HoverCardContent"/> as separate <c>Side</c>/<c>Align</c> strings from the
/// primitive rather than on the root; <see cref="HoverCardContent"/>'s focus behaviour
/// defaults to off (see there) instead of the popover primitive's on; the content stays in
/// the DOM while closed (hidden by the browser as a closed popover) with
/// <c>data-state="closed"</c> instead of unmounting (not Kobalte's
/// <c>data-expanded</c>/<c>data-closed</c> pair); and there is no <c>as</c> polymorphism
/// (library-wide v1 decision). A part used outside a <see cref="HoverCard"/> throws this
/// context's error (<c>No value provided for context
/// 'NetWasm.UI.BareComponents.HoverCard'</c>).
/// </para>
/// </remarks>
public sealed class HoverCard : Component
{
    /// <summary>The controlled open state, owned by the caller. Leave it null (the default) to let the hover card keep its own.</summary>
    public Signal<bool>? Open { get; set; }

    /// <summary>The initial open state when <see cref="Open"/> is not set.</summary>
    public bool DefaultOpen { get; set; }

    /// <summary>Called with the new state when the user opens or closes the hover card — never when the caller writes <see cref="Open"/>.</summary>
    public Action<bool>? OnOpenChange { get; set; }

    /// <summary>How long the pointer rests on the trigger before the card opens, in milliseconds. 700 by default.</summary>
    public int OpenDelay { get; set; } = 700;

    /// <summary>How long after the pointer and focus leave the trigger and content before the card closes, in milliseconds. 300 by default.</summary>
    public int CloseDelay { get; set; } = 300;

    /// <summary>The hover card's parts: a <see cref="HoverCardTrigger"/> and a <see cref="HoverCardContent"/>.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var state = new HoverCardState(Open ?? new Signal<bool>(DefaultOpen), OnOpenChange, OpenDelay, CloseDelay);
        Provide(HoverCardState.Context, state);
        OnCleanup(state.CancelTimers);
        return new NetWasm.UI.Primitives.Popover
        {
            // The shared signal is passed as Open, so DefaultOpen is already reflected in it;
            // the primitive's own callback re-enters through PrimitiveChanged (cancel timers, forward the report).
            Open = state.OpenSignal,
            OnOpenChange = state.PrimitiveChanged,
            Attributes = Part.WithSlot("hover-card", Attributes),
            ChildContent = ChildContent,
        }.Render();
    }
}

/// <summary>
/// The trigger of a <see cref="HoverCard"/>: the popover primitive's button (which toggles on
/// click, and is the anchor the content is placed next to) plus the hover-intent handlers this
/// part adds through its forwarded attributes — <c>pointerenter</c>/<c>pointerleave</c> for the
/// delayed open and close (touch pointers ignored), and focus/blur (<c>focusin</c>/<c>focus</c>
/// and <c>focusout</c>/<c>blur</c>) for the immediate open on focus and the delayed close on
/// blur. A caller's own handlers for the same events still run: both listeners are attached.
/// Must be used inside a <see cref="HoverCard"/> (using it outside throws the context error).
/// </summary>
public sealed class HoverCardTrigger : Component
{
    /// <summary>The trigger's content (its label).</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var state = Use(HoverCardState.Context);
        var own = new Content[]
        {
            On("pointerenter", e =>
            {
                if (e.PointerType == "touch") return;
                state.TriggerPointerEnter();
            }),
            On("pointerleave", e =>
            {
                if (e.PointerType == "touch") return;
                state.TriggerPointerLeave();
            }),
            On("focusin", () => state.TriggerFocusIn()),
            On("focus", () => state.TriggerFocusIn()),
            On("focusout", e =>
            {
                if (!e.RelatedInside) state.TriggerFocusOut();
            }),
            On("blur", () => state.TriggerFocusOut()),
        };
        var merged = new Content[own.Length + Attributes.Length + 1];
        merged[0] = Part.Slot("hover-card-trigger");
        Array.Copy(own, 0, merged, 1, own.Length);
        Array.Copy(Attributes, 0, merged, 1 + own.Length, Attributes.Length);
        return new NetWasm.UI.Primitives.PopoverTrigger
        {
            Attributes = merged,
            ChildContent = ChildContent,
        }.Render();
    }
}

/// <summary>
/// The hover card panel (<c>role="dialog"</c>, non-modal): the popover primitive's content,
/// placed next to the <see cref="HoverCardTrigger"/> according to the placement props below,
/// publishing <c>data-state="open"|"closed"</c> plus <c>data-side</c>/<c>data-align</c>
/// telling where it actually ended up after collision handling. Moving the pointer into it
/// (or taking focus in it) cancels a pending close, so the preview can be read and used;
/// leaving it schedules the close after the root's <c>CloseDelay</c>. Give it an accessible
/// name with <c>aria-label</c> or <c>aria-labelledby</c>. It stays in the DOM while closed
/// (the browser hides a closed popover). Must be used inside a <see cref="HoverCard"/>
/// (using it outside throws the context error).
/// </summary>
/// <remarks>
/// Deviations from Kobalte and from <see cref="PopoverContent"/>: the placement props are
/// separate <c>Side</c>/<c>Align</c> strings (the primitive's) instead of Kobalte's single
/// composite <c>placement</c> plus <c>gutter</c>/<c>shift</c>/<c>flip</c> options on the root;
/// its <c>id</c> is generated by the primitive so the trigger can point at it (select the
/// panel by class or a <c>data-*</c> attribute instead); and <see cref="AutoFocus"/> defaults
/// to false here (the primitive's popover default is true) — a hover card is a preview the
/// pointer is resting on, so opening must not steal focus from wherever it is; keyboard users
/// tab into the content themselves, and moving focus in cancels a pending close.
/// </para>
/// <para>
/// Deferred accessibility item: the panel is <c>role="dialog"</c> because it composes
/// <see cref="PopoverContent"/>, while Kobalte's hover card carries no dialog role (the
/// primitive is non-modal, so no focus trap follows, but the role implies more than a
/// preview). Recommended override: splat a <c>role</c> caller attribute on the content —
/// for example <c>role="group"</c> when the preview is only a labelled grouping of
/// controls — which wins over the primitive's <c>dialog</c>; do that when a dialog role
/// would misdescribe the preview to assistive technology.
/// </para>
/// </remarks>
public sealed class HoverCardContent : Component
{
    /// <summary>The side of the trigger to place the panel on: <c>top</c>, <c>right</c>, <c>bottom</c> (default) or <c>left</c>.</summary>
    public string Side { get; set; } = "bottom";

    /// <summary>How to line the panel up with the trigger along that side: <c>start</c> (left or top edges), <c>center</c> (default) or <c>end</c> (right or bottom edges).</summary>
    public string Align { get; set; } = "center";

    /// <summary>The gap between the trigger and the panel, in pixels.</summary>
    public double SideOffset { get; set; }

    /// <summary>Moves the panel along the side, in pixels, away from the aligned edge.</summary>
    public double AlignOffset { get; set; }

    /// <summary>The distance to keep from the viewport edges when avoiding collisions, in pixels.</summary>
    public double CollisionPadding { get; set; }

    /// <summary>Flips the panel to the other side and shifts it to stay in the viewport. On by default.</summary>
    public bool AvoidCollisions { get; set; } = true;

    /// <summary>
    /// Moves focus to the first tabbable element in the panel (or the panel itself) when it
    /// opens. Off by default for a hover card (unlike <see cref="PopoverContent"/>), so a hover
    /// preview does not steal focus; turn it on only if the opening interaction should move
    /// focus in.
    /// </summary>
    public bool AutoFocus { get; set; }

    /// <summary>The panel's content: the preview markup.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var state = Use(HoverCardState.Context);
        var own = new Content[]
        {
            On("pointerenter", e =>
            {
                if (e.PointerType == "touch") return;
                state.ContentPointerEnter();
            }),
            On("pointerleave", e =>
            {
                if (e.PointerType == "touch") return;
                state.ContentPointerLeave();
            }),
            On("focusin", () => state.ContentFocusIn()),
            On("focusout", e =>
            {
                if (!e.RelatedInside) state.ContentFocusOut();
            }),
        };
        var merged = new Content[own.Length + Attributes.Length + 1];
        merged[0] = Part.Slot("hover-card-content");
        Array.Copy(own, 0, merged, 1, own.Length);
        Array.Copy(Attributes, 0, merged, 1 + own.Length, Attributes.Length);
        return new NetWasm.UI.Primitives.PopoverContent
        {
            Side = Side,
            Align = Align,
            SideOffset = SideOffset,
            AlignOffset = AlignOffset,
            CollisionPadding = CollisionPadding,
            AvoidCollisions = AvoidCollisions,
            AutoFocus = AutoFocus,
            Attributes = merged,
            ChildContent = ChildContent,
        }.Render();
    }
}
