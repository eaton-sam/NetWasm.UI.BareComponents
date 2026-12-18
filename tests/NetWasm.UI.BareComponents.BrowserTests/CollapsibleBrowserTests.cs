using Microsoft.Playwright;
using Xunit;

namespace NetWasm.UI.BareComponents.BrowserTests;

/// <summary>
/// Overlays / Collapsible: the trigger toggles <c>aria-expanded</c>/<c>data-state</c> and the
/// panel's <c>hidden</c> attribute, the open panel publishes its measured height as
/// <c>--nwui-collapsible-content-height</c>, Space/Enter toggle once, caller writes do not fire
/// the change callback, and the open-by-default and disabled collapsibles render their states.
/// </summary>
[Collection("Browser")]
public sealed class CollapsibleBrowserTests
{
    private readonly SiteFixture fixture;

    public CollapsibleBrowserTests(SiteFixture fixture)
    {
        this.fixture = fixture;
    }

    [Fact]
    public async Task Trigger_toggles_hidden_and_aria_expanded_on_controlled_and_uncontrolled_collapsibles()
    {
        await using var page = await fixture.OpenAsync("/components/collapsible");
        await BrowserAssertions.AssertComponentPageAsync(page, "Collapsible", "collapsible");

        var blocks = page.Page.Locator(".bc-collapsible-demo-block");
        Assert.Equal(2, await blocks.CountAsync());

        // Controlled first block.
        var controlled = blocks.Nth(0);
        var root = controlled.Locator("[data-slot=collapsible]");
        var trigger = root.Locator("button");
        var panel = root.Locator("[role=region]");
        var status = controlled.Locator(".bc-collapsible-demo-row .bc-collapsible-demo-note");
        var openButton = controlled.Locator(".bc-collapsible-demo-button").Nth(0);
        var closeButton = controlled.Locator(".bc-collapsible-demo-button").Nth(1);

        await page.ExpectAttributeAsync(root, "class", "bc-collapsible");
        await page.ExpectAttributeAsync(root, "data-state", "closed");
        await page.ExpectAttributeAsync(trigger, "data-slot", "collapsible-trigger");
        await page.ExpectAttributeAsync(trigger, "type", "button");
        await page.ExpectAttributeAsync(trigger, "aria-expanded", "false");
        await page.ExpectAttributeAsync(trigger, "data-state", "closed");
        await page.ExpectAttributeAsync(panel, "data-slot", "collapsible-content");
        await page.ExpectAttributeAsync(panel, "data-state", "closed");
        await page.ExpectAttributeAsync(panel, "hidden", "");
        Assert.Equal(await panel.GetAttributeAsync("id"), await trigger.GetAttributeAsync("aria-controls"));
        Assert.Equal(await trigger.GetAttributeAsync("id"), await panel.GetAttributeAsync("aria-labelledby"));
        Assert.False(await panel.IsVisibleAsync(), "A closed collapsible panel must be hidden.");
        await BrowserAssertions.ExpectTextContainsAsync(status, "none yet", "collapsible status");

        // Clicking the trigger opens it; clicking again closes it.
        await page.ClickAsync(trigger);
        await page.ExpectAttributeAsync(root, "data-state", "open");
        await page.ExpectAttributeAsync(trigger, "aria-expanded", "true");
        await page.ExpectAttributeAsync(trigger, "data-state", "open");
        await page.ExpectAttributeAsync(panel, "data-state", "open");
        await page.ExpectAttributeAsync(panel, "hidden", null);
        Assert.True(await panel.IsVisibleAsync(), "The open collapsible panel must be visible.");
        await BrowserAssertions.ExpectTextContainsAsync(status, "opened by the user", "collapsible status");
        var panelHeight = (await page.RectAsync(panel)).Height;
        await InteractionBrowserHelpers.ExpectStyleVarNearAsync(
            panel, "--nwui-collapsible-content-height", panelHeight, 1, "collapsible content height");

        await page.ClickAsync(trigger);
        await page.ExpectAttributeAsync(root, "data-state", "closed");
        await page.ExpectAttributeAsync(trigger, "aria-expanded", "false");
        await page.ExpectAttributeAsync(panel, "data-state", "closed");
        await page.ExpectAttributeAsync(panel, "hidden", "");
        Assert.False(await panel.IsVisibleAsync(), "The closed collapsible panel must be hidden again.");
        await BrowserAssertions.ExpectTextContainsAsync(status, "closed by the user", "collapsible status");
        Assert.Equal("", await panel.EvaluateAsync<string>(
            "el => el.style.getPropertyValue('--nwui-collapsible-content-height')"));

        // The page's signal writes toggle the panel without firing the user callback.
        await page.ClickAsync(openButton);
        await page.ExpectAttributeAsync(root, "data-state", "open");
        await page.ExpectAttributeAsync(trigger, "aria-expanded", "true");
        await page.ExpectAttributeAsync(panel, "hidden", null);
        Assert.True(await panel.IsVisibleAsync(), "The caller-opened panel must be visible.");
        await BrowserAssertions.ExpectTextContainsAsync(status, "closed by the user", "collapsible status after a caller open");

        await page.ClickAsync(closeButton);
        await page.ExpectAttributeAsync(root, "data-state", "closed");
        await page.ExpectAttributeAsync(trigger, "aria-expanded", "false");
        await page.ExpectAttributeAsync(panel, "hidden", "");
        Assert.False(await panel.IsVisibleAsync(), "The caller-closed panel must be hidden.");
        await BrowserAssertions.ExpectTextContainsAsync(status, "closed by the user", "collapsible status after a caller close");

        // Keyboard: Space and Enter toggle once (the browser's synthetic click after the key
        // press must not toggle a second time).
        await trigger.FocusAsync();
        await page.PressAsync("Space");
        await page.ExpectAttributeAsync(root, "data-state", "open");
        await page.ExpectAttributeAsync(trigger, "aria-expanded", "true");
        await page.ExpectAttributeAsync(panel, "hidden", null);
        await BrowserAssertions.ExpectTextContainsAsync(status, "opened by the user", "collapsible status after Space");
        await page.PressAsync("Enter");
        await page.ExpectAttributeAsync(root, "data-state", "closed");
        await page.ExpectAttributeAsync(trigger, "aria-expanded", "false");
        await page.ExpectAttributeAsync(panel, "hidden", "");
        await BrowserAssertions.ExpectTextContainsAsync(status, "closed by the user", "collapsible status after Enter");

        // Second block: open by default toggles closed and open; the disabled trigger stays closed.
        var second = blocks.Nth(1);
        var defaultRoot = second.Locator("[data-slot=collapsible]").Nth(0);
        var defaultTrigger = defaultRoot.Locator("button");
        var defaultPanel = defaultRoot.Locator("[role=region]");
        await page.ExpectAttributeAsync(defaultRoot, "data-state", "open");
        await page.ExpectAttributeAsync(defaultTrigger, "aria-expanded", "true");
        await page.ExpectAttributeAsync(defaultPanel, "data-state", "open");
        await page.ExpectAttributeAsync(defaultPanel, "hidden", null);
        Assert.True(await defaultPanel.IsVisibleAsync(), "The DefaultOpen collapsible panel must start visible.");

        await page.ClickAsync(defaultTrigger);
        await page.ExpectAttributeAsync(defaultRoot, "data-state", "closed");
        await page.ExpectAttributeAsync(defaultTrigger, "aria-expanded", "false");
        await page.ExpectAttributeAsync(defaultPanel, "data-state", "closed");
        await page.ExpectAttributeAsync(defaultPanel, "hidden", "");
        Assert.False(await defaultPanel.IsVisibleAsync(), "The DefaultOpen panel must hide when toggled closed.");

        await page.ClickAsync(defaultTrigger);
        await page.ExpectAttributeAsync(defaultRoot, "data-state", "open");
        await page.ExpectAttributeAsync(defaultTrigger, "aria-expanded", "true");
        await page.ExpectAttributeAsync(defaultPanel, "hidden", null);
        Assert.True(await defaultPanel.IsVisibleAsync(), "The DefaultOpen panel must show again.");

        var disabledRoot = second.Locator("[data-slot=collapsible]").Nth(1);
        var disabledTrigger = disabledRoot.Locator("button");
        var disabledPanel = disabledRoot.Locator("[role=region]");
        await page.ExpectAttributeAsync(disabledRoot, "data-state", "closed");
        await page.ExpectAttributeAsync(disabledTrigger, "aria-expanded", "false");
        await page.ExpectAttributeAsync(disabledTrigger, "disabled", "");
        await page.ExpectAttributeAsync(disabledTrigger, "data-disabled", "");
        await page.ExpectAttributeAsync(disabledPanel, "data-state", "closed");
        await page.ExpectAttributeAsync(disabledPanel, "hidden", "");
        Assert.True(await disabledTrigger.IsDisabledAsync(), "The disabled collapsible trigger must be disabled.");
        Assert.False(await disabledPanel.IsVisibleAsync(), "The disabled collapsible panel must stay hidden.");

        await page.ClickAsync(disabledTrigger, new LocatorClickOptions { Force = true });
        await page.ExpectAttributeAsync(disabledRoot, "data-state", "closed");
        await page.ExpectAttributeAsync(disabledTrigger, "aria-expanded", "false");
        await page.ExpectAttributeAsync(disabledPanel, "hidden", "");
        Assert.False(await disabledPanel.IsVisibleAsync(), "Clicking the disabled trigger must not reveal the panel.");

        page.AssertNoErrors();
    }
}
