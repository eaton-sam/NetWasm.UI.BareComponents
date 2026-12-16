using Xunit;

namespace NetWasm.UI.BareComponents.BrowserTests;

/// <summary>
/// Color / ColorPicker: the popover opens from the trigger, picking a preset and moving the area
/// update the trigger's text/swatch and every bound widget around the shared color, Escape closes
/// and restores focus, and the presets-only picker closes on select with focus restore.
/// </summary>
[Collection("Browser")]
public sealed class ColorPickerBrowserTests
{
    private readonly SiteFixture fixture;

    public ColorPickerBrowserTests(SiteFixture fixture)
    {
        this.fixture = fixture;
    }

    [Fact]
    public async Task Open_preset_area_escape_and_close_on_select()
    {
        await using var page = await fixture.OpenAsync("/components/color-picker");
        await BrowserAssertions.AssertComponentPageAsync(page, "Color Picker", "color-picker");

        var blocks = page.Page.Locator(".bc-color-picker-demo-block");
        Assert.Equal(2, await blocks.CountAsync());

        var block = blocks.Nth(0);
        var root = block.Locator("[data-slot=color-picker]");
        var trigger = block.Locator("[data-slot=color-picker-trigger]");
        var content = block.Locator("[data-slot=color-picker-content]");
        var valueSwatch = trigger.Locator("[data-slot=color-picker-value-swatch]");
        var valueText = trigger.Locator("[data-slot=color-picker-value-text]");
        var hidden = block.Locator("[data-slot=color-picker-hidden-input]");
        var note = block.Locator(".bc-color-picker-demo-note");

        await page.ExpectAttributeAsync(root, "role", "group");
        await page.ExpectAttributeAsync(root, "data-state", "closed");
        await page.ExpectAttributeAsync(root, "data-color", "#336699");
        Assert.Contains("--nwui-color-picker-value:rgb(51, 102, 153)", await root.GetAttributeAsync("style"));
        await page.ExpectAttributeAsync(trigger, "aria-haspopup", "dialog");
        await page.ExpectAttributeAsync(trigger, "aria-expanded", "false");
        await page.ExpectAttributeAsync(trigger, "data-state", "closed");
        await page.ExpectAttributeAsync(content, "role", "dialog");
        await page.ExpectAttributeAsync(content, "popover", "auto");
        await page.ExpectAttributeAsync(content, "data-state", "closed");
        await page.ExpectAttributeAsync(content, "aria-label", "Color picker");
        await BrowserAssertions.ExpectTextAsync(valueText, "#336699", "color-picker value text");
        await page.ExpectAttributeAsync(valueSwatch, "data-color", "#336699");
        await BrowserAssertions.ExpectInputValueAsync(hidden, "rgb(51, 102, 153)", "color-picker hidden input");
        await BrowserAssertions.ExpectTextContainsAsync(note, "Current: rgb(51, 102, 153)", "color-picker note");
        Assert.False(await content.EvaluateAsync<bool>("el => el.matches(':popover-open')"), "A closed color picker must not be open.");

        // Open the popover with the trigger.
        await page.ClickAsync(trigger);
        await page.ExpectAttributeAsync(root, "data-state", "open");
        await page.ExpectAttributeAsync(trigger, "aria-expanded", "true");
        await page.ExpectAttributeAsync(trigger, "data-state", "open");
        await page.ExpectAttributeAsync(content, "data-state", "open");
        Assert.True(await content.EvaluateAsync<bool>("el => el.matches(':popover-open')"), "The color picker panel should be open.");
        await OverlayBrowserHelpers.AssertPlacedAdjacentAsync(page, trigger, content, expectedSide: null, expectedAlign: "start");

        // Picking a preset keeps the panel open (no CloseOnSelect) and updates the trigger and bound widgets.
        var presets = content.Locator("[data-slot=color-swatch-picker-item]");
        Assert.Equal(10, await presets.CountAsync());
        await page.ClickAsync(presets.Nth(0));
        await page.ExpectAttributeAsync(content, "data-state", "open");
        await page.ExpectAttributeAsync(root, "data-color", "#EF4444");
        await BrowserAssertions.ExpectTextAsync(valueText, "#EF4444", "color-picker value text after preset");
        await page.ExpectAttributeAsync(valueSwatch, "data-color", "#EF4444");
        await BrowserAssertions.ExpectInputValueAsync(hidden, "rgb(239, 68, 68)", "color-picker hidden input after preset");
        await BrowserAssertions.ExpectTextContainsAsync(note, "Current: rgb(239, 68, 68)", "color-picker note after preset");
        await page.ExpectAttributeAsync(presets.Nth(0), "aria-selected", "true");
        await page.ExpectAttributeAsync(content.Locator("[data-slot=color-field-input]"), "data-format", "hex");
        await BrowserAssertions.ExpectInputValueAsync(content.Locator("[data-slot=color-field-input]"), "#EF4444", "bound color field after preset");
        await page.ExpectAttributeAsync(content.Locator("[data-slot=color-area]"), "data-color", "#EF4444");

        // Moving the area updates the picker color and the trigger's display parts.
        var background = content.Locator("[data-slot=color-area-background]");
        var areaRect = await InteractionBrowserHelpers.ScrollAndRectAsync(page, background);
        await page.DragAsync(
            areaRect.CenterX,
            areaRect.CenterY,
            areaRect.Left + (areaRect.Width * 0.75),
            areaRect.Top + (areaRect.Height * 0.25),
            steps: 8);
        await page.ExpectAttributeAsync(content, "data-state", "open");
        var movedColor = await root.GetAttributeAsync("data-color");
        Assert.NotNull(movedColor);
        Assert.NotEqual("#EF4444", movedColor);
        await BrowserAssertions.ExpectTextAsync(valueText, movedColor!, "color-picker value text after area drag");
        await page.ExpectAttributeAsync(valueSwatch, "data-color", movedColor!);
        var hiddenValue = await hidden.InputValueAsync();
        Assert.NotEqual("rgb(239, 68, 68)", hiddenValue);
        await BrowserAssertions.ExpectTextContainsAsync(note, "Current: " + hiddenValue, "color-picker note after area drag");
        await BrowserAssertions.ExpectInputValueAsync(content.Locator("[data-slot=color-field-input]"), movedColor!, "bound color field after area drag");

        // The drag leaves focus on the color-area thumb inside the popover. Escape must still
        // reach the browser's popover dismissal default action from that focused child (the
        // thumb's keydown handler must not cancel unhandled keys like Escape).
        await BrowserAssertions.ExpectFocusedAsync(
            page,
            content.Locator("[data-slot=color-area-thumb]"),
            "the color-area thumb after the drag");

        // Escape closes and returns focus to the trigger.
        await page.PressAsync("Escape");
        await page.ExpectAttributeAsync(content, "data-state", "closed");
        await page.ExpectAttributeAsync(trigger, "aria-expanded", "false");
        await page.ExpectAttributeAsync(root, "data-state", "closed");
        Assert.False(await content.EvaluateAsync<bool>("el => el.matches(':popover-open')"), "Escape should close the color picker.");
        await BrowserAssertions.ExpectFocusedAsync(page, trigger, "the color-picker trigger after Escape");

        // Presets only, CloseOnSelect: picking closes and returns focus to the trigger.
        var closeBlock = blocks.Nth(1);
        var closeRoot = closeBlock.Locator("[data-slot=color-picker]");
        var closeTrigger = closeBlock.Locator("[data-slot=color-picker-trigger]");
        var closeContent = closeBlock.Locator("[data-slot=color-picker-content]");
        var closeValueText = closeTrigger.Locator("[data-slot=color-picker-value-text]");
        await page.ExpectAttributeAsync(closeRoot, "data-color", "#3B82F6");
        await BrowserAssertions.ExpectTextAsync(closeValueText, "#3B82F6", "presets-only picker value text");
        await page.ClickAsync(closeTrigger);
        await page.ExpectAttributeAsync(closeContent, "data-state", "open");
        await page.ClickAsync(closeContent.Locator("[data-slot=color-swatch-picker-item]").Nth(0));
        await page.ExpectAttributeAsync(closeContent, "data-state", "closed");
        await page.ExpectAttributeAsync(closeTrigger, "aria-expanded", "false");
        await page.ExpectAttributeAsync(closeRoot, "data-state", "closed");
        Assert.False(await closeContent.EvaluateAsync<bool>("el => el.matches(':popover-open')"), "Picking a preset should close the presets-only picker.");
        await BrowserAssertions.ExpectFocusedAsync(page, closeTrigger, "the presets-only trigger after picking");
        await BrowserAssertions.ExpectTextAsync(closeValueText, "#EF4444", "presets-only picker value text after pick");
        await page.ExpectAttributeAsync(closeRoot, "data-color", "#EF4444");

        page.AssertNoErrors();
    }
}
