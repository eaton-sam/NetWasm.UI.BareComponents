using Microsoft.Playwright;
using Xunit;

namespace NetWasm.UI.BareComponents.BrowserTests;

/// <summary>
/// Pointer / Slider: dragging the thumb and the track (with live <c>data-dragging</c> and
/// position CSS variables), keyboard steps and clamping, the two-thumb range clamping to its
/// neighbour and minimum gap, tracked vertical dragging, and the disabled slider ignoring input.
/// </summary>
[Collection("Browser")]
public sealed class SliderBrowserTests
{
    private readonly SiteFixture fixture;

    public SliderBrowserTests(SiteFixture fixture)
    {
        this.fixture = fixture;
    }

    [Fact]
    public async Task Drag_keyboard_range_clamp_vertical_and_disabled()
    {
        await using var page = await fixture.OpenAsync("/components/slider");
        await BrowserAssertions.AssertComponentPageAsync(page, "Slider", "slider");

        var blocks = page.Page.Locator(".bc-slider-demo-block");
        Assert.Equal(3, await blocks.CountAsync());

        // Controlled single-thumb slider.
        var block = blocks.Nth(0);
        var root = block.Locator("[data-slot=slider]");
        var track = block.Locator("[data-slot=slider-track]");
        var range = block.Locator("[data-slot=slider-range]");
        var thumb = block.Locator("[data-slot=slider-thumb]");
        var valueLabel = block.Locator("[data-slot=slider-value-label]");
        var hidden = block.Locator("[data-slot=slider-hidden-input]");
        var note = block.Locator(".bc-slider-demo-note");

        await page.ExpectAttributeAsync(root, "data-orientation", "horizontal");
        await page.ExpectAttributeAsync(thumb, "role", "slider");
        await page.ExpectAttributeAsync(thumb, "aria-valuemin", "0");
        await page.ExpectAttributeAsync(thumb, "aria-valuemax", "100");
        await page.ExpectAttributeAsync(thumb, "aria-valuenow", "30");
        await BrowserAssertions.ExpectTextAsync(valueLabel, "30", "slider value label");
        await BrowserAssertions.ExpectTextContainsAsync(note, "Try the readout below: 30", "slider note");
        await BrowserAssertions.ExpectInputValueAsync(hidden, "30", "slider hidden input");
        await InteractionBrowserHelpers.ExpectStyleVarNearAsync(thumb, "--nwui-slider-thumb-position", 30, 0.01, "thumb position");
        await InteractionBrowserHelpers.ExpectStyleVarNearAsync(range, "--nwui-slider-range-start", 0, 0.01, "range start");
        await InteractionBrowserHelpers.ExpectStyleVarNearAsync(range, "--nwui-slider-range-end", 30, 0.01, "range end");

        // Drag the thumb from 30% to 80% of the track with real mouse moves.
        var trackRect = await InteractionBrowserHelpers.ScrollAndRectAsync(page, track);
        var sawDragging = false;
        await page.DragAsync(
            trackRect.Left + (trackRect.Width * 0.30),
            trackRect.CenterY,
            trackRect.Left + (trackRect.Width * 0.80),
            trackRect.CenterY,
            steps: 8,
            onStep: async () =>
            {
                if (await root.GetAttributeAsync("data-dragging") is not null
                    && await thumb.GetAttributeAsync("data-dragging") is not null)
                {
                    sawDragging = true;
                }
            });

        Assert.True(sawDragging, "Expected data-dragging on the slider root and thumb during the pointer drag.");
        await page.ExpectAttributeAsync(root, "data-dragging", null);
        await page.ExpectAttributeAsync(thumb, "data-dragging", null);
        await InteractionBrowserHelpers.ExpectNumberNearAsync(thumb, "aria-valuenow", 80, 2, "slider after thumb drag");
        var draggedRaw = await thumb.GetAttributeAsync("aria-valuenow");
        Assert.NotNull(draggedRaw);
        await BrowserAssertions.ExpectTextAsync(valueLabel, draggedRaw!, "slider value label after drag");
        await BrowserAssertions.ExpectTextContainsAsync(note, "Try the readout below: " + draggedRaw, "slider note after drag");
        await BrowserAssertions.ExpectInputValueAsync(hidden, draggedRaw!, "slider hidden input after drag");
        await InteractionBrowserHelpers.ExpectStyleVarNearAsync(thumb, "--nwui-slider-thumb-position", 80, 2, "thumb position after drag");
        await InteractionBrowserHelpers.ExpectStyleVarNearAsync(range, "--nwui-slider-range-end", 80, 2, "range end after drag");

        // Drag starting on the track (not the thumb) moves the closest thumb.
        await page.DragAsync(
            trackRect.Left + (trackRect.Width * 0.25),
            trackRect.CenterY,
            trackRect.Left + (trackRect.Width * 0.60),
            trackRect.CenterY,
            steps: 6);
        await InteractionBrowserHelpers.ExpectNumberNearAsync(thumb, "aria-valuenow", 60, 2, "slider after track drag");

        // Keyboard: Home/Arrow/Page/Shift+Arrow/End and clamping at the maximum.
        await thumb.FocusAsync();
        await page.PressAsync("Home");
        await page.ExpectAttributeAsync(thumb, "aria-valuenow", "0");
        await page.PressAsync("ArrowRight");
        await page.ExpectAttributeAsync(thumb, "aria-valuenow", "1");
        await page.PressAsync("PageUp");
        await page.ExpectAttributeAsync(thumb, "aria-valuenow", "11");
        await page.PressAsync("Shift+ArrowRight");
        await page.ExpectAttributeAsync(thumb, "aria-valuenow", "21");
        await page.PressAsync("End");
        await page.ExpectAttributeAsync(thumb, "aria-valuenow", "100");
        await page.PressAsync("ArrowRight");
        await page.ExpectAttributeAsync(thumb, "aria-valuenow", "100");
        await BrowserAssertions.ExpectTextAsync(valueLabel, "100", "slider value label at max");
        await BrowserAssertions.ExpectInputValueAsync(hidden, "100", "slider hidden input at max");
        await BrowserAssertions.ExpectTextContainsAsync(note, "Try the readout below: 100", "slider note at max");
        await InteractionBrowserHelpers.ExpectStyleVarNearAsync(thumb, "--nwui-slider-thumb-position", 100, 0.01, "thumb position at max");

        // Range slider: keyboard clamps to the neighbour's gap and the bounds.
        var rangeBlock = blocks.Nth(1);
        var rangeRoot = rangeBlock.Locator("[data-slot=slider]");
        var rangeTrack = rangeBlock.Locator("[data-slot=slider-track]");
        var rangeThumbs = rangeBlock.Locator("[data-slot=slider-thumb]");
        var rangeNote = rangeBlock.Locator(".bc-slider-demo-note");
        Assert.Equal(2, await rangeThumbs.CountAsync());
        var minThumb = rangeThumbs.Nth(0);
        var maxThumb = rangeThumbs.Nth(1);
        await page.ExpectAttributeAsync(minThumb, "aria-valuenow", "20");
        await page.ExpectAttributeAsync(maxThumb, "aria-valuenow", "80");
        await BrowserAssertions.ExpectTextContainsAsync(rangeNote, "Current range: 20 to 80", "range note");

        await minThumb.FocusAsync();
        await page.PressAsync("End");
        await page.ExpectAttributeAsync(minThumb, "aria-valuenow", "75");
        await page.ExpectAttributeAsync(maxThumb, "aria-valuenow", "80");
        await page.PressAsync("Home");
        await page.ExpectAttributeAsync(minThumb, "aria-valuenow", "0");

        await maxThumb.FocusAsync();
        await page.PressAsync("Home");
        await page.ExpectAttributeAsync(maxThumb, "aria-valuenow", "5");
        await page.ExpectAttributeAsync(minThumb, "aria-valuenow", "0");
        await page.PressAsync("End");
        await page.ExpectAttributeAsync(maxThumb, "aria-valuenow", "100");
        await BrowserAssertions.ExpectTextContainsAsync(rangeNote, "Current range: 0 to 100", "range note after End");

        // Dragging the track moves the closest thumb, then dragging a thumb clamps to the gap.
        var rangeTrackRect = await InteractionBrowserHelpers.ScrollAndRectAsync(page, rangeTrack);
        await page.DragAsync(
            rangeTrackRect.Left + (rangeTrackRect.Width * 0.90),
            rangeTrackRect.CenterY,
            rangeTrackRect.Left + (rangeTrackRect.Width * 0.50),
            rangeTrackRect.CenterY,
            steps: 6);
        await InteractionBrowserHelpers.ExpectNumberNearAsync(maxThumb, "aria-valuenow", 50, 2, "max thumb after track drag");
        await page.ExpectAttributeAsync(minThumb, "aria-valuenow", "0");
        await BrowserAssertions.ExpectTextContainsAsync(rangeNote, "Current range: 0 to 50", "range note after track drag");

        var minRect = await page.RectAsync(minThumb);
        await page.DragAsync(
            minRect.CenterX,
            minRect.CenterY,
            rangeTrackRect.Left + (rangeTrackRect.Width * 0.95),
            rangeTrackRect.CenterY,
            steps: 8);
        await InteractionBrowserHelpers.ExpectNumberNearAsync(minThumb, "aria-valuenow", 45, 1, "min thumb clamped by min steps");
        await page.ExpectAttributeAsync(maxThumb, "aria-valuenow", "50");
        await BrowserAssertions.ExpectTextContainsAsync(rangeNote, "Current range: 45 to 50", "range note after clamp");
        await page.ExpectAttributeAsync(rangeRoot, "data-dragging", null);

        // Vertical and disabled sliders.
        var row = blocks.Nth(2).Locator(".bc-slider-demo-row");
        var sliders = row.Locator("[data-slot=slider]");
        var verticalRoot = sliders.Nth(0);
        var verticalTrack = verticalRoot.Locator("[data-slot=slider-track]");
        var verticalThumb = verticalRoot.Locator("[data-slot=slider-thumb]");
        await page.ExpectAttributeAsync(verticalRoot, "data-orientation", "vertical");
        await page.ExpectAttributeAsync(verticalThumb, "aria-orientation", "vertical");
        await page.ExpectAttributeAsync(verticalThumb, "aria-valuenow", "45");

        var verticalRect = await InteractionBrowserHelpers.ScrollAndRectAsync(page, verticalTrack);
        await page.DragAsync(
            verticalRect.CenterX,
            verticalRect.Bottom - (verticalRect.Height * 0.45),
            verticalRect.CenterX,
            verticalRect.Bottom - (verticalRect.Height * 0.80),
            steps: 6);
        await InteractionBrowserHelpers.ExpectNumberNearAsync(verticalThumb, "aria-valuenow", 80, 2, "vertical thumb after drag");
        await verticalThumb.FocusAsync();
        await page.PressAsync("Home");
        await page.ExpectAttributeAsync(verticalThumb, "aria-valuenow", "0");
        await page.PressAsync("ArrowUp");
        await page.ExpectAttributeAsync(verticalThumb, "aria-valuenow", "1");

        var disabledRoot = sliders.Nth(1);
        var disabledTrack = disabledRoot.Locator("[data-slot=slider-track]");
        var disabledThumb = disabledRoot.Locator("[data-slot=slider-thumb]");
        var disabledHidden = disabledRoot.Locator("[data-slot=slider-hidden-input]");
        await page.ExpectAttributeAsync(disabledRoot, "data-disabled", "");
        await page.ExpectAttributeAsync(disabledThumb, "data-disabled", "");
        await page.ExpectAttributeAsync(disabledThumb, "aria-disabled", "true");
        await page.ExpectAttributeAsync(disabledThumb, "tabindex", "-1");
        await page.ExpectAttributeAsync(disabledHidden, "disabled", "");

        var disabledRect = await InteractionBrowserHelpers.ScrollAndRectAsync(page, disabledTrack);
        await page.DragAsync(
            disabledRect.Left + (disabledRect.Width * 0.20),
            disabledRect.CenterY,
            disabledRect.Left + (disabledRect.Width * 0.80),
            disabledRect.CenterY,
            steps: 4);
        await disabledThumb.FocusAsync();
        await page.PressAsync("End");
        await page.ExpectAttributeAsync(disabledThumb, "aria-valuenow", "45");
        await page.ExpectAttributeAsync(disabledThumb, "data-dragging", null);
        await BrowserAssertions.ExpectInputValueAsync(disabledHidden, "45", "disabled slider hidden input");

        page.AssertNoErrors();
    }
}
