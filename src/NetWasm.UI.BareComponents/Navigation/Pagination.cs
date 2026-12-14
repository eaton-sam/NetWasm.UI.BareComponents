using System;
using System.Collections.Generic;
using NetWasm.UI;
using NetWasm.UI.BareComponents.Internal;
using NetWasm.UI.Reactive;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents;

/// <summary>
/// One entry of a <see cref="Pagination"/>'s computed page list: either a page to render or
/// an ellipsis standing for a run of skipped pages. Instances are created by
/// <see cref="PaginationItems"/> (or its <see cref="PaginationItems.Item"/> slot) as the page
/// changes; callers only read them. Modeled on the entries Kobalte's <c>Pagination.Items</c>
/// renders through its <c>itemComponent</c>/<c>ellipsisComponent</c> props.
/// </summary>
public sealed class PaginationPageItem
{
    internal PaginationPageItem(int page, bool isEllipsis, int key, bool isCurrent)
    {
        Page = page;
        IsEllipsis = isEllipsis;
        Key = key;
        IsCurrent = isCurrent;
    }

    /// <summary>The 1-indexed page number, or 0 for an ellipsis entry (which stands for skipped pages).</summary>
    public int Page { get; }

    /// <summary>Whether this entry is an ellipsis (a run of skipped pages) rather than a page.</summary>
    public bool IsEllipsis { get; }

    /// <summary>Whether this entry is the current page (never true for an ellipsis).</summary>
    public bool IsCurrent { get; }

    /// <summary>The stable key <see cref="PaginationItems"/> lists this entry by: the page number, or -1/-2 for the first/second ellipsis.</summary>
    internal int Key { get; }
}

/// <summary>
/// What the parts of a <see cref="Pagination"/> share: the ownable page (see
/// <see cref="Internal.Controllable{T}"/>), the paging configuration (total count, siblings
/// shown around the current page, boundary pages always shown, the fixed-items mode and the
/// optional anchor <c>href</c> factory), the disabled flag, and the computed elided page
/// list. Internal: callers talk to the parts only, and a part used outside its root throws
/// when it reads this context. Modeled on Kobalte's <c>pagination-context</c>.
/// </summary>
/// <remarks>
/// The current page is always presented clamped to <c>[1, Count]</c> (when the count is at
/// least 1): a caller signal (or default) outside that range shows its nearest bound, and
/// user navigation targets are clamped the same way, so a change callback never reports a
/// page outside the range. Kobalte clamps only the upper bound (<c>Math.min(page, count)</c>);
/// see <see cref="Pagination"/>.
/// </remarks>
internal sealed class PaginationState
{
    /// <summary>The context the <see cref="Pagination"/> root provides and its parts read.</summary>
    public static readonly Context<PaginationState> Context = new("NetWasm.UI.BareComponents.Pagination");

    private readonly Computed<IReadOnlyList<PaginationPageItem>> items;

    /// <summary>
    /// Creates the shared state for one pagination.
    /// </summary>
    /// <param name="page">The ownable page.</param>
    /// <param name="onPageChange">Called with the new page on user changes only, or <see langword="null"/>.</param>
    /// <param name="count">The total number of pages (values below 1 render no pages).</param>
    /// <param name="siblingCount">How many pages to show on each side of the current page (values below 0 count as 0).</param>
    /// <param name="boundaryCount">How many pages to always show at each end (values below 0 count as 0).</param>
    /// <param name="showFirst">Whether the first boundary block is shown at all.</param>
    /// <param name="showLast">Whether the last boundary block is shown at all.</param>
    /// <param name="fixedItems">The fixed-items mode: <c>""</c> (off), <c>"true"</c> (keep the rendered item count constant, ellipses counted) or <c>"no-ellipsis"</c> (keep it constant without counting ellipses).</param>
    /// <param name="disabled">Whether the whole pagination is disabled (reactive).</param>
    /// <param name="href">The optional anchor factory used by <see cref="PaginationLink"/> when a link has no factory of its own, or <see langword="null"/>.</param>
    public PaginationState(
        Controllable<int> page,
        Action<int>? onPageChange,
        int count,
        int siblingCount,
        int boundaryCount,
        bool showFirst,
        bool showLast,
        string fixedItems,
        Prop<bool> disabled,
        Func<int, string>? href)
    {
        PageState = page;
        OnPageChange = onPageChange;
        Count = count;
        SiblingCount = siblingCount < 0 ? 0 : siblingCount;
        BoundaryCount = boundaryCount < 0 ? 0 : boundaryCount;
        ShowFirst = showFirst;
        ShowLast = showLast;
        FixedItems = fixedItems ?? "";
        Disabled = disabled;
        Href = href;
        items = new Computed<IReadOnlyList<PaginationPageItem>>(() =>
            ComputeItems(Count, CurrentPage(), SiblingCount, BoundaryCount, ShowFirst, ShowLast, FixedItems));
    }

    /// <summary>The ownable page (controlled signal or one seeded from the default).</summary>
    public Controllable<int> PageState { get; }

    /// <summary>The page-change callback, fired only for user changes.</summary>
    public Action<int>? OnPageChange { get; }

    /// <summary>The total number of pages.</summary>
    public int Count { get; }

    /// <summary>How many pages are shown on each side of the current page.</summary>
    public int SiblingCount { get; }

    /// <summary>How many pages are always shown at each end (when <see cref="ShowFirst"/>/<see cref="ShowLast"/> allow the block).</summary>
    public int BoundaryCount { get; }

    /// <summary>Whether the first boundary block is shown at all.</summary>
    public bool ShowFirst { get; }

    /// <summary>Whether the last boundary block is shown at all.</summary>
    public bool ShowLast { get; }

    /// <summary>The fixed-items mode (<c>""</c>, <c>"true"</c> or <c>"no-ellipsis"</c>).</summary>
    public string FixedItems { get; }

    /// <summary>Whether the whole pagination is disabled. Read inside reactive lambdas and event handlers to follow the root's prop.</summary>
    public Prop<bool> Disabled { get; }

    /// <summary>The optional anchor factory inherited by <see cref="PaginationLink"/>s without one of their own.</summary>
    public Func<int, string>? Href { get; }

    /// <summary>Clamps <paramref name="page"/> to <c>[1, <see cref="Count"/>]</c> (to 1 when there are no pages).</summary>
    /// <param name="page">The page to clamp.</param>
    public int ClampPage(int page)
    {
        if (Count < 1) return 1;
        if (page < 1) return 1;
        return page > Count ? Count : page;
    }

    /// <summary>The current page, clamped to <c>[1, Count]</c> (tracked).</summary>
    public int CurrentPage() => ClampPage(PageState.Value);

    /// <summary>Whether <paramref name="page"/> is the current page (tracked).</summary>
    /// <param name="page">The page to test.</param>
    public bool IsCurrent(int page) => CurrentPage() == page;

    /// <summary>
    /// The user-navigation path: ignored while the pagination is disabled or when the
    /// clamped target is already the (clamped) current page; otherwise writes the
    /// uncontrolled signal and fires <see cref="OnPageChange"/> through
    /// <see cref="Internal.Controllable{T}.Set(T, Action{T})"/> — in controlled mode the
    /// caller's signal is never written.
    /// </summary>
    /// <param name="page">The requested page (clamped to <c>[1, Count]</c>).</param>
    public void SetPage(int page)
    {
        if (Disabled.Value) return;
        var target = ClampPage(page);
        if (target == CurrentPage()) return;
        PageState.Set(target, OnPageChange);
    }

    /// <summary>The computed elided page list (tracked): pages and ellipses in render order.</summary>
    public IReadOnlyList<PaginationPageItem> Items() => items.Value;

    /// <summary>
    /// Computes the visible page list for <paramref name="page"/> out of <paramref name="count"/>
    /// pages: the boundary blocks, ellipses for the skipped runs and the sibling range around
    /// the current page. Ports Kobalte's <c>Pagination.Items</c> algorithm (including its
    /// fixed-items padding and its "render directly when the count is small" shortcut),
    /// generalized from Kobalte's single boundary page (<c>showFirst</c>/<c>showLast</c>) to
    /// <paramref name="boundaryCount"/> pages at each end; with a boundary count of 1 the
    /// result is Kobalte's, entry for entry.
    /// </summary>
    /// <param name="count">The total number of pages.</param>
    /// <param name="page">The current page (clamped to <c>[1, count]</c>).</param>
    /// <param name="siblingCount">How many pages to show on each side of the current page.</param>
    /// <param name="boundaryCount">How many pages to always show at each end.</param>
    /// <param name="showFirst">Whether the first boundary block is shown at all.</param>
    /// <param name="showLast">Whether the last boundary block is shown at all.</param>
    /// <param name="fixedItems"><c>""</c>, <c>"true"</c> or <c>"no-ellipsis"</c> (see <see cref="Pagination.FixedItems"/>).</param>
    /// <returns>The entries in render order (empty when <paramref name="count"/> is below 1).</returns>
    internal static IReadOnlyList<PaginationPageItem> ComputeItems(
        int count, int page, int siblingCount, int boundaryCount, bool showFirst, bool showLast, string fixedItems)
    {
        var result = new List<PaginationPageItem>();
        if (count < 1) return result;
        if (page < 1) page = 1;
        if (page > count) page = count;
        if (siblingCount < 0) siblingCount = 0;
        if (boundaryCount < 0) boundaryCount = 0;

        var bFirst = showFirst ? boundaryCount : 0;
        var bLast = showLast ? boundaryCount : 0;
        var fixedTrue = fixedItems == "true";
        var noEllipsis = fixedItems == "no-ellipsis";
        var fixedMode = fixedTrue || noEllipsis;

        // Render directly if count is so small that it does not make sense to render an
        // ellipsis (Kobalte: count below 2*siblings + 6 with fixed items, +4 without; the
        // boundary pages take the place of Kobalte's constant 2 here).
        if (count < 2 * siblingCount + (bFirst + bLast) + (fixedMode ? 4 : 2))
        {
            for (var p = 1; p <= count; p++) result.Add(new PaginationPageItem(p, false, p, p == page));
            return result;
        }

        var showFirstBlock = bFirst > 0 && page - 1 > siblingCount + bFirst - 1;
        var showLastBlock = bLast > 0 && count - page > siblingCount + bLast - 1;

        var firstBoundaryEnd = showFirst ? bFirst : 0;
        var lastBoundaryStart = showLast ? count - bLast + 1 : count + 1;
        var lastBoundaryCount = showLast ? bLast : 0;

        var firstSiblingPage = page - Math.Min(page - 1, siblingCount);
        var lastSiblingPage = page + Math.Min(count - page, siblingCount);

        var showFirstEllipsis = !noEllipsis && firstSiblingPage > firstBoundaryEnd + 1;
        var showLastEllipsis = !noEllipsis && lastSiblingPage < lastBoundaryStart - 1;

        var previousSiblingCount = Math.Min(page - 1, siblingCount);
        var nextSiblingCount = Math.Min(count - page, siblingCount);

        if (fixedMode)
        {
            // Add back the difference between the opposite side and the sibling count, so the
            // range around the current page keeps a constant size near the ends.
            var previousRef = previousSiblingCount;
            var nextRef = nextSiblingCount;
            previousSiblingCount += Math.Max(siblingCount - nextRef, 0);
            nextSiblingCount += Math.Max(siblingCount - previousRef, 0);

            if (showFirst && !showFirstBlock) nextSiblingCount += bFirst;
            if (showLast && !showLastBlock) previousSiblingCount += bLast;

            if (fixedTrue)
            {
                if (!showFirstEllipsis) nextSiblingCount++;
                if (!showLastEllipsis) previousSiblingCount++;

                // Replace an ellipsis that would stand for a single page with that page.
                if (page - previousSiblingCount - (firstBoundaryEnd + 1) == 1)
                {
                    showFirstEllipsis = false;
                    previousSiblingCount++;
                }

                if (count - page - nextSiblingCount - lastBoundaryCount == 1)
                {
                    showLastEllipsis = false;
                    nextSiblingCount++;
                }
            }
        }

        var lastAdded = 0;
        void AddPage(int p)
        {
            if (p < 1 || p > count || p <= lastAdded) return;
            result.Add(new PaginationPageItem(p, false, p, p == page));
            lastAdded = p;
        }

        if (showFirstBlock)
        {
            for (var p = 1; p <= bFirst; p++) AddPage(p);
        }

        if (showFirstEllipsis) result.Add(new PaginationPageItem(0, true, -1, false));

        for (var p = page - previousSiblingCount; p < page; p++) AddPage(p);
        AddPage(page);
        for (var p = page + 1; p <= page + nextSiblingCount; p++) AddPage(p);

        if (showLastEllipsis) result.Add(new PaginationPageItem(0, true, -2, false));

        if (showLastBlock)
        {
            for (var p = count - bLast + 1; p <= count; p++) AddPage(p);
        }

        return result;
    }
}

/// <summary>
/// What the parts inside one <see cref="PaginationItem"/> share: the pagination state and
/// the item's page. Internal: callers talk to the parts only, and a part used outside its
/// item throws when it reads this context.
/// </summary>
internal sealed class PaginationItemState
{
    /// <summary>The context the <see cref="PaginationItem"/> provides and its parts read.</summary>
    public static readonly Context<PaginationItemState> Context = new("NetWasm.UI.BareComponents.PaginationItem");

    /// <summary>Creates the shared state for one pagination item.</summary>
    /// <param name="group">The enclosing pagination's shared state.</param>
    /// <param name="value">The item's page (1-indexed).</param>
    public PaginationItemState(PaginationState group, int value)
    {
        Group = group;
        Value = value;
    }

    /// <summary>The enclosing pagination's shared state.</summary>
    public PaginationState Group { get; }

    /// <summary>The item's page (1-indexed).</summary>
    public int Value { get; }
}

/// <summary>
/// A list of page numbers that lets users change the current page: a
/// <c>&lt;nav aria-label="Pagination"&gt;</c> providing the ownable page state its parts share
/// (see <see cref="PaginationState"/>), measured against Kobalte's <c>Pagination.Root</c>.
/// Inside it, a <see cref="PaginationList"/> (or the auto-rendering
/// <see cref="PaginationItems"/>) holds <see cref="PaginationItem"/>s with
/// <see cref="PaginationLink"/>s, <see cref="PaginationEllipsis"/>s and the
/// <see cref="PaginationFirst"/>/<see cref="PaginationPrevious"/>/
/// <see cref="PaginationNext"/>/<see cref="PaginationLast"/> jump buttons.
/// </summary>
/// <remarks>
/// <para>
/// Controlled and uncontrolled follow the library's ownable-state convention: <see cref="Page"/>
/// is the caller's signal when given one, otherwise the pagination keeps its own state
/// seeded from <see cref="DefaultPage"/>; <see cref="OnPageChange"/> reports only changes the
/// user made (clicking a link or a jump button), never one the caller made by writing the
/// signal, and in controlled mode the caller's signal is never written. The current page is
/// presented clamped to <c>[1, <see cref="Count"/>]</c> and user navigation is clamped the
/// same way (a navigation to the already-current page fires nothing).
/// </para>
/// <para>
/// Deviations from Kobalte: there is no <c>itemComponent</c>/<c>ellipsisComponent</c> render
/// props on the root — the elided list is rendered by the <see cref="PaginationItems"/> part
/// (with its <see cref="PaginationItems.Item"/> and <see cref="PaginationItems.Ellipsis"/>
/// custom slots) or composed by hand from <see cref="PaginationList"/> parts, because every
/// part here is a component with its own element (Kobalte's root also wraps its children in
/// its own <c>&lt;ul&gt;</c>; here <see cref="PaginationList"/>/<see cref="PaginationItems"/>
/// own the list element, since a NetWasm.UI component builds exactly one root node, so
/// Kobalte's fragment-shaped <c>Items</c> renders the <c>&lt;ul&gt;</c> itself). The single
/// boundary page Kobalte models with the <c>showFirst</c>/<c>showLast</c> booleans is
/// generalized by <see cref="BoundaryCount"/> (the booleans are kept, with Kobalte's
/// defaults, so a boundary count of 1 reproduces Kobalte's list exactly); <c>fixedItems</c>
/// is the string <c>""</c>/<c>"true"</c>/<c>"no-ellipsis"</c> instead of Kobalte's
/// <c>boolean | "no-ellipsis"</c>. <see cref="PaginationFirst"/> and
/// <see cref="PaginationLast"/> are extensions beyond Kobalte (which ships only Previous
/// and Next). The root <see cref="Disabled"/> really disables the controls (Kobalte's
/// <c>disabled</c> only publishes <c>data-disabled</c> on the root and its buttons stay
/// clickable). There is no <c>as</c> polymorphism (library-wide v1 decision): the root is
/// always a <c>&lt;nav&gt;</c>, and although the label defaults to <c>"Pagination"</c> it
/// resolves through the nearest <see cref="I18nProvider"/> under
/// <see cref="I18nKeys.PaginationLabel"/> — override it with an <c>aria-label</c> caller
/// attribute. A part used outside a <see cref="Pagination"/> throws the context error
/// (<c>No value provided for context 'NetWasm.UI.BareComponents.Pagination'</c>).
/// </para>
/// </remarks>
public sealed class Pagination : Component
{
    /// <summary>The controlled current page (1-indexed). When given, the caller owns the signal and writes it back (typically from <see cref="OnPageChange"/>); the component never writes it. Values outside <c>[1, <see cref="Count"/>]</c> present as their nearest bound.</summary>
    public Signal<int>? Page { get; set; }

    /// <summary>The initial page when uncontrolled (<see cref="Page"/> is null). Defaults to page 1; clamped to <c>[1, <see cref="Count"/>]</c> for display.</summary>
    public int DefaultPage { get; set; } = 1;

    /// <summary>Called with the new page (1-indexed, clamped) on user navigation only — never when the caller writes <see cref="Page"/>, and never for a navigation to the current page.</summary>
    public Action<int>? OnPageChange { get; set; }

    /// <summary>The total number of pages. Below 1 renders no page items, and every jump button is disabled. Read once at build time (like Kobalte's prop, but not reactive — rebuild the pagination to change it).</summary>
    public int Count { get; set; }

    /// <summary>How many pages to show on each side of the current page. Defaults to 1; negative counts as 0. Read once at build time.</summary>
    public int SiblingCount { get; set; } = 1;

    /// <summary>
    /// How many pages to always show at each end (the first and last boundary blocks).
    /// Defaults to 1 — exactly Kobalte's <c>showFirst</c>/<c>showLast</c> behavior; 0 shows no
    /// boundary pages (like hiding both), larger values show more. A boundary block is only
    /// rendered as its own block when it is not already reached by the sibling range (then
    /// those pages are part of the range). Read once at build time.
    /// </summary>
    public int BoundaryCount { get; set; } = 1;

    /// <summary>Whether the first boundary block is shown at all. Defaults to true (Kobalte's <c>showFirst</c>).</summary>
    public bool ShowFirst { get; set; } = true;

    /// <summary>Whether the last boundary block is shown at all. Defaults to true (Kobalte's <c>showLast</c>).</summary>
    public bool ShowLast { get; set; } = true;

    /// <summary>
    /// Whether to always show the same number of items (to avoid content shift), as in
    /// Kobalte's <c>fixedItems</c>: <c>""</c> (the default, off), <c>"true"</c> (the count is
    /// kept constant counting ellipses as items) or <c>"no-ellipsis"</c> (the count is kept
    /// constant without counting ellipses — for use when ellipses are customized away).
    /// Any other value counts as off.
    /// </summary>
    public string FixedItems { get; set; } = "";

    /// <summary>Whether the whole pagination is disabled. Publishes <c>data-disabled</c> on the root and disables every link and jump button; user navigation is then ignored. A <see cref="Prop{T}"/> so it can be a constant or follow a signal.</summary>
    public Prop<bool> Disabled { get; set; } = false;

    /// <summary>
    /// The optional factory that makes <see cref="PaginationLink"/>s render anchors: given a
    /// page it returns that page's <c>href</c>. A link's own <c>Href</c> wins over this one;
    /// when neither is set links render as buttons (Kobalte's <c>Item</c> is always a button —
    /// see <see cref="PaginationLink"/>). Read once at build time.
    /// </summary>
    public Func<int, string>? Href { get; set; }

    /// <summary>The pagination's parts: a <see cref="PaginationList"/> (manual) or <see cref="PaginationItems"/> (auto-elided), in any order.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var state = new PaginationState(
            new Controllable<int>(Page, DefaultPage),
            OnPageChange,
            Count,
            SiblingCount,
            BoundaryCount,
            ShowFirst,
            ShowLast,
            FixedItems,
            Disabled,
            Href);
        Provide(PaginationState.Context, state);
        return Nav(
            Attr("aria-label", I18n.Translate(I18nKeys.PaginationLabel, "Pagination")),
            Part.Slot("pagination"),
            DataState.Disabled(() => Disabled.Value),
            Splat(Attributes),
            ChildContent is null ? Spread() : ChildContent);
    }
}

/// <summary>
/// The manual page list: a <c>&lt;ul&gt;</c> whose children the caller composes by hand from
/// <see cref="PaginationItem"/>s (each holding a <see cref="PaginationLink"/>),
/// <see cref="PaginationEllipsis"/>s and the jump buttons. Use <see cref="PaginationItems"/>
/// instead to have the elided list computed from the root's paging configuration. Must be
/// used inside a <see cref="Pagination"/> (using it outside throws the context error).
/// </summary>
/// <remarks>
/// Deviation from Kobalte: upstream has no list part — <c>Pagination.Root</c> wraps its
/// children in its own <c>&lt;ul&gt;</c>. Here the root renders its children directly (a
/// component builds one root node) and this part owns the list element, so manual and
/// auto-elided compositions share the same shape.
/// </remarks>
public sealed class PaginationList : Component
{
    /// <summary>The list's items: pagination items, ellipses and jump buttons.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var state = Use(PaginationState.Context);
        return Ul(
            Part.Slot("pagination-list"),
            DataState.Disabled(() => state.Disabled.Value),
            Splat(Attributes),
            ChildContent is null ? Spread() : ChildContent);
    }
}

/// <summary>
/// The auto-elided page list (Kobalte's <c>Pagination.Items</c>): a <c>&lt;ul&gt;</c> rendering
/// the root's computed page list — boundary blocks, ellipses for the skipped runs and the
/// sibling range around the current page (see <see cref="PaginationState.ComputeItems(int, int, int, int, bool, bool, string)"/>)
/// — as <see cref="PaginationItem"/>s with <see cref="PaginationLink"/>s and
/// <see cref="PaginationEllipsis"/>s, updating as the page changes. Must be used inside a
/// <see cref="Pagination"/> (using it outside throws the context error).
/// </summary>
/// <remarks>
/// <para>
/// Customization goes through slots instead of Kobalte's root-level
/// <c>itemComponent</c>/<c>ellipsisComponent</c> render props: <see cref="Item"/> receives
/// each page entry and renders inside that entry's <see cref="PaginationItem"/> (typically
/// a <see cref="PaginationLink"/>), and <see cref="Ellipsis"/> renders inside each ellipsis
/// item. Parts placed before/after the computed entries go in <see cref="Before"/> and
/// <see cref="ChildContent"/> (typically the jump buttons), all inside the same
/// <c>&lt;ul&gt;</c>.
/// </para>
/// <para>
/// Deviation from Kobalte: <c>Items</c> there is a fragment rendered inside the
/// <c>&lt;ul&gt;</c> the root generates; a NetWasm.UI component builds exactly one root node,
/// so this part renders the <c>&lt;ul&gt;</c> itself (<c>data-slot="pagination-items"</c>).
/// </para>
/// </remarks>
public sealed class PaginationItems : Component
{
    /// <summary>
    /// The custom page-entry content, receiving each computed <see cref="PaginationPageItem"/>
    /// and rendered inside that entry's <see cref="PaginationItem"/> (the item context is
    /// provided around it, so a <see cref="PaginationLink"/> inside works as usual). Without
    /// it each page renders a default <see cref="PaginationLink"/> (the page number).
    /// </summary>
    public Slot<PaginationPageItem>? Item { get; set; }

    /// <summary>The ellipsis entries' custom content, rendered inside each <see cref="PaginationEllipsis"/>. Without it the default visual ellipsis renders (see <see cref="PaginationEllipsis"/>).</summary>
    public Slot? Ellipsis { get; set; }

    /// <summary>Parts rendered before the computed entries, inside the list (typically a <see cref="PaginationFirst"/> and/or <see cref="PaginationPrevious"/>).</summary>
    public Slot? Before { get; set; }

    /// <summary>Parts rendered after the computed entries, inside the list (typically a <see cref="PaginationNext"/> and/or <see cref="PaginationLast"/>).</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var state = Use(PaginationState.Context);
        var itemSlot = Item;
        var ellipsisSlot = Ellipsis;
        return Ul(
            Part.Slot("pagination-items"),
            DataState.Disabled(() => state.Disabled.Value),
            Splat(Attributes),
            Before is null ? Spread() : Before,
            Each(
                () => state.Items(),
                entry => entry.Key,
                entry =>
                {
                    if (entry.IsEllipsis)
                    {
                        return new PaginationEllipsis { ChildContent = ellipsisSlot }.Render();
                    }

                    var page = entry.Page;
                    return new PaginationItem
                    {
                        Value = page,
                        ChildContent = itemSlot is null
                            ? new Slot(() => (Content)new PaginationLink().Render())
                            : new Slot(() => (Content)itemSlot.With(entry)),
                    }.Render();
                }),
            ChildContent is null ? Spread() : ChildContent);
    }
}

/// <summary>
/// One page of the list: an <c>&lt;li&gt;</c> with the page's <see cref="Value"/> published as
/// <c>data-slot-value</c>, <c>data-current=""</c> while it is the current page and
/// <c>data-disabled=""</c> while the pagination is disabled, providing the item context its
/// <see cref="PaginationLink"/> reads. Must be used inside a <see cref="Pagination"/>
/// (using it outside throws the context error).
/// </summary>
/// <remarks>
/// Deviation from Kobalte: upstream's <c>Pagination.Item</c> is the <c>&lt;li&gt;</c> and its
/// button combined (the render props — <c>aria-current</c>, <c>data-current</c> — land on the
/// button); here the item and the clickable control are separate parts
/// (<see cref="PaginationItem"/> and <see cref="PaginationLink"/>, so the clickable element
/// can be a button or, with an <c>href</c> factory, an anchor), and the current state is
/// published on both.
/// </remarks>
public sealed class PaginationItem : Component
{
    /// <summary>The item's page (1-indexed). Defaults to 1.</summary>
    public int Value { get; set; } = 1;

    /// <summary>The item's content, typically a <see cref="PaginationLink"/>.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var group = Use(PaginationState.Context);
        var value = Value;
        Provide(PaginationItemState.Context, new PaginationItemState(group, value));
        return Li(
            Part.Slot("pagination-item", Forms.TextFieldState.FormatInt(value)),
            Attr("data-current", () => group.IsCurrent(value) ? "" : null),
            DataState.Disabled(() => group.Disabled.Value),
            Splat(Attributes),
            ChildContent is null ? Spread() : ChildContent);
    }
}

/// <summary>
/// The clickable control for a <see cref="PaginationItem"/>'s page: by default a native
/// <c>&lt;button type="button"&gt;</c> that navigates to the item's page, publishing
/// <c>aria-current="page"</c> and <c>data-current=""</c> while current and
/// <c>data-disabled=""</c> (plus the native <c>disabled</c>) while the pagination is
/// disabled. Without content it shows the page number. Must be used inside a
/// <see cref="PaginationItem"/> (using it outside throws that context's error, and outside
/// a <see cref="Pagination"/> the pagination context error).
/// </summary>
/// <remarks>
/// <para>
/// With an <see cref="Href"/> factory (this link's own, or the root's
/// <see cref="Pagination.Href"/>) it renders a native <c>&lt;a&gt;</c> instead, whose
/// <c>href</c> is the factory applied to the page — clicking still navigates through the
/// page state, so a factory that points at the page's route doubles as the link target and
/// the state update (leave the page uncontrolled, or sync it from the route). While the
/// pagination is disabled the anchor gets no <c>href</c>, an explicit <c>role="link"</c>
/// (an anchor without <c>href</c> has no implicit link role) and
/// <c>aria-disabled="true"</c>, like <see cref="Link"/>.
/// </para>
/// <para>
/// Deviation from Kobalte: upstream's <c>Item</c> is a button by default and becomes another
/// element only through <c>as</c> polymorphism (no <c>as</c> in this library's v1 — see
/// <see cref="Pagination"/>). The <c>href</c> factory is this library's answer for anchor
/// paginations; without one the link is a button, as upstream.
/// </para>
/// </remarks>
public sealed class PaginationLink : Component
{
    /// <summary>
    /// This link's own anchor factory: given the page, returns its <c>href</c>. When set (or
    /// when the root's <see cref="Pagination.Href"/> is set and this is null) the link renders
    /// as an anchor; otherwise as a button. Read once at build time.
    /// </summary>
    public Func<int, string>? Href { get; set; }

    /// <summary>The link's content. Null shows the item's page number.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var group = Use(PaginationState.Context);
        var item = Use(PaginationItemState.Context);
        var value = item.Value;
        var hrefFactory = Href ?? group.Href;
        Content content = ChildContent is null ? Text(Forms.TextFieldState.FormatInt(value)) : ChildContent;
        if (hrefFactory is not null)
        {
            return A(
                Part.Slot("pagination-link"),
                Attr("href", () => group.Disabled.Value ? null : hrefFactory(value)),
                Attr("role", () => group.Disabled.Value ? "link" : null),
                Attr("aria-disabled", () => group.Disabled.Value ? "true" : null),
                Attr("aria-current", () => group.IsCurrent(value) ? "page" : null),
                Attr("data-current", () => group.IsCurrent(value) ? "" : null),
                DataState.Disabled(() => group.Disabled.Value),
                Splat(Attributes),
                OnClick(() =>
                {
                    if (!group.Disabled.Value) group.SetPage(value);
                }),
                content);
        }

        return Html.Button(
            Attr("type", "button"),
            Part.Slot("pagination-link"),
            Attr("aria-current", () => group.IsCurrent(value) ? "page" : null),
            Attr("data-current", () => group.IsCurrent(value) ? "" : null),
            Attr("disabled", () => group.Disabled.Value ? "" : null),
            DataState.Disabled(() => group.Disabled.Value),
            Splat(Attributes),
            OnClick(() => group.SetPage(value)),
            content);
    }
}

/// <summary>
/// A run of skipped pages in the list: an <c>&lt;li&gt;</c> whose default content is a visual
/// ellipsis (<c>…</c> in an <c>aria-hidden</c> span) plus a visually hidden "More pages"
/// text for assistive technology. Caller content replaces the default. Must be used inside
/// a <see cref="Pagination"/> (using it outside throws the context error).
/// </summary>
/// <remarks>
/// Deviation from Kobalte: upstream's <c>Pagination.Ellipsis</c> is a bare
/// <c>&lt;li&gt;&lt;div&gt;</c> rendering whatever children the caller passes (its
/// <c>ellipsisComponent</c> decides the text); here the <c>…</c>/“More pages” pairing is the
/// default content, since the parts are components, and the caller's attributes land on the
/// <c>&lt;li&gt;</c>. The visually hidden span carries the library's functional
/// visually-hidden style (see <c>SwitchState.VisuallyHiddenStyle</c> in the forms family) —
/// hiding for function, not decoration; no CSS ships here.
/// </remarks>
public sealed class PaginationEllipsis : Component
{
    /// <summary>The ellipsis content. Null renders the default <c>…</c> plus visually hidden "More pages".</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        _ = Use(PaginationState.Context);
        Content content;
        if (ChildContent is not null)
        {
            content = ChildContent;
        }
        else
        {
            content = Spread(
                Span(Attr("aria-hidden", "true"), Text("…")),
                Span(Style(Forms.SwitchState.VisuallyHiddenStyle), Text(I18n.Translate(I18nKeys.PaginationMorePages, "More pages"))));
        }

        return Li(
            Part.Slot("pagination-ellipsis"),
            Splat(Attributes),
            content);
    }
}

/// <summary>
/// Shared builder for the <c>&lt;li&gt;</c>-wrapped jump buttons
/// (<see cref="PaginationFirst"/>, <see cref="PaginationPrevious"/>,
/// <see cref="PaginationNext"/>, <see cref="PaginationLast"/>): the list item carries the
/// part's <c>data-slot</c>, the button carries the <c>&lt;part&gt;-button</c> slot, the
/// caller's attributes, the disabled state (native <c>disabled</c> plus
/// <c>aria-disabled</c>/<c>data-disabled</c>, also while the whole pagination is disabled)
/// and the click that navigates. Internal.
/// </summary>
internal static class PaginationNavButton
{
    /// <summary>Builds one jump-button list item.</summary>
    /// <param name="group">The enclosing pagination's shared state.</param>
    /// <param name="slot">The part name published on the <c>&lt;li&gt;</c> (for example <c>"pagination-previous"</c>).</param>
    /// <param name="buttonSlot">The button's slot (<c>&lt;slot&gt;-button</c>).</param>
    /// <param name="target">Reads the page the button navigates to (evaluated at click time).</param>
    /// <param name="atBound">Reads whether the button is at its bound (disables it, together with the group's disabled flag).</param>
    /// <param name="attributes">The caller's attributes, splatted onto the button after its own.</param>
    /// <param name="content">The button's content, or its default text when null.</param>
    /// <param name="defaultText">The default button text (for example <c>"Previous"</c>).</param>
    public static Node Build(
        PaginationState group,
        string slot,
        string buttonSlot,
        Func<int> target,
        Func<bool> atBound,
        Content[] attributes,
        Slot? content,
        string defaultText) =>
        Li(
            Part.Slot(slot),
            Html.Button(
                Attr("type", "button"),
                Part.Slot(buttonSlot),
                Attr("disabled", () => atBound() || group.Disabled.Value ? "" : null),
                Attr("aria-disabled", () => atBound() || group.Disabled.Value ? "true" : null),
                DataState.Disabled(() => atBound() || group.Disabled.Value),
                Splat(attributes),
                OnClick(() => group.SetPage(target())),
                content is null ? Text(defaultText) : content));
}

/// <summary>
/// A button that jumps to the previous page: an <c>&lt;li data-slot="pagination-previous"&gt;</c>
/// wrapping a <c>&lt;button data-slot="pagination-previous-button"&gt;</c> (the caller's
/// attributes land on the button), disabled (with <c>aria-disabled</c>/<c>data-disabled</c>)
/// on the first page or while the pagination is disabled. Without content it shows
/// "Previous". Must be used inside a <see cref="Pagination"/> (using it outside throws the
/// context error). Modeled on Kobalte's <c>Pagination.Previous</c>.
/// </summary>
/// <remarks>
/// Deviation from Kobalte: upstream also publishes <c>tabindex="-1"</c> on the disabled
/// button (redundant with the native <c>disabled</c>, which already removes it from the tab
/// order); here only the native disabled state is published. The caller's attributes land on
/// the button, not the <c>&lt;li&gt;</c>.
/// </remarks>
public sealed class PaginationPrevious : Component
{
    /// <summary>The button's content. Null shows "Previous".</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var group = Use(PaginationState.Context);
        return PaginationNavButton.Build(
            group,
            "pagination-previous",
            "pagination-previous-button",
            () => group.CurrentPage() - 1,
            () => group.CurrentPage() <= 1,
            Attributes,
            ChildContent,
            I18n.Translate(I18nKeys.PaginationPrevious, "Previous"));
    }
}

/// <summary>
/// A button that jumps to the next page: an <c>&lt;li data-slot="pagination-next"&gt;</c>
/// wrapping a <c>&lt;button data-slot="pagination-next-button"&gt;</c> (the caller's
/// attributes land on the button), disabled (with <c>aria-disabled</c>/<c>data-disabled</c>)
/// on the last page or while the pagination is disabled. Without content it shows "Next".
/// Must be used inside a <see cref="Pagination"/> (using it outside throws the context
/// error). Modeled on Kobalte's <c>Pagination.Next</c>; see <see cref="PaginationPrevious"/>
/// for the deviations.
/// </summary>
public sealed class PaginationNext : Component
{
    /// <summary>The button's content. Null shows "Next".</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var group = Use(PaginationState.Context);
        return PaginationNavButton.Build(
            group,
            "pagination-next",
            "pagination-next-button",
            () => group.CurrentPage() + 1,
            () => group.CurrentPage() >= group.Count,
            Attributes,
            ChildContent,
            I18n.Translate(I18nKeys.PaginationNext, "Next"));
    }
}

/// <summary>
/// A button that jumps to the first page: an <c>&lt;li data-slot="pagination-first"&gt;</c>
/// wrapping a <c>&lt;button data-slot="pagination-first-button"&gt;</c> (the caller's
/// attributes land on the button), disabled (with <c>aria-disabled</c>/<c>data-disabled</c>)
/// on the first page or while the pagination is disabled. Without content it shows "First".
/// Must be used inside a <see cref="Pagination"/> (using it outside throws the context
/// error). An extension beyond Kobalte (which ships only Previous/Next); see
/// <see cref="PaginationPrevious"/> for the shared deviations.
/// </summary>
public sealed class PaginationFirst : Component
{
    /// <summary>The button's content. Null shows "First".</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var group = Use(PaginationState.Context);
        return PaginationNavButton.Build(
            group,
            "pagination-first",
            "pagination-first-button",
            () => 1,
            () => group.CurrentPage() <= 1,
            Attributes,
            ChildContent,
            I18n.Translate(I18nKeys.PaginationFirst, "First"));
    }
}

/// <summary>
/// A button that jumps to the last page: an <c>&lt;li data-slot="pagination-last"&gt;</c>
/// wrapping a <c>&lt;button data-slot="pagination-last-button"&gt;</c> (the caller's
/// attributes land on the button), disabled (with <c>aria-disabled</c>/<c>data-disabled</c>)
/// on the last page or while the pagination is disabled. Without content it shows "Last".
/// Must be used inside a <see cref="Pagination"/> (using it outside throws the context
/// error). An extension beyond Kobalte (which ships only Previous/Next); see
/// <see cref="PaginationPrevious"/> for the shared deviations.
/// </summary>
public sealed class PaginationLast : Component
{
    /// <summary>The button's content. Null shows "Last".</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var group = Use(PaginationState.Context);
        return PaginationNavButton.Build(
            group,
            "pagination-last",
            "pagination-last-button",
            () => group.Count,
            () => group.CurrentPage() >= group.Count,
            Attributes,
            ChildContent,
            I18n.Translate(I18nKeys.PaginationLast, "Last"));
    }
}
