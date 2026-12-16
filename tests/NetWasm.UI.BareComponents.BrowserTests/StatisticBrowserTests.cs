using Microsoft.Playwright;
using Xunit;

namespace NetWasm.UI.BareComponents.BrowserTests;

/// <summary>
/// Display / Statistic: parts render with their <c>data-slot</c>, the increment button updates
/// the live-region value, and the trend's <c>data-direction</c> matches the sign of its change
/// (an increase trend and a decrease trend are both present).
/// </summary>
[Collection("Browser")]
public sealed class StatisticBrowserTests
{
    private readonly SiteFixture fixture;

    public StatisticBrowserTests(SiteFixture fixture)
    {
        this.fixture = fixture;
    }

    [Fact]
    public async Task Increment_updates_value_and_trend_direction_matches_sign()
    {
        await using var page = await fixture.OpenAsync("/components/statistic");
        await BrowserAssertions.AssertComponentPageAsync(page, "Statistic", "statistic");

        var demo = page.Page.Locator(".bc-statistic-demo");
        var stats = demo.Locator("[data-slot=statistic]");
        Assert.Equal(2, await stats.CountAsync());
        var first = stats.Nth(0);
        var second = stats.Nth(1);

        // Complete statistic: parts, aria wiring, formatted value, unit and increase trend.
        foreach (var part in new[] { "statistic-label", "statistic-value", "statistic-unit", "statistic-trend", "statistic-description" })
        {
            Assert.Equal(1, await first.Locator("[data-slot=" + part + "]").CountAsync());
        }

        var firstLabel = first.Locator("[data-slot=statistic-label]");
        var firstDescription = first.Locator("[data-slot=statistic-description]");
        await BrowserAssertions.ExpectTextAsync(firstLabel, "Active users", "label");
        Assert.Equal(await firstLabel.GetAttributeAsync("id"), await first.GetAttributeAsync("aria-labelledby"));
        Assert.Equal(await firstDescription.GetAttributeAsync("id"), await first.GetAttributeAsync("aria-describedby"));
        var firstValue = first.Locator("[data-slot=statistic-value]");
        await BrowserAssertions.ExpectTextAsync(firstValue, "12840", "value");
        Assert.Equal("polite", await firstValue.GetAttributeAsync("aria-live"));
        Assert.Equal("true", await firstValue.GetAttributeAsync("aria-atomic"));
        await BrowserAssertions.ExpectTextAsync(first.Locator("[data-slot=statistic-unit]"), "users", "unit");
        var firstTrend = first.Locator("[data-slot=statistic-trend]");
        Assert.Equal("increase", await firstTrend.GetAttributeAsync("data-direction"));
        Assert.Equal(1, await firstTrend.Locator("[aria-hidden=true]").CountAsync());
        await BrowserAssertions.ExpectTextContainsAsync(firstTrend, "increased by 2.5%", "increase trend accessible text");

        // Reactive statistic: the increment button updates the live value.
        var secondValue = second.Locator("[data-slot=statistic-value]");
        await BrowserAssertions.ExpectTextAsync(secondValue, "1024", "reactive value");
        Assert.Equal("polite", await secondValue.GetAttributeAsync("aria-live"));
        Assert.Equal("true", await secondValue.GetAttributeAsync("aria-atomic"));
        await BrowserAssertions.ExpectTextAsync(second.Locator("[data-slot=statistic-label]"), "Visitors today", "reactive label");
        await BrowserAssertions.ExpectTextAsync(second.Locator("[data-slot=statistic-unit]"), "people", "reactive unit");
        var increment = demo.Locator("button").Filter(new LocatorFilterOptions { HasText = "+128 visitors" });
        await page.ClickAsync(increment);
        await BrowserAssertions.ExpectTextAsync(secondValue, "1152", "reactive value");
        await page.ClickAsync(increment);
        await BrowserAssertions.ExpectTextAsync(secondValue, "1280", "reactive value");

        // Trend direction follows the sign of Change: the second demo trend is a decrease.
        var secondTrend = second.Locator("[data-slot=statistic-trend]");
        Assert.Equal("decrease", await secondTrend.GetAttributeAsync("data-direction"));
        await BrowserAssertions.ExpectTextContainsAsync(secondTrend, "decreased by 1%", "decrease trend accessible text");

        page.AssertNoErrors();
    }
}
