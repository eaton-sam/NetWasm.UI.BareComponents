using Microsoft.Playwright;
using Xunit;

namespace NetWasm.UI.BareComponents.BrowserTests;

/// <summary>
/// Display / Meter: the reactive meter advances in 10 GB steps, clamps at its 100 max, and its
/// <c>data-low</c>/<c>data-high</c>/<c>data-optimum</c> threshold attributes follow the value.
/// </summary>
[Collection("Browser")]
public sealed class MeterBrowserTests
{
    private readonly SiteFixture fixture;

    public MeterBrowserTests(SiteFixture fixture)
    {
        this.fixture = fixture;
    }

    [Fact]
    public async Task Plus_ten_clamps_at_max_and_threshold_flags_follow_the_value()
    {
        await using var page = await fixture.OpenAsync("/components/meter");
        await BrowserAssertions.AssertComponentPageAsync(page, "Meter", "meter");

        var demo = page.Page.Locator(".bc-meter-demo");
        var meters = demo.Locator("[data-slot=meter]");
        Assert.Equal(2, await meters.CountAsync());
        var staticMeter = meters.Nth(0);
        var reactive = meters.Nth(1);

        // Static meter: 65 is inside the optimum region (between Low 25 and High 85).
        Assert.Equal("meter", await staticMeter.GetAttributeAsync("role"));
        Assert.Equal("65", await staticMeter.GetAttributeAsync("aria-valuenow"));
        Assert.Equal("65%", await staticMeter.GetAttributeAsync("aria-valuetext"));
        Assert.Equal("0", await staticMeter.GetAttributeAsync("aria-valuemin"));
        Assert.Equal("100", await staticMeter.GetAttributeAsync("aria-valuemax"));
        Assert.Null(await staticMeter.GetAttributeAsync("data-low"));
        Assert.Null(await staticMeter.GetAttributeAsync("data-high"));
        Assert.Equal("", await staticMeter.GetAttributeAsync("data-optimum"));
        await BrowserAssertions.ExpectTextAsync(
            staticMeter.Locator("[data-slot=meter-value-label]"),
            "65%",
            "static value label");

        // Reactive meter starts at 72: above Low 25, below High 85, inside the optimum region.
        await page.ExpectAttributeAsync(reactive, "aria-valuenow", "72");
        await page.ExpectAttributeAsync(reactive, "aria-valuetext", "72%");
        Assert.Null(await reactive.GetAttributeAsync("data-low"));
        Assert.Null(await reactive.GetAttributeAsync("data-high"));
        Assert.Equal("", await reactive.GetAttributeAsync("data-optimum"));
        var fill = reactive.Locator("[data-slot=meter-fill]");
        await page.ExpectAttributeAsync(fill, "data-value", "72");
        await page.ExpectAttributeAsync(fill, "data-percentage", "72%");
        var valueLabel = reactive.Locator("[data-slot=meter-value-label]");
        await BrowserAssertions.ExpectTextAsync(valueLabel, "72%", "value label");
        var status = demo.Locator(".bc-meter-demo-row .bc-meter-demo-status");
        await BrowserAssertions.ExpectTextAsync(status, "72 GB used", "status");

        var plusTen = demo.Locator("button").Filter(new LocatorFilterOptions { HasText = "+10 GB" });
        var minusTen = demo.Locator("button").Filter(new LocatorFilterOptions { HasText = "-10 GB" });

        // 72 -> 82 still inside the optimum region.
        await page.ClickAsync(plusTen);
        await page.ExpectAttributeAsync(reactive, "aria-valuenow", "82");
        Assert.Null(await reactive.GetAttributeAsync("data-low"));
        Assert.Null(await reactive.GetAttributeAsync("data-high"));
        Assert.Equal("", await reactive.GetAttributeAsync("data-optimum"));
        await BrowserAssertions.ExpectTextAsync(status, "82 GB used", "status");

        // 82 -> 92 crosses High 85: data-high replaces data-optimum on root and fill.
        await page.ClickAsync(plusTen);
        await page.ExpectAttributeAsync(reactive, "aria-valuenow", "92");
        await page.ExpectAttributeAsync(reactive, "aria-valuetext", "92%");
        Assert.Null(await reactive.GetAttributeAsync("data-low"));
        Assert.Equal("", await reactive.GetAttributeAsync("data-high"));
        Assert.Null(await reactive.GetAttributeAsync("data-optimum"));
        await page.ExpectAttributeAsync(fill, "data-high", "");
        await page.ExpectAttributeAsync(fill, "data-optimum", null);
        await page.ExpectAttributeAsync(fill, "data-value", "92");
        await BrowserAssertions.ExpectTextAsync(valueLabel, "92%", "value label");
        await BrowserAssertions.ExpectTextAsync(status, "92 GB used", "status");

        // 92 -> 100 reaches max; an extra +10 stays clamped at 100.
        await page.ClickAsync(plusTen);
        await page.ExpectAttributeAsync(reactive, "aria-valuenow", "100");
        await page.ExpectAttributeAsync(reactive, "aria-valuetext", "100%");
        await page.ExpectAttributeAsync(reactive, "data-high", "");
        await page.ExpectAttributeAsync(fill, "data-value", "100");
        await page.ExpectAttributeAsync(fill, "data-percentage", "100%");
        await BrowserAssertions.ExpectTextAsync(status, "100 GB used", "status");

        await page.ClickAsync(plusTen);
        await page.ExpectAttributeAsync(reactive, "aria-valuenow", "100");
        await page.ExpectAttributeAsync(reactive, "aria-valuetext", "100%");
        await page.ExpectAttributeAsync(fill, "data-value", "100");
        await BrowserAssertions.ExpectTextAsync(status, "100 GB used", "status");
        await BrowserAssertions.ExpectTextAsync(valueLabel, "100%", "value label");

        // Step down below Low 25: 100 -> 20 takes eight -10 clicks; data-low replaces data-high.
        for (var click = 0; click < 8; click++)
        {
            await page.ClickAsync(minusTen);
        }

        await page.ExpectAttributeAsync(reactive, "aria-valuenow", "20");
        await page.ExpectAttributeAsync(reactive, "aria-valuetext", "20%");
        await page.ExpectAttributeAsync(reactive, "data-low", "");
        Assert.Null(await reactive.GetAttributeAsync("data-high"));
        Assert.Null(await reactive.GetAttributeAsync("data-optimum"));
        await page.ExpectAttributeAsync(fill, "data-low", "");
        await page.ExpectAttributeAsync(fill, "data-high", null);
        await page.ExpectAttributeAsync(fill, "data-value", "20");
        await BrowserAssertions.ExpectTextAsync(valueLabel, "20%", "value label");
        await BrowserAssertions.ExpectTextAsync(status, "20 GB used", "status");

        page.AssertNoErrors();
    }
}
