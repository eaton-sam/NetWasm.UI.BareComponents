using System.Collections.Generic;
using NetWasm.UI;
using NetWasm.UI.Dom;
using NetWasm.UI.Reactive;
using NetWasm.UI.Testing;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents.Tests;

/// <summary>
/// Covers <see cref="NavigationMenu"/> and its parts: nav/list/item/trigger/content/link
/// markup and ARIA, one open item at a time, hover intent on the fake clock
/// (<see cref="TestRenderer.AdvanceTime"/>: delayed open, delayed close, entering the content
/// cancelling a pending close, hover switching), click toggling, Escape closing with focus
/// restore, roving ArrowLeft/ArrowRight (and Home/End) between triggers including switching
/// the open item, the ArrowDown open key, the active link's <c>aria-current</c>, controlled
/// and default values, an outside press closing, caller attributes on every part, the disabled
/// trigger, timer disposal on removal, and parts outside their roots throwing. The viewport
/// tests add: only the active content renders, in the shared viewport (hidden and empty while
/// closed), the trigger-geometry CSS variables measured from <see cref="TestRenderer.SetRect"/>
/// rects (updated on switch, on resize and on a window resize), hover/Escape/ArrowDown working
/// in viewport mode, inline content still working with no viewport, and the viewport working
/// when built before the list.
/// </summary>
public class NavigationMenuTests
{
    private sealed class Options
    {
        public Signal<string?>? Value { get; set; }
        public List<string?> Changes { get; } = new();
        public bool DisableProducts { get; set; }
        public bool DocsActive { get; set; }
    }

    // The links are a factory, not a cached array: a panel that leaves and opens again
    // re-renders its slot, and a component instance can only be rendered once (a second
    // Render returns its disposed root node). Slot lambdas must build fresh instances,
    // exactly as a .nwui template's slot does.
    private static NavigationMenuItem ItemWithPanel(string value, string triggerClass, string triggerText, string contentClass, Func<Content[]> links, bool triggerDisabled = false) => new()
    {
        Value = value,
        Attributes = [Class("i-" + value)],
        ChildContent = new Slot(() => new Content[]
        {
            new NavigationMenuTrigger
            {
                Disabled = triggerDisabled,
                Attributes = [Class(triggerClass)],
                ChildContent = new Slot(() => Text(triggerText)),
            },
            new NavigationMenuContent
            {
                Attributes = [Class(contentClass), Attr("aria-label", triggerText)],
                ChildContent = new Slot(() => links()),
            },
        }),
    };

    private static NavigationMenuLink Link(string cls, string href, string text, bool active = false) => new()
    {
        Href = href,
        Active = active,
        Attributes = [Class(cls)],
        ChildContent = new Slot(() => Text(text)),
    };

    private static NavigationMenuList NavList(Options o) => new()
    {
        Attributes = [Attr("data-testid", "nav-list")],
        ChildContent = new Slot(() => new Content[]
        {
            ItemWithPanel("learn", "t-learn", "Learn", "c-learn", () => new Content[]
            {
                Link("l-started", "/learn/getting-started", "Getting started"),
                Link("l-guides", "/learn/guides", "Guides"),
            }),
            ItemWithPanel("products", "t-products", "Products", "c-products", () => new Content[]
            {
                Link("l-widgets", "/products/widgets", "Widgets"),
            }, o.DisableProducts),
            new NavigationMenuItem
            {
                Value = "docs",
                Attributes = [Class("i-docs")],
                ChildContent = new Slot(() => new Content[]
                {
                    Link("l-docs", "/docs", "Docs", o.DocsActive),
                }),
            },
        }),
    };

    private static NavigationMenu NewNavMenu(Options o, string? defaultValue = null, int openDelay = 200, int closeDelay = 300, string orientation = "horizontal", Content[]? rootAttributes = null) => new()
    {
        Value = o.Value,
        DefaultValue = defaultValue,
        OnValueChange = o.Changes.Add,
        OpenDelay = openDelay,
        CloseDelay = closeDelay,
        Orientation = orientation,
        Attributes = rootAttributes ?? [Attr("data-testid", "nav-root")],
        ChildContent = new Slot(() => new Content[] { NavList(o) }),
    };

    private static NavigationMenu NewNavMenuWithViewport(Options o, string? defaultValue = null, Content[]? viewportAttributes = null, Content[]? indicatorAttributes = null, bool viewportFirst = false)
    {
        Content viewport = new NavigationMenuViewport
        {
            Attributes = viewportAttributes ?? [Class("viewport"), Attr("data-testid", "nav-viewport")],
        };
        Content indicator = new NavigationMenuIndicator
        {
            Attributes = indicatorAttributes ?? [Class("indicator")],
        };
        Content list = NavList(o);
        var parts = viewportFirst
            ? new Content[] { viewport, list, indicator }
            : new Content[] { list, indicator, viewport };
        return new NavigationMenu
        {
            Value = o.Value,
            DefaultValue = defaultValue,
            OnValueChange = o.Changes.Add,
            OpenDelay = 200,
            CloseDelay = 300,
            Attributes = [Attr("data-testid", "nav-root")],
            ChildContent = new Slot(() => parts),
        };
    }

    private static TestElement ViewportOf(TestRenderer r) => r.Find("[data-slot=navigation-menu-viewport]");

    private static TestElement IndicatorOf(TestRenderer r) => r.Find("[data-slot=navigation-menu-indicator]");

    private static string? FocusedClass(TestRenderer r) => r.Focused?.GetAttribute("class");

    private static int ContentCount(TestRenderer r) => r.FindAll("[data-slot=navigation-menu-content]").Count;

    [Fact]
    public void Renders_nav_list_items_triggers_and_a_link_only_item()
    {
        var o = new Options();
        using var r = TestRenderer.Render(NewNavMenu(o));
        var root = r.Find("[data-testid=nav-root]");

        Assert.Equal("nav", root.Tag);
        Assert.Equal("navigation-menu", root.GetAttribute("data-slot"));
        Assert.Equal("Main", root.GetAttribute("aria-label"));
        Assert.Equal("horizontal", root.GetAttribute("data-orientation"));
        // aria-orientation lives on the list (the nav's navigation role does not support it).
        Assert.Null(root.GetAttribute("aria-orientation"));
        Assert.Equal("horizontal", r.Find("[data-testid=nav-list]").GetAttribute("aria-orientation"));
        Assert.Equal("horizontal", r.Find("[data-testid=nav-list]").GetAttribute("data-orientation"));
        Assert.Equal("", root.GetAttribute("data-closed"));
        Assert.Null(root.GetAttribute("data-expanded"));

        Assert.Equal("ul", r.Find("[data-testid=nav-list]").Tag);
        Assert.Equal("navigation-menu-list", r.Find("[data-testid=nav-list]").GetAttribute("data-slot"));
        Assert.Equal(3, r.FindAll("[data-slot=navigation-menu-item]").Count);
        Assert.Equal("learn", r.Find(".i-learn").GetAttribute("data-slot-value"));
        Assert.Equal("closed", r.Find(".i-learn").GetAttribute("data-state"));

        var learn = r.Find(".t-learn");
        Assert.Equal("button", learn.Tag);
        Assert.Equal("button", learn.GetAttribute("type"));
        Assert.Equal("navigation-menu-trigger", learn.GetAttribute("data-slot"));
        Assert.Equal("false", learn.GetAttribute("aria-expanded"));
        Assert.Equal("0", learn.GetAttribute("tabindex"));
        Assert.Equal("-1", r.Find(".t-products").GetAttribute("tabindex"));
        Assert.NotNull(learn.GetAttribute("aria-controls"));

        // Closed panels are not rendered at all.
        Assert.Equal(0, ContentCount(r));

        var docs = r.Find(".l-docs");
        Assert.Equal("a", docs.Tag);
        Assert.Equal("navigation-menu-link", docs.GetAttribute("data-slot"));
        Assert.Equal("/docs", docs.GetAttribute("href"));
        Assert.Null(docs.GetAttribute("aria-current"));
        Assert.Null(docs.GetAttribute("data-active"));
    }

    [Fact]
    public void The_aria_label_is_overridable_through_the_splat_and_vertical_orientation_publishes()
    {
        var o = new Options();
        using var r = TestRenderer.Render(NewNavMenu(o, orientation: "vertical", rootAttributes: [Attr("aria-label", "Primary")]));
        var root = r.Find("[data-slot=navigation-menu]");

        Assert.Equal("Primary", root.GetAttribute("aria-label"));
        Assert.Equal("vertical", root.GetAttribute("data-orientation"));
        Assert.Null(root.GetAttribute("aria-orientation"));
        Assert.Equal("vertical", r.Find("[data-slot=navigation-menu-list]").GetAttribute("aria-orientation"));
        Assert.Equal("vertical", r.Find("[data-slot=navigation-menu-list]").GetAttribute("data-orientation"));
    }

    [Fact]
    public void Clicking_a_trigger_opens_only_its_item_and_toggles_it_closed()
    {
        var o = new Options();
        using var r = TestRenderer.Render(NewNavMenu(o));

        r.Click(r.Find(".t-learn"));
        var content = r.Find(".c-learn");
        Assert.Equal("div", content.Tag);
        Assert.Equal("navigation-menu-content", content.GetAttribute("data-slot"));
        Assert.Equal("open", content.GetAttribute("data-state"));
        Assert.Equal(content.GetAttribute("id"), r.Find(".t-learn").GetAttribute("aria-controls"));
        Assert.Equal("true", r.Find(".t-learn").GetAttribute("aria-expanded"));
        Assert.Equal("open", r.Find(".i-learn").GetAttribute("data-state"));
        Assert.Equal("", r.Find("[data-testid=nav-root]").GetAttribute("data-expanded"));
        Assert.Equal(["learn"], o.Changes);

        // One open at a time: opening Products closes Learn.
        r.Click(r.Find(".t-products"));
        Assert.Equal(1, ContentCount(r));
        Assert.Single(r.FindAll(".c-products"));
        Assert.Equal("false", r.Find(".t-learn").GetAttribute("aria-expanded"));
        Assert.Equal(["learn", "products"], o.Changes);

        // Clicking the open trigger closes it.
        r.Click(r.Find(".t-products"));
        Assert.Equal(0, ContentCount(r));
        Assert.Equal("closed", r.Find(".t-products").GetAttribute("data-state"));
        Assert.Equal(["learn", "products", null], o.Changes);
    }

    [Fact]
    public void Hover_opens_after_OpenDelay_and_closes_after_CloseDelay()
    {
        var o = new Options();
        using var r = TestRenderer.Render(NewNavMenu(o));
        var trigger = r.Find(".t-learn");

        TestKit.PointerEnter(r, trigger);
        r.AdvanceTime(199);
        Assert.Equal(0, ContentCount(r));
        Assert.Empty(o.Changes);

        r.AdvanceTime(1);
        Assert.Equal(1, ContentCount(r));
        Assert.Equal(["learn"], o.Changes);

        TestKit.PointerLeave(r, trigger);
        r.AdvanceTime(299);
        Assert.Equal(1, ContentCount(r));

        r.AdvanceTime(1);
        Assert.Equal(0, ContentCount(r));
        Assert.Equal(["learn", null], o.Changes);
    }

    [Fact]
    public void Leaving_before_the_open_delay_cancels_the_opening()
    {
        var o = new Options();
        using var r = TestRenderer.Render(NewNavMenu(o));
        var trigger = r.Find(".t-learn");

        TestKit.PointerEnter(r, trigger);
        r.AdvanceTime(100);
        TestKit.PointerLeave(r, trigger);
        r.AdvanceTime(1000);

        Assert.Equal(0, ContentCount(r));
        Assert.Empty(o.Changes);
    }

    [Fact]
    public void Moving_into_the_content_cancels_a_pending_close_and_leaving_it_closes()
    {
        var o = new Options();
        using var r = TestRenderer.Render(NewNavMenu(o));
        var trigger = r.Find(".t-learn");

        TestKit.PointerEnter(r, trigger);
        r.AdvanceTime(200);
        Assert.Equal(1, ContentCount(r));

        TestKit.PointerLeave(r, trigger);
        r.AdvanceTime(100);
        var content = r.Find(".c-learn");
        TestKit.PointerEnter(r, content);
        r.AdvanceTime(1000);
        Assert.Equal(1, ContentCount(r));
        Assert.Equal(["learn"], o.Changes);

        TestKit.PointerLeave(r, content);
        r.AdvanceTime(299);
        Assert.Equal(1, ContentCount(r));
        r.AdvanceTime(1);
        Assert.Equal(0, ContentCount(r));
        Assert.Equal(["learn", null], o.Changes);
    }

    [Fact]
    public void Hovering_another_trigger_switches_the_open_item_after_the_delay()
    {
        var o = new Options();
        using var r = TestRenderer.Render(NewNavMenu(o));

        r.Click(r.Find(".t-learn"));
        Assert.Single(r.FindAll(".c-learn"));

        TestKit.PointerEnter(r, r.Find(".t-products"));
        r.AdvanceTime(199);
        Assert.Single(r.FindAll(".c-learn"));

        r.AdvanceTime(1);
        Assert.Empty(r.FindAll(".c-learn"));
        Assert.Single(r.FindAll(".c-products"));
        Assert.Equal(["learn", "products"], o.Changes);
    }

    [Fact]
    public void Touch_pointer_events_do_not_hover_open_it()
    {
        var o = new Options();
        using var r = TestRenderer.Render(NewNavMenu(o));

        TestKit.PointerEnter(r, r.Find(".t-learn"), "touch");
        r.AdvanceTime(1000);

        Assert.Equal(0, ContentCount(r));
        Assert.Empty(o.Changes);
    }

    [Fact]
    public void Escape_inside_the_content_closes_and_returns_focus_to_the_trigger()
    {
        var o = new Options();
        using var r = TestRenderer.Render(NewNavMenu(o));

        r.Click(r.Find(".t-learn"));
        var link = r.Find(".l-started");
        r.Focus(link);
        TestKit.Escape(r, link);

        Assert.Equal(0, ContentCount(r));
        Assert.Equal("t-learn", FocusedClass(r));
        Assert.Equal(["learn", null], o.Changes);
    }

    [Fact]
    public void Escape_on_the_trigger_closes_too()
    {
        var o = new Options();
        using var r = TestRenderer.Render(NewNavMenu(o));

        r.Click(r.Find(".t-learn"));
        r.Focus(r.Find(".t-learn"));
        TestKit.Escape(r, r.Find(".t-learn"));

        Assert.Equal(0, ContentCount(r));
        Assert.Equal("t-learn", FocusedClass(r));
        Assert.Equal(["learn", null], o.Changes);
    }

    [Fact]
    public void ArrowRight_and_ArrowLeft_move_between_triggers_skipping_link_only_items()
    {
        var o = new Options();
        using var r = TestRenderer.Render(NewNavMenu(o));
        var learn = r.Find(".t-learn");
        r.Focus(learn);

        TestKit.Press(r, learn, "ArrowRight");
        Assert.Equal("t-products", FocusedClass(r));
        Assert.Equal("-1", learn.GetAttribute("tabindex"));
        Assert.Equal("0", r.Find(".t-products").GetAttribute("tabindex"));

        // The link-only Docs item has no trigger, so the next stop wraps to Learn.
        TestKit.Press(r, r.Find(".t-products"), "ArrowRight");
        Assert.Equal("t-learn", FocusedClass(r));

        TestKit.Press(r, learn, "ArrowLeft");
        Assert.Equal("t-products", FocusedClass(r));

        Assert.Equal(0, ContentCount(r));
        Assert.Empty(o.Changes);
    }

    [Fact]
    public void Home_and_End_move_to_the_first_and_last_triggers()
    {
        var o = new Options();
        using var r = TestRenderer.Render(NewNavMenu(o));
        r.Focus(r.Find(".t-learn"));

        TestKit.End(r, r.Find(".t-learn"));
        Assert.Equal("t-products", FocusedClass(r));

        TestKit.Home(r, r.Find(".t-products"));
        Assert.Equal("t-learn", FocusedClass(r));
        Assert.Equal("0", r.Find(".t-learn").GetAttribute("tabindex"));
    }

    [Fact]
    public void Arrowing_while_an_item_is_open_switches_the_open_item()
    {
        var o = new Options();
        using var r = TestRenderer.Render(NewNavMenu(o));

        r.Click(r.Find(".t-learn"));
        r.Focus(r.Find(".t-learn"));
        TestKit.Press(r, r.Find(".t-learn"), "ArrowRight");

        Assert.Equal("t-products", FocusedClass(r));
        Assert.Empty(r.FindAll(".c-learn"));
        Assert.Single(r.FindAll(".c-products"));
        Assert.Equal(["learn", "products"], o.Changes);
    }

    [Fact]
    public void ArrowDown_opens_the_item_and_focuses_its_first_link()
    {
        var o = new Options();
        using var r = TestRenderer.Render(NewNavMenu(o));
        var learn = r.Find(".t-learn");
        r.Focus(learn);

        TestKit.ArrowDown(r, learn);

        Assert.Single(r.FindAll(".c-learn"));
        Assert.Equal(["learn"], o.Changes);

        // The focus move lands on the next tick, after the panel is built.
        r.AdvanceTime(1);
        Assert.Equal("l-started", FocusedClass(r));
    }

    [Fact]
    public void An_active_link_publishes_aria_current_and_data_active()
    {
        var o = new Options { DocsActive = true };
        using var r = TestRenderer.Render(NewNavMenu(o));

        var docs = r.Find(".l-docs");
        Assert.Equal("page", docs.GetAttribute("aria-current"));
        Assert.Equal("", docs.GetAttribute("data-active"));
    }

    [Fact]
    public void A_controlled_menu_follows_the_callers_signal_without_reporting_caller_writes()
    {
        var value = new Signal<string?>(null);
        var o = new Options { Value = value };
        using var r = TestRenderer.Render(NewNavMenu(o));

        value.Value = "learn";
        Assert.Single(r.FindAll(".c-learn"));
        Assert.Empty(o.Changes);

        value.Value = null;
        Assert.Equal(0, ContentCount(r));
        Assert.Empty(o.Changes);

        // A user change reports and writes the bound signal.
        r.Click(r.Find(".t-products"));
        Assert.Equal("products", value.Value);
        Assert.Equal(["products"], o.Changes);
    }

    [Fact]
    public void Uncontrolled_menu_starts_from_DefaultValue_without_reporting()
    {
        var o = new Options();
        using var r = TestRenderer.Render(NewNavMenu(o, defaultValue: "learn"));

        Assert.Single(r.FindAll(".c-learn"));
        Assert.Empty(o.Changes);
    }

    [Fact]
    public void A_press_outside_the_menu_closes_it()
    {
        var o = new Options();
        using var r = TestRenderer.Render(NewNavMenu(o));

        r.Click(r.Find(".t-learn"));
        Assert.Equal(1, ContentCount(r));

        TestKit.ClickOutside(r);

        Assert.Equal(0, ContentCount(r));
        Assert.Equal(["learn", null], o.Changes);
    }

    [Fact]
    public void A_disabled_trigger_cannot_open_and_is_skipped_by_the_arrows()
    {
        var o = new Options { DisableProducts = true };
        using var r = TestRenderer.Render(NewNavMenu(o));
        var products = r.Find(".t-products");

        Assert.Equal("", products.GetAttribute("disabled"));
        Assert.Equal("", products.GetAttribute("data-disabled"));

        r.Click(products);
        Assert.Equal(0, ContentCount(r));

        TestKit.PointerEnter(r, products);
        r.AdvanceTime(1000);
        Assert.Equal(0, ContentCount(r));

        var learn = r.Find(".t-learn");
        r.Focus(learn);
        TestKit.Press(r, learn, "ArrowRight");
        Assert.Equal("t-learn", FocusedClass(r));
        Assert.Empty(o.Changes);
    }

    [Fact]
    public void The_callers_attributes_land_on_every_part()
    {
        var o = new Options();
        using var r = TestRenderer.Render(NewNavMenu(o));

        r.Click(r.Find(".t-learn"));

        Assert.Equal("nav-root", r.Find("[data-slot=navigation-menu]").GetAttribute("data-testid"));
        Assert.Equal("nav-list", r.Find("[data-slot=navigation-menu-list]").GetAttribute("data-testid"));
        Assert.Equal("Learn", r.Find(".c-learn").GetAttribute("aria-label"));
        Assert.Equal("navigation-menu-content", r.Find(".c-learn").GetAttribute("data-slot"));
        Assert.Equal("/learn/getting-started", r.Find(".l-started").GetAttribute("href"));
    }

    [Fact]
    public void Removing_the_menu_disposes_its_pending_hover_timer()
    {
        var host = new ConditionalNavMenu();
        using var r = TestRenderer.Render(host);
        var trigger = r.Find(".t-learn");

        TestKit.PointerEnter(r, trigger);
        host.Show.Value = false;
        r.AdvanceTime(1000);

        Assert.Empty(host.NavOptions.Changes);
    }

    [Fact]
    public void Parts_outside_a_NavigationMenu_throw_the_context_error()
    {
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new NavigationMenuList()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new NavigationMenuItem()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new NavigationMenuTrigger()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new NavigationMenuContent()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new NavigationMenuLink()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new NavigationMenuViewport()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new NavigationMenuIndicator()));

        // A trigger directly in the nav (outside any item) throws too.
        var bare = new NavigationMenu
        {
            ChildContent = new Slot(() => new NavigationMenuTrigger { ChildContent = new Slot(() => Text("Learn")) }),
        };
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(bare));
    }

    [Fact]
    public void The_viewport_is_hidden_and_empty_while_closed_and_renders_only_the_active_content()
    {
        var o = new Options();
        using var r = TestRenderer.Render(NewNavMenuWithViewport(o));

        // Closed: the viewport and indicator are present but hidden, empty, and valueless.
        var viewport = ViewportOf(r);
        Assert.Equal("div", viewport.Tag);
        Assert.Equal("presentation", viewport.GetAttribute("role"));
        Assert.Equal("horizontal", viewport.GetAttribute("data-orientation"));
        Assert.Equal("closed", viewport.GetAttribute("data-state"));
        Assert.Equal("", viewport.GetAttribute("hidden"));
        Assert.Null(viewport.GetAttribute("data-value"));
        Assert.Equal(0, ContentCount(r));

        var indicator = IndicatorOf(r);
        Assert.Equal("true", indicator.GetAttribute("aria-hidden"));
        Assert.Equal("closed", indicator.GetAttribute("data-state"));
        Assert.Equal("", indicator.GetAttribute("hidden"));
        Assert.Null(indicator.GetAttribute("data-value"));

        // Open Learn: its panel renders in the viewport, not inline in its item.
        r.Click(r.Find(".t-learn"));
        Assert.Equal(1, ContentCount(r));
        Assert.Single(r.FindAll("[data-slot=navigation-menu-viewport] .c-learn"));
        Assert.Empty(r.FindAll(".i-learn .c-learn"));
        Assert.Equal(r.Find(".c-learn").GetAttribute("id"), r.Find(".t-learn").GetAttribute("aria-controls"));
        Assert.Equal("open", ViewportOf(r).GetAttribute("data-state"));
        Assert.Equal("learn", ViewportOf(r).GetAttribute("data-value"));
        Assert.Null(ViewportOf(r).GetAttribute("hidden"));
        Assert.Equal("", ViewportOf(r).GetAttribute("data-expanded"));
        Assert.Equal("open", IndicatorOf(r).GetAttribute("data-state"));
        Assert.Equal("learn", IndicatorOf(r).GetAttribute("data-value"));
        Assert.Null(IndicatorOf(r).GetAttribute("hidden"));

        // Opening Products moves the viewport's panel (only the active one renders).
        r.Click(r.Find(".t-products"));
        Assert.Equal(1, ContentCount(r));
        Assert.Empty(r.FindAll(".c-learn"));
        Assert.Single(r.FindAll("[data-slot=navigation-menu-viewport] .c-products"));
        Assert.Equal("products", ViewportOf(r).GetAttribute("data-value"));
        Assert.Equal("products", IndicatorOf(r).GetAttribute("data-value"));

        // Closed again: hidden and empty.
        r.Click(r.Find(".t-products"));
        Assert.Equal(0, ContentCount(r));
        Assert.Equal("closed", ViewportOf(r).GetAttribute("data-state"));
        Assert.Equal("", ViewportOf(r).GetAttribute("hidden"));
        Assert.Null(ViewportOf(r).GetAttribute("data-value"));
        Assert.Equal("closed", IndicatorOf(r).GetAttribute("data-state"));
        Assert.Equal(["learn", "products", null], o.Changes);
    }

    [Fact]
    public void The_viewport_and_indicator_publish_the_trigger_geometry_as_css_variables()
    {
        var o = new Options();
        using var r = TestRenderer.Render(NewNavMenuWithViewport(o));
        r.Viewport = new Rect(0, 0, 1024, 768);
        // Geometry is relative to the root, so offset both rects by the root's rect.
        r.SetRect(r.Find("[data-testid=nav-root]"), new Rect(10, 20, 600, 50));
        r.SetRect(r.Find(".t-learn"), new Rect(100, 40, 80, 24));
        r.SetRect(r.Find(".t-products"), new Rect(220, 40, 96, 24));

        r.Click(r.Find(".t-learn"));

        var viewportStyle = ViewportOf(r).GetAttribute("style");
        Assert.Contains("--nwui-navigation-menu-viewport-left:90px", viewportStyle);
        Assert.Contains("--nwui-navigation-menu-viewport-top:20px", viewportStyle);
        Assert.Contains("--nwui-navigation-menu-viewport-width:80px", viewportStyle);
        Assert.Contains("--nwui-navigation-menu-viewport-height:24px", viewportStyle);

        var indicatorStyle = IndicatorOf(r).GetAttribute("style");
        Assert.Contains("--nwui-navigation-menu-indicator-left:90px", indicatorStyle);
        Assert.Contains("--nwui-navigation-menu-indicator-top:20px", indicatorStyle);
        Assert.Contains("--nwui-navigation-menu-indicator-width:80px", indicatorStyle);
        Assert.Contains("--nwui-navigation-menu-indicator-height:24px", indicatorStyle);
        Assert.Contains("--nwui-navigation-menu-viewport-left:90px", indicatorStyle);

        // Switching the open item re-measures from the new trigger.
        r.Click(r.Find(".t-products"));
        viewportStyle = ViewportOf(r).GetAttribute("style");
        Assert.Contains("--nwui-navigation-menu-viewport-left:210px", viewportStyle);
        Assert.Contains("--nwui-navigation-menu-viewport-width:96px", viewportStyle);
        Assert.Contains("--nwui-navigation-menu-indicator-left:210px", IndicatorOf(r).GetAttribute("style"));
    }

    [Fact]
    public void Resizing_a_trigger_or_the_window_updates_the_css_variables()
    {
        var o = new Options();
        using var r = TestRenderer.Render(NewNavMenuWithViewport(o));
        r.Viewport = new Rect(0, 0, 1024, 768);
        var learn = r.Find(".t-learn");
        r.SetRect(learn, new Rect(100, 40, 80, 24));
        r.Click(learn);
        Assert.Contains("--nwui-navigation-menu-viewport-left:100px", ViewportOf(r).GetAttribute("style"));

        // The trigger moving (its resize observers fire) re-measures.
        r.SetRect(learn, new Rect(150, 40, 80, 24));
        Assert.Contains("--nwui-navigation-menu-viewport-left:150px", ViewportOf(r).GetAttribute("style"));
        Assert.Contains("--nwui-navigation-menu-indicator-left:150px", IndicatorOf(r).GetAttribute("style"));

        // The panel's size is published too, once its rect is known (a panel resize).
        r.SetRect(r.Find(".c-learn"), new Rect(150, 64, 240, 180));
        Assert.Contains("--nwui-navigation-menu-viewport-content-width:240px", ViewportOf(r).GetAttribute("style"));
        Assert.Contains("--nwui-navigation-menu-viewport-content-height:180px", ViewportOf(r).GetAttribute("style"));

        // A window resize re-measures against the (moved) root.
        r.SetRect(r.Find("[data-testid=nav-root]"), new Rect(50, 0, 600, 50));
        r.DispatchWindow(new DomEvent("resize"));
        Assert.Contains("--nwui-navigation-menu-viewport-left:100px", ViewportOf(r).GetAttribute("style"));
    }

    [Fact]
    public void Hover_Escape_and_the_open_key_work_in_viewport_mode()
    {
        var o = new Options();
        using var r = TestRenderer.Render(NewNavMenuWithViewport(o));
        var trigger = r.Find(".t-learn");

        // Hover intent opens into the viewport; moving into the panel cancels the close.
        TestKit.PointerEnter(r, trigger);
        r.AdvanceTime(200);
        Assert.Single(r.FindAll("[data-slot=navigation-menu-viewport] .c-learn"));

        TestKit.PointerLeave(r, trigger);
        r.AdvanceTime(100);
        TestKit.PointerEnter(r, r.Find(".c-learn"));
        r.AdvanceTime(1000);
        Assert.Equal(1, ContentCount(r));

        // Escape inside the viewport panel closes and returns focus to the trigger.
        var link = r.Find(".l-started");
        r.Focus(link);
        TestKit.Escape(r, link);
        Assert.Equal(0, ContentCount(r));
        Assert.Equal("t-learn", FocusedClass(r));

        // ArrowDown opens and focuses the first link, now inside the viewport.
        r.Focus(r.Find(".t-learn"));
        TestKit.ArrowDown(r, r.Find(".t-learn"));
        Assert.Single(r.FindAll("[data-slot=navigation-menu-viewport] .c-learn"));
        r.AdvanceTime(1);
        Assert.Equal("l-started", FocusedClass(r));
        Assert.Equal(["learn", null, "learn"], o.Changes);

        // Roving while open switches the item rendered in the viewport.
        TestKit.Press(r, r.Find(".t-learn"), "ArrowRight");
        Assert.Single(r.FindAll("[data-slot=navigation-menu-viewport] .c-products"));
        Assert.Equal("t-products", FocusedClass(r));
    }

    [Fact]
    public void Reopening_the_same_item_after_Escape_rebuilds_its_panel()
    {
        var o = new Options();
        using var r = TestRenderer.Render(NewNavMenu(o));
        var trigger = r.Find(".t-learn");

        r.Click(trigger);
        Assert.Single(r.FindAll(".c-learn"));

        var link = r.Find(".l-started");
        r.Focus(link);
        TestKit.Escape(r, link);
        Assert.Equal(0, ContentCount(r));
        Assert.Equal("t-learn", FocusedClass(r));

        // The closed panel was disposed; opening the same item again builds a fresh one
        // (fresh links), rather than resurrecting the disposed nodes.
        r.Focus(trigger);
        r.Click(trigger);
        Assert.Single(r.FindAll(".c-learn"));
        Assert.Single(r.FindAll(".l-started"));
        Assert.Equal(["learn", null, "learn"], o.Changes);
    }

    [Fact]
    public void Inline_content_still_works_without_a_viewport()
    {
        var o = new Options();
        using var r = TestRenderer.Render(NewNavMenu(o));

        Assert.Empty(r.FindAll("[data-slot=navigation-menu-viewport]"));
        Assert.Empty(r.FindAll("[data-slot=navigation-menu-indicator]"));

        r.Click(r.Find(".t-learn"));

        Assert.Single(r.FindAll(".i-learn .c-learn"));
        Assert.Equal("open", r.Find(".c-learn").GetAttribute("data-state"));
    }

    [Fact]
    public void A_controlled_value_moves_the_viewport_content_and_variables_without_reporting()
    {
        var value = new Signal<string?>(null);
        var o = new Options { Value = value };
        using var r = TestRenderer.Render(NewNavMenuWithViewport(o));
        r.SetRect(r.Find(".t-learn"), new Rect(100, 40, 80, 24));

        value.Value = "learn";
        Assert.Single(r.FindAll("[data-slot=navigation-menu-viewport] .c-learn"));
        Assert.Empty(o.Changes);
        Assert.Contains("--nwui-navigation-menu-viewport-left:100px", ViewportOf(r).GetAttribute("style"));

        value.Value = null;
        Assert.Equal(0, ContentCount(r));
        Assert.Equal("closed", ViewportOf(r).GetAttribute("data-state"));
        Assert.Empty(o.Changes);
    }

    [Fact]
    public void A_default_value_opens_in_the_viewport_at_once()
    {
        var o = new Options();
        using var r = TestRenderer.Render(NewNavMenuWithViewport(o, defaultValue: "learn"));

        Assert.Single(r.FindAll("[data-slot=navigation-menu-viewport] .c-learn"));
        Assert.Equal("open", ViewportOf(r).GetAttribute("data-state"));
        Assert.Equal("learn", ViewportOf(r).GetAttribute("data-value"));
        Assert.Empty(o.Changes);
    }

    [Fact]
    public void The_viewport_built_before_the_list_still_renders_the_active_content()
    {
        var o = new Options();
        using var r = TestRenderer.Render(NewNavMenuWithViewport(o, viewportFirst: true));

        r.Click(r.Find(".t-learn"));

        Assert.Single(r.FindAll("[data-slot=navigation-menu-viewport] .c-learn"));
        Assert.Empty(r.FindAll(".i-learn .c-learn"));
    }

    [Fact]
    public void The_callers_attributes_land_on_the_viewport_and_indicator_and_join_the_style()
    {
        var o = new Options();
        using var r = TestRenderer.Render(NewNavMenuWithViewport(
            o,
            viewportAttributes: [Class("vp-custom"), Attr("data-testid", "nav-viewport"), Attr("style", "color:red")],
            indicatorAttributes: [Class("ind-custom"), Attr("data-testid", "nav-indicator")]));
        r.SetRect(r.Find(".t-learn"), new Rect(100, 40, 80, 24));
        r.Click(r.Find(".t-learn"));

        var viewport = ViewportOf(r);
        Assert.Contains("vp-custom", viewport.GetAttribute("class"));
        Assert.Equal("nav-viewport", viewport.GetAttribute("data-testid"));
        Assert.Contains("color:red", viewport.GetAttribute("style"));
        Assert.Contains("--nwui-navigation-menu-viewport-left:100px", viewport.GetAttribute("style"));

        var indicator = IndicatorOf(r);
        Assert.Contains("ind-custom", indicator.GetAttribute("class"));
        Assert.Equal("nav-indicator", indicator.GetAttribute("data-testid"));
        Assert.Contains("--nwui-navigation-menu-indicator-left:100px", indicator.GetAttribute("style"));
    }

    /// <summary>A navigation menu whose presence is driven by a signal, for the timer-disposal test.</summary>
    private sealed class ConditionalNavMenu : Component
    {
        public readonly Signal<bool> Show = new(true);
        public readonly Options NavOptions = new();

        protected override Node Build() =>
            Div(When(() => Show.Value, () => Div(NewNavMenu(NavOptions))));
    }
}
