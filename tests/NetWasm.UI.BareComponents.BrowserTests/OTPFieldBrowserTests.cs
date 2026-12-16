using Microsoft.Playwright;
using Xunit;

namespace NetWasm.UI.BareComponents.BrowserTests;

/// <summary>
/// Forms / OTPField: typing advances slot by slot, Backspace on an empty slot retreats and
/// clears the previous one, a multi-character input event (paste/autofill) distributes across the
/// slots and fires completion, and the demo's Clear code button empties the controlled value.
/// </summary>
[Collection("Browser")]
public sealed class OTPFieldBrowserTests
{
    private readonly SiteFixture fixture;

    public OTPFieldBrowserTests(SiteFixture fixture)
    {
        this.fixture = fixture;
    }

    [Fact]
    public async Task Typing_paste_completion_backspace_and_clear()
    {
        await using var page = await fixture.OpenAsync("/components/otp-field");
        await BrowserAssertions.AssertComponentPageAsync(page, "OTP Field", "otp-field");

        var demo = page.Page.Locator(".bc-otp-field-demo");
        var root = demo.Locator("[data-slot=otp-field]");
        var slots = root.Locator("[data-slot=otp-field-input]");
        Assert.Equal(6, await slots.CountAsync());
        var hidden = root.Locator("[data-slot=otp-field-hidden-input]");
        var status = demo.Locator(".bc-otp-field-demo-status");
        var clear = demo.Locator("button").Filter(new LocatorFilterOptions { HasText = "Clear code" });

        // Initial state: six empty slots, first slot is the roving tab stop.
        await page.ExpectAttributeAsync(root, "role", "group");
        await page.ExpectAttributeAsync(root, "data-required", null);
        await page.ExpectAttributeAsync(hidden, "name", "code");
        await BrowserAssertions.ExpectInputValueAsync(hidden, "", "otp hidden input");
        await BrowserAssertions.ExpectTextContainsAsync(status, "Filled: 0 of 6", "status");
        await BrowserAssertions.ExpectTextContainsAsync(status, "Waiting for the code.", "status");
        for (var i = 0; i < 6; i++)
        {
            await BrowserAssertions.ExpectInputValueAsync(slots.Nth(i), "", "slot " + (i + 1));
            await page.ExpectAttributeAsync(slots.Nth(i), "data-index", i.ToString());
            await page.ExpectAttributeAsync(slots.Nth(i), "tabindex", i == 0 ? "0" : "-1");
        }

        await page.ExpectAttributeAsync(slots.Nth(0), "id", "bc-otp-code");
        await page.ExpectAttributeAsync(slots.Nth(1), "id", "bc-otp-code-2");
        await page.ExpectAttributeAsync(slots.Nth(0), "aria-label", "Digit 1 of 6");
        await page.ExpectAttributeAsync(slots.Nth(0), "inputmode", "numeric");
        await page.ExpectAttributeAsync(slots.Nth(0), "aria-describedby", "bc-otp-code-description");

        // Typing 4 fills slot 1 and advances focus to slot 2; then 8 fills slot 2.
        await slots.Nth(0).FocusAsync();
        await page.Page.Keyboard.TypeAsync("4");
        await page.WaitForFramesAsync(1);
        await BrowserAssertions.ExpectInputValueAsync(slots.Nth(0), "4", "slot 1");
        await BrowserAssertions.ExpectInputValueAsync(hidden, "4", "otp hidden input");
        await BrowserAssertions.ExpectTextContainsAsync(status, "Filled: 1 of 6", "status");
        await page.ExpectFocusedAsync("#bc-otp-code-2");
        await page.ExpectAttributeAsync(slots.Nth(1), "tabindex", "0");
        await page.ExpectAttributeAsync(slots.Nth(0), "tabindex", "-1");

        await page.Page.Keyboard.TypeAsync("8");
        await page.WaitForFramesAsync(1);
        await BrowserAssertions.ExpectInputValueAsync(slots.Nth(1), "8", "slot 2");
        await BrowserAssertions.ExpectInputValueAsync(hidden, "48", "otp hidden input");
        await BrowserAssertions.ExpectTextContainsAsync(status, "Filled: 2 of 6", "status");
        await page.ExpectFocusedAsync("#bc-otp-code-3");
        await page.ExpectAttributeAsync(slots.Nth(2), "tabindex", "0");

        // Backspace on the empty third slot retreats to slot 2 and clears it.
        await page.PressAsync("Backspace");
        await BrowserAssertions.ExpectInputValueAsync(slots.Nth(1), "", "slot 2");
        await BrowserAssertions.ExpectInputValueAsync(slots.Nth(0), "4", "slot 1");
        await BrowserAssertions.ExpectInputValueAsync(hidden, "4", "otp hidden input");
        await BrowserAssertions.ExpectTextContainsAsync(status, "Filled: 1 of 6", "status");
        await page.ExpectFocusedAsync("#bc-otp-code-2");
        await page.ExpectAttributeAsync(slots.Nth(1), "tabindex", "0");

        // A multi-character input event (paste/autofill) distributes across the six slots.
        await slots.Nth(0).FillAsync("482913");
        await page.WaitForFramesAsync(1);
        var expected = new[] { "4", "8", "2", "9", "1", "3" };
        for (var i = 0; i < expected.Length; i++)
        {
            await BrowserAssertions.ExpectInputValueAsync(slots.Nth(i), expected[i], "slot " + (i + 1));
        }

        await BrowserAssertions.ExpectInputValueAsync(hidden, "482913", "otp hidden input");
        await BrowserAssertions.ExpectTextContainsAsync(status, "Filled: 6 of 6", "status");
        await BrowserAssertions.ExpectTextContainsAsync(status, "Complete: 482913", "status");
        await page.ExpectAttributeAsync(slots.Nth(5), "tabindex", "0");
        await page.ExpectAttributeAsync(slots.Nth(0), "tabindex", "-1");

        // Clear code empties the controlled value and resets the status.
        await page.ClickAsync(clear);
        for (var i = 0; i < 6; i++)
        {
            await BrowserAssertions.ExpectInputValueAsync(slots.Nth(i), "", "slot " + (i + 1));
        }

        await BrowserAssertions.ExpectInputValueAsync(hidden, "", "otp hidden input");
        await BrowserAssertions.ExpectTextContainsAsync(status, "Filled: 0 of 6", "status");
        await BrowserAssertions.ExpectTextContainsAsync(status, "Waiting for the code.", "status");
        await page.ExpectAttributeAsync(slots.Nth(0), "tabindex", "0");

        page.AssertNoErrors();
    }
}
