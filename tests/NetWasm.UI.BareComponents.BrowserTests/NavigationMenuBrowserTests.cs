using Microsoft.Playwright;
using Xunit;

namespace NetWasm.UI.BareComponents.BrowserTests;

/// <summary>
/// Overlays / NavigationMenu: hovering a trigger opens its panel only after the 200 ms open
/// delay, the shared viewport renders only the active item's panel, the indicator (and viewport)
/// publish the active trigger's geometry and move when the open item switches, hovering another
/// trigger switches the panel, and Escape closes with focus restored to the trigger.
/// </summary>
[Collection("Browser")]
public sealed class NavigationMenuBrowserTests
{
    private readonly SiteFixture fixture;

    public NavigationMenuBrowserTests(SiteFixture fixture)
    {
        this.fixture = fixture;
    }

    [Fact]
    public async Task Hover_opens_after_delay_viewport_indicator_switches_and_Escape_restores_focus()
    {
        await using var page = await fixture.OpenAsync("/components/navigation-menu");
        await BrowserAssertions.AssertComponentPageAsync(page, "Navigation Menu", "navigation-menu");

        var blocks = page.Page.Locator(".bc-navigation-menu-demo-block");
        Assert.Equal(2, await blocks.CountAsync());
        var block = blocks.Nth(0);
        var root = block.Locator("[data-slot=navigation-menu]");
        var list = block.Locator("[data-slot=navigation-menu-list]");
        var triggers = block.Locator("[data-slot=navigation-menu-trigger]");
        var viewport = block.Locator("[data-slot=navigation-menu-viewport]");
        var indicator = block.Locator("[data-slot=navigation-menu-indicator]");
        var note = block.Locator(".bc-navigation-menu-demo-note").Last;
        var learnTrigger = triggers.Nth(0);
        var productsTrigger = triggers.Nth(1);
        var learnItem = block.Locator("[data-slot=navigation-menu-item][data-slot-value=learn]");
        var productsItem = block.Locator("[data-slot=navigation-menu-item][data-slot-value=products]");

        // Initial page and closed state.
        Assert.Equal("nav", await root.EvaluateAsync<string>("el => el.tagName.toLowerCase()"));
        await page.ExpectAttributeAsync(root, "aria-label", "Main");
        await page.ExpectAttributeAsync(root, "data-orientation", "horizontal");
        await page.ExpectAttributeAsync(list, "aria-orientation", "horizontal");
        await page.ExpectAttributeAsync(list, "data-orientation", "horizontal");
        Assert.Equal(2, await triggers.CountAsync());
        await page.ExpectAttributeAsync(learnTrigger, "type", "button");
        await page.ExpectAttributeAsync(learnTrigger, "aria-expanded", "false");
        await page.ExpectAttributeAsync(learnTrigger, "data-state", "closed");
        Assert.False(string.IsNullOrEmpty(await learnTrigger.GetAttributeAsync("aria-controls")));
        await page.ExpectAttributeAsync(productsTrigger, "aria-expanded", "false");
        await page.ExpectAttributeAsync(productsTrigger, "data-state", "closed");

        await page.ExpectAttributeAsync(viewport, "role", "presentation");
        await page.ExpectAttributeAsync(viewport, "data-orientation", "horizontal");
        await page.ExpectAttributeAsync(viewport, "data-state", "closed");
        await page.ExpectAttributeAsync(viewport, "hidden", "");
        await page.ExpectAttributeAsync(viewport, "data-value", null);
        Assert.Equal(0, await viewport.Locator("[data-slot=navigation-menu-content]").CountAsync());
        await page.ExpectAttributeAsync(indicator, "aria-hidden", "true");
        await page.ExpectAttributeAsync(indicator, "data-state", "closed");
        await page.ExpectAttributeAsync(indicator, "hidden", "");
        await page.ExpectAttributeAsync(indicator, "data-value", null);

        var docsLink = block.Locator("[data-slot=navigation-menu-link]").Filter(new LocatorFilterOptions { HasText = "Docs" });
        await page.ExpectAttributeAsync(docsLink, "aria-current", "page");
        await page.ExpectAttributeAsync(docsLink, "data-active", "");
        await BrowserAssertions.ExpectTextContainsAsync(note, "Open: none", "navigation menu status");

        // Hovering Learn opens only after the 200 ms open delay.
        await page.HoverAsync(learnTrigger);
        Assert.Equal("false", await learnTrigger.GetAttributeAsync("aria-expanded"));
        await Task.Delay(60);
        Assert.Equal("false", await learnTrigger.GetAttributeAsync("aria-expanded"));
        await page.ExpectAttributeAsync(learnTrigger, "aria-expanded", "true");
        await page.ExpectAttributeAsync(learnTrigger, "data-state", "open");
        await page.ExpectAttributeAsync(learnItem, "data-state", "open");
        await page.ExpectAttributeAsync(productsItem, "data-state", "closed");
        await page.ExpectAttributeAsync(viewport, "data-state", "open");
        await page.ExpectAttributeAsync(viewport, "data-value", "learn");
        await page.ExpectAttributeAsync(viewport, "hidden", null);
        await page.ExpectAttributeAsync(indicator, "data-state", "open");
        await page.ExpectAttributeAsync(indicator, "data-value", "learn");
        await page.ExpectAttributeAsync(indicator, "hidden", null);
        await BrowserAssertions.ExpectTextContainsAsync(note, "Open: learn · Last reported change: learn.", "navigation menu status after hover");

        // The viewport renders only the active panel (Learn's links, not Products').
        var panels = viewport.Locator("[data-slot=navigation-menu-content]");
        Assert.Equal(1, await panels.CountAsync());
        await page.ExpectAttributeAsync(panels.First, "id", await learnTrigger.GetAttributeAsync("aria-controls"));
        await BrowserAssertions.ExpectTextContainsAsync(panels.First, "Button docs", "Learn panel in the viewport");
        var panelText = await panels.First.TextContentAsync() ?? "";
        Assert.DoesNotContain("Popover", panelText, StringComparison.Ordinal);
        await BrowserAssertions.ExpectTextContainsAsync(block.Locator("[data-slot=navigation-menu-content]").First, "Tabs guide", "Learn panel text");

        // Wait for the measured geometry variables, then capture the indicator's starting place.
        await WaitForGeometryAsync(page, indicator);
        await page.WaitForFramesAsync(2);
        var learnIndicatorStyle = await indicator.GetAttributeAsync("style") ?? "";
        Assert.Contains("--nwui-navigation-menu-indicator-left", learnIndicatorStyle);
        var learnViewportStyle = await viewport.GetAttributeAsync("style") ?? "";
        Assert.Contains("--nwui-navigation-menu-viewport-left", learnViewportStyle);
        var learnIndicatorRect = await page.RectAsync(indicator);
        Assert.True(learnIndicatorRect.Width > 0, "The open indicator must have a measurable width.");

        // Hovering Products switches the open panel after the delay: the viewport now shows only
        // Products' links, and the indicator moves to the Products trigger.
        await page.HoverAsync(productsTrigger);
        await page.ExpectAttributeAsync(productsTrigger, "aria-expanded", "true");
        await page.ExpectAttributeAsync(productsTrigger, "data-state", "open");
        await page.ExpectAttributeAsync(productsItem, "data-state", "open");
        await page.ExpectAttributeAsync(learnTrigger, "aria-expanded", "false");
        await page.ExpectAttributeAsync(learnTrigger, "data-state", "closed");
        await page.ExpectAttributeAsync(learnItem, "data-state", "closed");
        await page.ExpectAttributeAsync(viewport, "data-value", "products");
        await page.ExpectAttributeAsync(indicator, "data-value", "products");
        Assert.Equal(1, await panels.CountAsync());
        await BrowserAssertions.ExpectTextContainsAsync(panels.First, "Popover", "Products panel in the viewport");
        panelText = await panels.First.TextContentAsync() ?? "";
        Assert.DoesNotContain("Button docs", panelText, StringComparison.Ordinal);
        await page.Page.WaitForFunctionAsync(
            "(prev) => { const el = document.querySelector('.bc-navigation-menu-indicator'); return !!el && el.getAttribute('style') !== prev; }",
            learnIndicatorStyle,
            new PageWaitForFunctionOptions { Timeout = 5000 });
        await page.WaitForFramesAsync(2);
        var productsIndicatorStyle = await indicator.GetAttributeAsync("style") ?? "";
        Assert.NotEqual(learnIndicatorStyle, productsIndicatorStyle);
        Assert.Contains("--nwui-navigation-menu-indicator-left", productsIndicatorStyle);
        var productsIndicatorRect = await page.RectAsync(indicator);
        Assert.True(
            productsIndicatorRect.Left > learnIndicatorRect.Left + 1,
            "The indicator should move right to the Products trigger; Learn left " + learnIndicatorRect.Left + ", Products left " + productsIndicatorRect.Left + ".");
        await BrowserAssertions.ExpectTextContainsAsync(note, "Open: products · Last reported change: products.", "navigation menu status after hover switching");

        // Leaving both trigger and panel closes it after the close delay.
        await page.Page.Mouse.MoveAsync(4, 4);
        await page.ExpectAttributeAsync(viewport, "data-state", "closed");
        await page.ExpectAttributeAsync(viewport, "hidden", "");
        Assert.Equal(0, await panels.CountAsync());
        await page.ExpectAttributeAsync(indicator, "data-state", "closed");
        await page.ExpectAttributeAsync(indicator, "hidden", "");
        await BrowserAssertions.ExpectTextContainsAsync(note, "Open: none", "navigation menu status after leaving");

        // ArrowDown on the focused Learn trigger opens it and focuses its first link; Escape
        // closes it and returns focus to the trigger.
        await learnTrigger.FocusAsync();
        await page.PressAsync("ArrowDown");
        await page.ExpectAttributeAsync(learnTrigger, "aria-expanded", "true");
        await page.ExpectAttributeAsync(viewport, "data-value", "learn");
        var firstLink = viewport.Locator("[data-slot=navigation-menu-content] [data-slot=navigation-menu-link]").First;
        await BrowserAssertions.ExpectTextAsync(firstLink, "Button docs", "Learn's first link");
        await BrowserAssertions.ExpectFocusedAsync(page, firstLink, "the first link in the open panel after ArrowDown");
        await page.PressAsync("Escape");
        await page.ExpectAttributeAsync(viewport, "data-state", "closed");
        await page.ExpectAttributeAsync(viewport, "hidden", "");
        await page.ExpectAttributeAsync(indicator, "hidden", "");
        await page.ExpectAttributeAsync(learnTrigger, "aria-expanded", "false");
        await page.ExpectAttributeAsync(learnTrigger, "data-state", "closed");
        await page.ExpectAttributeAsync(learnItem, "data-state", "closed");
        Assert.Equal(0, await viewport.Locator("[data-slot=navigation-menu-content]").CountAsync());
        await BrowserAssertions.ExpectFocusedAsync(page, learnTrigger, "the Learn trigger after Escape inside the panel");
        await BrowserAssertions.ExpectTextContainsAsync(note, "Open: none · Last reported change: none.", "navigation menu status after Escape");

        page.AssertNoErrors();
    }

    private static async Task WaitForGeometryAsync(BrowserPage page, ILocator indicator)
    {
        await page.Page.WaitForFunctionAsync(
            "() => { const el = document.querySelector('.bc-navigation-menu-indicator'); return !!el && (el.getAttribute('style') || '').indexOf('--nwui-navigation-menu-indicator-left') >= 0; }",
            null,
            new PageWaitForFunctionOptions { Timeout = 5000 });
    }
}
