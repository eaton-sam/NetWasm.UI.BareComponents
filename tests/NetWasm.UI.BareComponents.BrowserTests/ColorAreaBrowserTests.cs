using Xunit;

namespace NetWasm.UI.BareComponents.BrowserTests;

/// <summary>
/// Color / ColorArea: pointer drags over the background with live <c>data-dragging</c> and
/// clamping at the edges, arrow/Home/End keys, reactive <c>data-x-value</c>/<c>data-y-value</c>
/// and <c>--nwui-color-area-x</c>/<c>-y</c>/<c>-hue</c> variables on the thumb, the preview
/// swatch/readout, and the disabled area ignoring input.
/// </summary>
[Collection("Browser")]
public sealed class ColorAreaBrowserTests
{
    private readonly SiteFixture fixture;

    public ColorAreaBrowserTests(SiteFixture fixture)
    {
        this.fixture = fixture;
    }

    [Fact]
    public async Task Pointer_drag_arrows_clamping_variables_and_disabled()
    {
        await using var page = await fixture.OpenAsync("/components/color-area");
        await BrowserAssertions.AssertComponentPageAsync(page, "Color Area", "color-area");

        var blocks = page.Page.Locator(".bc-color-area-demo-block");
        Assert.Equal(2, await blocks.CountAsync());

        // Controlled saturation/lightness area with a fixed hue.
        var block = blocks.Nth(0);
        var root = block.Locator("[data-slot=color-area]");
        var background = block.Locator("[data-slot=color-area-background]");
        var thumb = block.Locator("[data-slot=color-area-thumb]");
        var preview = block.Locator("[data-slot=color-swatch]").First;
        var current = block.Locator(".bc-color-area-demo-current");

        await page.ExpectAttributeAsync(root, "data-x-channel", "saturation");
        await page.ExpectAttributeAsync(root, "data-y-channel", "lightness");
        await page.ExpectAttributeAsync(root, "data-color", "#336699");
        await page.ExpectAttributeAsync(root, "data-dragging", null);
        await page.ExpectAttributeAsync(thumb, "role", "slider");
        await page.ExpectAttributeAsync(thumb, "aria-valuemin", "0");
        await page.ExpectAttributeAsync(thumb, "aria-valuemax", "100");
        await page.ExpectAttributeAsync(thumb, "aria-valuenow", "50");
        await page.ExpectAttributeAsync(thumb, "aria-valuetext", "Saturation 50%, Lightness 40%");
        await page.ExpectAttributeAsync(thumb, "data-x-value", "50");
        await page.ExpectAttributeAsync(thumb, "data-y-value", "40");
        await BrowserAssertions.ExpectTextContainsAsync(current, "Current: rgb(51, 102, 153)", "color-area current text");
        await page.ExpectAttributeAsync(preview, "data-color", "#336699");
        await InteractionBrowserHelpers.ExpectStyleVarNearAsync(thumb, "--nwui-color-area-x", 50, 0.01, "area thumb x");
        await InteractionBrowserHelpers.ExpectStyleVarNearAsync(thumb, "--nwui-color-area-y", 60, 0.01, "area thumb y");
        await InteractionBrowserHelpers.ExpectStyleVarNearAsync(thumb, "--nwui-color-area-hue", 210, 1, "area hue");

        // Center the background in the viewport and take a fresh rect for every drag: a drag
        // can change the page's layout (the readout text changes) and centered geometry keeps
        // the edge targets inside the viewport. Also assert that the pointerdown start point
        // lands on the background or its thumb.
        async Task<ElementRect> PrepareDragAsync()
        {
            await InteractionBrowserHelpers.CenterInViewportAsync(page, background);
            var bounds = await page.RectAsync(background);
            var startX = bounds.CenterX;
            var startY = bounds.CenterY;
            var landsOnBackground = await background.EvaluateAsync<bool>(
                "(el, point) => { const hit = document.elementFromPoint(point[0], point[1]); return !!hit && (hit === el || el.contains(hit)); }",
                new double[] { startX, startY });
            Assert.True(landsOnBackground, "Expected the drag start point to land on the color-area background or thumb.");
            return bounds;
        }

        // Drag from the center to 75% x / 25% from the top (saturation 75, lightness 75).
        var rect = await PrepareDragAsync();
        var sawDragging = false;
        await page.DragAsync(
            rect.CenterX,
            rect.CenterY,
            rect.Left + (rect.Width * 0.75),
            rect.Top + (rect.Height * 0.25),
            steps: 8,
            onStep: async () =>
            {
                if (await root.GetAttributeAsync("data-dragging") is not null
                    && await background.GetAttributeAsync("data-dragging") is not null
                    && await thumb.GetAttributeAsync("data-dragging") is not null)
                {
                    sawDragging = true;
                }
            });

        Assert.True(sawDragging, "Expected data-dragging on the area root, background and thumb during the drag.");
        await page.ExpectAttributeAsync(root, "data-dragging", null);
        await page.ExpectAttributeAsync(background, "data-dragging", null);
        await page.ExpectAttributeAsync(thumb, "data-dragging", null);
        await InteractionBrowserHelpers.ExpectNumberNearAsync(thumb, "data-x-value", 75, 2, "area saturation after drag");
        await InteractionBrowserHelpers.ExpectNumberNearAsync(thumb, "data-y-value", 75, 2, "area lightness after drag");
        await InteractionBrowserHelpers.ExpectStyleVarNearAsync(thumb, "--nwui-color-area-x", 75, 2, "area thumb x after drag");
        await InteractionBrowserHelpers.ExpectStyleVarNearAsync(thumb, "--nwui-color-area-y", 25, 2, "area thumb y after drag");
        var draggedColor = await root.GetAttributeAsync("data-color");
        Assert.NotNull(draggedColor);
        Assert.NotEqual("#336699", draggedColor);
        await page.ExpectAttributeAsync(preview, "data-color", draggedColor);
        await BrowserAssertions.ExpectTextContainsAsync(current, "Current: rgb(", "color-area current text after drag");
        Assert.DoesNotContain("rgb(51, 102, 153)", await current.TextContentAsync() ?? "");

        // Drag past the right edge at mid height: saturation clamps to 100 while lightness
        // reads 50, so saturation is unambiguously at its maximum (unlike white below).
        var rightRect = await PrepareDragAsync();
        await page.DragAsync(
            rightRect.CenterX,
            rightRect.CenterY,
            rightRect.Right + 100,
            rightRect.CenterY,
            steps: 5);
        await page.ExpectAttributeAsync(thumb, "data-x-value", "100");
        await InteractionBrowserHelpers.ExpectNumberNearAsync(thumb, "data-y-value", 50, 2, "area lightness after right-edge drag");
        var rightEdgeColor = await root.GetAttributeAsync("data-color");
        Assert.NotNull(rightEdgeColor);
        Assert.NotEqual("#FFFFFF", rightEdgeColor);
        Assert.NotEqual("#000000", rightEdgeColor);
        await page.ExpectAttributeAsync(preview, "data-color", rightEdgeColor);

        // Drag past the top-right corner: both axes clamp to their maxima. The result is
        // white (lightness 100); x is not asserted because HSL saturation is undefined at
        // white and reads 0 there.
        var topRightRect = await PrepareDragAsync();
        await page.DragAsync(
            topRightRect.CenterX,
            topRightRect.CenterY,
            topRightRect.Right + 100,
            topRightRect.Top - 100,
            steps: 5);
        await page.ExpectAttributeAsync(thumb, "data-y-value", "100");
        await page.ExpectAttributeAsync(root, "data-color", "#FFFFFF");
        await page.ExpectAttributeAsync(preview, "data-color", "#FFFFFF");

        // Drag past the bottom-left corner: clamps to black.
        var bottomLeftRect = await PrepareDragAsync();
        await page.DragAsync(
            bottomLeftRect.CenterX,
            bottomLeftRect.CenterY,
            bottomLeftRect.Left - 100,
            bottomLeftRect.Bottom + 100,
            steps: 5);
        await page.ExpectAttributeAsync(thumb, "data-x-value", "0");
        await page.ExpectAttributeAsync(thumb, "data-y-value", "0");
        await page.ExpectAttributeAsync(root, "data-color", "#000000");

        // Keyboard steps from a mid color, then Home/End bounds.
        var midRect = await PrepareDragAsync();
        await page.DragAsync(
            midRect.CenterX,
            midRect.CenterY,
            midRect.Left + (midRect.Width * 0.5),
            midRect.Top + (midRect.Height * 0.5),
            steps: 4);
        await thumb.FocusAsync();
        var xBefore = await InteractionBrowserHelpers.ReadNumberAsync(thumb, "data-x-value");
        await page.PressAsync("ArrowRight");
        await InteractionBrowserHelpers.ExpectNumberNearAsync(thumb, "data-x-value", xBefore + 1, 1.5, "area saturation after ArrowRight");
        var xAfterRight = await InteractionBrowserHelpers.ReadNumberAsync(thumb, "data-x-value");
        var yBefore = await InteractionBrowserHelpers.ReadNumberAsync(thumb, "data-y-value");
        await page.PressAsync("ArrowLeft");
        await InteractionBrowserHelpers.ExpectNumberNearAsync(thumb, "data-x-value", xAfterRight - 1, 1.5, "area saturation after ArrowLeft");
        await page.PressAsync("ArrowUp");
        await InteractionBrowserHelpers.ExpectNumberNearAsync(thumb, "data-y-value", yBefore + 1, 1.5, "area lightness after ArrowUp");
        await page.PressAsync("Home");
        await page.ExpectAttributeAsync(thumb, "data-x-value", "0");
        await page.ExpectAttributeAsync(thumb, "data-y-value", "0");
        await page.ExpectAttributeAsync(root, "data-color", "#000000");
        await page.PressAsync("End");
        await page.ExpectAttributeAsync(root, "data-color", "#FFFFFF");

        // Disabled area ignores pointer input and removes the thumb's tab stop.
        var disabledBlock = blocks.Nth(1);
        var disabledRoot = disabledBlock.Locator("[data-slot=color-area]");
        var disabledBackground = disabledBlock.Locator("[data-slot=color-area-background]");
        var disabledThumb = disabledBlock.Locator("[data-slot=color-area-thumb]");
        await page.ExpectAttributeAsync(disabledRoot, "data-disabled", "");
        await page.ExpectAttributeAsync(disabledBackground, "data-disabled", "");
        await page.ExpectAttributeAsync(disabledThumb, "data-disabled", "");
        await page.ExpectAttributeAsync(disabledThumb, "tabindex", null);
        await page.ExpectAttributeAsync(disabledBlock.Locator("[data-slot=color-area-hidden-input-x]"), "disabled", "");
        await page.ExpectAttributeAsync(disabledBlock.Locator("[data-slot=color-area-hidden-input-y]"), "disabled", "");
        await page.ExpectAttributeAsync(disabledRoot, "data-color", "#FF0000");
        var disabledRect = await InteractionBrowserHelpers.ScrollAndRectAsync(page, disabledBackground);
        await InteractionBrowserHelpers.ClickPointAsync(page, disabledRect.CenterX, disabledRect.CenterY);
        await page.ExpectAttributeAsync(disabledRoot, "data-color", "#FF0000");
        await page.ExpectAttributeAsync(disabledThumb, "data-dragging", null);

        page.AssertNoErrors();
    }
}
