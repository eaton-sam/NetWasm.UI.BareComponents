using Microsoft.Playwright;
using Xunit;

namespace NetWasm.UI.BareComponents.BrowserTests;

/// <summary>
/// Display / Link: a normal link follows its href, a guarded click counter fires while enabled,
/// and the reactive disabled state removes href, publishes aria-disabled and blocks the click.
/// </summary>
[Collection("Browser")]
public sealed class LinkBrowserTests
{
    private readonly SiteFixture fixture;

    public LinkBrowserTests(SiteFixture fixture)
    {
        this.fixture = fixture;
    }

    [Fact]
    public async Task Href_follows_and_disabled_guard_blocks_clicks()
    {
        await using var page = await fixture.OpenAsync("/components/link");
        await BrowserAssertions.AssertComponentPageAsync(page, "Link", "link");

        var demo = page.Page.Locator(".bc-link-demo");
        var links = demo.Locator("[data-slot=link]");
        Assert.Equal(3, await links.CountAsync());
        var normal = links.Nth(0);
        var staticDisabled = links.Nth(1);
        var counting = links.Nth(2);
        var toggleDisabled = demo.Locator("button").Filter(new LocatorFilterOptions { HasText = "Toggle disabled" });
        var status = demo.Locator(".bc-link-demo-status");

        // The normal link publishes its href and is not marked disabled.
        Assert.Equal("/components/button", await normal.GetAttributeAsync("href"));
        Assert.Null(await normal.GetAttributeAsync("aria-disabled"));
        Assert.Null(await normal.GetAttributeAsync("data-disabled"));

        // The always-disabled link has no href, keeps its link role and is aria-disabled.
        Assert.Null(await staticDisabled.GetAttributeAsync("href"));
        Assert.Equal("true", await staticDisabled.GetAttributeAsync("aria-disabled"));
        Assert.Equal("link", await staticDisabled.GetAttributeAsync("role"));
        Assert.Equal("", await staticDisabled.GetAttributeAsync("data-disabled"));
        await page.ClickAsync(staticDisabled, new LocatorClickOptions { Force = true });
        Assert.Equal("/components/link", new Uri(page.Page.Url).AbsolutePath);

        // The guarded counting link fires its click while enabled.
        await BrowserAssertions.ExpectTextAsync(status, "Clicked 0 times · Disabled: no", "status");
        Assert.Equal("#link-demo", await counting.GetAttributeAsync("href"));
        await page.ClickAsync(counting, new LocatorClickOptions { Force = true });
        await BrowserAssertions.ExpectTextAsync(status, "Clicked 1 times · Disabled: no", "status");
        Assert.Equal("/components/link", new Uri(page.Page.Url).AbsolutePath);

        // Toggling disabled removes href, publishes aria-disabled and blocks OnClick.
        await page.ClickAsync(toggleDisabled);
        await BrowserAssertions.ExpectTextAsync(status, "Clicked 1 times · Disabled: yes", "status");
        Assert.Null(await counting.GetAttributeAsync("href"));
        Assert.Equal("true", await counting.GetAttributeAsync("aria-disabled"));
        Assert.Equal("link", await counting.GetAttributeAsync("role"));
        Assert.Equal("", await counting.GetAttributeAsync("data-disabled"));
        await page.ClickAsync(counting, new LocatorClickOptions { Force = true });
        await BrowserAssertions.ExpectTextAsync(status, "Clicked 1 times · Disabled: yes", "status");
        Assert.Equal("/components/link", new Uri(page.Page.Url).AbsolutePath);

        // Re-enabling restores href, drops the disabled ARIA state and allows clicks again.
        await page.ClickAsync(toggleDisabled);
        await BrowserAssertions.ExpectTextAsync(status, "Clicked 1 times · Disabled: no", "status");
        Assert.Equal("#link-demo", await counting.GetAttributeAsync("href"));
        Assert.Null(await counting.GetAttributeAsync("aria-disabled"));
        Assert.Null(await counting.GetAttributeAsync("data-disabled"));
        Assert.Null(await counting.GetAttributeAsync("role"));
        await page.ClickAsync(counting, new LocatorClickOptions { Force = true });
        await BrowserAssertions.ExpectTextAsync(status, "Clicked 2 times · Disabled: no", "status");

        // Following the normal link navigates to the Button family page.
        await BrowserAssertions.NavigateViaLinkAsync(page, normal, "/components/button", "Button");

        page.AssertNoErrors();
    }
}
