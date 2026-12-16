using Xunit;

namespace NetWasm.UI.BareComponents.BrowserTests;

/// <summary>
/// Color / ColorSlider: two channel sliders sharing one color; dragging the hue track updates
/// both roots/the preview swatch while preserving the other channels, keyboard steps/Home/End
/// (including the hue wrap), clamping on the saturation track, keyed range parts and the
/// channel gradient variable.
/// </summary>
[Collection("Browser")]
public sealed class ColorSliderBrowserTests
{
    private readonly SiteFixture fixture;

    public ColorSliderBrowserTests(SiteFixture fixture)
    {
        this.fixture = fixture;
    }

    [Fact]
    public async Task Drag_keys_per_channel_and_shared_color()
    {
        await using var page = await fixture.OpenAsync("/components/color-slider");
        await BrowserAssertions.AssertComponentPageAsync(page, "Color Slider", "color-slider");

        var block = page.Page.Locator(".bc-color-slider-demo-block");
        Assert.Equal(1, await block.CountAsync());
        var roots = block.Locator("[data-slot=color-slider]");
        Assert.Equal(2, await roots.CountAsync());
        var hueRoot = roots.Nth(0);
        var satRoot = roots.Nth(1);
        var hueTrack = hueRoot.Locator("[data-slot=color-slider-track]");
        var hueThumb = hueRoot.Locator("[data-slot=color-slider-thumb]");
        var hueHidden = hueRoot.Locator("[data-slot=slider-hidden-input]");
        var hueValueLabel = hueRoot.Locator("[data-slot=color-slider-value-label]");
        var satTrack = satRoot.Locator("[data-slot=color-slider-track]");
        var satThumb = satRoot.Locator("[data-slot=color-slider-thumb]");
        var satValueLabel = satRoot.Locator("[data-slot=color-slider-value-label]");
        var preview = block.Locator("[data-slot=color-swatch]").First;
        var current = block.Locator(".bc-color-slider-demo-current");

        await page.ExpectAttributeAsync(hueRoot, "role", "group");
        await page.ExpectAttributeAsync(hueRoot, "data-channel", "hue");
        await page.ExpectAttributeAsync(hueRoot, "data-channel-value", "210\u00B0");
        await page.ExpectAttributeAsync(hueRoot, "data-color", "#336699BF");
        await page.ExpectAttributeAsync(satRoot, "data-channel", "saturation");
        await page.ExpectAttributeAsync(satRoot, "data-channel-value", "50%");
        await page.ExpectAttributeAsync(satRoot, "data-color", "#336699BF");
        await page.ExpectAttributeAsync(hueThumb, "role", "slider");
        await page.ExpectAttributeAsync(hueThumb, "aria-valuemin", "0");
        await page.ExpectAttributeAsync(hueThumb, "aria-valuemax", "360");
        await page.ExpectAttributeAsync(hueThumb, "aria-valuenow", "210");
        await page.ExpectAttributeAsync(hueThumb, "aria-valuetext", "210\u00B0");
        await page.ExpectAttributeAsync(satThumb, "aria-valuemin", "0");
        await page.ExpectAttributeAsync(satThumb, "aria-valuemax", "100");
        await page.ExpectAttributeAsync(satThumb, "aria-valuenow", "50");
        await page.ExpectAttributeAsync(satThumb, "aria-valuetext", "50%");
        await BrowserAssertions.ExpectTextAsync(hueValueLabel, "210\u00B0", "hue value label");
        await BrowserAssertions.ExpectTextAsync(satValueLabel, "50%", "saturation value label");
        await BrowserAssertions.ExpectInputValueAsync(hueHidden, "210", "hue hidden input");
        await BrowserAssertions.ExpectTextContainsAsync(current, "Current: rgba(51, 102, 153, 0.75)", "color-slider current text");
        await page.ExpectAttributeAsync(preview, "data-color", "#336699BF");
        Assert.Equal(0, await hueRoot.Locator("[data-slot=color-slider-range]").CountAsync());
        Assert.Equal(1, await satRoot.Locator("[data-slot=color-slider-range]").CountAsync());
        Assert.Contains("--nwui-color-slider-gradient:linear-gradient(to right,", await hueTrack.GetAttributeAsync("style"));
        Assert.Contains("--nwui-color-slider-gradient:linear-gradient(to right,", await satTrack.GetAttributeAsync("style"));

        // Drag the hue track from 50% to 25% (hue 90), keeping saturation and alpha.
        var hueRect = await InteractionBrowserHelpers.ScrollAndRectAsync(page, hueTrack);
        var sawDragging = false;
        await page.DragAsync(
            hueRect.Left + (hueRect.Width * 0.50),
            hueRect.CenterY,
            hueRect.Left + (hueRect.Width * 0.25),
            hueRect.CenterY,
            steps: 8,
            onStep: async () =>
            {
                if (await hueRoot.GetAttributeAsync("data-dragging") is not null
                    && await hueTrack.GetAttributeAsync("data-dragging") is not null
                    && await hueThumb.GetAttributeAsync("data-dragging") is not null)
                {
                    sawDragging = true;
                }
            });

        Assert.True(sawDragging, "Expected data-dragging on the hue root, track and thumb during the drag.");
        await page.ExpectAttributeAsync(hueRoot, "data-dragging", null);
        await page.ExpectAttributeAsync(hueThumb, "data-dragging", null);
        await InteractionBrowserHelpers.ExpectNumberNearAsync(hueThumb, "aria-valuenow", 90, 2, "hue after drag");
        await InteractionBrowserHelpers.ExpectNumberNearAsync(satThumb, "aria-valuenow", 50, 2, "saturation preserved after hue drag");
        var hueAfterDrag = await hueRoot.GetAttributeAsync("data-color");
        Assert.NotNull(hueAfterDrag);
        Assert.NotEqual("#336699BF", hueAfterDrag);
        await page.ExpectAttributeAsync(satRoot, "data-color", hueAfterDrag);
        await page.ExpectAttributeAsync(preview, "data-color", hueAfterDrag);
        Assert.DoesNotContain("rgba(51, 102, 153, 0.75)", await current.TextContentAsync() ?? "");
        await InteractionBrowserHelpers.ExpectStyleVarNearAsync(hueThumb, "--nwui-slider-thumb-position", 25, 1, "hue thumb position");

        // Keyboard on the hue thumb: one degree steps, Shift is a tenth of the range (36 degrees), Home/End wrap.
        await hueThumb.FocusAsync();
        var hueNow = await InteractionBrowserHelpers.ReadNumberAsync(hueThumb, "aria-valuenow");
        await page.PressAsync("ArrowRight");
        await InteractionBrowserHelpers.ExpectNumberNearAsync(hueThumb, "aria-valuenow", hueNow + 1, 2, "hue after ArrowRight");
        await page.PressAsync("Home");
        await page.ExpectAttributeAsync(hueThumb, "aria-valuenow", "0");
        await page.ExpectAttributeAsync(hueRoot, "data-channel-value", "0\u00B0");
        await page.PressAsync("Shift+ArrowRight");
        await InteractionBrowserHelpers.ExpectNumberNearAsync(hueThumb, "aria-valuenow", 36, 2, "hue after Shift+ArrowRight");
        await page.PressAsync("End");
        await InteractionBrowserHelpers.ExpectNumberNearAsync(hueThumb, "aria-valuenow", 0, 2, "hue after End wraps 360 to 0");
        await BrowserAssertions.ExpectInputValueAsync(hueHidden, "0", "hue hidden input after End");

        // Drag the saturation track to 80%, then clamp at 100% past the right edge.
        var satRect = await InteractionBrowserHelpers.ScrollAndRectAsync(page, satTrack);
        await page.DragAsync(
            satRect.Left + (satRect.Width * 0.50),
            satRect.CenterY,
            satRect.Left + (satRect.Width * 0.80),
            satRect.CenterY,
            steps: 6);
        await InteractionBrowserHelpers.ExpectNumberNearAsync(satThumb, "aria-valuenow", 80, 2, "saturation after drag");
        await page.ExpectAttributeAsync(satRoot, "data-channel-value", "80%");

        await page.DragAsync(
            satRect.Left + (satRect.Width * 0.50),
            satRect.CenterY,
            satRect.Right + 100,
            satRect.CenterY,
            steps: 5);
        await page.ExpectAttributeAsync(satThumb, "aria-valuenow", "100");
        await page.ExpectAttributeAsync(satRoot, "data-channel-value", "100%");

        // Keyboard bounds on saturation (Home/End), sharing the color back to the hue slider.
        await satThumb.FocusAsync();
        await page.PressAsync("Home");
        await page.ExpectAttributeAsync(satThumb, "aria-valuenow", "0");
        await page.ExpectAttributeAsync(satRoot, "data-channel-value", "0%");
        await page.PressAsync("End");
        await page.ExpectAttributeAsync(satThumb, "aria-valuenow", "100");
        await page.ExpectAttributeAsync(satRoot, "data-channel-value", "100%");
        await page.ExpectAttributeAsync(hueRoot, "data-color", await satRoot.GetAttributeAsync("data-color") ?? "");
        await page.ExpectAttributeAsync(preview, "data-color", await satRoot.GetAttributeAsync("data-color") ?? "");

        page.AssertNoErrors();
    }
}
