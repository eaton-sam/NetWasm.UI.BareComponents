using Microsoft.Playwright;
using Xunit;

namespace NetWasm.UI.BareComponents.BrowserTests;

/// <summary>
/// Display / Image: a good source loads (the image is no longer hidden and the fallback is
/// hidden), toggling to the empty/broken source reports the error and shows the fallback
/// after the fallback delay, and toggling back loads the image again; the status readout
/// follows each transition.
/// </summary>
[Collection("Browser")]
public sealed class ImageBrowserTests
{
    private readonly SiteFixture fixture;

    public ImageBrowserTests(SiteFixture fixture)
    {
        this.fixture = fixture;
    }

    [Fact]
    public async Task Good_source_loads_broken_source_shows_fallback_and_status_updates()
    {
        await using var page = await fixture.OpenAsync("/components/image");
        await BrowserAssertions.AssertComponentPageAsync(page, "Image", "image");

        var demo = page.Page.Locator(".bc-image-demo");
        var toggle = demo.Locator("button").Filter(new LocatorFilterOptions { HasText = "Toggle source" });
        var status = demo.Locator(".bc-image-demo-row .bc-image-demo-status");
        var root = demo.Locator("[data-slot=image]");
        var img = demo.Locator("[data-slot=image-img]");
        var fallback = demo.Locator("[data-slot=image-fallback]");

        // A good source loads: the image is shown, hidden is removed, natural size is non-zero.
        await page.ExpectAttributeAsync(root, "data-status", "loaded");
        await page.ExpectAttributeAsync(img, "data-status", "loaded");
        Assert.Null(await img.GetAttributeAsync("hidden"));
        Assert.True(await img.EvaluateAsync<bool>("el => el.complete && el.naturalWidth > 0"), "Expected the good image source to have loaded.");
        Assert.NotNull(await img.GetAttributeAsync("src"));
        await page.ExpectAttributeAsync(fallback, "hidden", "");
        Assert.Equal(0, await fallback.Locator(".bc-image-fallback-text").CountAsync());
        await BrowserAssertions.ExpectTextAsync(status, "Status: loaded", "status");

        // Toggling to the broken (empty) source errors, hides the img and shows the fallback.
        await page.ClickAsync(toggle);
        await BrowserAssertions.ExpectTextAsync(status, "Status: error", "status");
        await page.ExpectAttributeAsync(root, "data-status", "error");
        await page.ExpectAttributeAsync(img, "data-status", "error");
        await page.ExpectAttributeAsync(img, "hidden", "");
        Assert.Null(await img.GetAttributeAsync("src"));
        await page.ExpectAttributeAsync(fallback, "data-status", "error");
        await page.ExpectAttributeAsync(fallback, "hidden", null);
        var fallbackText = fallback.Locator(".bc-image-fallback-text");
        await BrowserAssertions.ExpectTextAsync(fallbackText, "Could not load image", "fallback text");
        Assert.True(await fallbackText.IsVisibleAsync(), "Expected the error fallback text to be visible.");

        // Toggling back to the good source loads again and hides the fallback content.
        await page.ClickAsync(toggle);
        await BrowserAssertions.ExpectTextAsync(status, "Status: loaded", "status");
        await page.ExpectAttributeAsync(root, "data-status", "loaded");
        await page.ExpectAttributeAsync(img, "data-status", "loaded");
        Assert.Null(await img.GetAttributeAsync("hidden"));
        Assert.True(await img.EvaluateAsync<bool>("el => el.complete && el.naturalWidth > 0"), "Expected the restored image source to have loaded.");
        await page.ExpectAttributeAsync(fallback, "hidden", "");
        Assert.Equal(0, await fallback.Locator(".bc-image-fallback-text").CountAsync());

        page.AssertNoErrors();
    }
}
