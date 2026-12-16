using Xunit;

namespace NetWasm.UI.BareComponents.BrowserTests;

/// <summary>
/// Color / ColorSwatch: opaque, translucent and missing colors publish their
/// <c>data-color</c>/<c>data-alpha</c> attributes and <c>--nwui-color</c>/<c>--nwui-color-alpha</c>
/// custom properties, and the reactive swatch follows the page's color buttons (including the
/// checkerboard hint).
/// </summary>
[Collection("Browser")]
public sealed class ColorSwatchBrowserTests
{
    private readonly SiteFixture fixture;

    public ColorSwatchBrowserTests(SiteFixture fixture)
    {
        this.fixture = fixture;
    }

    [Fact]
    public async Task Data_color_alpha_and_custom_properties_follow_the_color()
    {
        await using var page = await fixture.OpenAsync("/components/color-swatch");
        await BrowserAssertions.AssertComponentPageAsync(page, "Color Swatch", "color-swatch");

        var blocks = page.Page.Locator(".bc-color-swatch-demo-block");
        Assert.Equal(2, await blocks.CountAsync());

        var staticSwatches = blocks.Nth(0).Locator("[data-slot=color-swatch]");
        Assert.Equal(3, await staticSwatches.CountAsync());
        var red = staticSwatches.Nth(0);
        await page.ExpectAttributeAsync(red, "role", "img");
        await page.ExpectAttributeAsync(red, "aria-label", "rgb(255, 0, 0)");
        await page.ExpectAttributeAsync(red, "data-color", "#FF0000");
        await page.ExpectAttributeAsync(red, "data-alpha", null);
        await page.ExpectAttributeAsync(red, "data-checkerboard", null);
        Assert.Contains("--nwui-color:rgb(255, 0, 0)", await red.GetAttributeAsync("style"));
        Assert.Contains("--nwui-color-alpha:1", await red.GetAttributeAsync("style"));

        var steel = staticSwatches.Nth(1);
        await page.ExpectAttributeAsync(steel, "aria-label", "rgb(51, 102, 153)");
        await page.ExpectAttributeAsync(steel, "data-color", "#336699");
        await page.ExpectAttributeAsync(steel, "data-alpha", null);

        var none = staticSwatches.Nth(2);
        await page.ExpectAttributeAsync(none, "aria-label", "Transparent");
        await page.ExpectAttributeAsync(none, "data-color", null);
        await page.ExpectAttributeAsync(none, "data-alpha", null);
        Assert.Contains("--nwui-color:transparent", await none.GetAttributeAsync("style"));
        Assert.Contains("--nwui-color-alpha:0", await none.GetAttributeAsync("style"));

        // Reactive translucent swatch with the checkerboard hint.
        var reactiveBlock = blocks.Nth(1);
        var swatch = reactiveBlock.Locator("[data-slot=color-swatch]");
        var note = reactiveBlock.Locator(".bc-color-swatch-demo-note");
        var caption = reactiveBlock.Locator(".bc-color-swatch-demo-caption");
        var buttons = reactiveBlock.Locator(".bc-color-swatch-demo-button");
        await page.ExpectAttributeAsync(swatch, "data-color", "#FF000080");
        await page.ExpectAttributeAsync(swatch, "data-alpha", "0.5");
        await page.ExpectAttributeAsync(swatch, "data-checkerboard", "");
        Assert.Contains("--nwui-color:rgba(255, 0, 0, 0.5)", await swatch.GetAttributeAsync("style"));
        Assert.Contains("--nwui-color-alpha:0.5", await swatch.GetAttributeAsync("style"));
        await BrowserAssertions.ExpectTextContainsAsync(note, "Current: rgba(255, 0, 0, 0.5)", "swatch note");
        await BrowserAssertions.ExpectTextAsync(caption, "rgba(255, 0, 0, 0.5)", "swatch caption");

        await page.ClickAsync(buttons.Nth(0)); // Red
        await page.ExpectAttributeAsync(swatch, "data-color", "#FF0000");
        await page.ExpectAttributeAsync(swatch, "data-alpha", null);
        await page.ExpectAttributeAsync(swatch, "data-checkerboard", "");
        await page.ExpectAttributeAsync(swatch, "aria-label", "rgb(255, 0, 0)");
        await BrowserAssertions.ExpectTextContainsAsync(note, "Current: rgb(255, 0, 0)", "swatch note after red");
        await BrowserAssertions.ExpectTextAsync(caption, "rgb(255, 0, 0)", "swatch caption after red");

        await page.ClickAsync(buttons.Nth(1)); // Faded blue
        await page.ExpectAttributeAsync(swatch, "data-color", "#33669980");
        await page.ExpectAttributeAsync(swatch, "data-alpha", "0.5");
        await page.ExpectAttributeAsync(swatch, "aria-label", "rgba(51, 102, 153, 0.5)");
        await BrowserAssertions.ExpectTextContainsAsync(note, "Current: rgba(51, 102, 153, 0.5)", "swatch note after faded blue");
        Assert.Contains("--nwui-color:rgba(51, 102, 153, 0.5)", await swatch.GetAttributeAsync("style"));

        await page.ClickAsync(buttons.Nth(2)); // Clear
        await page.ExpectAttributeAsync(swatch, "data-color", null);
        await page.ExpectAttributeAsync(swatch, "data-alpha", null);
        await page.ExpectAttributeAsync(swatch, "aria-label", "Transparent");
        Assert.Contains("--nwui-color:transparent", await swatch.GetAttributeAsync("style"));
        Assert.Contains("--nwui-color-alpha:0", await swatch.GetAttributeAsync("style"));
        await BrowserAssertions.ExpectTextContainsAsync(note, "Current: none (transparent)", "swatch note after clear");
        await BrowserAssertions.ExpectTextAsync(caption, "none (transparent)", "swatch caption after clear");

        page.AssertNoErrors();
    }
}
