using System;
using NetWasm.UI;
using NetWasm.UI.BareComponents.Forms;
using NetWasm.UI.BareComponents.Internal;
using NetWasm.UI.Dom;
using NetWasm.UI.Reactive;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents;

/// <summary>
/// The root of a compound collapsible (modeled on Kobalte's <c>Collapsible.Root</c>, the
/// WAI-ARIA disclosure pattern): a <c>&lt;div&gt;</c> providing the shared open state for a
/// <see cref="CollapsibleTrigger"/> button and a <see cref="CollapsibleContent"/> region,
/// publishing <c>data-state="open"|"closed"</c>, the expanded pair and <c>data-disabled</c>.
/// </summary>
/// <remarks>
/// <para>
/// Controlled and uncontrolled follow the library's ownable-state convention: <see cref="Open"/>
/// is the caller's signal when given one, otherwise the collapsible keeps its own state seeded
/// from <see cref="DefaultOpen"/>; <see cref="OnOpenChange"/> reports only changes the user made
/// (activating the trigger), never one the caller made by writing the signal. In controlled mode
/// the component never writes the caller's signal: the caller writes it back from the callback
/// (for example through <c>@bind-Open</c> plus an <c>OnOpenChange</c> handler).
/// <see cref="Disabled"/> disables the trigger (both the <c>disabled</c> attribute and
/// <c>data-disabled</c>) and publishes <c>data-disabled</c> on the root, trigger and content; it
/// follows a signal reactively. The ids of the root, trigger and content are generated once in
/// the root with <c>UseId("collapsible")</c> (or from <see cref="Id"/>): the trigger and content
/// ids derive from it as <c>&lt;id&gt;-trigger</c> and <c>&lt;id&gt;-content</c>.
/// </para>
/// <para>
/// Deviations from Kobalte: this is a local implementation replacing the earlier wrapper of
/// <c>NwUi.Primitives.Disclosure</c>. Breaking change from that wrapper: the old two-slot API (the
/// trigger label in a named <c>Trigger</c> slot and the panel in the root's default content) is
/// replaced by the compound parts <see cref="CollapsibleTrigger"/> and
/// <see cref="CollapsibleContent"/> placed in <see cref="ChildContent"/>, each carrying caller
/// attributes and its own <c>data-slot</c>; controlled mode no longer writes the caller's
/// <see cref="Open"/> signal. The content stays in the DOM while closed with <c>hidden</c> unless
/// <see cref="CollapsibleContent.ForceMount"/> is set (in Kobalte the closed content is unmounted
/// unless <c>forceMount</c>), and its height is published as
/// <c>--nwui-collapsible-content-height</c> (in pixels) only while open, rather than Kobalte's
/// <c>--kb-collapsible-content-height</c>/<c>-width</c> variables; there is no width variable and
/// no exit-animation hold (the content hides at once). The trigger always publishes
/// <c>aria-controls</c> at the content (Kobalte sets it only while open). State is published as
/// <c>data-state</c> plus Kobalte's <c>data-expanded</c>/<c>data-closed</c> pair, and there is no
/// <c>as</c> polymorphism (library-wide v1 decision). A part used outside its root throws the
/// context error (<c>No value provided for context 'NetWasm.UI.BareComponents.Collapsible'</c>).
/// </para>
/// </remarks>
public sealed class Collapsible : Component
{
    /// <summary>The controlled open state, owned by the caller. Leave it null (the default) to let the collapsible keep its own.</summary>
    public Signal<bool>? Open { get; set; }

    /// <summary>The initial open state when <see cref="Open"/> is not set.</summary>
    public bool DefaultOpen { get; set; }

    /// <summary>Called with the new state when the user toggles the collapsible; never when the caller writes <see cref="Open"/>.</summary>
    public Action<bool>? OnOpenChange { get; set; }

    /// <summary>Disables the trigger button and publishes <c>data-disabled</c> on the root, trigger and content. Follows a signal reactively.</summary>
    public Prop<bool> Disabled { get; set; } = false;

    /// <summary>
    /// The root element's id. Null (the default) generates one with <c>UseId("collapsible")</c>;
    /// the trigger and content ids derive from it as <c>&lt;id&gt;-trigger</c> and
    /// <c>&lt;id&gt;-content</c>. A caller <c>id</c> attribute splatted on the root wins over it
    /// (and then no longer matches the derived ids).
    /// </summary>
    public string? Id { get; set; }

    /// <summary>The collapsible's parts: a <see cref="CollapsibleTrigger"/> and a <see cref="CollapsibleContent"/>.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var open = new Controllable<bool>(Open, DefaultOpen);
        var explicitId = Id;
        var id = string.IsNullOrEmpty(explicitId) ? UseId("collapsible") : explicitId!;
        var state = new CollapsibleState(id, open, OnOpenChange, Disabled);
        Provide(CollapsibleState.Context, state);
        return Div(
            Html.Id(state.Id),
            Part.Slot("collapsible"),
            DataState.State(() => state.IsOpen()),
            DataState.Expanded(() => state.IsOpen()),
            DataState.Disabled(() => state.Disabled.Value),
            Splat(Attributes),
            ChildContent is null ? Spread() : ChildContent);
    }
}

/// <summary>
/// The button that expands and collapses its <see cref="Collapsible"/> (modeled on Kobalte's
/// <c>Collapsible.Trigger</c>): a native <c>&lt;button type="button"&gt;</c> with
/// <c>aria-expanded</c>, <c>aria-controls</c> pointing at the content, and
/// <c>data-state="open"|"closed"</c>, the expanded pair and <c>data-disabled</c>. Clicking it, or
/// pressing Enter or Space while it has focus, toggles the collapsible (subject to the root's
/// <see cref="Collapsible.Disabled"/>). Must be used inside a <see cref="Collapsible"/> (using it
/// outside throws the context error).
/// </summary>
/// <remarks>
/// Enter and Space are handled on <c>keydown</c> so the keyboard path works consistently with
/// mouse activation; the native button click that the browser synthesizes for that same key
/// press is ignored once, so one key press toggles only once. A native <c>&lt;button&gt;</c>
/// already gets this, so no extra key handling is attached to Kobalte's trigger. The caller's
/// attributes land on the button.
/// </remarks>
public sealed class CollapsibleTrigger : Component
{
    /// <summary>The trigger's content (its label).</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var state = Use(CollapsibleState.Context);
        var suppressClick = false;
        return Button(
            Attr("type", "button"),
            Html.Id(state.TriggerId),
            Part.Slot("collapsible-trigger"),
            Attr("aria-expanded", () => state.IsOpen() ? "true" : "false"),
            Attr("aria-controls", state.ContentId),
            DataState.State(() => state.IsOpen()),
            DataState.Expanded(() => state.IsOpen()),
            DataState.Disabled(() => state.Disabled.Value),
            Attr("disabled", () => state.Disabled.Value ? "" : null),
            Splat(Attributes),
            OnClick(() =>
            {
                if (state.Disabled.Value) return;
                if (suppressClick)
                {
                    suppressClick = false;
                    return;
                }

                state.Toggle();
            }),
            OnKeyDown(e =>
            {
                if (e.Repeat) return;
                if (e.Key != "Enter" && e.Key != " ") return;
                if (state.Disabled.Value) return;
                suppressClick = true;
                state.Toggle();
            }),
            ChildContent is null ? Spread() : ChildContent);
    }
}

/// <summary>
/// The region a <see cref="CollapsibleTrigger"/> expands and collapses (modeled on Kobalte's
/// <c>Collapsible.Content</c>): a <c>&lt;div role="region"&gt;</c> with <c>id</c>,
/// <c>aria-labelledby</c> pointing at the trigger, <c>data-state="open"|"closed"</c>, the
/// expanded pair and <c>data-disabled</c>. The content stays in the DOM and is <c>hidden</c>
/// while closed unless <see cref="ForceMount"/> is set. While open its measured height is
/// published on its inline <c>style</c> as <c>--nwui-collapsible-content-height</c> (in pixels),
/// refreshed when it resizes; the variable is absent while closed. Must be used inside a
/// <see cref="Collapsible"/> (using it outside throws the context error).
/// </summary>
/// <remarks>
/// The height is measured with <see cref="Element.GetRect"/> after the DOM applies the open
/// state and observed with <see cref="Html.OnResize"/> while open, so CSS can animate between
/// 0 and the measured height (for example <c>height: var(--nwui-collapsible-content-height)</c>);
/// the content itself is not animated or kept mounted through an exit animation. With
/// <see cref="ForceMount"/> the closed content is not <c>hidden</c>, as in Kobalte's
/// <c>forceMount</c>: the consumer hides or animates it through <c>data-state="closed"</c> and
/// the expanded pair (without CSS it stays visible to sighted and assistive users). The caller's
/// attributes land on the region, with a caller <c>style</c> joined after the height variable.
/// </remarks>
public sealed class CollapsibleContent : Component
{
    /// <summary>
    /// Whether to render the content visibly even while the collapsible is closed: without it a
    /// closed content has the <c>hidden</c> attribute; with it the closed content stays
    /// unhidden with <c>data-state="closed"</c> (Kobalte's <c>forceMount</c>), for exit
    /// animations or always-mounted styling hooks.
    /// </summary>
    public bool ForceMount { get; set; }

    /// <summary>The content region's content.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var state = Use(CollapsibleState.Context);
        var forceMount = ForceMount;
        var height = new Signal<int>(0);
        var disposed = false;
        OnCleanup(() => disposed = true);

        void UpdateHeight(double raw)
        {
            if (disposed || !state.IsOpenPeek()) return;
            var next = (int)Math.Ceiling(raw);
            if (next < 0) next = 0;
            if (height.Peek() != next) height.Value = next;
        }

        var splatItems = new Content[(Attributes?.Length ?? 0) + 1];
        splatItems[0] = Style(() => state.IsOpen() && height.Value > 0
            ? CollapsibleState.HeightProperty + ":" + TextFieldState.FormatInt(height.Value) + "px"
            : null);
        Attributes?.CopyTo(splatItems, 1);

        Element content = null!;
        content = Div(
            Html.Id(state.ContentId),
            Part.Slot("collapsible-content"),
            Attr("role", "region"),
            Attr("aria-labelledby", state.TriggerId),
            DataState.State(() => state.IsOpen()),
            DataState.Expanded(() => state.IsOpen()),
            DataState.Disabled(() => state.Disabled.Value),
            Attr("hidden", () => state.IsOpen() || forceMount ? null : ""),
            Splat(splatItems),
            ChildContent is null ? Spread() : ChildContent);

        // Measure once the open state has been applied, then follow the content's size while
        // open. Owned by this effect run, so the observer exists only while the content is open.
        _ = new Effect(() =>
        {
            if (!state.IsOpen())
            {
                height.Value = 0;
                return;
            }

            OnMount(() =>
            {
                if (disposed || !state.IsOpenPeek()) return;
                UpdateHeight(content.GetRect().Height);
            });
            _ = OnResize(content, rect => UpdateHeight(rect.Height));
        });

        return content;
    }
}

/// <summary>
/// What the parts of a <see cref="Collapsible"/> share: the ownable open state, the disabled
/// prop, the generated ids and the toggle action. Internal: callers talk to the parts only,
/// and a part used outside its root throws when it reads this context. Modeled on Kobalte's
/// <c>collapsible-context</c>.
/// </summary>
internal sealed class CollapsibleState
{
    /// <summary>The name of the CSS custom property that carries the open content's height.</summary>
    public const string HeightProperty = "--nwui-collapsible-content-height";

    /// <summary>The context the <see cref="Collapsible"/> root provides and its parts read.</summary>
    public static readonly Context<CollapsibleState> Context = new("NetWasm.UI.BareComponents.Collapsible");

    private readonly Controllable<bool> open;
    private readonly Action<bool>? onOpenChange;

    /// <summary>Creates the shared state for one collapsible.</summary>
    /// <param name="id">The base element id; the trigger and content ids derive from it.</param>
    /// <param name="open">The ownable open state (controlled signal or one seeded from the default).</param>
    /// <param name="onOpenChange">Called with the new state on user changes only, or <see langword="null"/>.</param>
    /// <param name="disabled">Whether the collapsible is disabled (reactive).</param>
    public CollapsibleState(string id, Controllable<bool> open, Action<bool>? onOpenChange, Prop<bool> disabled)
    {
        Id = id;
        this.open = open;
        this.onOpenChange = onOpenChange;
        Disabled = disabled;
    }

    /// <summary>The root element's id.</summary>
    public string Id { get; }

    /// <summary>The trigger button's id: <see cref="Id"/> plus <c>-trigger</c>.</summary>
    public string TriggerId => Id + "-trigger";

    /// <summary>The content region's id: <see cref="Id"/> plus <c>-content</c>.</summary>
    public string ContentId => Id + "-content";

    /// <summary>Whether the collapsible is disabled. Read inside reactive lambdas to follow the root's prop.</summary>
    public Prop<bool> Disabled { get; }

    /// <summary>The open state (tracked). Read inside reactive lambdas.</summary>
    public bool IsOpen() => open.Value;

    /// <summary>The open state without tracking (for event handlers and DOM reads).</summary>
    public bool IsOpenPeek() => open.Signal.Peek();

    /// <summary>
    /// Toggles the open state as a user change: writes the uncontrolled signal and reports
    /// through the root's callback; in controlled mode it leaves the caller's signal alone.
    /// Disabled collapsibles ignore it.
    /// </summary>
    public void Toggle()
    {
        if (Disabled.Value) return;
        open.Set(!open.Signal.Peek(), onOpenChange);
    }
}
