using System;
using NetWasm.UI;
using NetWasm.UI.BareComponents.Internal;
using NetWasm.UI.Reactive;

namespace NetWasm.UI.BareComponents;

/// <summary>
/// The root of a compound popover (modeled on Kobalte's <c>Popover.Root</c>): a non-modal
/// panel anchored to its trigger, built on the <c>NwUi.Primitives.Popover</c> root — it wraps
/// that root, wires the open state through it and renders the trigger and content around it.
/// The content is a native <c>popover="auto"</c> element: the browser puts it in the top
/// layer, closes it on Escape and on a click outside, and keeps nested popovers open
/// together; C# places it next to the trigger (flipping and shifting to stay in the
/// viewport) from <see cref="PopoverContent"/>'s placement props.
/// </summary>
/// <remarks>
/// <para>
/// Controlled and uncontrolled follow the library's ownable-state convention: <see cref="Open"/>
/// is the caller's signal when given one, otherwise the popover keeps its own state seeded from
/// <see cref="DefaultOpen"/>; <see cref="OnOpenChange"/> reports only changes the user made
/// (trigger toggle, close button, Escape, light dismiss from an outside click), never one the
/// caller made by writing the signal. On a user change the primitive also writes the caller's
/// signal, so <c>@bind-Open</c> tracks both directions.
/// </para>
/// <para>
/// Deviations from Kobalte: there is no <c>Anchor</c> part — NwUi 0.21 has no separate anchor
/// part, so <see cref="PopoverTrigger"/> is the anchor the content is placed next to; there is
/// no <c>Portal</c> part either (the native popover is already in the top layer); there are no
/// <c>Title</c>/<c>Description</c> parts (give <see cref="PopoverContent"/> an accessible name
/// with <c>aria-label</c> or <c>aria-labelledby</c> attributes); the placement props live on
/// <see cref="PopoverContent"/> as separate <c>Side</c>/<c>Align</c> strings from the primitive
/// rather than one composite <c>placement</c> on the root; there is no <c>modal</c>,
/// <c>preventScroll</c>, <c>forceMount</c>, <c>translations</c> or <c>id</c> prop, and no
/// <c>onOpenAutoFocus</c>/<c>onCloseAutoFocus</c>/<c>onEscapeKeyDown</c>/outside-interaction
/// handler props on the content (the primitive does not expose them); the content stays in the
/// DOM while closed (hidden by the browser as a closed popover) with
/// <c>data-state="closed"</c> instead of unmounting; state is published as <c>data-state</c>
/// (not Kobalte's <c>data-expanded</c>/<c>data-closed</c> pair); and there is no <c>as</c>
/// polymorphism (library-wide v1 decision). A part used outside a <see cref="Popover"/> throws
/// the primitive's context error (<c>No value provided for context
/// 'NetWasm.UI.Primitives.Popover'</c>).
/// </para>
/// </remarks>
public sealed class Popover : Component
{
    /// <summary>The controlled open state, owned by the caller. Leave it null (the default) to let the popover keep its own.</summary>
    public Signal<bool>? Open { get; set; }

    /// <summary>The initial open state when <see cref="Open"/> is not set.</summary>
    public bool DefaultOpen { get; set; }

    /// <summary>Called with the new state when the user opens or closes the popover — never when the caller writes <see cref="Open"/>.</summary>
    public Action<bool>? OnOpenChange { get; set; }

    /// <summary>The popover's parts: a <see cref="PopoverTrigger"/> and a <see cref="PopoverContent"/>.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build() =>
        new NetWasm.UI.Primitives.Popover
        {
            Open = Open,
            DefaultOpen = DefaultOpen,
            OnOpenChange = OnOpenChange,
            Attributes = Part.WithSlot("popover", Attributes),
            ChildContent = ChildContent,
        }.Render();
}

/// <summary>
/// The button that opens and closes the <see cref="Popover"/> — and the anchor the content is
/// placed next to (there is no separate anchor part, see <see cref="Popover"/>): a native
/// <c>&lt;button&gt;</c> from the primitive, with <c>aria-haspopup="dialog"</c>, a reactive
/// <c>aria-expanded</c>, <c>aria-controls</c> and <c>popovertarget</c> pointing at the content,
/// plus <c>data-state</c>. Clicking it toggles the popover. Must be used inside a
/// <see cref="Popover"/> (using it outside throws the context error).
/// </summary>
public sealed class PopoverTrigger : Component
{
    /// <summary>The trigger's content (its label).</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build() =>
        new NetWasm.UI.Primitives.PopoverTrigger
        {
            Attributes = Part.WithSlot("popover-trigger", Attributes),
            ChildContent = ChildContent,
        }.Render();
}

/// <summary>
/// The popover panel (<c>role="dialog"</c>, non-modal): a native <c>popover="auto"</c> element
/// placed next to the <see cref="PopoverTrigger"/> according to the placement props below,
/// publishing <c>data-state="open"|"closed"</c> plus <c>data-side</c>/<c>data-align</c> telling
/// where it actually ended up after collision handling, and the primitive's CSS variables
/// (<c>--nwui-anchor-width</c>, <c>--nwui-anchor-height</c>, <c>--nwui-available-width</c>,
/// <c>--nwui-available-height</c>) for sizing it. Focus moves into it when it opens (see
/// <see cref="AutoFocus"/>) and back to the trigger when it closes with focus inside. Give it
/// an accessible name with <c>aria-label</c> or <c>aria-labelledby</c>. It stays in the DOM
/// while closed (the browser hides a closed popover). Must be used inside a
/// <see cref="Popover"/> (using it outside throws the context error).
/// </summary>
/// <remarks>
/// Deviations from Kobalte: the placement props are separate <c>Side</c>/<c>Align</c> strings
/// (the primitive's) instead of Kobalte's single composite <c>placement</c> plus
/// <c>gutter</c>/<c>shift</c>/<c>flip</c> options on the root; its <c>id</c> is generated by
/// the primitive so the trigger can point at it (a caller <c>id</c> attribute does not win —
/// select the panel by class or a <c>data-*</c> attribute instead); and there are no
/// <c>onOpenAutoFocus</c>/<c>onCloseAutoFocus</c>/<c>onEscapeKeyDown</c> handler props.
/// </remarks>
public sealed class PopoverContent : Component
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

    /// <summary>Moves focus to the first tabbable element in the panel (or the panel itself) when it opens. On by default.</summary>
    public bool AutoFocus { get; set; } = true;

    /// <summary>The panel's content: body markup and optionally a <see cref="PopoverClose"/>.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build() =>
        new NetWasm.UI.Primitives.PopoverContent
        {
            Side = Side,
            Align = Align,
            SideOffset = SideOffset,
            AlignOffset = AlignOffset,
            CollisionPadding = CollisionPadding,
            AvoidCollisions = AvoidCollisions,
            AutoFocus = AutoFocus,
            Attributes = Part.WithSlot("popover-content", Attributes),
            ChildContent = ChildContent,
        }.Render();
}

/// <summary>
/// A button that closes the <see cref="Popover"/> it is in (Kobalte's <c>CloseButton</c>,
/// named <see cref="PopoverClose"/> here): a native <c>&lt;button&gt;</c> from the primitive.
/// Must be used inside a <see cref="Popover"/> (using it outside throws the context error).
/// </summary>
public sealed class PopoverClose : Component
{
    /// <summary>The button's content (its label).</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build() =>
        new NetWasm.UI.Primitives.PopoverClose
        {
            Attributes = Part.WithSlot("popover-close", Attributes),
            ChildContent = ChildContent,
        }.Render();
}
