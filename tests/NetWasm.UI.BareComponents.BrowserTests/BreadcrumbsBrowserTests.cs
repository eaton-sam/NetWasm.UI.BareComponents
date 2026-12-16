using Microsoft.Playwright;
using Xunit;

namespace NetWasm.UI.BareComponents.BrowserTests;

/// <summary>
/// Display / Breadcrumbs: two trails render their parts, the current item carries
/// <c>aria-current="page"</c>, the custom-separator trail toggles on and off, disabled links
/// stay inert, and a link navigates to its destination.
/// </summary>
[Collection("Browser")]
public sealed class BreadcrumbsBrowserTests
{
    private readonly SiteFixture fixture;

    public BreadcrumbsBrowserTests(SiteFixture fixture)
    {
        this.fixture = fixture;
    }

    [Fact]
    public async Task Links_separators_current_item_and_navigation()
    {
        await using var page = await fixture.OpenAsync("/components/breadcrumbs");
        await BrowserAssertions.AssertComponentPageAsync(page, "Breadcrumbs", "breadcrumbs");

        var demo = page.Page.Locator(".bc-breadcrumbs-demo");
        var toggleCustom = demo.Locator("button").Filter(new LocatorFilterOptions { HasText = "Toggle custom-separator trail" });
        var status = demo.Locator(".bc-breadcrumbs-demo-row .bc-breadcrumbs-demo-status");

        await BrowserAssertions.ExpectTextAsync(status, "Custom trail shown: yes", "status");
        var trails = demo.Locator("[data-slot=breadcrumbs]");
        Assert.Equal(2, await trails.CountAsync());

        // First trail: Components -> Button -> current Breadcrumbs, separated by the default "/".
        var first = trails.Nth(0);
        Assert.Equal("Breadcrumbs", await first.GetAttributeAsync("aria-label"));
        var firstLinks = first.Locator("[data-slot=breadcrumbs-link]");
        Assert.Equal(3, await firstLinks.CountAsync());
        Assert.Equal("/components", await firstLinks.Nth(0).GetAttributeAsync("href"));
        Assert.Equal("/components/button", await firstLinks.Nth(1).GetAttributeAsync("href"));
        var firstCurrent = firstLinks.Nth(2);
        Assert.Null(await firstCurrent.GetAttributeAsync("href"));
        Assert.Equal("page", await firstCurrent.GetAttributeAsync("aria-current"));
        Assert.Equal("", await firstCurrent.GetAttributeAsync("data-current"));
        Assert.Equal("true", await firstCurrent.GetAttributeAsync("aria-disabled"));
        Assert.Equal("", await firstCurrent.GetAttributeAsync("data-disabled"));
        var firstSeparators = first.Locator("[data-slot=breadcrumbs-separator]");
        Assert.Equal(2, await firstSeparators.CountAsync());
        await BrowserAssertions.ExpectTextAsync(firstSeparators.Nth(0), "/", "first separator");
        Assert.Equal("true", await firstSeparators.Nth(0).GetAttributeAsync("aria-hidden"));
        await BrowserAssertions.ExpectTextAsync(firstSeparators.Nth(1), "/", "second separator");

        // Second trail: custom "›" separator, disabled Archive link, current Breadcrumbs.
        var second = trails.Nth(1);
        var secondSeparators = second.Locator("[data-slot=breadcrumbs-separator]");
        Assert.Equal(2, await secondSeparators.CountAsync());
        await BrowserAssertions.ExpectTextAsync(secondSeparators.Nth(0), "›", "custom separator");
        await BrowserAssertions.ExpectTextAsync(secondSeparators.Nth(1), "›", "custom separator");
        var archive = second.Locator("[data-slot=breadcrumbs-link]").Filter(new LocatorFilterOptions { HasText = "Archive" });
        Assert.Null(await archive.GetAttributeAsync("href"));
        Assert.Equal("true", await archive.GetAttributeAsync("aria-disabled"));
        Assert.Equal("", await archive.GetAttributeAsync("data-disabled"));
        Assert.Equal("link", await archive.GetAttributeAsync("role"));
        await page.ClickAsync(archive, new LocatorClickOptions { Force = true });
        Assert.Equal("/components/breadcrumbs", new Uri(page.Page.Url).AbsolutePath);
        var secondCurrent = second.Locator("[data-slot=breadcrumbs-link][aria-current=page]");
        Assert.Equal(1, await secondCurrent.CountAsync());
        await BrowserAssertions.ExpectTextAsync(secondCurrent, "Breadcrumbs", "second current link");

        // Toggling the custom-separator trail removes it (and its custom separators).
        await page.ClickAsync(toggleCustom);
        await BrowserAssertions.ExpectTextAsync(status, "Custom trail shown: no", "status");
        Assert.Equal(1, await demo.Locator("[data-slot=breadcrumbs]").CountAsync());
        Assert.Equal(1, await demo.Locator("p.bc-breadcrumbs-demo-status").CountAsync());
        Assert.Equal(2, await demo.Locator("[data-slot=breadcrumbs-separator]").CountAsync());

        // Toggling it back restores the custom separator.
        await page.ClickAsync(toggleCustom);
        await BrowserAssertions.ExpectTextAsync(status, "Custom trail shown: yes", "status");
        Assert.Equal(2, await demo.Locator("[data-slot=breadcrumbs]").CountAsync());
        Assert.Equal(4, await demo.Locator("[data-slot=breadcrumbs-separator]").CountAsync());
        Assert.Equal(0, await demo.Locator("p.bc-breadcrumbs-demo-status").CountAsync());

        // A trail link navigates to its href.
        var componentsLink = demo.Locator("[data-slot=breadcrumbs]").Nth(0)
            .Locator("[data-slot=breadcrumbs-link]")
            .Filter(new LocatorFilterOptions { HasText = "Components" });
        await BrowserAssertions.NavigateViaLinkAsync(page, componentsLink, "/components", "Components");

        page.AssertNoErrors();
    }
}
