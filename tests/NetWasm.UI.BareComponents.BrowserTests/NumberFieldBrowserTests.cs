using Microsoft.Playwright;
using Xunit;

namespace NetWasm.UI.BareComponents.BrowserTests;

/// <summary>
/// Forms / NumberField: spin buttons step and return focus to the input; ArrowUp/Down/Home/End
/// step or jump to the bounds; typing 250 with max 100 clamps on Enter; the increment button
/// disables at the maximum and decrement at the minimum.
/// </summary>
[Collection("Browser")]
public sealed class NumberFieldBrowserTests
{
    private readonly SiteFixture fixture;

    public NumberFieldBrowserTests(SiteFixture fixture)
    {
        this.fixture = fixture;
    }

    [Fact]
    public async Task Spin_buttons_keys_clamp_and_bounds_disable_buttons()
    {
        await using var page = await fixture.OpenAsync("/components/number-field");
        await BrowserAssertions.AssertComponentPageAsync(page, "Number Field", "number-field");

        var demo = page.Page.Locator(".bc-number-field-demo");
        var fields = demo.Locator("[data-slot=number-field]");
        Assert.Equal(2, await fields.CountAsync());
        var field = fields.Nth(0);
        var input = field.Locator("#bc-number-count");
        var decrement = field.Locator("[data-slot=number-field-decrement]");
        var increment = field.Locator("[data-slot=number-field-increment]");
        var hidden = field.Locator("[data-slot=number-field-hidden-input]");
        var description = field.Locator("[data-slot=number-field-description]");

        // Initial value 4, bounds 0..100, step 2; the hidden input carries name and value.
        await page.ExpectAttributeAsync(field, "role", "group");
        await page.ExpectAttributeAsync(input, "role", "spinbutton");
        await page.ExpectAttributeAsync(input, "aria-valuemin", "0");
        await page.ExpectAttributeAsync(input, "aria-valuemax", "100");
        await page.ExpectAttributeAsync(input, "aria-valuenow", "4");
        await page.ExpectAttributeAsync(input, "aria-valuetext", "4");
        await page.ExpectAttributeAsync(input, "aria-describedby", "bc-number-count-description");
        await BrowserAssertions.ExpectInputValueAsync(input, "4", "count input");
        await page.ExpectAttributeAsync(hidden, "name", "count");
        await BrowserAssertions.ExpectInputValueAsync(hidden, "4", "count hidden input");
        await BrowserAssertions.ExpectTextContainsAsync(description, "Current value: 4", "count description");
        Assert.False(await increment.IsDisabledAsync());
        Assert.False(await decrement.IsDisabledAsync());

        // Spin buttons step by 2 and return focus to the input.
        await page.ClickAsync(increment);
        await BrowserAssertions.ExpectInputValueAsync(input, "6", "count input");
        await page.ExpectAttributeAsync(input, "aria-valuenow", "6");
        await BrowserAssertions.ExpectInputValueAsync(hidden, "6", "count hidden input");
        await BrowserAssertions.ExpectTextContainsAsync(description, "Current value: 6", "count description");
        await page.ExpectFocusedAsync("#bc-number-count");

        await page.ClickAsync(decrement);
        await BrowserAssertions.ExpectInputValueAsync(input, "4", "count input");
        await page.ExpectAttributeAsync(input, "aria-valuenow", "4");
        await BrowserAssertions.ExpectInputValueAsync(hidden, "4", "count hidden input");
        await BrowserAssertions.ExpectTextContainsAsync(description, "Current value: 4", "count description");

        // ArrowUp/ArrowDown step by 2, Home/End jump to the bounds.
        await input.FocusAsync();
        await page.PressAsync("ArrowUp");
        await BrowserAssertions.ExpectInputValueAsync(input, "6", "count input");
        await page.ExpectAttributeAsync(input, "aria-valuenow", "6");
        await page.PressAsync("ArrowDown");
        await BrowserAssertions.ExpectInputValueAsync(input, "4", "count input");
        await page.ExpectAttributeAsync(input, "aria-valuenow", "4");

        await page.PressAsync("Home");
        await BrowserAssertions.ExpectInputValueAsync(input, "0", "count input");
        await page.ExpectAttributeAsync(input, "aria-valuenow", "0");
        await BrowserAssertions.ExpectInputValueAsync(hidden, "0", "count hidden input");
        await BrowserAssertions.ExpectTextContainsAsync(description, "Current value: 0", "count description");
        Assert.True(await decrement.IsDisabledAsync());
        Assert.False(await increment.IsDisabledAsync());

        await page.PressAsync("End");
        await BrowserAssertions.ExpectInputValueAsync(input, "100", "count input");
        await page.ExpectAttributeAsync(input, "aria-valuenow", "100");
        await BrowserAssertions.ExpectInputValueAsync(hidden, "100", "count hidden input");
        await BrowserAssertions.ExpectTextContainsAsync(description, "Current value: 100", "count description");
        Assert.False(await decrement.IsDisabledAsync());
        Assert.True(await increment.IsDisabledAsync());

        // The disabled increment button ignores a forced click.
        await page.ClickAsync(increment, new LocatorClickOptions { Force = true });
        await BrowserAssertions.ExpectInputValueAsync(input, "100", "count input");
        await BrowserAssertions.ExpectInputValueAsync(hidden, "100", "count hidden input");

        // Typing 250 above the maximum 100 clamps on Enter and snaps to the step grid.
        await input.FocusAsync();
        await input.FillAsync("250");
        await page.WaitForFramesAsync(1);
        await BrowserAssertions.ExpectInputValueAsync(input, "250", "raw count input");
        await page.PressAsync("Enter");
        await BrowserAssertions.ExpectInputValueAsync(input, "100", "count input");
        await page.ExpectAttributeAsync(input, "aria-valuenow", "100");
        await BrowserAssertions.ExpectInputValueAsync(hidden, "100", "count hidden input");
        await BrowserAssertions.ExpectTextContainsAsync(description, "Current value: 100", "count description");
        Assert.True(await increment.IsDisabledAsync());

        page.AssertNoErrors();
    }
}
