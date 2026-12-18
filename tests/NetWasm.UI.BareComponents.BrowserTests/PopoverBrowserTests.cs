using Microsoft.Playwright;
using Xunit;

namespace NetWasm.UI.BareComponents.BrowserTests;

/// <summary>
/// Overlays / Popover: opens on click (and the page's controlled signal), moves focus into the
/// content, closes on Escape, an outside click and the close button, restores focus to the
/// trigger, and publishes <c>data-side</c>/<c>data-align</c> matching the placed geometry.
/// </summary>
[Collection("Browser")]
public sealed class PopoverBrowserTests
{
    private readonly SiteFixture fixture;

    public PopoverBrowserTests(SiteFixture fixture)
    {
        this.fixture = fixture;
    }

    [Fact]
    public async Task Opens_on_click_closes_on_Escape_and_outside_click_and_publishes_placement()
    {
        await using var page = await fixture.OpenAsync("/components/popover");
        await BrowserAssertions.AssertComponentPageAsync(page, "Popover", "popover");

        var blocks = page.Page.Locator(".bc-popover-demo-block");
        Assert.Equal(3, await blocks.CountAsync());

        var controlled = blocks.Nth(0);
        var root = controlled.Locator("[data-slot=popover]");
        var trigger = controlled.Locator("[data-slot=popover-trigger]");
        var content = controlled.Locator("[data-slot=popover-content]");
        var pageButtons = controlled.Locator(".bc-popover-demo-button");
        var status = controlled.Locator(".bc-popover-demo-note").Nth(1);
        var filterStatus = controlled.Locator(".bc-popover-demo-note").Last;
        var input = controlled.Locator("#bc-popover-filter");
        var close = content.Locator("[data-slot=popover-close]");

        await page.ExpectAttributeAsync(root, "data-state", "closed");
        await page.ExpectAttributeAsync(trigger, "type", "button");
        await page.ExpectAttributeAsync(trigger, "aria-haspopup", "dialog");
        await page.ExpectAttributeAsync(trigger, "aria-expanded", "false");
        await page.ExpectAttributeAsync(trigger, "data-state", "closed");
        await page.ExpectAttributeAsync(content, "role", "dialog");
        await page.ExpectAttributeAsync(content, "popover", "auto");
        await page.ExpectAttributeAsync(content, "data-state", "closed");
        await page.ExpectAttributeAsync(content, "data-side", "bottom");
        await page.ExpectAttributeAsync(content, "data-align", "start");
        Assert.Equal(
            await content.Locator("[data-slot=popover-title]").GetAttributeAsync("id"),
            await content.GetAttributeAsync("aria-labelledby"));
        Assert.Equal(
            await content.Locator("[data-slot=popover-description]").GetAttributeAsync("id"),
            await content.GetAttributeAsync("aria-describedby"));
        await BrowserAssertions.ExpectTextAsync(content.Locator("h2[data-slot=popover-title]"), "Filters", "popover title");
        var contentId = await content.GetAttributeAsync("id");
        Assert.False(string.IsNullOrEmpty(contentId));
        Assert.Equal(contentId, await trigger.GetAttributeAsync("aria-controls"));
        Assert.Equal(contentId, await trigger.GetAttributeAsync("popovertarget"));
        Assert.False(await content.EvaluateAsync<bool>("el => el.matches(':popover-open')"), "A closed popover must not be open.");
        await BrowserAssertions.ExpectTextContainsAsync(status, "Last change: none yet.", "popover status");

        // Opening from the page signal opens without consulting the user callback.
        await page.ClickAsync(pageButtons.Nth(0));
        await page.ExpectAttributeAsync(content, "data-state", "open");
        await page.ExpectAttributeAsync(trigger, "aria-expanded", "true");
        await page.ExpectAttributeAsync(root, "data-state", "open");
        Assert.True(await content.EvaluateAsync<bool>("el => el.matches(':popover-open')"), "The popover should be open as a native popover.");
        await OverlayBrowserHelpers.AssertPlacedAdjacentAsync(page, trigger, content, expectedSide: null, expectedAlign: "start");
        await BrowserAssertions.ExpectTextContainsAsync(status, "Last change: none yet.", "popover status after a caller open");
        await BrowserAssertions.ExpectFocusedAsync(page, input, "the first field in the popover");

        // Clicking the trigger toggles it closed as a user change.
        await page.ClickAsync(trigger);
        await page.ExpectAttributeAsync(content, "data-state", "closed");
        await page.ExpectAttributeAsync(trigger, "aria-expanded", "false");
        await page.ExpectAttributeAsync(trigger, "data-state", "closed");
        Assert.False(await content.EvaluateAsync<bool>("el => el.matches(':popover-open')"), "The trigger click should have closed the popover.");
        await BrowserAssertions.ExpectTextContainsAsync(status, "Last change: closed by the user.", "popover status");

        // Clicking the trigger opens; focus moves into the panel and it filters live.
        await page.ClickAsync(trigger);
        await page.ExpectAttributeAsync(content, "data-state", "open");
        await page.ExpectAttributeAsync(trigger, "aria-expanded", "true");
        await page.ExpectAttributeAsync(root, "data-state", "open");
        await BrowserAssertions.ExpectTextContainsAsync(status, "Last change: opened by the user.", "popover status");
        await OverlayBrowserHelpers.AssertPlacedAdjacentAsync(page, trigger, content, expectedSide: null, expectedAlign: "start");
        await BrowserAssertions.ExpectFocusedAsync(page, input, "the filter input after the popover opens");
        await page.TypeAsync("#bc-popover-filter", "pri");
        await BrowserAssertions.ExpectTextContainsAsync(filterStatus, "Filter text: pri", "popover filter status");

        // Escape closes and returns focus to the trigger.
        await page.PressAsync("Escape");
        await page.ExpectAttributeAsync(content, "data-state", "closed");
        await page.ExpectAttributeAsync(trigger, "aria-expanded", "false");
        await page.ExpectAttributeAsync(trigger, "data-state", "closed");
        Assert.False(await content.EvaluateAsync<bool>("el => el.matches(':popover-open')"), "Escape should have closed the popover.");
        await BrowserAssertions.ExpectFocusedAsync(page, trigger, "the popover trigger after Escape");
        await BrowserAssertions.ExpectTextContainsAsync(status, "Last change: closed by the user.", "popover status");

        // Reopen and click outside (on the page heading): light dismiss closes it.
        await page.ClickAsync(trigger);
        await page.ExpectAttributeAsync(content, "data-state", "open");
        await BrowserAssertions.ExpectTextContainsAsync(status, "Last change: opened by the user.", "popover status");
        await page.ClickAsync(page.Page.Locator("h1"));
        await page.ExpectAttributeAsync(content, "data-state", "closed");
        await page.ExpectAttributeAsync(trigger, "aria-expanded", "false");
        Assert.False(await content.EvaluateAsync<bool>("el => el.matches(':popover-open')"), "An outside click should have closed the popover.");
        await BrowserAssertions.ExpectTextContainsAsync(status, "Last change: closed by the user.", "popover status");

        // Reopen and close with the Done button: focus returns to the trigger.
        await page.ClickAsync(trigger);
        await page.ExpectAttributeAsync(content, "data-state", "open");
        await BrowserAssertions.ExpectFocusedAsync(page, input, "the filter input on reopen");
        await page.ClickAsync(close);
        await page.ExpectAttributeAsync(content, "data-state", "closed");
        await page.ExpectAttributeAsync(trigger, "aria-expanded", "false");
        Assert.False(await content.EvaluateAsync<bool>("el => el.matches(':popover-open')"), "The close button should have closed the popover.");
        await BrowserAssertions.ExpectFocusedAsync(page, trigger, "the popover trigger after Done");
        await BrowserAssertions.ExpectTextContainsAsync(status, "Last change: closed by the user.", "popover status");

        // Uncontrolled Share popover (placed above): opens/closes and publishes alignment/side.
        var uncontrolled = blocks.Nth(1);
        var shareRoot = uncontrolled.Locator("[data-slot=popover]");
        var shareTrigger = uncontrolled.Locator("[data-slot=popover-trigger]");
        var shareContent = uncontrolled.Locator("[data-slot=popover-content]");
        await page.ExpectAttributeAsync(shareContent, "data-state", "closed");
        await page.ExpectAttributeAsync(shareContent, "data-align", "center");
        Assert.Equal(
            await shareContent.Locator("[data-slot=popover-title]").GetAttributeAsync("id"),
            await shareContent.GetAttributeAsync("aria-labelledby"));
        Assert.Equal(
            await shareContent.Locator("[data-slot=popover-description]").GetAttributeAsync("id"),
            await shareContent.GetAttributeAsync("aria-describedby"));

        await page.ClickAsync(shareTrigger);
        await page.ExpectAttributeAsync(shareContent, "data-state", "open");
        await page.ExpectAttributeAsync(shareTrigger, "aria-expanded", "true");
        await page.ExpectAttributeAsync(shareRoot, "data-state", "open");
        Assert.True(await shareContent.EvaluateAsync<bool>("el => el.matches(':popover-open')"), "The uncontrolled popover should be open.");
        await OverlayBrowserHelpers.AssertPlacedAdjacentAsync(page, shareTrigger, shareContent, expectedSide: null, expectedAlign: "center");

        await page.PressAsync("Escape");
        await page.ExpectAttributeAsync(shareContent, "data-state", "closed");
        await page.ExpectAttributeAsync(shareTrigger, "aria-expanded", "false");
        await page.ExpectAttributeAsync(shareRoot, "data-state", "closed");
        Assert.False(await shareContent.EvaluateAsync<bool>("el => el.matches(':popover-open')"), "Escape should close the uncontrolled popover.");
        await BrowserAssertions.ExpectFocusedAsync(page, shareTrigger, "the Share trigger after Escape");

        // Anchored popover: placed against the PopoverAnchor box, not the trigger button.
        var anchored = blocks.Nth(2);
        var anchor = anchored.Locator("[data-slot=popover-anchor]");
        var anchorTrigger = anchored.Locator("[data-slot=popover-trigger]");
        var anchorContent = anchored.Locator("[data-slot=popover-content]");
        var anchorProxy = anchored.Locator("[data-slot=popover-anchor-proxy]");
        await page.ExpectAttributeAsync(anchorContent, "data-state", "closed");
        Assert.Equal(1, await anchorProxy.CountAsync());
        await page.ExpectAttributeAsync(anchorProxy, "aria-hidden", "true");
        Assert.Equal(
            await anchorContent.Locator("[data-slot=popover-title]").GetAttributeAsync("id"),
            await anchorContent.GetAttributeAsync("aria-labelledby"));

        await page.ClickAsync(anchorTrigger);
        await page.ExpectAttributeAsync(anchorContent, "data-state", "open");
        await OverlayBrowserHelpers.AssertPlacedAdjacentAsync(page, anchor, anchorContent, expectedSide: "bottom", expectedAlign: "start");
        var anchorRect = await page.RectAsync(anchor);
        var anchorTriggerRect = await page.RectAsync(anchorTrigger);
        var proxyRect = await page.RectAsync(anchorProxy);
        Assert.True(
            anchorRect.Width > anchorTriggerRect.Width + 4 || anchorRect.Height > anchorTriggerRect.Height + 4,
            "The anchor should be larger than the trigger (the demo pads it).");
        Assert.InRange(Math.Abs(proxyRect.Left - anchorRect.Left), 0, 1);
        Assert.InRange(Math.Abs(proxyRect.Top - anchorRect.Top), 0, 1);
        Assert.InRange(Math.Abs(proxyRect.Width - anchorRect.Width), 0, 1);
        Assert.InRange(Math.Abs(proxyRect.Height - anchorRect.Height), 0, 1);

        // Closing returns focus to the visible trigger, not the hidden proxy.
        await page.ClickAsync(anchorContent.Locator("[data-slot=popover-close]"));
        await page.ExpectAttributeAsync(anchorContent, "data-state", "closed");
        await BrowserAssertions.ExpectFocusedAsync(page, anchorTrigger, "the visible trigger after closing an anchored popover");

        page.AssertNoErrors();
    }
}
