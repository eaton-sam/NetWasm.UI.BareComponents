using Xunit;

namespace NetWasm.UI.BareComponents.BrowserTests;

/// <summary>
/// Color / ColorWheel: pressing and dragging the ring sets the hue from the pointer angle,
/// arrow/Shift/Home/End keys step and wrap the hue, the angle/radius/x/y CSS variables and the
/// shared preview swatch update, and the disabled wheel ignores pointer input.
/// </summary>
[Collection("Browser")]
public sealed class ColorWheelBrowserTests
{
    private readonly SiteFixture fixture;

    public ColorWheelBrowserTests(SiteFixture fixture)
    {
        this.fixture = fixture;
    }

    [Fact]
    public async Task Ring_press_drag_arrows_variables_and_disabled()
    {
        await using var page = await fixture.OpenAsync("/components/color-wheel");
        await BrowserAssertions.AssertComponentPageAsync(page, "Color Wheel", "color-wheel");

        var blocks = page.Page.Locator(".bc-color-wheel-demo-block");
        Assert.Equal(2, await blocks.CountAsync());

        var block = blocks.Nth(0);
        var root = block.Locator("[data-slot=color-wheel]");
        var track = block.Locator("[data-slot=color-wheel-track]");
        var thumb = block.Locator("[data-slot=color-wheel-thumb]");
        var valueLabel = block.Locator("[data-slot=color-wheel-value-label]");
        var hidden = block.Locator("[data-slot=color-wheel-hidden-input]");
        var preview = block.Locator("[data-slot=color-swatch]").First;
        var current = block.Locator(".bc-color-wheel-demo-current");

        await page.ExpectAttributeAsync(root, "role", "group");
        await page.ExpectAttributeAsync(root, "data-hue", "210");
        await page.ExpectAttributeAsync(root, "data-color", "#336699");
        await page.ExpectAttributeAsync(thumb, "role", "slider");
        await page.ExpectAttributeAsync(thumb, "aria-valuemin", "0");
        await page.ExpectAttributeAsync(thumb, "aria-valuemax", "360");
        await page.ExpectAttributeAsync(thumb, "aria-valuenow", "210");
        await page.ExpectAttributeAsync(thumb, "aria-valuetext", "210\u00B0");
        await BrowserAssertions.ExpectTextAsync(valueLabel, "210\u00B0", "hue value label");
        await BrowserAssertions.ExpectInputValueAsync(hidden, "210", "wheel hidden input");
        await BrowserAssertions.ExpectTextContainsAsync(current, "Current: rgb(51, 102, 153)", "wheel current text");
        await page.ExpectAttributeAsync(preview, "data-color", "#336699");
        await InteractionBrowserHelpers.ExpectStyleVarNearAsync(thumb, "--nwui-color-wheel-angle", 210, 0.01, "wheel angle");
        await InteractionBrowserHelpers.ExpectStyleVarNearAsync(thumb, "--nwui-color-wheel-x", 13.27, 0.5, "wheel thumb x");
        await InteractionBrowserHelpers.ExpectStyleVarNearAsync(thumb, "--nwui-color-wheel-y", 28.79, 0.5, "wheel thumb y");

        // Press on the ring at east (hue 0).
        var rect = await InteractionBrowserHelpers.ScrollAndRectAsync(page, track);
        var eastX = rect.CenterX + (rect.Width * 0.35);
        var southY = rect.CenterY + (rect.Height * 0.35);
        await InteractionBrowserHelpers.ClickPointAsync(page, eastX, rect.CenterY);
        await page.ExpectAttributeAsync(root, "data-hue", "0");
        await page.ExpectAttributeAsync(thumb, "aria-valuenow", "0");
        var eastColor = await root.GetAttributeAsync("data-color");
        Assert.NotNull(eastColor);
        Assert.NotEqual("#336699", eastColor);
        await page.ExpectAttributeAsync(preview, "data-color", eastColor!);
        await BrowserAssertions.ExpectInputValueAsync(hidden, "0", "wheel hidden input after east press");

        // Drag from east to south (hue 90) with real mouse moves.
        var sawDragging = false;
        await page.DragAsync(
            eastX,
            rect.CenterY,
            rect.CenterX,
            southY,
            steps: 8,
            onStep: async () =>
            {
                if (await root.GetAttributeAsync("data-dragging") is not null
                    && await track.GetAttributeAsync("data-dragging") is not null
                    && await thumb.GetAttributeAsync("data-dragging") is not null)
                {
                    sawDragging = true;
                }
            });

        Assert.True(sawDragging, "Expected data-dragging on the wheel root, track and thumb during the drag.");
        await page.ExpectAttributeAsync(root, "data-dragging", null);
        await page.ExpectAttributeAsync(track, "data-dragging", null);
        await page.ExpectAttributeAsync(thumb, "data-dragging", null);
        await InteractionBrowserHelpers.ExpectNumberNearAsync(thumb, "aria-valuenow", 90, 2, "hue after ring drag");
        await InteractionBrowserHelpers.ExpectStyleVarNearAsync(thumb, "--nwui-color-wheel-angle", 90, 2, "wheel angle after drag");
        var draggedColor = await root.GetAttributeAsync("data-color");
        Assert.NotNull(draggedColor);
        Assert.NotEqual(eastColor, draggedColor);
        await page.ExpectAttributeAsync(preview, "data-color", draggedColor);
        Assert.DoesNotContain("rgb(51, 102, 153)", await current.TextContentAsync() ?? "");

        // Keyboard: one degree steps, Shift ten, Home/End and wraparound.
        await thumb.FocusAsync();
        var hueNow = await InteractionBrowserHelpers.ReadNumberAsync(thumb, "aria-valuenow");
        await page.PressAsync("ArrowRight");
        await InteractionBrowserHelpers.ExpectNumberNearAsync(thumb, "aria-valuenow", hueNow + 1, 2, "hue after ArrowRight");
        await page.PressAsync("ArrowLeft");
        await InteractionBrowserHelpers.ExpectNumberNearAsync(thumb, "aria-valuenow", hueNow, 2, "hue after ArrowLeft");
        await page.PressAsync("Shift+ArrowUp");
        await InteractionBrowserHelpers.ExpectNumberNearAsync(thumb, "aria-valuenow", hueNow + 10, 2, "hue after Shift+ArrowUp");
        await page.PressAsync("Home");
        await page.ExpectAttributeAsync(thumb, "aria-valuenow", "0");
        await page.ExpectAttributeAsync(root, "data-hue", "0");
        await BrowserAssertions.ExpectInputValueAsync(hidden, "0", "wheel hidden input after Home");
        await page.PressAsync("ArrowDown");
        await InteractionBrowserHelpers.ExpectNumberNearAsync(thumb, "aria-valuenow", 359, 2, "hue after wrap down");
        await page.PressAsync("End");
        await InteractionBrowserHelpers.ExpectNumberNearAsync(thumb, "aria-valuenow", 0, 2, "hue after End wrap");
        var finalColor = await root.GetAttributeAsync("data-color");
        await page.ExpectAttributeAsync(preview, "data-color", finalColor ?? "");

        // Disabled wheel ignores a ring press at south.
        var disabledBlock = blocks.Nth(1);
        var disabledRoot = disabledBlock.Locator("[data-slot=color-wheel]");
        var disabledTrack = disabledBlock.Locator("[data-slot=color-wheel-track]");
        var disabledThumb = disabledBlock.Locator("[data-slot=color-wheel-thumb]");
        var disabledHidden = disabledBlock.Locator("[data-slot=color-wheel-hidden-input]");
        await page.ExpectAttributeAsync(disabledRoot, "data-disabled", "");
        await page.ExpectAttributeAsync(disabledTrack, "data-disabled", "");
        await page.ExpectAttributeAsync(disabledThumb, "data-disabled", "");
        await page.ExpectAttributeAsync(disabledThumb, "aria-disabled", "true");
        await page.ExpectAttributeAsync(disabledThumb, "tabindex", null);
        await page.ExpectAttributeAsync(disabledHidden, "disabled", "");
        await page.ExpectAttributeAsync(disabledRoot, "data-hue", "0");
        await page.ExpectAttributeAsync(disabledRoot, "data-color", "#FF0000");
        var disabledRect = await InteractionBrowserHelpers.ScrollAndRectAsync(page, disabledTrack);
        await InteractionBrowserHelpers.ClickPointAsync(page, disabledRect.CenterX, disabledRect.CenterY + (disabledRect.Height * 0.35));
        await page.ExpectAttributeAsync(disabledRoot, "data-hue", "0");
        await page.ExpectAttributeAsync(disabledRoot, "data-color", "#FF0000");
        await page.ExpectAttributeAsync(disabledThumb, "data-dragging", null);

        page.AssertNoErrors();
    }
}
