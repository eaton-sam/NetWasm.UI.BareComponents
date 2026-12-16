using Microsoft.Playwright;
using Xunit;

namespace NetWasm.UI.BareComponents.BrowserTests;

/// <summary>
/// Display / Button: a click increments the demo counter, a disabled button ignores pointer
/// clicks, and native keyboard Enter/Space activate a focused button.
/// </summary>
[Collection("Browser")]
public sealed class ButtonBrowserTests
{
    private readonly SiteFixture fixture;

    public ButtonBrowserTests(SiteFixture fixture)
    {
        this.fixture = fixture;
    }

    [Fact]
    public async Task Click_disabled_guard_and_keyboard_activation()
    {
        await using var page = await fixture.OpenAsync("/components/button");
        await BrowserAssertions.AssertComponentPageAsync(page, "Button", "button");

        var demo = page.Page.Locator(".bc-button-demo");
        var clickMe = demo.Locator("button").Filter(new LocatorFilterOptions { HasText = "Click me" });
        var toggleDisabled = demo.Locator("button").Filter(new LocatorFilterOptions { HasText = "Toggle disabled" });
        var alwaysDisabled = demo.Locator("div.bc-button-demo-row").Nth(1).Locator("button");
        var status = demo.Locator(".bc-button-demo-status").First;

        await BrowserAssertions.ExpectTextAsync(status, "Clicks: 0 · Disabled: no", "status");
        Assert.False(await clickMe.IsDisabledAsync());
        Assert.Null(await clickMe.GetAttributeAsync("data-disabled"));
        Assert.True(await alwaysDisabled.IsDisabledAsync());
        Assert.Equal("", await alwaysDisabled.GetAttributeAsync("data-disabled"));

        // Pointer click increments the counter.
        await page.ClickAsync(clickMe);
        await BrowserAssertions.ExpectTextAsync(status, "Clicks: 1 · Disabled: no", "status");
        await page.ClickAsync(clickMe);
        await BrowserAssertions.ExpectTextAsync(status, "Clicks: 2 · Disabled: no", "status");

        // Keyboard Enter and Space fire the native button click.
        await clickMe.FocusAsync();
        await page.PressAsync("Enter");
        await BrowserAssertions.ExpectTextAsync(status, "Clicks: 3 · Disabled: no", "status");
        await clickMe.FocusAsync();
        await page.PressAsync(" ");
        await BrowserAssertions.ExpectTextAsync(status, "Clicks: 4 · Disabled: no", "status");

        // Disabling publishes disabled + data-disabled and a forced pointer click does nothing.
        await page.ClickAsync(toggleDisabled);
        await BrowserAssertions.ExpectTextAsync(status, "Clicks: 4 · Disabled: yes", "status");
        Assert.True(await clickMe.IsDisabledAsync());
        Assert.Equal("", await clickMe.GetAttributeAsync("data-disabled"));
        await page.ClickAsync(clickMe, new LocatorClickOptions { Force = true });
        await BrowserAssertions.ExpectTextAsync(status, "Clicks: 4 · Disabled: yes", "status");

        // Re-enabling removes both attributes and clicks work again.
        await page.ClickAsync(toggleDisabled);
        await BrowserAssertions.ExpectTextAsync(status, "Clicks: 4 · Disabled: no", "status");
        Assert.False(await clickMe.IsDisabledAsync());
        Assert.Null(await clickMe.GetAttributeAsync("data-disabled"));
        await page.ClickAsync(clickMe);
        await BrowserAssertions.ExpectTextAsync(status, "Clicks: 5 · Disabled: no", "status");

        page.AssertNoErrors();
    }
}
