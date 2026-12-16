using Microsoft.Playwright;
using Xunit;

namespace NetWasm.UI.BareComponents.BrowserTests;

/// <summary>
/// Forms / Switch: clicking the control toggles <c>aria-checked</c>, the published
/// checked/unchecked dataset and the hidden input's checked state; Space toggles the focused
/// control; the required/invalid error wiring updates; a disabled switch cannot be toggled.
/// </summary>
[Collection("Browser")]
public sealed class SwitchBrowserTests
{
    private readonly SiteFixture fixture;

    public SwitchBrowserTests(SiteFixture fixture)
    {
        this.fixture = fixture;
    }

    [Fact]
    public async Task Click_and_space_toggle_and_the_hidden_input_follows()
    {
        await using var page = await fixture.OpenAsync("/components/switch");
        await BrowserAssertions.AssertComponentPageAsync(page, "Switch", "switch");

        var demo = page.Page.Locator(".bc-switch-demo");
        var roots = demo.Locator("[data-slot=switch]");
        Assert.Equal(3, await roots.CountAsync());
        var notifyNote = demo.Locator(".bc-switch-demo-note").First;

        // First switch: checked initially, control is a role="switch" button over a hidden input.
        var notifications = roots.Nth(0);
        var control = notifications.Locator("[data-slot=switch-control]");
        var input = notifications.Locator("input[data-slot=switch-input]");
        await page.ExpectAttributeAsync(notifications, "data-checked", "");
        await page.ExpectAttributeAsync(notifications, "data-unchecked", null);
        await page.ExpectAttributeAsync(control, "role", "switch");
        await page.ExpectAttributeAsync(control, "aria-checked", "true");
        await page.ExpectAttributeAsync(control, "aria-labelledby", "bc-switch-notifications-label");
        await page.ExpectAttributeAsync(control, "aria-describedby", "bc-switch-notifications-description");
        await page.ExpectAttributeAsync(input, "id", "bc-switch-notifications");
        await page.ExpectAttributeAsync(input, "name", "notifications");
        await page.ExpectAttributeAsync(input, "value", "on");
        await page.ExpectAttributeAsync(input, "tabindex", "-1");
        await page.ExpectAttributeAsync(input, "aria-hidden", "true");
        await BrowserAssertions.ExpectCheckedAsync(input, true, "hidden switch input");
        await BrowserAssertions.ExpectTextContainsAsync(notifyNote, "on", "notify note");
        Assert.Equal(
            "Notifications are on.",
            (await notifyNote.TextContentAsync())?.Trim());

        // Clicking the control toggles off: both the control and hidden input follow.
        await page.ClickAsync(control);
        await page.ExpectAttributeAsync(notifications, "data-unchecked", "");
        await page.ExpectAttributeAsync(notifications, "data-checked", null);
        await page.ExpectAttributeAsync(control, "aria-checked", "false");
        await page.ExpectAttributeAsync(input, "data-unchecked", "");
        await page.ExpectAttributeAsync(input, "data-checked", null);
        await BrowserAssertions.ExpectCheckedAsync(input, false, "hidden switch input");
        Assert.Equal("Notifications are off.", (await notifyNote.TextContentAsync())?.Trim());

        // Space toggles the focused native button back on.
        await control.FocusAsync();
        await page.PressAsync(" ");
        await page.ExpectAttributeAsync(notifications, "data-checked", "");
        await page.ExpectAttributeAsync(notifications, "data-unchecked", null);
        await page.ExpectAttributeAsync(control, "aria-checked", "true");
        await BrowserAssertions.ExpectCheckedAsync(input, true, "hidden switch input");
        Assert.Equal("Notifications are on.", (await notifyNote.TextContentAsync())?.Trim());

        // Required/invalid marketing switch: error part and ARIA publish, then clear.
        var marketing = roots.Nth(1);
        var marketingControl = marketing.Locator("[data-slot=switch-control]");
        var marketingError = marketing.Locator("[data-slot=switch-error]");
        await page.ExpectAttributeAsync(marketing, "data-required", "");
        await page.ExpectAttributeAsync(marketing, "data-invalid", "");
        await page.ExpectAttributeAsync(marketingControl, "aria-required", "true");
        await page.ExpectAttributeAsync(marketingControl, "aria-invalid", "true");
        await page.ExpectAttributeAsync(marketingControl, "aria-describedby", "bc-switch-marketing-error");
        Assert.Equal(1, await marketingError.CountAsync());
        await page.ExpectAttributeAsync(marketingError, "id", "bc-switch-marketing-error");
        await page.ExpectAttributeAsync(marketingError, "role", "alert");
        await BrowserAssertions.ExpectTextAsync(
            marketingError,
            "Marketing consent is required to continue.",
            "marketing error");

        var toggleInvalid = demo.Locator(".bc-switch-demo-button");
        await page.ClickAsync(toggleInvalid);
        await page.ExpectAttributeAsync(marketing, "data-invalid", null);
        await page.ExpectAttributeAsync(marketingControl, "aria-invalid", null);
        Assert.Equal(0, await marketing.Locator("[data-slot=switch-error]").CountAsync());

        // Disabled switch publishes data-disabled, is disabled and ignores a forced click.
        var sms = roots.Nth(2);
        var smsControl = sms.Locator("[data-slot=switch-control]");
        var smsInput = sms.Locator("input[data-slot=switch-input]");
        await page.ExpectAttributeAsync(sms, "data-disabled", "");
        await page.ExpectAttributeAsync(sms, "data-unchecked", "");
        await page.ExpectAttributeAsync(smsControl, "aria-checked", "false");
        Assert.True(await smsControl.IsDisabledAsync());
        Assert.True(await smsInput.IsDisabledAsync());
        await BrowserAssertions.ExpectCheckedAsync(smsInput, false, "sms input");
        await page.ClickAsync(smsControl, new LocatorClickOptions { Force = true });
        await page.ExpectAttributeAsync(sms, "data-unchecked", "");
        await page.ExpectAttributeAsync(smsControl, "aria-checked", "false");
        await BrowserAssertions.ExpectCheckedAsync(smsInput, false, "sms input");

        page.AssertNoErrors();
    }
}
