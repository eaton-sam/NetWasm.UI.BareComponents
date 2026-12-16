using Microsoft.Playwright;
using Xunit;

namespace NetWasm.UI.BareComponents.BrowserTests;

/// <summary>
/// Overlays / HoverCard: hovering opens after the open delay (default 700 ms and the demo's
/// custom 1000 ms), moving into the card keeps it open, leaving closes it after the close
/// delay (300 ms / 500 ms), hover never steals focus, and the link inside is reachable.
/// </summary>
[Collection("Browser")]
public sealed class HoverCardBrowserTests
{
    private readonly SiteFixture fixture;

    public HoverCardBrowserTests(SiteFixture fixture)
    {
        this.fixture = fixture;
    }

    [Fact]
    public async Task Hover_opens_after_delay_closes_after_close_delay_and_the_link_is_reachable()
    {
        await using var page = await fixture.OpenAsync("/components/hover-card");
        await BrowserAssertions.AssertComponentPageAsync(page, "Hover Card", "hover-card");

        var blocks = page.Page.Locator(".bc-hover-card-demo-block");
        Assert.Equal(2, await blocks.CountAsync());

        var preview = blocks.Nth(0);
        var root = preview.Locator("[data-slot=hover-card]");
        var trigger = preview.Locator("[data-slot=hover-card-trigger]");
        var content = preview.Locator("[data-slot=hover-card-content]");
        var link = content.Locator(".bc-hover-card-link");

        await page.ExpectAttributeAsync(root, "data-state", "closed");
        await page.ExpectAttributeAsync(trigger, "type", "button");
        await page.ExpectAttributeAsync(trigger, "aria-haspopup", "dialog");
        await page.ExpectAttributeAsync(trigger, "aria-expanded", "false");
        await page.ExpectAttributeAsync(trigger, "data-state", "closed");
        await page.ExpectAttributeAsync(content, "role", "group");
        await page.ExpectAttributeAsync(content, "aria-label", "Sam Reyes");
        await page.ExpectAttributeAsync(content, "popover", "auto");
        await page.ExpectAttributeAsync(content, "data-state", "closed");
        await page.ExpectAttributeAsync(content, "data-side", "bottom");
        await page.ExpectAttributeAsync(content, "data-align", "start");
        Assert.Equal(await content.GetAttributeAsync("id"), await trigger.GetAttributeAsync("aria-controls"));
        Assert.Equal("/components/popover", await link.GetAttributeAsync("href"));

        // Hover opens after the default 700 ms delay.
        await page.HoverAsync(trigger);
        Assert.Equal("closed", await content.GetAttributeAsync("data-state"));
        await Task.Delay(100);
        Assert.Equal("closed", await content.GetAttributeAsync("data-state"));
        await page.ExpectAttributeAsync(content, "data-state", "open");
        await page.ExpectAttributeAsync(trigger, "aria-expanded", "true");
        await page.ExpectAttributeAsync(trigger, "data-state", "open");
        await page.ExpectAttributeAsync(root, "data-state", "open");
        Assert.True(await content.EvaluateAsync<bool>("el => el.matches(':popover-open')"), "The open hover card should be a shown popover.");
        await OverlayBrowserHelpers.AssertPlacedAdjacentAsync(page, trigger, content, expectedSide: null, expectedAlign: "start");
        Assert.False(await content.EvaluateAsync<bool>("el => el.contains(document.activeElement)"), "Hovering must not move focus into the hover card.");

        // Moving the pointer into the card keeps it open past the close delay.
        await page.HoverAsync(link);
        await page.WaitForFramesAsync(1);
        await Task.Delay(400);
        Assert.Equal("open", await content.GetAttributeAsync("data-state"));

        // Leaving closes after the 300 ms close delay.
        await page.Page.Mouse.MoveAsync(4, 4);
        await Task.Delay(120);
        Assert.Equal("open", await content.GetAttributeAsync("data-state"));
        await page.ExpectAttributeAsync(content, "data-state", "closed");
        await page.ExpectAttributeAsync(trigger, "aria-expanded", "false");
        await page.ExpectAttributeAsync(trigger, "data-state", "closed");
        await page.ExpectAttributeAsync(root, "data-state", "closed");
        Assert.False(await content.EvaluateAsync<bool>("el => el.matches(':popover-open')"), "Leaving should close the hover card.");

        // Custom delays: 1000 ms to open, 500 ms to close.
        var slow = blocks.Nth(1);
        var slowRoot = slow.Locator("[data-slot=hover-card]");
        var slowTrigger = slow.Locator("[data-slot=hover-card-trigger]");
        var slowContent = slow.Locator("[data-slot=hover-card-content]");
        await page.ExpectAttributeAsync(slowContent, "data-state", "closed");
        await page.ExpectAttributeAsync(slowContent, "aria-label", "Slow preview");

        await page.HoverAsync(slowTrigger);
        Assert.Equal("closed", await slowContent.GetAttributeAsync("data-state"));
        await Task.Delay(200);
        Assert.Equal("closed", await slowContent.GetAttributeAsync("data-state"));
        await page.ExpectAttributeAsync(slowContent, "data-state", "open");
        await page.ExpectAttributeAsync(slowTrigger, "aria-expanded", "true");
        await page.ExpectAttributeAsync(slowRoot, "data-state", "open");
        await OverlayBrowserHelpers.AssertPlacedAdjacentAsync(page, slowTrigger, slowContent, expectedSide: null, expectedAlign: "center");

        await page.Page.Mouse.MoveAsync(4, 4);
        await Task.Delay(150);
        Assert.Equal("open", await slowContent.GetAttributeAsync("data-state"));
        await page.ExpectAttributeAsync(slowContent, "data-state", "closed");
        await page.ExpectAttributeAsync(slowTrigger, "aria-expanded", "false");
        await page.ExpectAttributeAsync(slowRoot, "data-state", "closed");

        // Reopen the preview card and follow the link inside it: it navigates to the Popover page.
        await page.HoverAsync(trigger);
        await page.ExpectAttributeAsync(content, "data-state", "open");
        await page.HoverAsync(link);
        await page.WaitForFramesAsync(1);
        Assert.Equal("open", await content.GetAttributeAsync("data-state"));
        await link.ClickAsync();
        await WaitForRouteAsync(page, "/components/popover", "Popover");

        page.AssertNoErrors();
    }

    private static async Task WaitForRouteAsync(BrowserPage page, string expectedPath, string expectedHeading)
    {
        var deadline = DateTime.UtcNow.AddSeconds(30);
        string? path = null;
        string? heading = null;
        while (DateTime.UtcNow < deadline)
        {
            try
            {
                path = new Uri(page.Page.Url).AbsolutePath;
                heading = (await page.Page.Locator("h1").First.TextContentAsync())?.Trim();
                if (string.Equals(path, expectedPath, StringComparison.Ordinal) &&
                    string.Equals(heading, expectedHeading, StringComparison.Ordinal))
                {
                    await page.WaitForFramesAsync(1);
                    return;
                }
            }
            catch (PlaywrightException)
            {
                // The page is mid-navigation.
            }

            await Task.Delay(50);
        }

        throw new Xunit.Sdk.XunitException(
            "Expected to navigate to '" + expectedPath + "' with heading '" + expectedHeading +
            "', but the page was at '" + (path ?? "(unknown)") + "' with heading '" + (heading ?? "(null)") + "'.");
    }
}
