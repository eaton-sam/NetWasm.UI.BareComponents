using NetWasm.UI;
using NetWasm.UI.BareComponents.Internal;
using NetWasm.UI.Reactive;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents;

/// <summary>
/// What the parts of a <see cref="Breadcrumbs"/> share: the root's default separator
/// content, which every <see cref="BreadcrumbsSeparator"/> without content of its own
/// renders. Internal: callers talk to the parts only, and a part used outside a
/// <see cref="Breadcrumbs"/> throws when it reads this context. Modeled on Kobalte's
/// <c>breadcrumbs-context</c>.
/// </summary>
internal sealed class BreadcrumbsState
{
    /// <summary>The context the <see cref="Breadcrumbs"/> root provides and its parts read.</summary>
    public static readonly Context<BreadcrumbsState> Context = new("NetWasm.UI.BareComponents.Breadcrumbs");

    /// <summary>Creates the shared state for one breadcrumbs trail.</summary>
    /// <param name="separator">The root's default separator content, or <see langword="null"/> for the built-in <c>/</c>.</param>
    public BreadcrumbsState(Slot? separator)
    {
        Separator = separator;
    }

    /// <summary>The root's default separator content, or <see langword="null"/> (separators then render <c>/</c>).</summary>
    public Slot? Separator { get; }
}

/// <summary>
/// Breadcrumbs show hierarchy and navigational context for a user's location within an
/// application: a <c>&lt;nav aria-label="Breadcrumbs"&gt;</c> providing the default
/// separator its <see cref="BreadcrumbsSeparator"/> parts render. Modeled on Kobalte's
/// <c>Breadcrumbs.Root</c> (plus the <see cref="BreadcrumbsList"/> and
/// <see cref="BreadcrumbsItem"/> parts below, which are extensions beyond Kobalte —
/// upstream ships only Root, Link and Separator).
/// </summary>
/// <remarks>
/// The default label resolves through the nearest <see cref="I18nProvider"/> under the
/// <see cref="I18nKeys.BreadcrumbsLabel"/> key (English <c>"Breadcrumbs"</c> with no
/// provider); a caller <c>aria-label</c> attribute still wins (splatted after the root's
/// own). There is no <c>as</c> polymorphism (library-wide v1 decision): the root is
/// always a <c>&lt;nav&gt;</c>.
/// </remarks>
public sealed class Breadcrumbs : Component
{
    /// <summary>
    /// The visual separator between each breadcrumb item: the default content of every
    /// <see cref="BreadcrumbsSeparator"/> that has no content of its own. Null (the
    /// default) renders <c>/</c>.
    /// </summary>
    public Slot? Separator { get; set; }

    /// <summary>The trail: usually a <see cref="BreadcrumbsList"/> of <see cref="BreadcrumbsItem"/>s.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        Provide(BreadcrumbsState.Context, new BreadcrumbsState(Separator));
        return Nav(
            Attr("aria-label", I18n.Translate(I18nKeys.BreadcrumbsLabel, "Breadcrumbs")),
            Part.Slot("breadcrumbs"),
            Splat(Attributes),
            ChildContent is null ? Spread() : ChildContent);
    }
}

/// <summary>
/// The ordered list of breadcrumb items: an <c>&lt;ol&gt;</c>. An extension beyond Kobalte
/// (upstream ships no list part — callers write their own <c>&lt;ol&gt;</c>), provided so
/// the common <c>nav &gt; ol &gt; li</c> trail composes from parts. Must be used inside a
/// <see cref="Breadcrumbs"/> (using it outside throws the context error), like every part
/// of this family.
/// </summary>
public sealed class BreadcrumbsList : Component
{
    /// <summary>The trail's items.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        Use(BreadcrumbsState.Context);
        return Ol(
            Part.Slot("breadcrumbs-list"),
            Splat(Attributes),
            ChildContent is null ? Spread() : ChildContent);
    }
}

/// <summary>
/// One step of the trail: an <c>&lt;li&gt;</c> holding a <see cref="BreadcrumbsLink"/> and,
/// except on the last step, a <see cref="BreadcrumbsSeparator"/>. An extension beyond
/// Kobalte (see <see cref="BreadcrumbsList"/>). Must be used inside a
/// <see cref="Breadcrumbs"/> (using it outside throws the context error).
/// </summary>
public sealed class BreadcrumbsItem : Component
{
    /// <summary>The item's link (and separator, when not last).</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        Use(BreadcrumbsState.Context);
        return Li(
            Part.Slot("breadcrumbs-item"),
            Splat(Attributes),
            ChildContent is null ? Spread() : ChildContent);
    }
}

/// <summary>
/// One breadcrumb link: a native <c>&lt;a&gt;</c>. Modeled on Kobalte's
/// <c>Breadcrumbs.Link</c>, which composes its <c>Link</c>: a current or disabled link
/// gets no <c>href</c>, publishes <c>role="link"</c>, <c>aria-disabled="true"</c> and
/// <c>data-disabled=""</c>.
/// </summary>
/// <remarks>
/// <para>
/// While <see cref="Current"/> is set the link represents the current page: it publishes
/// <c>aria-current="page"</c> (unless the caller passes another <c>aria-current</c>
/// attribute, which wins through the splat) and <c>data-current=""</c>, and it is treated
/// as disabled (no <c>href</c>, <c>role="link"</c>, <c>aria-disabled</c>,
/// <c>data-disabled</c>) exactly like Kobalte's composition with <c>Link</c>. The explicit
/// <c>role="link"</c> is needed because an anchor without <c>href</c> has no implicit link
/// role; no <c>tabindex</c> is published for a real anchor.
/// </para>
/// <para>
/// It needs no separator or id state from the root, but — like every part of this family,
/// and unlike Kobalte where the link does not read the breadcrumbs context — it must be
/// used inside a <see cref="Breadcrumbs"/> (using it outside throws the context error):
/// a breadcrumb link outside a trail is a wiring mistake. Deviation from Kobalte: no
/// <c>as</c> polymorphism (library-wide v1 decision) — always an <c>&lt;a&gt;</c>: while
/// enabled its implicit link role needs no explicit <c>role</c>, while current or disabled
/// an explicit <c>role="link"</c> is published (no <c>tabindex</c> — see <see cref="Link"/>).
/// </para>
/// </remarks>
public sealed class BreadcrumbsLink : Component
{
    /// <summary>The link's destination, published as <c>href</c> while neither current nor disabled. Null publishes no <c>href</c>.</summary>
    public string? Href { get; set; }

    /// <summary>
    /// Whether this link represents the current page. Publishes <c>aria-current="page"</c>
    /// (unless the caller passes another <c>aria-current</c>) and <c>data-current=""</c>,
    /// and disables the link (no <c>href</c>, <c>role="link"</c>, <c>aria-disabled</c>,
    /// <c>data-disabled</c>).
    /// </summary>
    public bool Current { get; set; }

    /// <summary>
    /// Whether the link is disabled. A <see cref="Prop{T}"/> so it can be a constant or follow a signal.
    /// While true (or while <see cref="Current"/>): no <c>href</c>, <c>role="link"</c>,
    /// <c>aria-disabled="true"</c>, <c>data-disabled=""</c>.
    /// </summary>
    public Prop<bool> Disabled { get; set; } = false;

    /// <summary>The link's text/content.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        Use(BreadcrumbsState.Context);
        return A(
            Part.Slot("breadcrumbs-link"),
            Attr("href", () => Disabled.Value || Current ? null : Href),
            Attr("role", () => Disabled.Value || Current ? "link" : null),
            Attr("aria-disabled", () => Disabled.Value || Current ? "true" : null),
            Attr("aria-current", () => Current ? "page" : null),
            Attr("data-current", () => Current ? "" : null),
            DataState.Disabled(() => Disabled.Value || Current),
            Splat(Attributes),
            ChildContent is null ? Spread() : ChildContent);
    }
}

/// <summary>
/// The visual separator between breadcrumb items: a <c>&lt;span aria-hidden="true"&gt;</c>
/// (hidden from assistive technology) rendering its own content when given, else the
/// <see cref="Breadcrumbs.Separator"/> content from the root, else <c>/</c>. Modeled on
/// Kobalte's <c>Breadcrumbs.Separator</c>. Must be used inside a <see cref="Breadcrumbs"/>
/// (using it outside throws the context error, as in Kobalte).
/// </summary>
public sealed class BreadcrumbsSeparator : Component
{
    /// <summary>
    /// This separator's own content, overriding the root's
    /// <see cref="Breadcrumbs.Separator"/>. Null renders the root's separator (or <c>/</c>).
    /// </summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var state = Use(BreadcrumbsState.Context);
        Content content;
        if (ChildContent is not null) content = ChildContent;
        else if (state.Separator is not null) content = state.Separator;
        else content = Text("/");
        return Span(
            Attr("aria-hidden", "true"),
            Part.Slot("breadcrumbs-separator"),
            Splat(Attributes),
            content);
    }
}
