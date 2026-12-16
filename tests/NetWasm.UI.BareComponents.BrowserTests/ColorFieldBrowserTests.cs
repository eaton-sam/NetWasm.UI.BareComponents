using Xunit;

namespace NetWasm.UI.BareComponents.BrowserTests;

/// <summary>
/// Color / ColorField: invalid text stays raw with <c>data-invalid</c> and does not change the
/// value; a valid typed value commits and normalizes to the field's display format; Escape
/// reverts; the rgb display format rewrites commits; and the caller invalid state renders the
/// error part.
/// </summary>
[Collection("Browser")]
public sealed class ColorFieldBrowserTests
{
    private readonly SiteFixture fixture;

    public ColorFieldBrowserTests(SiteFixture fixture)
    {
        this.fixture = fixture;
    }

    [Fact]
    public async Task Invalid_text_commit_normalization_escape_and_caller_invalid()
    {
        await using var page = await fixture.OpenAsync("/components/color-field");
        await BrowserAssertions.AssertComponentPageAsync(page, "Color Field", "color-field");

        var blocks = page.Page.Locator(".bc-color-field-demo-block");
        Assert.Equal(3, await blocks.CountAsync());

        var block = blocks.Nth(0);
        var root = block.Locator("[data-slot=color-field]");
        var input = root.Locator("input[data-slot=color-field-input]");
        var hidden = root.Locator("[data-slot=color-field-hidden-input]");
        var swatch = root.Locator("[data-slot=color-swatch]");
        var note = block.Locator("[data-slot=color-field-description]");

        await page.ExpectAttributeAsync(root, "role", "group");
        await page.ExpectAttributeAsync(root, "data-format", "hex");
        await page.ExpectAttributeAsync(root, "data-invalid", null);
        await BrowserAssertions.ExpectInputValueAsync(input, "#FF0000", "hex color field");
        await BrowserAssertions.ExpectInputValueAsync(hidden, "rgb(255, 0, 0)", "color-field hidden input");
        await page.ExpectAttributeAsync(swatch, "data-color", "#FF0000");
        await BrowserAssertions.ExpectTextContainsAsync(note, "Last commit: none yet", "color-field note");

        // Invalid text: raw text and value stay, data-invalid appears on root and input.
        await InteractionBrowserHelpers.ReplaceTextAsync(page, input, "not-a-color");
        await BrowserAssertions.ExpectInputValueAsync(input, "not-a-color", "color field while typing invalid text");
        await page.PressAsync("Tab");
        await BrowserAssertions.ExpectInputValueAsync(input, "not-a-color", "color field raw text after blur");
        await page.ExpectAttributeAsync(root, "data-invalid", "");
        await page.ExpectAttributeAsync(input, "data-invalid", "");
        await page.ExpectAttributeAsync(input, "aria-invalid", "true");
        await BrowserAssertions.ExpectInputValueAsync(hidden, "rgb(255, 0, 0)", "hidden input after invalid commit");
        await page.ExpectAttributeAsync(swatch, "data-color", "#FF0000");
        await BrowserAssertions.ExpectTextContainsAsync(note, "Last commit: none yet", "note after invalid commit");

        // A valid rgb() value commits on Enter and normalizes to hex.
        await InteractionBrowserHelpers.ReplaceTextAsync(page, input, "rgb(0, 128, 255)");
        await page.ExpectAttributeAsync(root, "data-invalid", null);
        await page.PressAsync("Enter");
        await BrowserAssertions.ExpectInputValueAsync(input, "#0080FF", "color field normalized to hex");
        await BrowserAssertions.ExpectInputValueAsync(hidden, "rgb(0, 128, 255)", "hidden input after rgb commit");
        await page.ExpectAttributeAsync(swatch, "data-color", "#0080FF");
        await page.ExpectAttributeAsync(root, "data-invalid", null);
        await BrowserAssertions.ExpectTextContainsAsync(note, "Last commit: rgb(0, 128, 255)", "note after rgb commit");

        // Escape reverts the raw text and leaves the value and invalid state free.
        await InteractionBrowserHelpers.ReplaceTextAsync(page, input, "not-a-color");
        await page.PressAsync("Escape");
        await BrowserAssertions.ExpectInputValueAsync(input, "#0080FF", "color field after Escape revert");
        await page.ExpectAttributeAsync(root, "data-invalid", null);
        await BrowserAssertions.ExpectTextContainsAsync(note, "Last commit: rgb(0, 128, 255)", "note after Escape");

        // Rgb display format normalizes commits to rgb(...).
        var accentBlock = blocks.Nth(1);
        var accentRoot = accentBlock.Locator("[data-slot=color-field]");
        var accentInput = accentRoot.Locator("input[data-slot=color-field-input]");
        await page.ExpectAttributeAsync(accentRoot, "data-format", "rgb");
        await BrowserAssertions.ExpectInputValueAsync(accentInput, "rgb(51, 102, 153)", "rgb color field");
        Assert.Equal(0, await accentRoot.Locator("[data-slot=color-field-hidden-input]").CountAsync());
        await InteractionBrowserHelpers.ReplaceTextAsync(page, accentInput, "#00FF00");
        await page.PressAsync("Enter");
        await BrowserAssertions.ExpectInputValueAsync(accentInput, "rgb(0, 255, 0)", "rgb color field after commit");

        // Caller invalid prop shows the error part and ARIA state.
        var invalidBlock = blocks.Nth(2);
        var invalidRoot = invalidBlock.Locator("[data-slot=color-field]");
        var invalidInput = invalidRoot.Locator("input[data-slot=color-field-input]");
        var toggle = invalidBlock.Locator(".bc-color-field-demo-button");
        await page.ExpectAttributeAsync(invalidRoot, "data-invalid", null);
        Assert.Equal(0, await invalidBlock.Locator("[data-slot=color-field-error]").CountAsync());
        await page.ClickAsync(toggle);
        await page.ExpectAttributeAsync(invalidRoot, "data-invalid", "");
        await page.ExpectAttributeAsync(invalidInput, "aria-invalid", "true");
        var error = invalidBlock.Locator("[data-slot=color-field-error]");
        Assert.Equal(1, await error.CountAsync());
        await BrowserAssertions.ExpectTextAsync(error, "That shade is no longer available.", "color-field error");
        await page.ClickAsync(toggle);
        await page.ExpectAttributeAsync(invalidRoot, "data-invalid", null);
        Assert.Equal(0, await invalidBlock.Locator("[data-slot=color-field-error]").CountAsync());

        page.AssertNoErrors();
    }
}
