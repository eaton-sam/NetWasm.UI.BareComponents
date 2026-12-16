using Microsoft.Playwright;
using Xunit;

namespace NetWasm.UI.BareComponents.BrowserTests;

/// <summary>
/// Navigation / Accordion: a trigger toggles its panel, single mode is exclusive and collapsible,
/// multiple mode toggles items independently, the arrow/Home/End keys move focus only (wrapping
/// and skipping disabled items), and a disabled item cannot be opened.
/// </summary>
[Collection("Browser")]
public sealed class AccordionBrowserTests
{
    private readonly SiteFixture fixture;

    public AccordionBrowserTests(SiteFixture fixture)
    {
        this.fixture = fixture;
    }

    [Fact]
    public async Task Trigger_toggles_panel_single_multiple_arrows_focus_only()
    {
        await using var page = await fixture.OpenAsync("/components/accordion");
        await BrowserAssertions.AssertComponentPageAsync(page, "Accordion", "accordion");

        var demo = page.Page.Locator(".bc-accordion-demo");
        var roots = demo.Locator("[data-slot=accordion]");
        Assert.Equal(2, await roots.CountAsync());

        // Single, collapsible mode: shipping starts open.
        var single = roots.Nth(0);
        await page.ExpectAttributeAsync(single, "data-orientation", "vertical");
        Assert.Equal(3, await single.Locator("h3").CountAsync());
        Assert.Equal(3, await single.Locator("[data-slot=accordion-item]").CountAsync());

        var shipping = single.Locator("[data-slot=accordion-item][data-slot-value=shipping]");
        var returns = single.Locator("[data-slot=accordion-item][data-slot-value=returns]");
        var warranty = single.Locator("[data-slot=accordion-item][data-slot-value=warranty]");
        var shippingTrigger = shipping.Locator("[data-slot=accordion-trigger]");
        var returnsTrigger = returns.Locator("[data-slot=accordion-trigger]");
        var warrantyTrigger = warranty.Locator("[data-slot=accordion-trigger]");
        var shippingContent = shipping.Locator("[data-slot=accordion-content]");
        var returnsContent = returns.Locator("[data-slot=accordion-content]");
        var warrantyContent = warranty.Locator("[data-slot=accordion-content]");

        foreach (var trigger in new[] { shippingTrigger, returnsTrigger, warrantyTrigger })
        {
            await page.ExpectAttributeAsync(trigger, "type", "button");
        }

        await page.ExpectAttributeAsync(shipping, "data-state", "open");
        await page.ExpectAttributeAsync(shippingTrigger, "aria-expanded", "true");
        await page.ExpectAttributeAsync(shippingTrigger, "data-state", "open");
        await page.ExpectAttributeAsync(shippingTrigger, "aria-controls", await shippingContent.GetAttributeAsync("id"));
        await page.ExpectAttributeAsync(shippingContent, "aria-labelledby", await shippingTrigger.GetAttributeAsync("id"));
        await page.ExpectAttributeAsync(shippingContent, "role", "region");
        await page.ExpectAttributeAsync(shippingContent, "data-state", "open");
        await page.ExpectAttributeAsync(shippingContent, "hidden", null);
        Assert.True(await shippingContent.IsVisibleAsync(), "Expected the shipping panel to be visible.");

        await page.ExpectAttributeAsync(returns, "data-state", "closed");
        await page.ExpectAttributeAsync(returnsTrigger, "aria-expanded", "false");
        await page.ExpectAttributeAsync(returnsTrigger, "data-state", "closed");
        await page.ExpectAttributeAsync(returnsTrigger, "aria-controls", await returnsContent.GetAttributeAsync("id"));
        await page.ExpectAttributeAsync(returnsContent, "data-state", "closed");
        await page.ExpectAttributeAsync(returnsContent, "hidden", "");
        Assert.False(await returnsContent.IsVisibleAsync(), "Expected the returns panel to be hidden.");

        // The disabled item publishes data-disabled on its item, trigger and content.
        await page.ExpectAttributeAsync(warranty, "data-state", "closed");
        await page.ExpectAttributeAsync(warranty, "data-disabled", "");
        await page.ExpectAttributeAsync(warrantyTrigger, "data-state", "closed");
        await page.ExpectAttributeAsync(warrantyTrigger, "data-disabled", "");
        await page.ExpectAttributeAsync(warrantyTrigger, "aria-expanded", "false");
        await page.ExpectAttributeAsync(warrantyContent, "data-disabled", "");
        await page.ExpectAttributeAsync(warrantyContent, "hidden", "");
        Assert.True(await warrantyTrigger.IsDisabledAsync());

        // Clicking Returns closes Shipping (single mode) and opens Returns.
        await page.ClickAsync(returnsTrigger);
        await page.ExpectAttributeAsync(shipping, "data-state", "closed");
        await page.ExpectAttributeAsync(shippingTrigger, "aria-expanded", "false");
        await page.ExpectAttributeAsync(shippingTrigger, "data-state", "closed");
        await page.ExpectAttributeAsync(shippingContent, "hidden", "");
        await page.ExpectAttributeAsync(shippingContent, "data-state", "closed");
        await page.ExpectAttributeAsync(returns, "data-state", "open");
        await page.ExpectAttributeAsync(returnsTrigger, "aria-expanded", "true");
        await page.ExpectAttributeAsync(returnsTrigger, "data-state", "open");
        await page.ExpectAttributeAsync(returnsContent, "hidden", null);
        await page.ExpectAttributeAsync(returnsContent, "data-state", "open");
        Assert.True(await returnsContent.IsVisibleAsync(), "Expected the returns panel to be visible.");

        // Collapsible: pressing the open trigger again closes it.
        await page.ClickAsync(returnsTrigger);
        await page.ExpectAttributeAsync(returns, "data-state", "closed");
        await page.ExpectAttributeAsync(returnsTrigger, "aria-expanded", "false");
        await page.ExpectAttributeAsync(returnsContent, "hidden", "");
        await page.ExpectAttributeAsync(shipping, "data-state", "closed");

        // A disabled trigger cannot be opened, even by a forced click.
        await page.ClickAsync(warrantyTrigger, new LocatorClickOptions { Force = true });
        await page.ExpectAttributeAsync(warranty, "data-state", "closed");
        await page.ExpectAttributeAsync(warrantyTrigger, "aria-expanded", "false");
        await page.ExpectAttributeAsync(warrantyContent, "hidden", "");
        await page.ExpectAttributeAsync(shipping, "data-state", "closed");
        await page.ExpectAttributeAsync(returns, "data-state", "closed");

        // Arrow keys, Home and End move focus only, wrapping and skipping the disabled item.
        await shippingTrigger.FocusAsync();
        await page.PressAsync("ArrowDown");
        await BrowserAssertions.ExpectFocusedAsync(page, returnsTrigger, "returns trigger after ArrowDown");
        await page.ExpectAttributeAsync(shippingTrigger, "aria-expanded", "false");
        await page.ExpectAttributeAsync(returnsTrigger, "aria-expanded", "false");
        await page.ExpectAttributeAsync(shipping, "data-state", "closed");
        await page.ExpectAttributeAsync(returns, "data-state", "closed");

        await page.PressAsync("ArrowDown");
        await BrowserAssertions.ExpectFocusedAsync(page, shippingTrigger, "shipping trigger after ArrowDown skips disabled and wraps");
        await page.ExpectAttributeAsync(shipping, "data-state", "closed");
        await page.ExpectAttributeAsync(returns, "data-state", "closed");
        await page.ExpectAttributeAsync(warranty, "data-state", "closed");

        await page.PressAsync("ArrowUp");
        await BrowserAssertions.ExpectFocusedAsync(page, returnsTrigger, "returns trigger after ArrowUp wraps backwards");
        await page.PressAsync("Home");
        await BrowserAssertions.ExpectFocusedAsync(page, shippingTrigger, "shipping trigger after Home");
        await page.PressAsync("End");
        await BrowserAssertions.ExpectFocusedAsync(page, returnsTrigger, "returns trigger after End");
        await page.ExpectAttributeAsync(shippingTrigger, "aria-expanded", "false");
        await page.ExpectAttributeAsync(returnsTrigger, "aria-expanded", "false");
        await page.ExpectAttributeAsync(warrantyTrigger, "aria-expanded", "false");

        // Multiple, controlled mode: one starts open; each trigger toggles only its own item.
        var multiple = roots.Nth(1);
        await page.ExpectAttributeAsync(multiple, "data-orientation", "vertical");
        var note = demo.Locator(".bc-accordion-demo-note");
        var one = multiple.Locator("[data-slot=accordion-item][data-slot-value=one]");
        var two = multiple.Locator("[data-slot=accordion-item][data-slot-value=two]");
        var oneTrigger = one.Locator("[data-slot=accordion-trigger]");
        var twoTrigger = two.Locator("[data-slot=accordion-trigger]");
        await page.ExpectAttributeAsync(one, "data-state", "open");
        await page.ExpectAttributeAsync(two, "data-state", "closed");
        await BrowserAssertions.ExpectTextContainsAsync(note, "Open now: one.", "accordion note");

        await page.ClickAsync(twoTrigger);
        await page.ExpectAttributeAsync(one, "data-state", "open");
        await page.ExpectAttributeAsync(two, "data-state", "open");
        await page.ExpectAttributeAsync(oneTrigger, "aria-expanded", "true");
        await page.ExpectAttributeAsync(twoTrigger, "aria-expanded", "true");
        await BrowserAssertions.ExpectTextContainsAsync(note, "Open now: one, two.", "accordion note");

        await page.ClickAsync(oneTrigger);
        await page.ExpectAttributeAsync(one, "data-state", "closed");
        await page.ExpectAttributeAsync(two, "data-state", "open");
        await page.ExpectAttributeAsync(oneTrigger, "aria-expanded", "false");
        await page.ExpectAttributeAsync(twoTrigger, "aria-expanded", "true");
        await BrowserAssertions.ExpectTextContainsAsync(note, "Open now: two.", "accordion note");

        // The demo's buttons drive the controlled values from outside: no user change, no note drift.
        var demoButtons = demo.Locator("button.bc-accordion-demo-button");
        Assert.Equal(2, await demoButtons.CountAsync());
        await page.ClickAsync(demoButtons.Nth(0));
        await page.ExpectAttributeAsync(one, "data-state", "open");
        await page.ExpectAttributeAsync(two, "data-state", "open");
        await BrowserAssertions.ExpectTextContainsAsync(note, "Open now: one, two.", "accordion note");

        await page.ClickAsync(demoButtons.Nth(1));
        await page.ExpectAttributeAsync(one, "data-state", "closed");
        await page.ExpectAttributeAsync(two, "data-state", "closed");
        await BrowserAssertions.ExpectTextContainsAsync(note, "Open now: none.", "accordion note");

        // A click on a trigger after the caller emptied the selection opens just that item.
        await page.ClickAsync(oneTrigger);
        await page.ExpectAttributeAsync(one, "data-state", "open");
        await page.ExpectAttributeAsync(two, "data-state", "closed");
        await BrowserAssertions.ExpectTextContainsAsync(note, "Open now: one.", "accordion note");

        page.AssertNoErrors();
    }
}
