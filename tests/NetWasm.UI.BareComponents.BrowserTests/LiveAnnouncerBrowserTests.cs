using Microsoft.Playwright;
using Xunit;

namespace NetWasm.UI.BareComponents.BrowserTests;

/// <summary>
/// Infrastructure / LiveAnnouncer: the polite (<c>role="status"</c>, <c>aria-live="polite"</c>)
/// and assertive (<c>role="alert"</c>, <c>aria-live="assertive"</c>) visually hidden regions
/// start empty, and the demo's polite and assertive buttons write their own region (on the next
/// tick) without disturbing the other one.
/// </summary>
[Collection("Browser")]
public sealed class LiveAnnouncerBrowserTests
{
    private readonly SiteFixture fixture;

    public LiveAnnouncerBrowserTests(SiteFixture fixture)
    {
        this.fixture = fixture;
    }

    [Fact]
    public async Task Polite_and_assertive_buttons_write_their_regions()
    {
        await using var page = await fixture.OpenAsync("/components/live-announcer");
        await BrowserAssertions.AssertComponentPageAsync(page, "LiveAnnouncer", "live-announcer");

        var demo = page.Page.Locator(".bc-live-announcer-demo");
        var root = demo.Locator("[data-slot=live-announcer]");
        var politeRegion = demo.Locator("[data-slot=live-announcer-polite]");
        var assertiveRegion = demo.Locator("[data-slot=live-announcer-assertive]");
        var politeButton = demo.Locator("button").Filter(new LocatorFilterOptions { HasText = "Announce politely" });
        var assertiveButton = demo.Locator("button").Filter(new LocatorFilterOptions { HasText = "Announce assertively" });
        var last = demo.Locator(".bc-live-announcer-last");

        await page.ExpectAttributeAsync(root, "data-slot", "live-announcer");
        await page.ExpectAttributeAsync(politeRegion, "role", "status");
        await page.ExpectAttributeAsync(politeRegion, "aria-live", "polite");
        await page.ExpectAttributeAsync(assertiveRegion, "role", "alert");
        await page.ExpectAttributeAsync(assertiveRegion, "aria-live", "assertive");
        await page.ExpectAttributeAsync(assertiveRegion, "aria-atomic", "true");
        var politeStyle = await politeRegion.GetAttributeAsync("style") ?? "";
        var assertiveStyle = await assertiveRegion.GetAttributeAsync("style") ?? "";
        Assert.Contains("position:absolute", politeStyle);
        Assert.Contains("clip:rect(0,0,0,0)", politeStyle);
        Assert.Contains("position:absolute", assertiveStyle);
        Assert.Contains("clip:rect(0,0,0,0)", assertiveStyle);
        await BrowserAssertions.ExpectTextAsync(politeRegion, "", "polite region before any announcement");
        await BrowserAssertions.ExpectTextAsync(assertiveRegion, "", "assertive region before any announcement");
        await BrowserAssertions.ExpectTextContainsAsync(last, "Last announced: (nothing yet)", "announcer last line");

        // Polite button writes the polite region only.
        await page.ClickAsync(politeButton);
        await BrowserAssertions.ExpectTextAsync(politeRegion, "Your changes were saved.", "polite live region");
        await BrowserAssertions.ExpectTextAsync(assertiveRegion, "", "assertive live region after a polite announcement");
        await BrowserAssertions.ExpectTextContainsAsync(last, "Last announced: polite: Your changes were saved.", "announcer last line after polite");

        // Assertive button writes the assertive region only; the polite message stays.
        await page.ClickAsync(assertiveButton);
        await BrowserAssertions.ExpectTextAsync(assertiveRegion, "Something went wrong and your changes were not saved.", "assertive live region");
        await BrowserAssertions.ExpectTextAsync(politeRegion, "Your changes were saved.", "polite live region after an assertive announcement");
        await BrowserAssertions.ExpectTextContainsAsync(last, "Last announced: assertive: Something went wrong and your changes were not saved.", "announcer last line after assertive");

        // Announcing the same polite message again clears then re-sets the region (it still reads
        // back the same message after the tick).
        await page.ClickAsync(politeButton);
        await BrowserAssertions.ExpectTextAsync(politeRegion, "Your changes were saved.", "polite live region after repeating");
        await BrowserAssertions.ExpectTextContainsAsync(last, "Last announced: polite: Your changes were saved.", "announcer last line after repeat");

        page.AssertNoErrors();
    }
}
