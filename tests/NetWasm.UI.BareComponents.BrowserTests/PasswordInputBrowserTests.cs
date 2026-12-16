using Microsoft.Playwright;
using Xunit;

namespace NetWasm.UI.BareComponents.BrowserTests;

/// <summary>
/// Forms / PasswordInput: the visibility toggle switches the input between password and text,
/// updates <c>data-visible</c> and the toggle's <c>aria-pressed</c>/<c>aria-label</c>, and the
/// caps-lock hint appears on an uppercase key typed without Shift and clears on a consistent key
/// or blur.
/// </summary>
[Collection("Browser")]
public sealed class PasswordInputBrowserTests
{
    private readonly SiteFixture fixture;

    public PasswordInputBrowserTests(SiteFixture fixture)
    {
        this.fixture = fixture;
    }

    [Fact]
    public async Task Visibility_toggle_and_caps_lock_hint()
    {
        await using var page = await fixture.OpenAsync("/components/password-input");
        await BrowserAssertions.AssertComponentPageAsync(page, "Password Input", "password-input");

        var demo = page.Page.Locator(".bc-password-input-demo");
        var root = demo.Locator("[data-slot=password-input]");
        var input = demo.Locator("#bc-pw-password");
        var toggle = demo.Locator("[data-slot=password-input-toggle]");
        var status = demo.Locator(".bc-password-input-demo-status");

        // Initial state: hidden password input, toggle not pressed, caps-lock hint off.
        await page.ExpectAttributeAsync(root, "data-visible", null);
        await page.ExpectAttributeAsync(root, "data-caps-lock", null);
        await page.ExpectAttributeAsync(root, "data-required", "");
        await page.ExpectAttributeAsync(input, "type", "password");
        await page.ExpectAttributeAsync(input, "data-visible", null);
        await page.ExpectAttributeAsync(input, "data-caps-lock", null);
        await page.ExpectAttributeAsync(input, "aria-required", "true");
        await page.ExpectAttributeAsync(toggle, "aria-pressed", "false");
        await page.ExpectAttributeAsync(toggle, "aria-label", "Show password");
        await page.ExpectAttributeAsync(toggle, "aria-controls", "bc-pw-password");
        await page.ExpectAttributeAsync(toggle, "data-visible", null);
        await BrowserAssertions.ExpectTextAsync(
            status,
            "The password is currently hidden and is 0 characters long.",
            "status");

        await page.TypeAsync("#bc-pw-password", "secret");
        await BrowserAssertions.ExpectInputValueAsync(input, "secret", "password input");
        await BrowserAssertions.ExpectTextAsync(
            status,
            "The password is currently hidden and is 6 characters long.",
            "status");

        // Toggling shows the password as plain text and updates the published state.
        await page.ClickAsync(toggle);
        await page.ExpectAttributeAsync(root, "data-visible", "");
        await page.ExpectAttributeAsync(input, "data-visible", "");
        await page.ExpectAttributeAsync(input, "type", "text");
        await page.ExpectAttributeAsync(toggle, "aria-pressed", "true");
        await page.ExpectAttributeAsync(toggle, "aria-label", "Hide password");
        await page.ExpectAttributeAsync(toggle, "data-visible", "");
        await BrowserAssertions.ExpectTextContainsAsync(toggle, "Hide", "toggle content");
        await BrowserAssertions.ExpectTextAsync(
            status,
            "The password is currently shown and is 6 characters long.",
            "status");

        // Toggling again hides it and restores the initial state.
        await page.ClickAsync(toggle);
        await page.ExpectAttributeAsync(root, "data-visible", null);
        await page.ExpectAttributeAsync(input, "data-visible", null);
        await page.ExpectAttributeAsync(input, "type", "password");
        await page.ExpectAttributeAsync(toggle, "aria-pressed", "false");
        await page.ExpectAttributeAsync(toggle, "aria-label", "Show password");
        await BrowserAssertions.ExpectTextContainsAsync(toggle, "Show", "toggle content");
        await BrowserAssertions.ExpectTextAsync(
            status,
            "The password is currently hidden and is 6 characters long.",
            "status");

        // Caps-lock hint: uppercase without Shift sets it; a consistent lowercase key clears it.
        await input.FocusAsync();
        await input.EvaluateAsync(
            "el => el.dispatchEvent(new KeyboardEvent('keydown', { key: 'A', shiftKey: false, bubbles: true, cancelable: true }))");
        await page.WaitForFramesAsync(1);
        await page.ExpectAttributeAsync(root, "data-caps-lock", "");
        await page.ExpectAttributeAsync(input, "data-caps-lock", "");

        await input.EvaluateAsync(
            "el => el.dispatchEvent(new KeyboardEvent('keydown', { key: 'a', shiftKey: false, bubbles: true, cancelable: true }))");
        await page.WaitForFramesAsync(1);
        await page.ExpectAttributeAsync(root, "data-caps-lock", null);
        await page.ExpectAttributeAsync(input, "data-caps-lock", null);

        // Set it again, then blur the input: the hint clears on blur.
        await input.EvaluateAsync(
            "el => el.dispatchEvent(new KeyboardEvent('keydown', { key: 'A', shiftKey: false, bubbles: true, cancelable: true }))");
        await page.WaitForFramesAsync(1);
        await page.ExpectAttributeAsync(root, "data-caps-lock", "");
        await input.EvaluateAsync("el => el.blur()");
        await page.WaitForFramesAsync(1);
        await page.ExpectAttributeAsync(root, "data-caps-lock", null);
        await page.ExpectAttributeAsync(input, "data-caps-lock", null);

        page.AssertNoErrors();
    }
}
