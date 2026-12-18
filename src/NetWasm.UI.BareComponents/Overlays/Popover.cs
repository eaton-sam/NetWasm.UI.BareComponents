using System;
using NetWasm.UI;
using NetWasm.UI.BareComponents.Internal;
using NetWasm.UI.Dom;
using NetWasm.UI.Reactive;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents;

/// <summary>
/// What the parts of a <see cref="Popover"/> share: the root id (the title and description ids
/// derive from it), which title/description parts are actually rendered (so the content can
/// compute reactive <c>aria-labelledby</c>/<c>aria-describedby</c>), the shared open signal,
/// and (for <see cref="PopoverAnchor"/>) the visible trigger, the real anchor element and the
/// hidden proxy trigger the primitive places the panel from. Internal: callers talk to the parts
/// only, and a part used outside a <see cref="Popover"/> throws when it reads this context.
/// </summary>
/// <remarks>
/// The title/description counts mirror <see cref="CardState"/>: a part leaving the tree (for
/// example through <c>@if</c>) drops its reference from the content. The anchor supports the
/// primitive's trigger-only placement without moving the visible trigger: beside it, a hidden
/// proxy trigger is kept fixed over the anchor element's measured rectangle, so the primitive
/// places the panel against the anchor's position and size.
/// </remarks>
internal sealed class PopoverState
{
    /// <summary>The context the <see cref="Popover"/> root provides and its parts read.</summary>
    public static readonly Context<PopoverState> Context = new("NetWasm.UI.BareComponents.Popover");

    private readonly Signal<int> titleCount = new(0);
    private readonly Signal<int> descriptionCount = new(0);
    private readonly Signal<bool> anchorProxyNeeded = new(false);
    private readonly Signal<string> anchorStyle = new(
        "position:fixed;left:0;top:0;width:0;height:0;padding:0;margin:0;border:0;opacity:0;pointer-events:none;overflow:hidden");

    /// <summary>Creates the shared state for one popover.</summary>
    /// <param name="id">The popover root's generated id; the title and description ids derive from it.</param>
    /// <param name="open">The open signal shared with the popover primitive.</param>
    public PopoverState(string id, Signal<bool> open)
    {
        Id = id;
        OpenSignal = open;
    }

    /// <summary>The popover root's id. The title and description ids derive from it.</summary>
    public string Id { get; }

    /// <summary>The generated title id: <see cref="Id"/> plus <c>-title</c>.</summary>
    public string TitleId => Id + "-title";

    /// <summary>The generated description id: <see cref="Id"/> plus <c>-description</c>.</summary>
    public string DescriptionId => Id + "-description";

    /// <summary>The open signal shared with the popover primitive.</summary>
    public Signal<bool> OpenSignal { get; }

    /// <summary>The visible trigger button, recorded by <see cref="PopoverTrigger"/> while it builds; null before it does (or after it leaves).</summary>
    public Element? VisibleTriggerElement { get; set; }

    /// <summary>The real anchor element, recorded by <see cref="PopoverAnchor"/> while it builds; null before it does (or after it leaves).</summary>
    public Element? AnchorElement { get; set; }

    /// <summary>The hidden proxy trigger the primitive places the panel from, recorded while it is built; null when no anchor was used.</summary>
    public Element? AnchorProxyElement { get; set; }

    /// <summary>Whether a <see cref="PopoverAnchor"/> has been rendered, so the hidden proxy trigger must exist (latched true).</summary>
    public bool NeedsAnchorProxy() => anchorProxyNeeded.Value;

    /// <summary>Whether a title part is currently rendered (tracked).</summary>
    public bool HasTitle => titleCount.Value > 0;

    /// <summary>Whether a description part is currently rendered (tracked).</summary>
    public bool HasDescription => descriptionCount.Value > 0;

    /// <summary>Records a rendered title part. Called by <see cref="PopoverTitle"/> while it builds; paired with <see cref="UnregisterTitle"/> on cleanup.</summary>
    public void RegisterTitle() => titleCount.Value = titleCount.Peek() + 1;

    /// <summary>Removes a title part's registration (on cleanup), so <see cref="AriaLabelledBy"/> stops referencing it.</summary>
    public void UnregisterTitle()
    {
        if (titleCount.Peek() > 0) titleCount.Value = titleCount.Peek() - 1;
    }

    /// <summary>Records a rendered description part. Called by <see cref="PopoverDescription"/> while it builds; paired with <see cref="UnregisterDescription"/> on cleanup.</summary>
    public void RegisterDescription() => descriptionCount.Value = descriptionCount.Peek() + 1;

    /// <summary>Removes a description part's registration (on cleanup), so <see cref="DescribedBy"/> stops referencing it.</summary>
    public void UnregisterDescription()
    {
        if (descriptionCount.Peek() > 0) descriptionCount.Value = descriptionCount.Peek() - 1;
    }

    /// <summary>
    /// The reactive <c>aria-labelledby</c> value for the popover content: the title id while a
    /// title part is rendered, else <see langword="null"/>. Read inside a reactive lambda so it
    /// follows parts that appear or leave after the root was built.
    /// </summary>
    public string? AriaLabelledBy() => titleCount.Value > 0 ? TitleId : null;

    /// <summary>
    /// The reactive <c>aria-describedby</c> value for the popover content: the description id
    /// while a description part is rendered, else <see langword="null"/>.
    /// </summary>
    public string? DescribedBy() => descriptionCount.Value > 0 ? DescriptionId : null;

    /// <summary>Records a rendered anchor element and latches the hidden proxy trigger on; paired with <see cref="UnregisterAnchor"/> on cleanup.</summary>
    /// <param name="element">The anchor element.</param>
    public void RegisterAnchor(Element element)
    {
        AnchorElement = element;
        if (!anchorProxyNeeded.Peek())
        {
            anchorProxyNeeded.Value = true;
        }
    }

    /// <summary>Removes an anchor element's registration (on cleanup); the proxy then follows the visible trigger's rect.</summary>
    /// <param name="element">The anchor element being removed.</param>
    public void UnregisterAnchor(Element element)
    {
        if (ReferenceEquals(AnchorElement, element))
        {
            AnchorElement = null;
            UpdateAnchorRect();
        }
    }

    /// <summary>
    /// Measures the real anchor element (or the visible trigger when no anchor is rendered) and
    /// moves the hidden proxy trigger over its rectangle. A no-op while no anchor has been used or
    /// when the element's rect cannot be read.
    /// </summary>
    public void UpdateAnchorRect()
    {
        if (!anchorProxyNeeded.Peek())
        {
            return;
        }

        var target = AnchorElement ?? VisibleTriggerElement;
        if (target is null)
        {
            return;
        }

        Rect rect;
        try
        {
            rect = target.GetRect();
        }
        catch (NotSupportedException)
        {
            return;
        }

        anchorStyle.Value = "position:fixed;left:" + Px(rect.X) + ";top:" + Px(rect.Y)
            + ";width:" + Px(rect.Width) + ";height:" + Px(rect.Height)
            + ";padding:0;margin:0;border:0;opacity:0;pointer-events:none;overflow:hidden";
    }

    /// <summary>The proxy trigger's functional positioning style (fixed over the anchor's rectangle, invisible, unclickable): positioning for the primitive's placement engine, not visual styling.</summary>
    /// <returns>The style text for the proxy trigger.</returns>
    public string AnchorStyle() => anchorStyle.Value;

    /// <summary>
    /// Builds the hidden proxy trigger: a second primitive <c>PopoverTrigger</c> rendered after the
    /// caller's parts, so the primitive records it as its trigger (the placement anchor). It is
    /// hidden from assistive technology and the tab order and carries no content.
    /// </summary>
    /// <returns>The proxy trigger node.</returns>
    public Node RenderAnchorProxy()
    {
        var node = new NetWasm.UI.Primitives.PopoverTrigger
        {
            Attributes = new Content[]
            {
                Part.Slot("popover-anchor-proxy"),
                Attr("aria-hidden", "true"),
                Attr("tabindex", "-1"),
                Attr("style", () => AnchorStyle()),
            },
        }.Render();
        if (node is Element element)
        {
            AnchorProxyElement = element;
            OnCleanup(() =>
            {
                if (ReferenceEquals(AnchorProxyElement, element))
                {
                    AnchorProxyElement = null;
                }
            });
        }

        return node;
    }

    /// <summary>
    /// When the primitive has just restored focus to the hidden proxy trigger (its panel gives
    /// focus back to its anchor on close), moves that focus on to the visible trigger. A no-op
    /// while focus is anywhere else or no proxy exists.
    /// </summary>
    public void RestoreTriggerFocusIfAnchored()
    {
        var proxy = AnchorProxyElement;
        var visible = VisibleTriggerElement;
        if (proxy is null || visible is null)
        {
            return;
        }

        bool focused;
        try
        {
            focused = proxy.HasFocus();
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

    private static string Px(double value) => ((int)Math.Round(value)).ToString() + "px";
}

/// <summary>
/// The root of a compound popover (modeled on Kobalte's <c>Popover.Root</c>): a non-modal
/// panel anchored to its trigger (or to a <see cref="PopoverAnchor"/> when one is rendered),
/// built on the <c>NwUi.Primitives.Popover</c> root; it wraps that root, wires the open state
/// through it and renders the trigger and content around it. The content is a native
/// <c>popover="auto"</c> element: the browser puts it in the top layer, closes it on Escape and
/// on a click outside, and keeps nested popovers open together; C# places it next to the trigger
/// (flipping and shifting to stay in the viewport) from <see cref="PopoverContent"/>'s placement
/// props.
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
/// The popover's parts include <see cref="PopoverTitle"/> and <see cref="PopoverDescription"/>:
/// their ids derive from one root <c>UseId("popover")</c> and the content's
/// <c>aria-labelledby</c>/<c>aria-describedby</c> follow whichever of them are rendered. A
/// <see cref="PopoverAnchor"/> optionally anchors the content to a separate element: the
/// primitive only places panels next to its own trigger, so the library renders a hidden,
/// <c>aria-hidden</c> proxy trigger fixed over the anchor element's measured rectangle
/// (<c>data-slot="popover-anchor-proxy"</c>) and keeps it in step on open, resize, scroll and
/// anchor resize, without moving the visible <see cref="PopoverTrigger"/>; the clean fix is a
/// separate anchor part in the primitive.
/// </para>
/// <para>
/// Deviations from Kobalte: there is no <c>Portal</c> part (the native popover is already in
/// the top layer); the placement props live on <see cref="PopoverContent"/> as separate
/// <c>Side</c>/<c>Align</c> strings from the primitive rather than one composite
/// <c>placement</c> on the root; there is no <c>modal</c>, <c>preventScroll</c>,
/// <c>forceMount</c>, <c>translations</c> or <c>id</c> prop, and no
/// <c>onOpenAutoFocus</c>/<c>onCloseAutoFocus</c>/<c>onEscapeKeyDown</c>/outside-interaction
/// handler props on the content (the primitive does not expose them); the content stays in the
/// DOM while closed (hidden by the browser as a closed popover) with
/// <c>data-state="closed"</c> instead of unmounting; state is published as <c>data-state</c>
/// (not Kobalte's <c>data-expanded</c>/<c>data-closed</c> pair), and there is no <c>as</c>
/// polymorphism (library-wide v1 decision). The anchor proxy is an extra hidden element the
/// primitive's placement engine requires, and it only re-measures on open, resize, scroll and
/// anchor resize (a layout shift caused by a sibling that triggers none of those is picked up on
/// the next positioning event). A part used outside a <see cref="Popover"/> throws the context
/// error (<c>No value provided for context 'NetWasm.UI.BareComponents.Popover'</c>).
/// </para>
/// </remarks>
public sealed class Popover : Component
{
    /// <summary>The controlled open state, owned by the caller. Leave it null (the default) to let the popover keep its own.</summary>
    public Signal<bool>? Open { get; set; }

    /// <summary>The initial open state when <see cref="Open"/> is not set.</summary>
    public bool DefaultOpen { get; set; }

    /// <summary>Called with the new state when the user opens or closes the popover; never when the caller writes <see cref="Open"/>.</summary>
    public Action<bool>? OnOpenChange { get; set; }

    /// <summary>The popover's parts: a <see cref="PopoverTrigger"/>, a <see cref="PopoverContent"/> and optionally a <see cref="PopoverAnchor"/>, <see cref="PopoverTitle"/> and <see cref="PopoverDescription"/>.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var id = UseId("popover");
        var open = Open ?? new Signal<bool>(DefaultOpen);
        var state = new PopoverState(id, open);
        Provide(PopoverState.Context, state);

        // Keep the hidden anchor proxy over the real anchor while the popover positions: measure
        // now, before the first placement, and follow window resizes and scrolls (the same events
        // the primitive repositions on; these listeners are registered before the primitive's).
        OnMount(() => state.UpdateAnchorRect());
        _ = OnWindow("resize", _ => state.UpdateAnchorRect(), ListenerFlags.Passive);
        _ = OnWindow("scroll", _ => state.UpdateAnchorRect(), ListenerFlags.Capture | ListenerFlags.Passive);
        _ = new Effect(() =>
        {
            if (!open.Value)
            {
                return;
            }

            OnMount(() => state.UpdateAnchorRect());
        });

        var childContent = ChildContent;
        var children = new Slot(() =>
        {
            // The proxy trigger is built after the caller's parts, so it is the element the
            // primitive records as its placement anchor (only once a PopoverAnchor has rendered).
            var proxy = When(() => state.NeedsAnchorProxy(), () => state.RenderAnchorProxy());
            return childContent is null
                ? new Content[] { Spread(), proxy }
                : new Content[] { childContent, proxy };
        });

        return new NetWasm.UI.Primitives.Popover
        {
            // The shared signal is passed as Open, so DefaultOpen is already reflected in it.
            Open = open,
            OnOpenChange = OnOpenChange,
            Attributes = Part.WithSlot("popover", Attributes),
            ChildContent = children,
        }.Render();
    }
}

/// <summary>
/// The button that opens and closes the <see cref="Popover"/>: a native
/// <c>&lt;button&gt;</c> from the primitive, with <c>aria-haspopup="dialog"</c>, a reactive
/// <c>aria-expanded</c>, <c>aria-controls</c> and <c>popovertarget</c> pointing at the content,
/// plus <c>data-state</c>. Clicking it toggles the popover. It is the anchor the content is
/// placed next to unless a <see cref="PopoverAnchor"/> is rendered. Must be used inside a
/// <see cref="Popover"/> (using it outside throws the context error).
/// </summary>
public sealed class PopoverTrigger : Component
{
    /// <summary>The trigger's content (its label).</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var state = Use(PopoverState.Context);
        var node = new NetWasm.UI.Primitives.PopoverTrigger
        {
            Attributes = Part.WithSlot("popover-trigger", Attributes),
            ChildContent = ChildContent,
        }.Render();
        if (node is Element element)
        {
            state.VisibleTriggerElement = element;
            OnCleanup(() =>
            {
                if (ReferenceEquals(state.VisibleTriggerElement, element))
                {
                    state.VisibleTriggerElement = null;
                }
            });
        }

        return node;
    }
}

/// <summary>
/// An optional element to position the <see cref="PopoverContent"/> against instead of the
/// visible <see cref="PopoverTrigger"/> (Kobalte's <c>Popover.Anchor</c>): a
/// <c>&lt;div&gt;</c> with the caller's attributes and content. Wrap the trigger in it or place
/// it anywhere else in the popover. Must be used inside a <see cref="Popover"/> (using it
/// outside throws the context error).
/// </summary>
/// <remarks>
/// The primitive only places panels next to its own trigger, so this part keeps a hidden proxy
/// trigger fixed over the anchor element's rectangle (see <see cref="Popover"/>); the visible
/// trigger stays where it is and still opens and closes the popover, and focus restored to the
/// anchor is moved on to the visible trigger. The anchor is re-measured when the popover opens,
/// on window resize and scroll, and when the anchor itself resizes. A caller <c>style</c> on
/// this part is joined with nothing of its own: the anchor is a plain positioned-as-usual
/// element in the caller's layout.
/// </remarks>
public sealed class PopoverAnchor : Component
{
    /// <summary>The anchor's content (optionally wrapping the <see cref="PopoverTrigger"/>).</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var state = Use(PopoverState.Context);
        Element anchor = null!;
        anchor = Div(
            Part.Slot("popover-anchor"),
            Splat(Attributes),
            ChildContent is null ? Spread() : ChildContent);
        state.RegisterAnchor(anchor);
        OnCleanup(() => state.UnregisterAnchor(anchor));
        _ = OnResize(anchor, _ => state.UpdateAnchorRect());
        return anchor;
    }
}

/// <summary>
/// The popover panel (<c>role="dialog"</c>, non-modal): a native <c>popover="auto"</c> element
/// placed next to the <see cref="PopoverTrigger"/> (or the <see cref="PopoverAnchor"/> when one
/// is rendered) according to the placement props below, publishing
/// <c>data-state="open"|"closed"</c> plus <c>data-side</c>/<c>data-align</c> telling where it
/// actually ended up after collision handling, and the primitive's CSS variables
/// (<c>--nwui-anchor-width</c>, <c>--nwui-anchor-height</c>, <c>--nwui-available-width</c>,
/// <c>--nwui-available-height</c>) for sizing it. Its <c>aria-labelledby</c> and
/// <c>aria-describedby</c> point at the rendered <see cref="PopoverTitle"/> and
/// <see cref="PopoverDescription"/> (a caller attribute of the same name still wins). Focus
/// moves into it when it opens (see <see cref="AutoFocus"/>) and back to the trigger when it
/// closes with focus inside. It stays in the DOM while closed (the browser hides a closed
/// popover). Must be used inside a <see cref="Popover"/> (using it outside throws the context
/// error).
/// </summary>
/// <remarks>
/// Deviations from Kobalte: the placement props are separate <c>Side</c>/<c>Align</c> strings
/// (the primitive's) instead of Kobalte's single composite <c>placement</c> plus
/// <c>gutter</c>/<c>shift</c>/<c>flip</c> options on the root; its <c>id</c> is generated by
/// the primitive so the trigger can point at it (a caller <c>id</c> attribute does not win;
/// select the panel by class or a <c>data-*</c> attribute instead), and there are no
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

    /// <summary>The panel's content: body markup, optionally a <see cref="PopoverTitle"/>, <see cref="PopoverDescription"/> and <see cref="PopoverClose"/>.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var state = Use(PopoverState.Context);
        var own = new Content[]
        {
            Attr("aria-labelledby", () => state.AriaLabelledBy()),
            Attr("aria-describedby", () => state.DescribedBy()),

            // The primitive's panel restores focus to its anchor when the browser closes it; its
            // own beforetoggle handler runs first (it is registered on the panel before these
            // attributes), so this moves focus off the hidden anchor proxy to the visible trigger.
            On("beforetoggle", e =>
            {
                if (e.NewState == "closed")
                {
                    state.RestoreTriggerFocusIfAnchored();
                }
            }),
            Part.Slot("popover-content"),
        };
        var merged = new Content[own.Length + Attributes.Length];
        own.CopyTo(merged, 0);
        Attributes.CopyTo(merged, own.Length);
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

/// <summary>
/// The popover's accessible title (Kobalte's <c>Popover.Title</c>): an <c>&lt;h2&gt;</c> with
/// id <c>&lt;id&gt;-title</c> derived from the root's <c>UseId</c>, wired to the
/// <see cref="PopoverContent"/> via <c>aria-labelledby</c> while it is rendered, and
/// <c>data-state="open"|"closed"</c>. Must be used inside a <see cref="Popover"/> (using it
/// outside throws the context error).
/// </summary>
/// <remarks>
/// Deviation from Kobalte: there is no custom <c>id</c> prop; the id is the deterministic suffix
/// of the root id (a caller <c>id</c> attribute still wins through the splat, but the content's
/// <c>aria-labelledby</c> keeps pointing at the generated id).
/// </remarks>
public sealed class PopoverTitle : Component
{
    /// <summary>The title's text/content.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var state = Use(PopoverState.Context);
        state.RegisterTitle();
        OnCleanup(() => state.UnregisterTitle());
        return H2(
            Id(state.TitleId),
            Part.Slot("popover-title"),
            DataState.State(() => state.OpenSignal.Value),
            Splat(Attributes),
            ChildContent is null ? Spread() : ChildContent);
    }
}

/// <summary>
/// The popover's accessible description (Kobalte's <c>Popover.Description</c>): a
/// <c>&lt;p&gt;</c> with id <c>&lt;id&gt;-description</c> derived from the root's
/// <c>UseId</c>, wired to the <see cref="PopoverContent"/> via <c>aria-describedby</c> while it
/// is rendered, and <c>data-state="open"|"closed"</c>. Must be used inside a
/// <see cref="Popover"/> (using it outside throws the context error).
/// </summary>
/// <remarks>
/// Deviation from Kobalte: there is no custom <c>id</c> prop; the id is the deterministic suffix
/// of the root id (a caller <c>id</c> attribute still wins through the splat, but the content's
/// <c>aria-describedby</c> keeps pointing at the generated id).
/// </remarks>
public sealed class PopoverDescription : Component
{
    /// <summary>The description's text/content.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var state = Use(PopoverState.Context);
        state.RegisterDescription();
        OnCleanup(() => state.UnregisterDescription());
        return P(
            Id(state.DescriptionId),
            Part.Slot("popover-description"),
            DataState.State(() => state.OpenSignal.Value),
            Splat(Attributes),
            ChildContent is null ? Spread() : ChildContent);
    }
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

    protected override Node Build()
    {
        _ = Use(PopoverState.Context);
        return new NetWasm.UI.Primitives.PopoverClose
        {
            Attributes = Part.WithSlot("popover-close", Attributes),
            ChildContent = ChildContent,
        }.Render();
    }
}
