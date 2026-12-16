using Xunit;

namespace NetWasm.UI.BareComponents.BrowserTests;

/// <summary>
/// Color / ColorSwatchPicker: clicking a preset selects it and updates the shared color/readout;
/// arrows move roving focus without selecting (grid row crossing and Home/End without wrapping);
/// Enter picks the focused swatch; the stack layout moves on up/down only and its nested swatch
/// inherits the item color.
/// </summary>
[Collection("Browser")]
public sealed class ColorSwatchPickerBrowserTests
{
    private readonly SiteFixture fixture;

    public ColorSwatchPickerBrowserTests(SiteFixture fixture)
    {
        this.fixture = fixture;
    }

    [Fact]
    public async Task Click_preset_arrows_roving_focus_enter_and_stack_layout()
    {
        await using var page = await fixture.OpenAsync("/components/color-swatch-picker");
        await BrowserAssertions.AssertComponentPageAsync(page, "Color Swatch Picker", "color-swatch-picker");

        var blocks = page.Page.Locator(".bc-color-swatch-picker-demo-block");
        Assert.Equal(2, await blocks.CountAsync());

        var block = blocks.Nth(0);
        var root = block.Locator("[data-slot=color-swatch-picker]");
        var note = block.Locator(".bc-color-swatch-picker-demo-note");
        var items = block.Locator("[data-slot=color-swatch-picker-item]");
        Assert.Equal(10, await items.CountAsync());
        await page.ExpectAttributeAsync(root, "role", "listbox");
        await page.ExpectAttributeAsync(root, "aria-label", "Presets");
        await page.ExpectAttributeAsync(root, "data-layout", "grid");
        await page.ExpectAttributeAsync(root, "data-color", "#336699");
        await BrowserAssertions.ExpectTextContainsAsync(note, "Selected: rgb(51, 102, 153)", "swatch-picker note");
        Assert.Equal(0, await block.Locator("[data-slot=color-swatch-picker-item][aria-selected=true]").CountAsync());
        await page.ExpectAttributeAsync(items.Nth(0), "tabindex", "0");
        await page.ExpectAttributeAsync(items.Nth(0), "data-color", "#EF4444");
        await page.ExpectAttributeAsync(items.Nth(5), "data-color", "#3B82F6");
        await page.ExpectAttributeAsync(items.Nth(9), "data-color", "#000000");
        Assert.Equal(0, await block.Locator("[data-slot=color-swatch-picker-item-indicator]").CountAsync());

        // Click a preset: selection, tab stop, color/readout and indicator follow.
        var item5 = items.Nth(5);
        await page.ClickAsync(item5);
        await page.ExpectAttributeAsync(item5, "aria-selected", "true");
        await page.ExpectAttributeAsync(item5, "data-selected", "");
        await page.ExpectAttributeAsync(item5, "tabindex", "0");
        await page.ExpectAttributeAsync(root, "data-color", "#3B82F6");
        await BrowserAssertions.ExpectTextContainsAsync(note, "Selected: rgb(59, 130, 246)", "swatch-picker note after click");
        Assert.Equal(1, await block.Locator("[data-slot=color-swatch-picker-item-indicator]").CountAsync());

        // Arrows move roving focus without selecting.
        var item0 = items.Nth(0);
        await item0.FocusAsync();
        await page.ExpectAttributeAsync(item0, "data-highlighted", "");
        await page.PressAsync("ArrowRight");
        var item1 = items.Nth(1);
        await BrowserAssertions.ExpectFocusedAsync(page, item1, "swatch item after ArrowRight");
        await page.ExpectAttributeAsync(item1, "tabindex", "0");
        await page.ExpectAttributeAsync(item1, "data-highlighted", "");
        await page.ExpectAttributeAsync(item5, "aria-selected", "true");
        await BrowserAssertions.ExpectTextContainsAsync(note, "Selected: rgb(59, 130, 246)", "selection unchanged by arrows");

        // Down crosses to the closest swatch in the next row; Home/End jump without wrapping.
        await page.PressAsync("ArrowDown");
        await BrowserAssertions.ExpectFocusedAsync(page, items.Nth(6), "swatch item after ArrowDown");
        await page.PressAsync("Home");
        await BrowserAssertions.ExpectFocusedAsync(page, items.Nth(0), "swatch item after Home");
        await page.PressAsync("End");
        await BrowserAssertions.ExpectFocusedAsync(page, items.Nth(9), "swatch item after End");
        await page.PressAsync("ArrowRight");
        await BrowserAssertions.ExpectFocusedAsync(page, items.Nth(9), "swatch item stays at the end (no wrap)");

        // Enter picks the focused swatch.
        await page.PressAsync("Enter");
        await page.ExpectAttributeAsync(items.Nth(9), "aria-selected", "true");
        await page.ExpectAttributeAsync(items.Nth(9), "data-selected", "");
        await page.ExpectAttributeAsync(item5, "aria-selected", "false");
        await page.ExpectAttributeAsync(root, "data-color", "#000000");
        await BrowserAssertions.ExpectTextContainsAsync(note, "Selected: rgb(0, 0, 0)", "swatch-picker note after Enter");

        // Stack layout: only up/down move, and the nested swatch inherits the item color.
        var stackBlock = blocks.Nth(1);
        var stackRoot = stackBlock.Locator("[data-slot=color-swatch-picker]");
        var stackItems = stackBlock.Locator("[data-slot=color-swatch-picker-item]");
        Assert.Equal(10, await stackItems.CountAsync());
        await page.ExpectAttributeAsync(stackRoot, "data-layout", "stack");
        await page.ExpectAttributeAsync(stackRoot, "aria-orientation", "vertical");
        await page.ExpectAttributeAsync(stackRoot, "data-color", "#FF0000");
        var nestedSwatches = stackBlock.Locator("[data-slot=color-swatch]");
        Assert.Equal(10, await nestedSwatches.CountAsync());
        for (var i = 0; i < 10; i++)
        {
            await page.ExpectAttributeAsync(nestedSwatches.Nth(i), "data-color", await stackItems.Nth(i).GetAttributeAsync("data-color") ?? "");
        }

        await stackItems.Nth(0).FocusAsync();
        await page.PressAsync("ArrowDown");
        await BrowserAssertions.ExpectFocusedAsync(page, stackItems.Nth(1), "stack item after ArrowDown");
        await page.PressAsync("ArrowRight");
        await BrowserAssertions.ExpectFocusedAsync(page, stackItems.Nth(1), "stack item ignores ArrowRight");
        await page.PressAsync("ArrowUp");
        await BrowserAssertions.ExpectFocusedAsync(page, stackItems.Nth(0), "stack item after ArrowUp");
        await page.PressAsync("Space");
        await page.ExpectAttributeAsync(stackItems.Nth(0), "aria-selected", "true");
        await page.ExpectAttributeAsync(stackRoot, "data-color", "#EF4444");

        page.AssertNoErrors();
    }
}
