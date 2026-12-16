using Xunit;

namespace NetWasm.UI.BareComponents.BrowserTests;

/// <summary>
/// Color / ColorChannelField: one spinbutton per channel sharing one color; ArrowUp/Down steps
/// and Home/End bounds, typed commits clamp out-of-range text to the channel range, the other
/// fields and preview swatch follow reactively, and the disabled field ignores input.
/// </summary>
[Collection("Browser")]
public sealed class ColorChannelFieldBrowserTests
{
    private readonly SiteFixture fixture;

    public ColorChannelFieldBrowserTests(SiteFixture fixture)
    {
        this.fixture = fixture;
    }

    [Fact]
    public async Task Arrows_commit_clamping_and_disabled()
    {
        await using var page = await fixture.OpenAsync("/components/color-channel-field");
        await BrowserAssertions.AssertComponentPageAsync(page, "Color Channel Field", "color-channel-field");

        var blocks = page.Page.Locator(".bc-color-channel-field-demo-block");
        Assert.Equal(2, await blocks.CountAsync());

        var block = blocks.Nth(0);
        var fields = block.Locator("[data-slot=color-channel-field]");
        Assert.Equal(7, await fields.CountAsync());
        var redRoot = fields.Nth(0);
        var greenRoot = fields.Nth(1);
        var blueRoot = fields.Nth(2);
        var hueRoot = fields.Nth(3);
        var satRoot = fields.Nth(4);
        var lightRoot = fields.Nth(5);
        var alphaRoot = fields.Nth(6);
        var redInput = redRoot.Locator("input[data-slot=color-channel-field-input]");
        var greenInput = greenRoot.Locator("input[data-slot=color-channel-field-input]");
        var blueInput = blueRoot.Locator("input[data-slot=color-channel-field-input]");
        var hueInput = hueRoot.Locator("input[data-slot=color-channel-field-input]");
        var satInput = satRoot.Locator("input[data-slot=color-channel-field-input]");
        var lightInput = lightRoot.Locator("input[data-slot=color-channel-field-input]");
        var alphaInput = alphaRoot.Locator("input[data-slot=color-channel-field-input]");
        var preview = block.Locator("[data-slot=color-swatch]").First;
        var current = block.Locator(".bc-color-channel-field-demo-current");

        await page.ExpectAttributeAsync(redRoot, "role", "group");
        await page.ExpectAttributeAsync(redRoot, "data-channel", "red");
        await page.ExpectAttributeAsync(redRoot, "data-channel-value", "51");
        await page.ExpectAttributeAsync(redInput, "role", "spinbutton");
        await page.ExpectAttributeAsync(redInput, "aria-valuemin", "0");
        await page.ExpectAttributeAsync(redInput, "aria-valuemax", "255");
        await page.ExpectAttributeAsync(redInput, "aria-valuenow", "51");
        await page.ExpectAttributeAsync(redRoot, "data-channel", "red");
        await BrowserAssertions.ExpectInputValueAsync(redInput, "51", "red channel field");
        await BrowserAssertions.ExpectInputValueAsync(greenInput, "102", "green channel field");
        await BrowserAssertions.ExpectInputValueAsync(blueInput, "153", "blue channel field");
        await BrowserAssertions.ExpectInputValueAsync(hueInput, "210\u00B0", "hue channel field");
        await page.ExpectAttributeAsync(hueInput, "aria-valuemax", "360");
        await BrowserAssertions.ExpectInputValueAsync(satInput, "50%", "saturation channel field");
        await BrowserAssertions.ExpectInputValueAsync(lightInput, "40%", "lightness channel field");
        await BrowserAssertions.ExpectInputValueAsync(alphaInput, "75%", "alpha channel field");
        await page.ExpectAttributeAsync(alphaInput, "aria-valuemax", "100");
        await page.ExpectAttributeAsync(preview, "data-color", "#336699BF");
        await BrowserAssertions.ExpectTextContainsAsync(current, "Current: rgba(51, 102, 153, 0.75)", "channel field current text");

        // ArrowUp/Down steps the focused channel and updates the shared swatch/readout.
        await redInput.FocusAsync();
        await page.PressAsync("ArrowUp");
        await page.ExpectAttributeAsync(redInput, "aria-valuenow", "52");
        await BrowserAssertions.ExpectInputValueAsync(redInput, "52", "red channel after ArrowUp");
        await page.ExpectAttributeAsync(redRoot, "data-channel-value", "52");
        await page.ExpectAttributeAsync(preview, "data-color", "#346699BF");
        await BrowserAssertions.ExpectTextContainsAsync(current, "Current: rgba(52, 102, 153, 0.75)", "current text after red step");
        await page.PressAsync("ArrowDown");
        await page.ExpectAttributeAsync(redInput, "aria-valuenow", "51");
        await BrowserAssertions.ExpectInputValueAsync(redInput, "51", "red channel after ArrowDown");
        await page.ExpectAttributeAsync(preview, "data-color", "#336699BF");

        // Typed commits clamp to the channel bounds (blue 999 -> 255, alpha 200% -> 100%).
        await InteractionBrowserHelpers.ReplaceTextAsync(page, blueInput, "999");
        await page.PressAsync("Enter");
        await BrowserAssertions.ExpectInputValueAsync(blueInput, "255", "blue channel after clamped commit");
        await page.ExpectAttributeAsync(blueRoot, "data-channel-value", "255");
        await page.ExpectAttributeAsync(blueInput, "aria-valuenow", "255");
        await page.ExpectAttributeAsync(preview, "data-color", "#3366FFBF");
        await BrowserAssertions.ExpectTextContainsAsync(current, "Current: rgba(51, 102, 255, 0.75)", "current text after blue clamp");
        await InteractionBrowserHelpers.ReplaceTextAsync(page, blueInput, "153");
        await page.PressAsync("Enter");
        await BrowserAssertions.ExpectInputValueAsync(blueInput, "153", "blue channel restored");

        await InteractionBrowserHelpers.ReplaceTextAsync(page, alphaInput, "200%");
        await page.PressAsync("Enter");
        await BrowserAssertions.ExpectInputValueAsync(alphaInput, "100%", "alpha channel after clamped commit");
        await page.ExpectAttributeAsync(alphaRoot, "data-channel-value", "100%");
        await page.ExpectAttributeAsync(alphaInput, "aria-valuenow", "100");
        await page.ExpectAttributeAsync(preview, "data-color", "#336699");
        await BrowserAssertions.ExpectTextContainsAsync(current, "Current: rgb(51, 102, 153)", "current text after alpha clamp");
        await InteractionBrowserHelpers.ReplaceTextAsync(page, alphaInput, "75%");
        await page.PressAsync("Enter");
        await BrowserAssertions.ExpectInputValueAsync(alphaInput, "75%", "alpha channel restored");

        // End/Home bounds and clamping while stepping with arrows.
        await greenInput.FocusAsync();
        await page.PressAsync("End");
        await page.ExpectAttributeAsync(greenInput, "aria-valuenow", "255");
        await BrowserAssertions.ExpectInputValueAsync(greenInput, "255", "green after End");
        await page.PressAsync("ArrowUp");
        await page.ExpectAttributeAsync(greenInput, "aria-valuenow", "255");
        await page.PressAsync("Home");
        await page.ExpectAttributeAsync(greenInput, "aria-valuenow", "0");
        await BrowserAssertions.ExpectInputValueAsync(greenInput, "0", "green after Home");
        await page.PressAsync("ArrowDown");
        await page.ExpectAttributeAsync(greenInput, "aria-valuenow", "0");
        await InteractionBrowserHelpers.ReplaceTextAsync(page, greenInput, "102");
        await page.PressAsync("Enter");
        await BrowserAssertions.ExpectInputValueAsync(greenInput, "102", "green restored");

        // Disabled field publishes state and ignores clicks.
        var disabledBlock = blocks.Nth(1);
        var disabledRoot = disabledBlock.Locator("[data-slot=color-channel-field]");
        var disabledInput = disabledRoot.Locator("input[data-slot=color-channel-field-input]");
        await page.ExpectAttributeAsync(disabledRoot, "data-disabled", "");
        await page.ExpectAttributeAsync(disabledInput, "disabled", "");
        await page.ExpectAttributeAsync(disabledInput, "data-disabled", "");
        await page.ExpectAttributeAsync(disabledInput, "aria-disabled", "true");
        await BrowserAssertions.ExpectInputValueAsync(disabledInput, "51", "disabled channel field");
        var disabledRect = await InteractionBrowserHelpers.ScrollAndRectAsync(page, disabledInput);
        await InteractionBrowserHelpers.ClickPointAsync(page, disabledRect.CenterX, disabledRect.CenterY);
        await BrowserAssertions.ExpectInputValueAsync(disabledInput, "51", "disabled channel field after click");
        await page.ExpectAttributeAsync(disabledRoot, "data-channel-value", "51");

        page.AssertNoErrors();
    }
}
