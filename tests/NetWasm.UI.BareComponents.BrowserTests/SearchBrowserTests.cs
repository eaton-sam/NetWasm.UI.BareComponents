using Microsoft.Playwright;
using Xunit;

namespace NetWasm.UI.BareComponents.BrowserTests;

/// <summary>
/// Forms / Search: Enter fires the search callback with the current text, the clear button
/// appears only while there is text, empties the input, removes itself and returns focus to the
/// input; Escape clears without searching.
/// </summary>
[Collection("Browser")]
public sealed class SearchBrowserTests
{
    private readonly SiteFixture fixture;

    public SearchBrowserTests(SiteFixture fixture)
    {
        this.fixture = fixture;
    }

    [Fact]
    public async Task Enter_searches_and_clear_empties_and_restores_focus()
    {
        await using var page = await fixture.OpenAsync("/components/search");
        await BrowserAssertions.AssertComponentPageAsync(page, "Search", "search");

        var demo = page.Page.Locator(".bc-search-demo");
        var root = demo.Locator("[data-slot=search]");
        var input = demo.Locator("#bc-search-query");
        var status = demo.Locator(".bc-search-demo-status");

        await page.ExpectAttributeAsync(root, "role", "group");
        await page.ExpectAttributeAsync(input, "type", "search");
        await page.ExpectAttributeAsync(input, "aria-describedby", "bc-search-query-description");
        Assert.Equal(0, await root.Locator("[data-slot=search-clear]").CountAsync());
        await BrowserAssertions.ExpectTextContainsAsync(status, "Last search: -", "status");

        // Typing shows the clear button and tracks the current text.
        await page.TypeAsync("#bc-search-query", "button");
        await BrowserAssertions.ExpectInputValueAsync(input, "button", "search input");
        await BrowserAssertions.ExpectTextContainsAsync(status, "Current text: button", "status");
        await BrowserAssertions.ExpectTextContainsAsync(status, "Last search: -", "status");
        var clear = root.Locator("[data-slot=search-clear]");
        Assert.Equal(1, await clear.CountAsync());
        await page.ExpectAttributeAsync(clear, "aria-label", "Clear search");
        await BrowserAssertions.ExpectTextAsync(clear, "Clear", "clear button");

        // Enter fires OnSearch with the current text.
        await page.PressAsync("Enter");
        await BrowserAssertions.ExpectTextContainsAsync(status, "Last search: button", "status");
        await BrowserAssertions.ExpectInputValueAsync(input, "button", "search input");
        Assert.Equal(1, await root.Locator("[data-slot=search-clear]").CountAsync());

        // Clear empties the input, removes the clear button and returns focus to the input.
        await page.ClickAsync(clear);
        await BrowserAssertions.ExpectInputValueAsync(input, "", "search input");
        await BrowserAssertions.ExpectTextContainsAsync(status, "Current text:  · Last search: button", "status");
        Assert.Equal(0, await root.Locator("[data-slot=search-clear]").CountAsync());
        await page.ExpectFocusedAsync("#bc-search-query");

        // Escape clears the text as well, without changing the last search.
        await page.TypeAsync("#bc-search-query", "other");
        await BrowserAssertions.ExpectInputValueAsync(input, "other", "search input");
        Assert.Equal(1, await root.Locator("[data-slot=search-clear]").CountAsync());
        await page.PressAsync("Escape");
        await BrowserAssertions.ExpectInputValueAsync(input, "", "search input");
        await BrowserAssertions.ExpectTextContainsAsync(status, "Last search: button", "status");
        Assert.Equal(0, await root.Locator("[data-slot=search-clear]").CountAsync());
        await page.ExpectFocusedAsync("#bc-search-query");

        page.AssertNoErrors();
    }
}
