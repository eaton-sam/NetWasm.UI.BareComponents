using Microsoft.Playwright;
using Xunit;

namespace NetWasm.UI.BareComponents.BrowserTests;

/// <summary>
/// Display / Alert: the warning alert toggles in and out of the DOM and only carries
/// <c>role="alert"</c> while shown; the always-rendered success and error alerts keep theirs.
/// </summary>
[Collection("Browser")]
public sealed class AlertBrowserTests
{
    private readonly SiteFixture fixture;

    public AlertBrowserTests(SiteFixture fixture)
    {
        this.fixture = fixture;
    }

    [Fact]
    public async Task Warning_toggles_and_role_alert_is_present_only_while_shown()
    {
        await using var page = await fixture.OpenAsync("/components/alert");
        await BrowserAssertions.AssertComponentPageAsync(page, "Alert", "alert");

        var demo = page.Page.Locator(".bc-alert-demo");
        var toggle = demo.Locator("button").Filter(new LocatorFilterOptions { HasText = "Toggle warning" });
        var status = demo.Locator(".bc-alert-demo-row .bc-alert-demo-status");

        // Initially the warning is shown alongside the success and error alerts.
        await BrowserAssertions.ExpectTextAsync(status, "Warning shown: yes", "status");
        var warning = demo.Locator(".bc-alert-warning");
        Assert.Equal(1, await warning.CountAsync());
        Assert.Equal("alert", await warning.GetAttributeAsync("role"));
        Assert.Equal(1, await warning.Locator("[data-slot=alert-title]").CountAsync());
        Assert.Equal(1, await warning.Locator("[data-slot=alert-description]").CountAsync());
        await BrowserAssertions.ExpectTextAsync(
            warning.Locator("[data-slot=alert-title]"),
            "Your trial ends soon",
            "warning title");
        Assert.Equal(3, await demo.Locator("[role=alert]").CountAsync());

        // Hiding the warning removes its alert (and only its alert) from the DOM.
        await page.ClickAsync(toggle);
        await BrowserAssertions.ExpectTextAsync(status, "Warning shown: no", "status");
        Assert.Equal(0, await demo.Locator(".bc-alert-warning").CountAsync());
        Assert.Equal(2, await demo.Locator("[role=alert]").CountAsync());
        Assert.Equal(1, await demo.Locator(".bc-alert-success[role=alert]").CountAsync());
        Assert.Equal(1, await demo.Locator(".bc-alert-error[role=alert]").CountAsync());
        Assert.Equal(1, await demo.Locator("p.bc-alert-demo-status").CountAsync());

        // Showing it again restores the three alerts and its role="alert".
        await page.ClickAsync(toggle);
        await BrowserAssertions.ExpectTextAsync(status, "Warning shown: yes", "status");
        warning = demo.Locator(".bc-alert-warning");
        Assert.Equal(1, await warning.CountAsync());
        Assert.Equal("alert", await warning.GetAttributeAsync("role"));
        Assert.Equal(3, await demo.Locator("[role=alert]").CountAsync());

        page.AssertNoErrors();
    }
}
