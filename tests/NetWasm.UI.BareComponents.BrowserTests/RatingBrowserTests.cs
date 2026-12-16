using Microsoft.Playwright;
using Xunit;

namespace NetWasm.UI.BareComponents.BrowserTests;

/// <summary>
/// Forms / Rating: clicking selects a value, hovering previews without changing the selection,
/// ArrowRight/ArrowLeft step the value, half steps publish <c>data-half</c>, Home/End jump to the
/// minimum/maximum, and read-only/disabled ratings do not change.
/// </summary>
[Collection("Browser")]
public sealed class RatingBrowserTests
{
    private readonly SiteFixture fixture;

    public RatingBrowserTests(SiteFixture fixture)
    {
        this.fixture = fixture;
    }

    [Fact]
    public async Task Click_hover_arrows_half_step_and_read_only()
    {
        await using var page = await fixture.OpenAsync("/components/rating");
        await BrowserAssertions.AssertComponentPageAsync(page, "Rating", "rating");

        var demo = page.Page.Locator(".bc-rating-demo");
        var ratings = demo.Locator("[data-slot=rating]");
        Assert.Equal(4, await ratings.CountAsync());
        var actionsNote = demo.Locator(".bc-rating-demo-note").First;

        // First rating is controlled at 3 with a hidden form input.
        var rating = ratings.Nth(0);
        await page.ExpectAttributeAsync(rating, "role", "radiogroup");
        await page.ExpectAttributeAsync(rating, "aria-orientation", "horizontal");
        await page.ExpectAttributeAsync(rating, "data-preview", null);
        var items = rating.Locator("[data-slot=rating-item]");
        Assert.Equal(5, await items.CountAsync());
        var hidden = rating.Locator("input[data-slot=rating-hidden-input]");
        await page.ExpectAttributeAsync(hidden, "name", "satisfaction");
        await BrowserAssertions.ExpectInputValueAsync(hidden, "3", "rating hidden input");
        await BrowserAssertions.ExpectTextAsync(
            actionsNote,
            "Score: 3. Hover previews a rating; clicking sets it.",
            "rating note");
        for (var i = 0; i < 5; i++)
        {
            var item = items.Nth(i);
            if (i < 3)
            {
                await page.ExpectAttributeAsync(item, "data-filled", "");
                await page.ExpectAttributeAsync(item, "data-highlighted", "");
            }
            else
            {
                await page.ExpectAttributeAsync(item, "data-filled", null);
                await page.ExpectAttributeAsync(item, "data-highlighted", null);
            }

            if (i == 2)
            {
                await page.ExpectAttributeAsync(item, "aria-checked", "true");
                await page.ExpectAttributeAsync(item, "data-checked", "");
            }
            else
            {
                await page.ExpectAttributeAsync(item, "aria-checked", "false");
                await page.ExpectAttributeAsync(item, "data-checked", null);
            }

            await page.ExpectAttributeAsync(item, "data-half", null);
        }

        // Clicking the fifth item selects 5.
        var item5 = rating.Locator("[data-slot=rating-item][data-value='5']");
        var item2 = rating.Locator("[data-slot=rating-item][data-value='2']");
        await page.ClickAsync(item5);
        await page.ExpectAttributeAsync(item5, "aria-checked", "true");
        await page.ExpectAttributeAsync(item5, "data-checked", "");
        await page.ExpectAttributeAsync(items.Nth(2), "aria-checked", "false");
        await page.ExpectAttributeAsync(items.Nth(2), "data-checked", null);
        await BrowserAssertions.ExpectInputValueAsync(hidden, "5", "rating hidden input");
        await BrowserAssertions.ExpectTextContainsAsync(actionsNote, "Score: 5.", "rating note");
        for (var i = 0; i < 5; i++)
        {
            await page.ExpectAttributeAsync(items.Nth(i), "data-filled", "");
        }

        // Hover previews 2 without changing the checked item or the hidden input.
        await page.HoverAsync(item2);
        await page.ExpectAttributeAsync(rating, "data-preview", "2");
        await page.ExpectAttributeAsync(items.Nth(0), "data-filled", "");
        await page.ExpectAttributeAsync(items.Nth(1), "data-filled", "");
        await page.ExpectAttributeAsync(items.Nth(2), "data-filled", null);
        await page.ExpectAttributeAsync(items.Nth(3), "data-filled", null);
        await page.ExpectAttributeAsync(item5, "aria-checked", "true");
        await page.ExpectAttributeAsync(item5, "data-checked", "");
        await BrowserAssertions.ExpectInputValueAsync(hidden, "5", "rating hidden input");

        // Leaving the rating restores the display from the selected value.
        await page.HoverAsync("h1");
        await page.ExpectAttributeAsync(rating, "data-preview", null);
        for (var i = 0; i < 5; i++)
        {
            await page.ExpectAttributeAsync(items.Nth(i), "data-filled", "");
        }

        // ArrowLeft steps from 5 to 4, ArrowRight steps back to 5.
        await item5.FocusAsync();
        await page.PressAsync("ArrowLeft");
        await BrowserAssertions.ExpectInputValueAsync(hidden, "4", "rating hidden input");
        await BrowserAssertions.ExpectTextContainsAsync(actionsNote, "Score: 4.", "rating note");
        await page.ExpectAttributeAsync(items.Nth(3), "aria-checked", "true");
        await page.ExpectAttributeAsync(items.Nth(3), "data-checked", "");
        await page.ExpectAttributeAsync(item5, "aria-checked", "false");
        await page.ExpectAttributeAsync(item5, "data-checked", null);
        await page.PressAsync("ArrowRight");
        await BrowserAssertions.ExpectInputValueAsync(hidden, "5", "rating hidden input");
        await BrowserAssertions.ExpectTextContainsAsync(actionsNote, "Score: 5.", "rating note");
        await page.ExpectAttributeAsync(item5, "aria-checked", "true");
        await page.ExpectAttributeAsync(item5, "data-checked", "");

        // Half-step rating: 2.5 starts on item 3 with data-half; arrows step by 0.5.
        var half = ratings.Nth(1);
        var halfHidden = half.Locator("input[data-slot=rating-hidden-input]");
        await page.ExpectAttributeAsync(halfHidden, "name", "quality");
        await BrowserAssertions.ExpectInputValueAsync(halfHidden, "2.5", "half rating input");
        var halfItems = half.Locator("[data-slot=rating-item]");
        Assert.Equal(5, await halfItems.CountAsync());
        var halfItem3 = halfItems.Nth(2);
        await page.ExpectAttributeAsync(halfItem3, "aria-checked", "true");
        await page.ExpectAttributeAsync(halfItem3, "data-checked", "");
        await page.ExpectAttributeAsync(halfItem3, "data-half", "");
        await page.ExpectAttributeAsync(halfItem3, "tabindex", "0");

        await halfItem3.FocusAsync();
        await page.PressAsync("ArrowRight");
        await BrowserAssertions.ExpectInputValueAsync(halfHidden, "3", "half rating input");
        await page.ExpectAttributeAsync(halfItem3, "data-half", null);
        await page.ExpectAttributeAsync(halfItem3, "aria-checked", "true");

        await page.PressAsync("ArrowLeft");
        await BrowserAssertions.ExpectInputValueAsync(halfHidden, "2.5", "half rating input");
        await page.ExpectAttributeAsync(halfItem3, "data-half", "");
        await page.ExpectAttributeAsync(halfItem3, "aria-checked", "true");

        await page.PressAsync("ArrowLeft");
        await BrowserAssertions.ExpectInputValueAsync(halfHidden, "2", "half rating input");
        await page.ExpectAttributeAsync(halfItem3, "aria-checked", "false");
        await page.ExpectAttributeAsync(halfItem3, "data-half", null);
        await page.ExpectAttributeAsync(halfItems.Nth(1), "aria-checked", "true");
        await page.ExpectAttributeAsync(halfItems.Nth(1), "data-checked", "");

        // Home selects the minimum step (0.5) and End selects the maximum.
        await page.PressAsync("Home");
        await BrowserAssertions.ExpectInputValueAsync(halfHidden, "0.5", "half rating input");
        await page.ExpectAttributeAsync(halfItems.Nth(0), "aria-checked", "true");
        await page.ExpectAttributeAsync(halfItems.Nth(0), "data-half", "");
        await page.ExpectAttributeAsync(halfItems.Nth(0), "data-checked", "");

        await page.PressAsync("End");
        await BrowserAssertions.ExpectInputValueAsync(halfHidden, "5", "half rating input");
        await page.ExpectAttributeAsync(halfItems.Nth(4), "aria-checked", "true");
        await page.ExpectAttributeAsync(halfItems.Nth(4), "data-checked", "");
        await page.ExpectAttributeAsync(halfItems.Nth(4), "data-half", null);
        for (var i = 0; i < 5; i++)
        {
            await page.ExpectAttributeAsync(halfItems.Nth(i), "data-filled", "");
        }

        // Read-only rating (default 4): clicking, hovering and arrow keys do nothing.
        var readOnly = ratings.Nth(2);
        await page.ExpectAttributeAsync(readOnly, "data-readonly", "");
        await page.ExpectAttributeAsync(readOnly, "aria-readonly", "true");
        var readOnlyHidden = readOnly.Locator("input[data-slot=rating-hidden-input]");
        var readOnlyItems = readOnly.Locator("[data-slot=rating-item]");
        await BrowserAssertions.ExpectInputValueAsync(readOnlyHidden, "4", "read-only rating input");
        await page.ExpectAttributeAsync(readOnlyItems.Nth(3), "aria-checked", "true");
        await page.ExpectAttributeAsync(readOnlyItems.Nth(3), "data-checked", "");
        var readOnlyItem2 = readOnlyItems.Nth(1);
        await page.ClickAsync(readOnlyItem2);
        await page.ExpectAttributeAsync(readOnlyItems.Nth(3), "aria-checked", "true");
        await page.ExpectAttributeAsync(readOnlyItem2, "aria-checked", "false");
        await page.ExpectAttributeAsync(readOnlyItem2, "data-checked", null);
        await BrowserAssertions.ExpectInputValueAsync(readOnlyHidden, "4", "read-only rating input");
        await page.HoverAsync(readOnlyItem2);
        await page.ExpectAttributeAsync(readOnly, "data-preview", null);
        await page.ExpectAttributeAsync(readOnlyItems.Nth(3), "data-filled", "");
        await page.ExpectAttributeAsync(readOnlyItems.Nth(4), "data-filled", null);
        await page.HoverAsync("h1");
        await readOnlyItems.Nth(3).FocusAsync();
        await page.PressAsync("ArrowLeft");
        await BrowserAssertions.ExpectInputValueAsync(readOnlyHidden, "4", "read-only rating input");
        await page.ExpectAttributeAsync(readOnlyItems.Nth(3), "aria-checked", "true");

        // Disabled rating (default 2): items are disabled and a forced click changes nothing.
        var disabled = ratings.Nth(3);
        await page.ExpectAttributeAsync(disabled, "data-disabled", "");
        await page.ExpectAttributeAsync(disabled, "aria-disabled", "true");
        var disabledHidden = disabled.Locator("input[data-slot=rating-hidden-input]");
        var disabledItems = disabled.Locator("[data-slot=rating-item]");
        await BrowserAssertions.ExpectInputValueAsync(disabledHidden, "2", "disabled rating input");
        await page.ExpectAttributeAsync(disabledItems.Nth(1), "aria-checked", "true");
        await page.ExpectAttributeAsync(disabledItems.Nth(1), "data-checked", "");
        Assert.True(await disabledItems.Nth(0).IsDisabledAsync());
        await page.ClickAsync(disabledItems.Nth(4), new LocatorClickOptions { Force = true });
        await BrowserAssertions.ExpectInputValueAsync(disabledHidden, "2", "disabled rating input");
        await page.ExpectAttributeAsync(disabledItems.Nth(1), "aria-checked", "true");
        await page.ExpectAttributeAsync(disabledItems.Nth(4), "aria-checked", "false");

        page.AssertNoErrors();
    }
}
