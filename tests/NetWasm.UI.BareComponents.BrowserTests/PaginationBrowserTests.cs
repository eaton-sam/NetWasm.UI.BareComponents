using Microsoft.Playwright;
using Xunit;
using Xunit.Sdk;

namespace NetWasm.UI.BareComponents.BrowserTests;

/// <summary>
/// Navigation / Pagination: First/Previous/Next/Last and a page link navigate and update the
/// computed page list, the current page publishes <c>aria-current="page"</c> and
/// <c>data-current</c>, the jump buttons disable at the bounds (Next/Last on the last page,
/// First/Previous on the first), and the demo's caller-driven buttons move the controlled page.
/// </summary>
[Collection("Browser")]
public sealed class PaginationBrowserTests
{
    private readonly SiteFixture fixture;

    public PaginationBrowserTests(SiteFixture fixture)
    {
        this.fixture = fixture;
    }

    private static async Task<string[]> LinkTextsAsync(ILocator demo)
    {
        var raw = await demo.Locator("[data-slot=pagination-link]").AllTextContentsAsync();
        var texts = new string[raw.Count];
        for (var i = 0; i < raw.Count; i++)
        {
            texts[i] = raw[i].Trim();
        }

        return texts;
    }

    private static async Task<ILocator> LinkAsync(ILocator demo, string text)
    {
        var links = demo.Locator("[data-slot=pagination-link]");
        var count = await links.CountAsync();
        for (var i = 0; i < count; i++)
        {
            var link = links.Nth(i);
            if (string.Equals(((await link.TextContentAsync()) ?? "").Trim(), text, StringComparison.Ordinal))
            {
                return link;
            }
        }

        throw new XunitException("No pagination link with text '" + text + "'.");
    }

    private static async Task ExpectPageAsync(BrowserPage page, ILocator demo, string pageText)
    {
        var note = demo.Locator(".bc-pagination-demo-note");
        await BrowserAssertions.ExpectTextContainsAsync(note, "Page " + pageText + " of 10.", "pagination note");

        var currentLinks = demo.Locator("[data-slot=pagination-link][aria-current=page]");
        Assert.Equal(1, await currentLinks.CountAsync());
        var currentLink = currentLinks.First;
        await BrowserAssertions.ExpectTextAsync(currentLink, pageText, "current pagination link");
        await page.ExpectAttributeAsync(currentLink, "data-current", "");

        var currentItems = demo.Locator("[data-slot=pagination-item][data-current]");
        Assert.Equal(1, await currentItems.CountAsync());
        await page.ExpectAttributeAsync(currentItems.First, "data-slot-value", pageText);
    }

    private static async Task ExpectEnabledAsync(BrowserPage page, ILocator button, string label)
    {
        await page.ExpectAttributeAsync(button, "disabled", null, label + " disabled");
        await page.ExpectAttributeAsync(button, "aria-disabled", null, label + " aria-disabled");
        await page.ExpectAttributeAsync(button, "data-disabled", null, label + " data-disabled");
        Assert.False(await button.IsDisabledAsync(), "Expected the " + label + " button to be enabled.");
    }

    private static async Task ExpectDisabledAsync(BrowserPage page, ILocator button, string label)
    {
        await page.ExpectAttributeAsync(button, "disabled", "", label + " disabled");
        await page.ExpectAttributeAsync(button, "aria-disabled", "true", label + " aria-disabled");
        await page.ExpectAttributeAsync(button, "data-disabled", "", label + " data-disabled");
        Assert.True(await button.IsDisabledAsync(), "Expected the " + label + " button to be disabled.");
    }

    [Fact]
    public async Task Jumps_and_page_clicks_move_the_current_page_and_disable_at_bounds()
    {
        await using var page = await fixture.OpenAsync("/components/pagination");
        await BrowserAssertions.AssertComponentPageAsync(page, "Pagination", "pagination");

        var demo = page.Page.Locator(".bc-pagination-demo");
        var nav = demo.Locator("[data-slot=pagination]");
        Assert.Equal(1, await nav.CountAsync());
        await page.ExpectAttributeAsync(nav, "aria-label", "Pagination");
        await page.ExpectAttributeAsync(nav, "data-disabled", null);
        Assert.Equal("UL", await demo.Locator("[data-slot=pagination-items]").EvaluateAsync<string>("el => el.tagName"));
        var ellipses = demo.Locator("[data-slot=pagination-ellipsis]");

        var first = demo.Locator("[data-slot=pagination-first-button]");
        var previous = demo.Locator("[data-slot=pagination-previous-button]");
        var next = demo.Locator("[data-slot=pagination-next-button]");
        var last = demo.Locator("[data-slot=pagination-last-button]");
        foreach (var button in new[] { first, previous, next, last })
        {
            await page.ExpectAttributeAsync(button, "type", "button");
        }

        // Page 4 of 10 starts with pages 1, 3, 4, 5, 10 and two ellipses; no bound is reached.
        await ExpectPageAsync(page, demo, "4");
        Assert.Equal(new[] { "1", "3", "4", "5", "10" }, await LinkTextsAsync(demo));
        Assert.Equal(2, await ellipses.CountAsync());
        await ExpectEnabledAsync(page, first, "First");
        await ExpectEnabledAsync(page, previous, "Previous");
        await ExpectEnabledAsync(page, next, "Next");
        await ExpectEnabledAsync(page, last, "Last");

        // Next moves one page forward.
        await page.ClickAsync(next);
        await ExpectPageAsync(page, demo, "5");
        Assert.Equal(new[] { "1", "4", "5", "6", "10" }, await LinkTextsAsync(demo));
        Assert.Equal(2, await ellipses.CountAsync());

        // Previous moves one page back.
        await page.ClickAsync(previous);
        await ExpectPageAsync(page, demo, "4");
        Assert.Equal(new[] { "1", "3", "4", "5", "10" }, await LinkTextsAsync(demo));

        // Clicking a page link selects that page.
        await page.ClickAsync(await LinkAsync(demo, "3"));
        await ExpectPageAsync(page, demo, "3");
        Assert.Equal(new[] { "1", "2", "3", "4", "10" }, await LinkTextsAsync(demo));
        Assert.Equal(1, await ellipses.CountAsync());

        // Last jumps to the final page; Next and Last disable there.
        await page.ClickAsync(last);
        await ExpectPageAsync(page, demo, "10");
        Assert.Equal(new[] { "1", "9", "10" }, await LinkTextsAsync(demo));
        Assert.Equal(1, await ellipses.CountAsync());
        await ExpectDisabledAsync(page, next, "Next");
        await ExpectDisabledAsync(page, last, "Last");
        await ExpectEnabledAsync(page, previous, "Previous");
        await ExpectEnabledAsync(page, first, "First");

        // A forced click on a disabled bound button changes nothing.
        await page.ClickAsync(next, new LocatorClickOptions { Force = true });
        await page.ClickAsync(last, new LocatorClickOptions { Force = true });
        await ExpectPageAsync(page, demo, "10");
        Assert.Equal(new[] { "1", "9", "10" }, await LinkTextsAsync(demo));

        // First jumps to the first page; First and Previous disable there.
        await page.ClickAsync(first);
        await ExpectPageAsync(page, demo, "1");
        Assert.Equal(new[] { "1", "2", "10" }, await LinkTextsAsync(demo));
        Assert.Equal(1, await ellipses.CountAsync());
        await ExpectDisabledAsync(page, first, "First");
        await ExpectDisabledAsync(page, previous, "Previous");
        await ExpectEnabledAsync(page, next, "Next");
        await ExpectEnabledAsync(page, last, "Last");

        await page.ClickAsync(previous, new LocatorClickOptions { Force = true });
        await ExpectPageAsync(page, demo, "1");

        // The demo's buttons write the controlled page from outside: the list follows.
        var demoButtons = demo.Locator("button.bc-pagination-demo-button");
        Assert.Equal(2, await demoButtons.CountAsync());
        await page.ClickAsync(demoButtons.Nth(1));
        await ExpectPageAsync(page, demo, "10");
        Assert.Equal(new[] { "1", "9", "10" }, await LinkTextsAsync(demo));
        await ExpectDisabledAsync(page, next, "Next");
        await ExpectDisabledAsync(page, last, "Last");

        await page.ClickAsync(demoButtons.Nth(0));
        await ExpectPageAsync(page, demo, "1");
        Assert.Equal(new[] { "1", "2", "10" }, await LinkTextsAsync(demo));
        await ExpectDisabledAsync(page, first, "First");
        await ExpectDisabledAsync(page, previous, "Previous");

        page.AssertNoErrors();
    }
}
