using Microsoft.Playwright;
using Xunit;

namespace NetWasm.UI.BareComponents.BrowserTests;

/// <summary>
/// Forms / ToggleButton: clicking toggles <c>aria-pressed</c> and <c>data-pressed</c> (both the
/// controlled button and the uncontrolled default-pressed one); a disabled button cannot be
/// pressed even with a forced click.
/// </summary>
[Collection("Browser")]
public sealed class ToggleButtonBrowserTests
{
    private readonly SiteFixture fixture;

    public ToggleButtonBrowserTests(SiteFixture fixture)
    {
        this.fixture = fixture;
    }

    [Fact]
    public async Task Click_toggles_pressed_and_disabled_cannot_press()
    {
        await using var page = await fixture.OpenAsync("/components/toggle-button");
        await BrowserAssertions.AssertComponentPageAsync(page, "Toggle Button", "toggle-button");

        var demo = page.Page.Locator(".bc-toggle-button-demo");
        var bold = demo.Locator(".bc-toggle-button-bold");
        var italic = demo.Locator(".bc-toggle-button-italic");
        var underline = demo.Locator(".bc-toggle-button-underline");
        var notes = demo.Locator(".bc-toggle-button-demo-note");
        Assert.Equal(3, await notes.CountAsync());

        // Controlled bold button starts not pressed; click presses it and the note follows.
        await page.ExpectAttributeAsync(bold, "aria-pressed", "false");
        await page.ExpectAttributeAsync(bold, "data-pressed", null);
        await BrowserAssertions.ExpectTextAsync(notes.Nth(0), "Bold is not pressed.", "bold note");
        await page.ClickAsync(bold);
        await page.ExpectAttributeAsync(bold, "aria-pressed", "true");
        await page.ExpectAttributeAsync(bold, "data-pressed", "");
        await BrowserAssertions.ExpectTextAsync(notes.Nth(0), "Bold is pressed.", "bold note");

        // Space/Enter activate the focused native button too.
        await bold.FocusAsync();
        await page.PressAsync(" ");
        await page.ExpectAttributeAsync(bold, "aria-pressed", "false");
        await page.ExpectAttributeAsync(bold, "data-pressed", null);
        await BrowserAssertions.ExpectTextAsync(notes.Nth(0), "Bold is not pressed.", "bold note");
        await page.PressAsync("Enter");
        await page.ExpectAttributeAsync(bold, "aria-pressed", "true");
        await page.ExpectAttributeAsync(bold, "data-pressed", "");
        await BrowserAssertions.ExpectTextAsync(notes.Nth(0), "Bold is pressed.", "bold note");

        // Uncontrolled italic button starts pressed (DefaultPressed) and toggles on click.
        await page.ExpectAttributeAsync(italic, "aria-pressed", "true");
        await page.ExpectAttributeAsync(italic, "data-pressed", "");
        await page.ClickAsync(italic);
        await page.ExpectAttributeAsync(italic, "aria-pressed", "false");
        await page.ExpectAttributeAsync(italic, "data-pressed", null);
        await page.ClickAsync(italic);
        await page.ExpectAttributeAsync(italic, "aria-pressed", "true");
        await page.ExpectAttributeAsync(italic, "data-pressed", "");

        // Disabled button publishes data-disabled, is disabled and ignores a forced click.
        await page.ExpectAttributeAsync(underline, "data-disabled", "");
        await page.ExpectAttributeAsync(underline, "aria-pressed", "false");
        await page.ExpectAttributeAsync(underline, "data-pressed", null);
        Assert.True(await underline.IsDisabledAsync());
        await page.ClickAsync(underline, new LocatorClickOptions { Force = true });
        await page.ExpectAttributeAsync(underline, "aria-pressed", "false");
        await page.ExpectAttributeAsync(underline, "data-pressed", null);

        page.AssertNoErrors();
    }
}
