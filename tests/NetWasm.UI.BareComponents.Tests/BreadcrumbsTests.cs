using NetWasm.UI;
using NetWasm.UI.Reactive;
using NetWasm.UI.Testing;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents.Tests;

/// <summary>
/// Covers the <see cref="Breadcrumbs"/> family: the <c>nav</c> root with its default (and
/// caller-overridden) <c>aria-label</c>, the list/item parts, link enabled/current/
/// disabled behavior (including a caller <c>aria-current</c> winning), the separator's
/// default/custom/overriding content, caller attributes on every part, and the separator
/// throwing outside a trail.
/// </summary>
public class BreadcrumbsTests
{
    private static BreadcrumbsLink MakeLink(string text, string? href = null, bool current = false, Prop<bool>? disabled = null) => new()
    {
        Href = href,
        Current = current,
        Disabled = disabled ?? false,
        ChildContent = new Slot(() => Text(text)),
    };

    private static BreadcrumbsItem MakeItem(BreadcrumbsLink link, BreadcrumbsSeparator? separator = null)
    {
        var parts = new Content[] { link };
        var withSeparator = new Content[separator is null ? parts.Length : parts.Length + 1];
        parts.CopyTo(withSeparator, 0);
        if (separator is not null) withSeparator[withSeparator.Length - 1] = separator;
        return new BreadcrumbsItem { ChildContent = new Slot(() => withSeparator) };
    }

    private static Breadcrumbs Root(Slot? separator = null, params Content[] items) => new()
    {
        Separator = separator,
        ChildContent = new Slot(() => new Content[]
        {
            new BreadcrumbsList { ChildContent = new Slot(() => items) },
        }),
    };

    private static Breadcrumbs Trail(Slot? separator = null) => Root(separator,
        MakeItem(MakeLink("Home", "/"), new BreadcrumbsSeparator()),
        MakeItem(MakeLink("Components", "/components"), new BreadcrumbsSeparator()),
        MakeItem(MakeLink("Breadcrumbs", current: true)));

    [Fact]
    public void Renders_a_nav_with_the_default_aria_label_and_the_trail_parts()
    {
        using var r = TestRenderer.Render(Trail());

        var nav = r.Find("nav[data-slot=breadcrumbs]");
        Assert.Equal("Breadcrumbs", nav.GetAttribute("aria-label"));
        Assert.Equal("ol", r.Find("[data-slot=breadcrumbs-list]").Tag);
        Assert.Equal(3, r.FindAll("[data-slot=breadcrumbs-item]").Count);
        Assert.Equal(3, r.FindAll("[data-slot=breadcrumbs-link]").Count);
        Assert.Equal(2, r.FindAll("[data-slot=breadcrumbs-separator]").Count);
    }

    [Fact]
    public void The_caller_can_override_the_aria_label_through_the_splat()
    {
        var root = Trail();
        root.Attributes = [Attr("aria-label", "You are here"), Attr("data-testid", "crumbs")];
        using var r = TestRenderer.Render(root);

        var nav = r.Find("[data-testid=crumbs]");
        Assert.Equal("You are here", nav.GetAttribute("aria-label"));
        Assert.Equal("breadcrumbs", nav.GetAttribute("data-slot"));
    }

    [Fact]
    public void Enabled_links_carry_href_and_no_current_or_disabled_state()
    {
        using var r = TestRenderer.Render(Trail());

        var home = r.FindAll("[data-slot=breadcrumbs-link]")[0];
        Assert.Equal("/", home.GetAttribute("href"));
        Assert.False(home.HasAttribute("role"));
        Assert.False(home.HasAttribute("aria-current"));
        Assert.False(home.HasAttribute("data-current"));
        Assert.False(home.HasAttribute("aria-disabled"));
        Assert.False(home.HasAttribute("data-disabled"));
        Assert.Equal("Home", home.Text);
    }

    [Fact]
    public void The_current_link_is_page_current_and_disabled_like_kobaltes_link_composition()
    {
        using var r = TestRenderer.Render(Trail());

        var current = r.FindAll("[data-slot=breadcrumbs-link]")[2];
        Assert.Equal("page", current.GetAttribute("aria-current"));
        Assert.True(current.HasAttribute("data-current"));
        Assert.Equal("", current.GetAttribute("data-current"));
        Assert.False(current.HasAttribute("href"));
        // No href means no implicit link role, so role="link" is explicit (no tabindex).
        Assert.Equal("link", current.GetAttribute("role"));
        Assert.False(current.HasAttribute("tabindex"));
        Assert.Equal("true", current.GetAttribute("aria-disabled"));
        Assert.True(current.HasAttribute("data-disabled"));
    }

    [Fact]
    public void A_caller_aria_current_wins_over_the_default_page()
    {
        var link = MakeLink("Breadcrumbs", current: true);
        link.Attributes = [Attr("aria-current", "true")];
        using var r = TestRenderer.Render(Root(items: [MakeItem(link)]));

        var el = r.Find("[data-slot=breadcrumbs-link]");
        Assert.Equal("true", el.GetAttribute("aria-current"));
        Assert.True(el.HasAttribute("data-current"));
        Assert.Equal("true", el.GetAttribute("aria-disabled"));
    }

    [Fact]
    public void A_disabled_link_gets_no_href_and_no_current_state()
    {
        using var r = TestRenderer.Render(Root(items: [MakeItem(MakeLink("Home", "/", disabled: true))]));

        var link = r.Find("[data-slot=breadcrumbs-link]");
        Assert.False(link.HasAttribute("href"));
        Assert.Equal("link", link.GetAttribute("role"));
        Assert.Equal("true", link.GetAttribute("aria-disabled"));
        Assert.True(link.HasAttribute("data-disabled"));
        Assert.False(link.HasAttribute("aria-current"));
        Assert.False(link.HasAttribute("data-current"));
    }

    [Fact]
    public void A_current_link_never_carries_an_href_even_when_one_is_given()
    {
        using var r = TestRenderer.Render(Root(items: [MakeItem(MakeLink("Here", "/here", current: true))]));

        Assert.False(r.Find("[data-slot=breadcrumbs-link]").HasAttribute("href"));
    }

    [Fact]
    public void Disabled_follows_its_signal_reactively()
    {
        var disabled = new Signal<bool>(false);
        using var r = TestRenderer.Render(Root(items: [MakeItem(MakeLink("Home", "/", disabled: disabled))]));

        var link = r.Find("[data-slot=breadcrumbs-link]");
        Assert.Equal("/", link.GetAttribute("href"));
        Assert.False(link.HasAttribute("role"));
        Assert.False(link.HasAttribute("data-disabled"));

        disabled.Value = true;
        Assert.False(link.HasAttribute("href"));
        Assert.Equal("link", link.GetAttribute("role"));
        Assert.Equal("true", link.GetAttribute("aria-disabled"));
        Assert.True(link.HasAttribute("data-disabled"));

        disabled.Value = false;
        Assert.Equal("/", link.GetAttribute("href"));
        Assert.False(link.HasAttribute("role"));
        Assert.False(link.HasAttribute("aria-disabled"));
        Assert.False(link.HasAttribute("data-disabled"));
    }

    [Fact]
    public void Separators_render_the_default_slash_hidden_from_assistive_technology()
    {
        using var r = TestRenderer.Render(Trail());

        Assert.Equal(2, r.FindAll("[data-slot=breadcrumbs-separator]").Count);
        foreach (var separator in r.FindAll("[data-slot=breadcrumbs-separator]"))
        {
            Assert.Equal("span", separator.Tag);
            Assert.Equal("/", separator.Text);
            Assert.Equal("true", separator.GetAttribute("aria-hidden"));
        }
    }

    [Fact]
    public void Separators_render_the_root_separator_content_when_set()
    {
        using var r = TestRenderer.Render(Trail(new Slot(() => Text(">"))));

        foreach (var separator in r.FindAll("[data-slot=breadcrumbs-separator]"))
        {
            Assert.Equal(">", separator.Text);
        }
    }

    [Fact]
    public void A_separator_with_its_own_content_overrides_the_root_separator()
    {
        var separator = new BreadcrumbsSeparator { ChildContent = new Slot(() => Text("custom")) };
        var root = Root(new Slot(() => Text(">")), MakeItem(MakeLink("Home", "/"), separator));
        using var r = TestRenderer.Render(root);

        var el = r.Find("[data-slot=breadcrumbs-separator]");
        Assert.Equal("custom", el.Text);
        Assert.Equal("true", el.GetAttribute("aria-hidden"));
    }

    [Fact]
    public void The_callers_attributes_land_on_each_part()
    {
        var link = MakeLink("Home", "/");
        link.Attributes = [Attr("data-testid", "the-link")];
        var separator = new BreadcrumbsSeparator();
        separator.Attributes = [Attr("data-testid", "the-separator")];
        var item = MakeItem(link, separator);
        item.Attributes = [Attr("data-testid", "the-item")];
        var list = new BreadcrumbsList { ChildContent = new Slot(() => new Content[] { item }) };
        list.Attributes = [Attr("data-testid", "the-list")];
        var root = new Breadcrumbs { ChildContent = new Slot(() => new Content[] { list }) };
        root.Attributes = [Attr("data-testid", "the-root")];

        using var r = TestRenderer.Render(root);

        Assert.Equal("breadcrumbs", r.Find("[data-testid=the-root]").GetAttribute("data-slot"));
        Assert.Equal("breadcrumbs-list", r.Find("[data-testid=the-list]").GetAttribute("data-slot"));
        Assert.Equal("breadcrumbs-item", r.Find("[data-testid=the-item]").GetAttribute("data-slot"));
        Assert.Equal("breadcrumbs-link", r.Find("[data-testid=the-link]").GetAttribute("data-slot"));
        Assert.Equal("breadcrumbs-separator", r.Find("[data-testid=the-separator]").GetAttribute("data-slot"));
    }

    [Fact]
    public void A_part_outside_a_Breadcrumbs_throws_the_context_error()
    {
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new BreadcrumbsList()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new BreadcrumbsItem()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(MakeLink("Home", "/")));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new BreadcrumbsSeparator()));
    }
}
