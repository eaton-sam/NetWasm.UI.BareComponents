using Microsoft.Playwright;
using Xunit;

namespace NetWasm.UI.BareComponents.BrowserTests;

/// <summary>
/// Display / Progress: the reactive progress +10% button advances the value, clamps at 100 and
/// publishes <c>data-progress="complete"</c>; the indeterminate progress publishes no
/// <c>aria-valuenow</c> (nor <c>aria-valuetext</c>/<c>data-progress</c>).
/// </summary>
[Collection("Browser")]
public sealed class ProgressBrowserTests
{
    private readonly SiteFixture fixture;

    public ProgressBrowserTests(SiteFixture fixture)
    {
        this.fixture = fixture;
    }

    [Fact]
    public async Task Plus_ten_clamps_at_100_and_indeterminate_has_no_aria_valuenow()
    {
        await using var page = await fixture.OpenAsync("/components/progress");
        await BrowserAssertions.AssertComponentPageAsync(page, "Progress", "progress");

        var demo = page.Page.Locator(".bc-progress-demo");
        var bars = demo.Locator("[data-slot=progress]");
        Assert.Equal(3, await bars.CountAsync());
        var staticBar = bars.Nth(0);
        var indeterminate = bars.Nth(1);
        var reactive = bars.Nth(2);

        // Static determinate bar.
        Assert.Equal("progressbar", await staticBar.GetAttributeAsync("role"));
        Assert.Equal("65", await staticBar.GetAttributeAsync("aria-valuenow"));
        Assert.Equal("65%", await staticBar.GetAttributeAsync("aria-valuetext"));
        Assert.Equal("0", await staticBar.GetAttributeAsync("aria-valuemin"));
        Assert.Equal("100", await staticBar.GetAttributeAsync("aria-valuemax"));
        Assert.Equal("loading", await staticBar.GetAttributeAsync("data-progress"));
        await BrowserAssertions.ExpectTextAsync(
            staticBar.Locator("[data-slot=progress-value-label]"),
            "65%",
            "static value label");

        // Indeterminate bar: no aria-valuenow / aria-valuetext / data-progress; data-indeterminate instead.
        Assert.Equal("progressbar", await indeterminate.GetAttributeAsync("role"));
        await page.ExpectAttributeAsync(indeterminate, "aria-valuenow", null);
        await page.ExpectAttributeAsync(indeterminate, "aria-valuetext", null);
        await page.ExpectAttributeAsync(indeterminate, "data-progress", null);
        await page.ExpectAttributeAsync(indeterminate, "data-indeterminate", "");
        Assert.Equal(0, await indeterminate.Locator("[aria-valuenow]").CountAsync());
        Assert.Equal(0, await indeterminate.Locator("[data-progress]").CountAsync());
        Assert.Equal(1, await indeterminate.Locator("[data-slot=progress-label][data-indeterminate]").CountAsync());
        await BrowserAssertions.ExpectTextAsync(
            indeterminate.Locator("[data-slot=progress-label]"),
            "Working",
            "indeterminate label");

        // Reactive determinate bar starts at 30.
        await page.ExpectAttributeAsync(reactive, "aria-valuenow", "30");
        await page.ExpectAttributeAsync(reactive, "aria-valuetext", "30%");
        await page.ExpectAttributeAsync(reactive, "data-progress", "loading");
        var fill = reactive.Locator("[data-slot=progress-fill]");
        await page.ExpectAttributeAsync(fill, "data-value", "30");
        await page.ExpectAttributeAsync(fill, "data-percentage", "30%");
        var valueLabel = reactive.Locator("[data-slot=progress-value-label]");
        await BrowserAssertions.ExpectTextAsync(valueLabel, "30%", "value label");

        var plusTen = demo.Locator("button").Filter(new LocatorFilterOptions { HasText = "+10%" });
        for (var click = 0; click < 7; click++)
        {
            await page.ClickAsync(plusTen);
        }

        // At 100: value labels/ARIA/data attributes all agree and data-progress flips to complete.
        await page.ExpectAttributeAsync(reactive, "aria-valuenow", "100");
        await page.ExpectAttributeAsync(reactive, "aria-valuetext", "100%");
        await page.ExpectAttributeAsync(reactive, "data-progress", "complete");
        await page.ExpectAttributeAsync(fill, "data-value", "100");
        await page.ExpectAttributeAsync(fill, "data-percentage", "100%");
        await page.ExpectAttributeAsync(fill, "data-progress", "complete");
        await BrowserAssertions.ExpectTextAsync(valueLabel, "100%", "value label");

        // An extra +10% click stays clamped at 100 and complete.
        await page.ClickAsync(plusTen);
        await page.ExpectAttributeAsync(reactive, "aria-valuenow", "100");
        await page.ExpectAttributeAsync(reactive, "aria-valuetext", "100%");
        await page.ExpectAttributeAsync(reactive, "data-progress", "complete");
        await page.ExpectAttributeAsync(fill, "data-value", "100");
        await BrowserAssertions.ExpectTextAsync(valueLabel, "100%", "value label");

        // Stepping back down returns to loading.
        var minusTen = demo.Locator("button").Filter(new LocatorFilterOptions { HasText = "-10%" });
        await page.ClickAsync(minusTen);
        await page.ExpectAttributeAsync(reactive, "aria-valuenow", "90");
        await page.ExpectAttributeAsync(reactive, "data-progress", "loading");
        await BrowserAssertions.ExpectTextAsync(valueLabel, "90%", "value label");

        page.AssertNoErrors();
    }
}
