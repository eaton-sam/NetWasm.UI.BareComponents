using Microsoft.Playwright;
using Xunit;

namespace NetWasm.UI.BareComponents.BrowserTests;

/// <summary>
/// Display / Card: every part renders with its <c>data-slot</c>, the header action's badge follows
/// the toggle in the footer, and the footer action's counter increments.
/// </summary>
[Collection("Browser")]
public sealed class CardBrowserTests
{
    private readonly SiteFixture fixture;

    public CardBrowserTests(SiteFixture fixture)
    {
        this.fixture = fixture;
    }

    [Fact]
    public async Task Parts_render_and_header_action_and_footer_counter_react()
    {
        await using var page = await fixture.OpenAsync("/components/card");
        await BrowserAssertions.AssertComponentPageAsync(page, "Card", "card");

        var demo = page.Page.Locator(".bc-card-demo");
        var card = demo.Locator("[data-slot=card]");
        Assert.Equal(1, await card.CountAsync());

        // Every part renders with its data-slot.
        foreach (var part in new[] { "card-header", "card-title", "card-description", "card-header-action", "card-content", "card-footer" })
        {
            Assert.Equal(1, await card.Locator("[data-slot=" + part + "]").CountAsync());
        }

        var title = card.Locator("[data-slot=card-title]");
        var description = card.Locator("[data-slot=card-description]");
        await BrowserAssertions.ExpectTextAsync(title, "Quarterly report", "card title");
        await BrowserAssertions.ExpectTextAsync(
            description,
            "A summary of the last three months.",
            "card description");

        // The root wires aria-labelledby/aria-describedby to the rendered title and description.
        Assert.Equal(await title.GetAttributeAsync("id"), await card.GetAttributeAsync("aria-labelledby"));
        Assert.Equal(await description.GetAttributeAsync("id"), await card.GetAttributeAsync("aria-describedby"));

        // The header action badge toggles between Shared and Private.
        var headerAction = card.Locator("[data-slot=card-header-action]");
        var badge = headerAction.Locator("[data-slot=badge]");
        await BrowserAssertions.ExpectTextAsync(headerAction, "Shared", "header action");
        var toggleSharing = card.Locator("button").Filter(new LocatorFilterOptions { HasText = "Toggle sharing" });
        await page.ClickAsync(toggleSharing);
        await BrowserAssertions.ExpectTextAsync(headerAction, "Private", "header action");
        Assert.Equal(1, await badge.CountAsync());
        await page.ClickAsync(toggleSharing);
        await BrowserAssertions.ExpectTextAsync(headerAction, "Shared", "header action");

        // The footer action increments the counter.
        var openReport = card.Locator("button").Filter(new LocatorFilterOptions { HasText = "Open report" });
        var status = card.Locator(".bc-card-demo-status");
        await BrowserAssertions.ExpectTextAsync(status, "Opened 0 times", "status");
        await page.ClickAsync(openReport);
        await BrowserAssertions.ExpectTextAsync(status, "Opened 1 times", "status");
        await page.ClickAsync(openReport);
        await BrowserAssertions.ExpectTextAsync(status, "Opened 2 times", "status");

        page.AssertNoErrors();
    }
}
