using System;
using System.Collections.Generic;
using NetWasm.UI;
using NetWasm.UI.Reactive;
using NetWasm.UI.Testing;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents.Tests;

/// <summary>
/// Covers the <see cref="Pagination"/> family: the <c>nav</c> root (default and
/// caller-overridden <c>aria-label</c>), the computed elision list (directly against
/// <see cref="PaginationState.ComputeItems"/>, including Kobalte's count-7 click-through
/// sequence and its sibling/fixed-items cases, plus the boundary-count generalization),
/// default/controlled page with <c>OnPageChange</c> firing only for user navigation,
/// clamping to <c>[1, Count]</c>, the ellipsis rendering, first/previous/next/last jumps
/// and their disabled states, current aria/data on item and link, the <c>href</c> factory
/// anchors, manual composition, custom item/ellipsis slots, caller attributes, and parts
/// outside the root throwing.
/// </summary>
public class PaginationTests
{
    private static Pagination Standard(
        List<int>? changes = null,
        Signal<int>? page = null,
        int defaultPage = 1,
        int count = 10,
        int siblingCount = 1,
        int boundaryCount = 1,
        bool showFirst = true,
        bool showLast = true,
        string fixedItems = "",
        Prop<bool>? disabled = null,
        Func<int, string>? href = null,
        Content[]? rootAttributes = null,
        Content[]? itemsAttributes = null) => new()
    {
        Page = page,
        DefaultPage = defaultPage,
        OnPageChange = changes is null ? null : changes.Add,
        Count = count,
        SiblingCount = siblingCount,
        BoundaryCount = boundaryCount,
        ShowFirst = showFirst,
        ShowLast = showLast,
        FixedItems = fixedItems,
        Disabled = disabled ?? false,
        Href = href,
        Attributes = rootAttributes ?? [],
        ChildContent = new Slot(() => new Content[]
        {
            new PaginationItems
            {
                Attributes = itemsAttributes ?? [],
                Before = new Slot(() => new Content[]
                {
                    new PaginationFirst { ChildContent = new Slot(() => Text("First")) },
                    new PaginationPrevious { ChildContent = new Slot(() => Text("Previous")) },
                }),
                ChildContent = new Slot(() => new Content[]
                {
                    new PaginationNext { ChildContent = new Slot(() => Text("Next")) },
                    new PaginationLast { ChildContent = new Slot(() => Text("Last")) },
                }),
            },
        }),
    };

    private static List<string> LinkTexts(TestRenderer r)
    {
        var texts = new List<string>();
        foreach (var link in r.FindAll("[data-slot=pagination-link]")) texts.Add(link.Text);
        return texts;
    }

    private static TestElement LinkByText(TestRenderer r, string text)
    {
        foreach (var link in r.FindAll("[data-slot=pagination-link]"))
        {
            if (link.Text == text) return link;
        }

        throw new InvalidOperationException("No pagination link with text: " + text);
    }

    private static string CurrentText(TestRenderer r)
    {
        foreach (var link in r.FindAll("[data-slot=pagination-link]"))
        {
            if (link.GetAttribute("aria-current") == "page") return link.Text;
        }

        return "";
    }

    private static List<string> EntryTexts(IReadOnlyList<PaginationPageItem> entries)
    {
        var texts = new List<string>();
        foreach (var entry in entries) texts.Add(entry.IsEllipsis ? "…" : entry.Page.ToString());
        return texts;
    }

    [Fact]
    public void Renders_a_nav_with_the_default_label_the_items_list_and_all_pages_when_small()
    {
        using var r = TestRenderer.Render(Standard(count: 5));

        var nav = r.Find("nav[data-slot=pagination]");
        Assert.Equal("Pagination", nav.GetAttribute("aria-label"));
        Assert.False(nav.HasAttribute("data-disabled"));
        Assert.Equal("ul", r.Find("[data-slot=pagination-items]").Tag);
        Assert.Equal(new[] { "1", "2", "3", "4", "5" }, LinkTexts(r));
        Assert.Empty(r.FindAll("[data-slot=pagination-ellipsis]"));
        Assert.Equal("1", CurrentText(r));
    }

    [Fact]
    public void The_caller_can_override_the_aria_label_through_the_splat()
    {
        using var r = TestRenderer.Render(Standard(
            rootAttributes: [Attr("aria-label", "Sites"), Attr("data-testid", "pager")]));

        var nav = r.Find("[data-testid=pager]");
        Assert.Equal("Sites", nav.GetAttribute("aria-label"));
        Assert.Equal("pagination", nav.GetAttribute("data-slot"));
    }

    [Fact]
    public void DefaultPage_marks_the_current_item_and_link()
    {
        using var r = TestRenderer.Render(Standard(defaultPage: 4, count: 10));

        Assert.Equal(new[] { "1", "3", "4", "5", "10" }, LinkTexts(r));
        var current = LinkByText(r, "4");
        Assert.Equal("page", current.GetAttribute("aria-current"));
        Assert.Equal("", current.GetAttribute("data-current"));
        Assert.False(current.HasAttribute("data-disabled"));

        var currentItems = new List<TestElement>();
        foreach (var item in r.FindAll("[data-slot=pagination-item]"))
        {
            if (item.HasAttribute("data-current")) currentItems.Add(item);
        }

        Assert.Single(currentItems);
        Assert.Equal("4", currentItems[0].GetAttribute("data-slot-value"));
        Assert.Equal("li", currentItems[0].Tag);

        var others = LinkByText(r, "3");
        Assert.False(others.HasAttribute("aria-current"));
        Assert.False(others.HasAttribute("data-current"));
    }

    [Fact]
    public void Clicking_a_link_navigates_and_reports_once_per_change()
    {
        var changes = new List<int>();
        using var r = TestRenderer.Render(Standard(changes, defaultPage: 2));

        var nextButton = r.Find("[data-slot=pagination-next-button]");
        r.Click(nextButton);
        Assert.Equal(new[] { 3 }, changes);
        Assert.Equal("3", CurrentText(r));

        // Clicking the current page's link changes nothing and reports nothing.
        r.Click(LinkByText(r, "3"));
        Assert.Equal(new[] { 3 }, changes);

        r.Click(LinkByText(r, "4"));
        Assert.Equal(new[] { 3, 4 }, changes);
        Assert.Equal("4", CurrentText(r));
    }

    [Fact]
    public void Controlled_page_follows_the_caller_signal_without_reporting_caller_writes()
    {
        var changes = new List<int>();
        var page = new Signal<int>(4);
        using var r = TestRenderer.Render(Standard(changes, page: page));

        Assert.Equal("4", CurrentText(r));
        Assert.Empty(changes);

        // A user change reports but does not write the caller's signal.
        r.Click(r.Find("[data-slot=pagination-next-button]"));
        Assert.Equal(new[] { 5 }, changes);
        Assert.Equal(4, page.Value);
        Assert.Equal("4", CurrentText(r));

        // A caller write moves the page without reporting.
        page.Value = 7;
        Assert.Equal("7", CurrentText(r));
        Assert.Equal(new[] { 5 }, changes);

        r.Click(r.Find("[data-slot=pagination-previous-button]"));
        Assert.Equal(new[] { 5, 6 }, changes);
        Assert.Equal(7, page.Value);
    }

    [Fact]
    public void Controlled_page_with_a_writeback_handler_follows_user_changes()
    {
        var page = new Signal<int>(2);
        var changes = new List<int>();
        var root = new Pagination
        {
            Page = page,
            Count = 5,
            OnPageChange = value =>
            {
                page.Value = value;
                changes.Add(value);
            },
            ChildContent = new Slot(() => new Content[] { new PaginationItems() }),
        };
        using var r = TestRenderer.Render(root);

        Assert.Empty(changes);
        r.Click(LinkByText(r, "4"));
        Assert.Equal(new[] { 4 }, changes);
        Assert.Equal(4, page.Value);
        Assert.Equal("4", CurrentText(r));
    }

    [Fact]
    public void Out_of_range_pages_clamp_to_the_bounds()
    {
        var changes = new List<int>();
        using (var r = TestRenderer.Render(Standard(changes, defaultPage: 99, count: 10)))
        {
            Assert.Equal("10", CurrentText(r));
            Assert.Empty(changes);
            // Next is at its bound and disabled: clicking it changes nothing.
            r.Click(r.Find("[data-slot=pagination-next-button]"));
            Assert.Empty(changes);
            Assert.Equal("10", CurrentText(r));
        }

        using (var r = TestRenderer.Render(Standard(changes, defaultPage: 0, count: 10)))
        {
            Assert.Equal("1", CurrentText(r));
            r.Click(r.Find("[data-slot=pagination-previous-button]"));
            Assert.Empty(changes);
            Assert.Equal("1", CurrentText(r));
        }

        // A controlled signal outside the range presents clamped too.
        var page = new Signal<int>(-3);
        using (var r = TestRenderer.Render(Standard(changes, page: page, count: 4)))
        {
            Assert.Equal("1", CurrentText(r));
            Assert.Empty(changes);
        }
    }

    [Fact]
    public void Elision_matches_kobaltes_count_seven_sequence()
    {
        // Kobalte's pagination.test.tsx: count=7, siblingCount=1 (default), clicking Next
        // from page 1 through page 7.
        var expected = new[]
        {
            new[] { "1", "2", "…" , "7" },
            new[] { "1", "2", "3", "…", "7" },
            new[] { "1", "2", "3", "4", "…", "7" },
            new[] { "1", "…", "3", "4", "5", "…", "7" },
            new[] { "1", "…", "4", "5", "6", "7" },
            new[] { "1", "…", "5", "6", "7" },
            new[] { "1", "…", "6", "7" },
        };
        for (var page = 1; page <= 7; page++)
        {
            var entries = PaginationState.ComputeItems(7, page, 1, 1, true, true, "");
            Assert.Equal(expected[page - 1], EntryTexts(entries));
        }
    }

    [Fact]
    public void Clicking_through_renders_the_kobalte_sequence()
    {
        using var r = TestRenderer.Render(Standard(count: 7));
        var next = r.Find("[data-slot=pagination-next-button]");

        Assert.Equal(new[] { "1", "2", "7" }, LinkTexts(r));
        Assert.Single(r.FindAll("[data-slot=pagination-ellipsis]"));

        r.Click(next);
        Assert.Equal(new[] { "1", "2", "3", "7" }, LinkTexts(r));
        Assert.Single(r.FindAll("[data-slot=pagination-ellipsis]"));

        r.Click(next);
        Assert.Equal(new[] { "1", "2", "3", "4", "7" }, LinkTexts(r));
        Assert.Single(r.FindAll("[data-slot=pagination-ellipsis]"));

        r.Click(next);
        Assert.Equal(new[] { "1", "3", "4", "5", "7" }, LinkTexts(r));
        Assert.Equal(2, r.FindAll("[data-slot=pagination-ellipsis]").Count);

        r.Click(next);
        Assert.Equal(new[] { "1", "4", "5", "6", "7" }, LinkTexts(r));
        Assert.Single(r.FindAll("[data-slot=pagination-ellipsis]"));

        r.Click(next);
        Assert.Equal(new[] { "1", "5", "6", "7" }, LinkTexts(r));
        Assert.Single(r.FindAll("[data-slot=pagination-ellipsis]"));

        r.Click(next);
        Assert.Equal(new[] { "1", "6", "7" }, LinkTexts(r));
        Assert.Single(r.FindAll("[data-slot=pagination-ellipsis]"));
    }

    [Fact]
    public void Elision_edge_cases_match_the_algorithm()
    {
        // A single page, and small counts rendered directly.
        Assert.Equal(new[] { "1" }, EntryTexts(PaginationState.ComputeItems(1, 1, 1, 1, true, true, "")));
        Assert.Equal(new[] { "1", "2", "3", "4", "5" }, EntryTexts(PaginationState.ComputeItems(5, 3, 1, 1, true, true, "")));
        // Count 6 with one sibling is just past the direct-render threshold.
        Assert.Equal(new[] { "1", "2", "3", "4", "…", "6" }, EntryTexts(PaginationState.ComputeItems(6, 3, 1, 1, true, true, "")));

        // Near the start and the end of a long list.
        Assert.Equal(new[] { "1", "2", "3", "…", "20" }, EntryTexts(PaginationState.ComputeItems(20, 2, 1, 1, true, true, "")));
        Assert.Equal(new[] { "1", "…", "18", "19", "20" }, EntryTexts(PaginationState.ComputeItems(20, 19, 1, 1, true, true, "")));

        // Two siblings (Kobalte's sibling test).
        Assert.Equal(
            new[] { "1", "2", "3", "4", "5", "6", "…", "10" },
            EntryTexts(PaginationState.ComputeItems(10, 4, 2, 1, true, true, "")));

        // No siblings.
        Assert.Equal(new[] { "1", "…", "5", "…", "10" }, EntryTexts(PaginationState.ComputeItems(10, 5, 0, 1, true, true, "")));

        // Hidden first/last (Kobalte's showFirst/showLast=false test).
        Assert.Equal(new[] { "…", "3", "4", "5", "…" }, EntryTexts(PaginationState.ComputeItems(10, 4, 1, 1, false, false, "")));

        // Fixed items (Kobalte's fixedItems tests, page 3 of 10).
        Assert.Equal(
            new[] { "1", "2", "3", "4", "5", "…", "10" },
            EntryTexts(PaginationState.ComputeItems(10, 3, 1, 1, true, true, "true")));
        Assert.Equal(
            new[] { "1", "2", "3", "4", "10" },
            EntryTexts(PaginationState.ComputeItems(10, 3, 1, 1, true, true, "no-ellipsis")));

        // The boundary-count generalization: two boundary pages, and none.
        Assert.Equal(
            new[] { "1", "2", "…", "9", "10", "11", "…", "19", "20" },
            EntryTexts(PaginationState.ComputeItems(20, 10, 1, 2, true, true, "")));
        Assert.Equal(
            new[] { "…", "9", "10", "11", "…" },
            EntryTexts(PaginationState.ComputeItems(20, 10, 1, 0, true, true, "")));

        // No pages at all.
        Assert.Empty(PaginationState.ComputeItems(0, 1, 1, 1, true, true, ""));
    }

    [Fact]
    public void Ellipses_render_a_hidden_visual_and_more_pages_text()
    {
        using var r = TestRenderer.Render(Standard(defaultPage: 5, count: 10));

        var ellipses = r.FindAll("[data-slot=pagination-ellipsis]");
        Assert.Equal(2, ellipses.Count);
        foreach (var ellipsis in ellipses)
        {
            Assert.Equal("li", ellipsis.Tag);
            Assert.Contains("More pages", ellipsis.Text);
        }

        var hidden = new List<TestElement>();
        foreach (var span in r.FindAll("span"))
        {
            if (span.GetAttribute("aria-hidden") == "true") hidden.Add(span);
        }

        Assert.Equal(2, hidden.Count);
        foreach (var span in hidden) Assert.Equal("…", span.Text);
    }

    [Fact]
    public void Jump_buttons_navigate_and_disable_at_the_bounds()
    {
        var changes = new List<int>();
        using var r = TestRenderer.Render(Standard(changes, defaultPage: 5, count: 10));

        var first = r.Find("[data-slot=pagination-first-button]");
        var previous = r.Find("[data-slot=pagination-previous-button]");
        var next = r.Find("[data-slot=pagination-next-button]");
        var last = r.Find("[data-slot=pagination-last-button]");
        Assert.Equal("li", r.Find("[data-slot=pagination-first]").Tag);
        foreach (var button in new[] { first, previous, next, last })
        {
            Assert.Equal("button", button.GetAttribute("type"));
            Assert.False(button.HasAttribute("disabled"));
            Assert.False(button.HasAttribute("data-disabled"));
            Assert.False(button.HasAttribute("aria-disabled"));
        }

        r.Click(last);
        Assert.Equal(new[] { 10 }, changes);
        Assert.Equal("10", CurrentText(r));
        Assert.True(next.HasAttribute("disabled"));
        Assert.True(next.HasAttribute("data-disabled"));
        Assert.Equal("true", next.GetAttribute("aria-disabled"));
        Assert.True(last.HasAttribute("disabled"));
        Assert.False(previous.HasAttribute("disabled"));
        Assert.False(first.HasAttribute("disabled"));

        // Clicking a bound-disabled button changes nothing.
        r.Click(next);
        Assert.Equal(new[] { 10 }, changes);

        r.Click(previous);
        Assert.Equal(new[] { 10, 9 }, changes);

        r.Click(first);
        Assert.Equal(new[] { 10, 9, 1 }, changes);
        Assert.Equal("1", CurrentText(r));
        Assert.True(first.HasAttribute("disabled"));
        Assert.True(previous.HasAttribute("data-disabled"));
        Assert.False(next.HasAttribute("disabled"));

        r.Click(r.Find("[data-slot=pagination-previous-button]"));
        Assert.Equal(new[] { 10, 9, 1 }, changes);
    }

    [Fact]
    public void The_href_factory_renders_anchors_that_still_navigate()
    {
        var changes = new List<int>();
        using var r = TestRenderer.Render(Standard(changes, count: 5, href: page => "/page/" + page.ToString()));

        var first = LinkByText(r, "1");
        Assert.Equal("a", first.Tag);
        Assert.Equal("/page/1", first.GetAttribute("href"));
        Assert.Equal("page", first.GetAttribute("aria-current"));

        r.Click(LinkByText(r, "3"));
        Assert.Equal(new[] { 3 }, changes);
        Assert.Equal("3", CurrentText(r));
        Assert.Equal("/page/3", LinkByText(r, "3").GetAttribute("href"));
    }

    [Fact]
    public void A_per_link_href_factory_wins_over_the_roots()
    {
        var root = new Pagination
        {
            Count = 3,
            Href = page => "/root/" + page.ToString(),
            ChildContent = new Slot(() => new Content[]
            {
                new PaginationList
                {
                    ChildContent = new Slot(() => new Content[]
                    {
                        new PaginationItem
                        {
                            Value = 2,
                            ChildContent = new Slot(() => new Content[]
                            {
                                new PaginationLink
                                {
                                    Href = page => "/own/" + page.ToString(),
                                    ChildContent = new Slot(() => Text("Two")),
                                },
                            }),
                        },
                    }),
                },
            }),
        };
        using var r = TestRenderer.Render(root);

        var link = r.Find("[data-slot=pagination-link]");
        Assert.Equal("a", link.Tag);
        Assert.Equal("/own/2", link.GetAttribute("href"));
    }

    [Fact]
    public void A_disabled_pagination_disables_every_control_and_blocks_navigation()
    {
        var changes = new List<int>();
        using var r = TestRenderer.Render(Standard(changes, count: 5, disabled: true, href: page => "/p/" + page.ToString()));

        Assert.True(r.Find("nav[data-slot=pagination]").HasAttribute("data-disabled"));
        var link = LinkByText(r, "2");
        Assert.Equal("a", link.Tag);
        Assert.False(link.HasAttribute("href"));
        Assert.Equal("link", link.GetAttribute("role"));
        Assert.Equal("true", link.GetAttribute("aria-disabled"));
        Assert.True(link.HasAttribute("data-disabled"));
        Assert.True(r.Find("[data-slot=pagination-next-button]").HasAttribute("disabled"));

        r.Click(link);
        r.Click(r.Find("[data-slot=pagination-next-button]"));
        Assert.Empty(changes);
        Assert.Equal("1", CurrentText(r));
    }

    [Fact]
    public void Manual_composition_with_the_list_item_and_link_parts()
    {
        var changes = new List<int>();
        var root = new Pagination
        {
            Count = 3,
            DefaultPage = 1,
            OnPageChange = changes.Add,
            ChildContent = new Slot(() => new Content[]
            {
                new PaginationList
                {
                    ChildContent = new Slot(() => new Content[]
                    {
                        new PaginationItem
                        {
                            Value = 2,
                            ChildContent = new Slot(() => new Content[]
                            {
                                new PaginationLink { ChildContent = new Slot(() => Text("Two")) },
                            }),
                        },
                        new PaginationEllipsis(),
                        new PaginationItem
                        {
                            Value = 3,
                            ChildContent = new Slot(() => new Content[]
                            {
                                new PaginationLink { ChildContent = new Slot(() => Text("Three")) },
                            }),
                        },
                    }),
                },
            }),
        };
        using var r = TestRenderer.Render(root);

        Assert.Equal("ul", r.Find("[data-slot=pagination-list]").Tag);
        var items = r.FindAll("[data-slot=pagination-item]");
        Assert.Equal(2, items.Count);
        Assert.Equal("2", items[0].GetAttribute("data-slot-value"));
        Assert.Equal("3", items[1].GetAttribute("data-slot-value"));
        Assert.Single(r.FindAll("[data-slot=pagination-ellipsis]"));

        r.Click(LinkByText(r, "Three"));
        Assert.Equal(new[] { 3 }, changes);
        Assert.Equal("Three", CurrentText(r));
    }

    [Fact]
    public void Custom_item_and_ellipsis_slots_render_inside_the_items()
    {
        var changes = new List<int>();
        var root = new Pagination
        {
            Count = 10,
            DefaultPage = 5,
            OnPageChange = changes.Add,
            ChildContent = new Slot(() => new Content[]
            {
                new PaginationItems
                {
                    Item = new Slot<PaginationPageItem>(entry => new PaginationLink
                    {
                        ChildContent = new Slot(() => Text("Page " + entry.Page.ToString())),
                    }.Render()),
                    Ellipsis = new Slot(() => Text("···")),
                },
            }),
        };
        using var r = TestRenderer.Render(root);

        Assert.Contains("Page 1", LinkTexts(r));
        Assert.Contains("Page 5", LinkTexts(r));
        var ellipses = r.FindAll("[data-slot=pagination-ellipsis]");
        Assert.Equal(2, ellipses.Count);
        Assert.Equal("···", ellipses[0].Text);

        r.Click(LinkByText(r, "Page 6"));
        Assert.Equal(new[] { 6 }, changes);
    }

    [Fact]
    public void The_callers_attributes_land_on_each_part()
    {
        using var r = TestRenderer.Render(Standard(
            count: 5,
            rootAttributes: [Class("pager"), Attr("data-testid", "the-root")],
            itemsAttributes: [Class("the-list"), Attr("data-testid", "the-items")]));

        var root = r.Find("[data-testid=the-root]");
        Assert.Equal("pager", root.GetAttribute("class"));
        Assert.Equal("pagination", root.GetAttribute("data-slot"));

        var items = r.Find("[data-testid=the-items]");
        Assert.Equal("the-list", items.GetAttribute("class"));
        Assert.Equal("pagination-items", items.GetAttribute("data-slot"));
    }

    [Fact]
    public void Parts_outside_a_Pagination_throw_the_context_error()
    {
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new PaginationList()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new PaginationItems()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new PaginationItem { Value = 1 }));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new PaginationLink()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new PaginationEllipsis()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new PaginationPrevious()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new PaginationNext()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new PaginationFirst()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new PaginationLast()));
    }

    [Fact]
    public void A_link_outside_an_item_inside_a_pagination_throws_the_item_context_error()
    {
        var root = new Pagination
        {
            Count = 3,
            ChildContent = new Slot(() => new Content[] { new PaginationLink() }),
        };
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(root));
    }
}
