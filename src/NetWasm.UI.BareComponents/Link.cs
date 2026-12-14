using System;
using NetWasm.UI;
using NetWasm.UI.BareComponents.Internal;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents;

/// <summary>
/// A link to another page or resource: a native <c>&lt;a&gt;</c>. Modeled on Kobalte's
/// <c>Link.Root</c>.
/// </summary>
/// <remarks>
/// <para>
/// While <see cref="Disabled"/> is set the anchor gets no <c>href</c>, publishes
/// <c>role="link"</c>, <c>aria-disabled="true"</c> and <c>data-disabled=""</c>, and
/// <see cref="OnClick"/> is guarded so it never fires (the guard reads the flag when the
/// click happens, so a reactive flag always wins). An anchor without <c>href</c> has no
/// implicit link role, so the explicit <c>role="link"</c> keeps it announced as a link;
/// no <c>tabindex</c> is published (a real anchor needs none while enabled, and a disabled
/// link is not focusable). While enabled there is no <c>role</c>, no
/// <c>aria-disabled</c> and no <c>data-disabled</c>, and <c>href</c> comes from
/// <see cref="Href"/> (omitted while it is null). Extra anchor attributes
/// (<c>target</c>, <c>rel</c>, …) go on the element through the caller's attributes,
/// splatted after the component's own, so a caller <c>href</c> wins over
/// <see cref="Href"/> if both are given.
/// </para>
/// <para>
/// Deviation from Kobalte: Kobalte is polymorphic and adds <c>role="link"</c> and
/// <c>tabindex="0"</c> when the rendered element is not an anchor (plus a redundant
/// <c>role="link"</c> when disabled). There is no <c>as</c> polymorphism in this library
/// (v1 decision) and the link is always a native anchor: while enabled the anchor's
/// implicit link role and focusability need neither attribute, and while disabled only
/// the explicit <c>role="link"</c> above is published (no <c>tabindex</c>, matching
/// Kobalte's disabled case). Compose a <see cref="Button"/> or a plain element when a
/// non-anchor link affordance is needed.
/// </para>
/// </remarks>
public sealed class Link : Component
{
    /// <summary>The link's destination, published as <c>href</c> while enabled. Null publishes no <c>href</c>.</summary>
    public string? Href { get; set; }

    /// <summary>
    /// Whether the link is disabled. A <see cref="Prop{T}"/> so it can be a constant or follow a signal.
    /// While true: no <c>href</c>, <c>role="link"</c>, <c>aria-disabled="true"</c>,
    /// <c>data-disabled=""</c>, and <see cref="OnClick"/> does not fire.
    /// </summary>
    public Prop<bool> Disabled { get; set; } = false;

    /// <summary>Called when the link is clicked (never while <see cref="Disabled"/>).</summary>
    public Action? OnClick { get; set; }

    /// <summary>The link's content.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build() =>
        A(
            Part.Slot("link"),
            Attr("href", () => Disabled.Value ? null : Href),
            Attr("role", () => Disabled.Value ? "link" : null),
            Attr("aria-disabled", () => Disabled.Value ? "true" : null),
            DataState.Disabled(() => Disabled.Value),
            Splat(Attributes),
            Html.OnClick(() =>
            {
                if (!Disabled.Value) OnClick?.Invoke();
            }),
            ChildContent is null ? Spread() : ChildContent);
}
