using Microsoft.Playwright;
using Xunit;

namespace NetWasm.UI.BareComponents.BrowserTests;

/// <summary>
/// Forms / RadioGroup: arrow keys select the next enabled radio (wrapping and skipping disabled
/// items), update the checked state, the roving tabindex and the shared readout.
/// </summary>
[Collection("Browser")]
public sealed class RadioGroupBrowserTests
{
    private readonly SiteFixture fixture;

    public RadioGroupBrowserTests(SiteFixture fixture)
    {
        this.fixture = fixture;
    }

    [Fact]
    public async Task Arrows_select_next_enabled_radio_and_roving_tabindex_follows()
    {
        await using var page = await fixture.OpenAsync("/components/radio-group");
        await BrowserAssertions.AssertComponentPageAsync(page, "Radio Group", "radio-group");

        var demo = page.Page.Locator(".bc-radio-group-demo");
        var groups = demo.Locator("[data-slot=radio-group]");
        Assert.Equal(2, await groups.CountAsync());
        var favoriteNote = demo.Locator(".bc-radio-group-demo-note").First;

        // Vertical pet group: cats is selected and is the roving tab stop.
        var pets = groups.Nth(0);
        await page.ExpectAttributeAsync(pets, "role", "radiogroup");
        await page.ExpectAttributeAsync(pets, "aria-orientation", "vertical");
        await page.ExpectAttributeAsync(pets, "data-orientation", "vertical");
        await page.ExpectAttributeAsync(pets, "aria-labelledby", await pets.Locator("[data-slot=radio-group-label]").GetAttributeAsync("id"));
        await page.ExpectAttributeAsync(pets, "aria-describedby", await pets.Locator("[data-slot=radio-group-description]").GetAttributeAsync("id"));
        var itemRoots = pets.Locator("[data-slot=radio-group-item]");
        Assert.Equal(3, await itemRoots.CountAsync());
        var dogs = itemRoots.Nth(0);
        var cats = itemRoots.Nth(1);
        var dragons = itemRoots.Nth(2);
        var dogsInput = pets.Locator("#bc-pet-dogs-input");
        var catsInput = pets.Locator("#bc-pet-cats-input");
        var dragonsInput = pets.Locator("#bc-pet-dragons-input");
        await BrowserAssertions.ExpectTextAsync(favoriteNote, "Favorite: cats", "favorite note");
        await page.ExpectAttributeAsync(cats, "data-checked", "");
        await page.ExpectAttributeAsync(dogs, "data-checked", null);
        await page.ExpectAttributeAsync(dragons, "data-checked", null);
        await BrowserAssertions.ExpectCheckedAsync(catsInput, true, "cats input");
        await BrowserAssertions.ExpectCheckedAsync(dogsInput, false, "dogs input");
        await BrowserAssertions.ExpectCheckedAsync(dragonsInput, false, "dragons input");
        await page.ExpectAttributeAsync(catsInput, "tabindex", "0");
        await page.ExpectAttributeAsync(dogsInput, "tabindex", "-1");
        await page.ExpectAttributeAsync(dragonsInput, "tabindex", "-1");
        Assert.Equal(1, await cats.Locator("[data-slot=radio-group-item-indicator]").CountAsync());
        Assert.Equal(0, await dogs.Locator("[data-slot=radio-group-item-indicator]").CountAsync());

        // ArrowDown from cats selects and focuses dragons; the tab stop and readout follow.
        await catsInput.FocusAsync();
        await page.PressAsync("ArrowDown");
        await page.ExpectFocusedAsync("#bc-pet-dragons-input");
        await page.ExpectAttributeAsync(dragons, "data-checked", "");
        await page.ExpectAttributeAsync(cats, "data-checked", null);
        await page.ExpectAttributeAsync(dogs, "data-checked", null);
        await BrowserAssertions.ExpectCheckedAsync(dragonsInput, true, "dragons input");
        await BrowserAssertions.ExpectCheckedAsync(catsInput, false, "cats input");
        await page.ExpectAttributeAsync(dragonsInput, "tabindex", "0");
        await page.ExpectAttributeAsync(catsInput, "tabindex", "-1");
        await page.ExpectAttributeAsync(dogsInput, "tabindex", "-1");
        await BrowserAssertions.ExpectTextAsync(favoriteNote, "Favorite: dragons", "favorite note");
        Assert.Equal(1, await dragons.Locator("[data-slot=radio-group-item-indicator]").CountAsync());
        Assert.Equal(0, await cats.Locator("[data-slot=radio-group-item-indicator]").CountAsync());

        // ArrowDown wraps around to the first item (dogs).
        await page.PressAsync("ArrowDown");
        await page.ExpectFocusedAsync("#bc-pet-dogs-input");
        await page.ExpectAttributeAsync(dogs, "data-checked", "");
        await page.ExpectAttributeAsync(dragons, "data-checked", null);
        await BrowserAssertions.ExpectCheckedAsync(dogsInput, true, "dogs input");
        await page.ExpectAttributeAsync(dogsInput, "tabindex", "0");
        await page.ExpectAttributeAsync(dragonsInput, "tabindex", "-1");
        await BrowserAssertions.ExpectTextAsync(favoriteNote, "Favorite: dogs", "favorite note");

        // Horizontal size group skips the disabled large item while moving right.
        var sizes = groups.Nth(1);
        await page.ExpectAttributeAsync(sizes, "aria-orientation", "horizontal");
        await page.ExpectAttributeAsync(sizes, "data-orientation", "horizontal");
        var sizeRoots = sizes.Locator("[data-slot=radio-group-item]");
        Assert.Equal(3, await sizeRoots.CountAsync());
        var smallRoot = sizeRoots.Nth(0);
        var mediumRoot = sizeRoots.Nth(1);
        var largeRoot = sizeRoots.Nth(2);
        var smallInput = sizes.Locator("#bc-size-small-input");
        var mediumInput = sizes.Locator("#bc-size-medium-input");
        var largeInput = sizes.Locator("#bc-size-large-input");
        await page.ExpectAttributeAsync(smallRoot, "data-checked", "");
        await BrowserAssertions.ExpectCheckedAsync(smallInput, true, "small input");
        await page.ExpectAttributeAsync(smallInput, "tabindex", "0");

        await page.ExpectAttributeAsync(largeRoot, "data-disabled", "");
        Assert.True(await largeInput.IsDisabledAsync());
        await BrowserAssertions.ExpectCheckedAsync(largeInput, false, "large input");
        await page.ExpectAttributeAsync(largeRoot, "data-checked", null);

        await smallInput.FocusAsync();
        await page.PressAsync("ArrowRight");
        await page.ExpectFocusedAsync("#bc-size-medium-input");
        await page.ExpectAttributeAsync(mediumRoot, "data-checked", "");
        await page.ExpectAttributeAsync(smallRoot, "data-checked", null);
        await BrowserAssertions.ExpectCheckedAsync(mediumInput, true, "medium input");
        await BrowserAssertions.ExpectCheckedAsync(smallInput, false, "small input");
        await page.ExpectAttributeAsync(mediumInput, "tabindex", "0");
        await page.ExpectAttributeAsync(smallInput, "tabindex", "-1");

        // ArrowRight from medium skips the disabled large item and wraps to small.
        await page.PressAsync("ArrowRight");
        await page.ExpectFocusedAsync("#bc-size-small-input");
        await page.ExpectAttributeAsync(smallRoot, "data-checked", "");
        await page.ExpectAttributeAsync(mediumRoot, "data-checked", null);
        await page.ExpectAttributeAsync(largeRoot, "data-checked", null);
        await BrowserAssertions.ExpectCheckedAsync(smallInput, true, "small input");
        await BrowserAssertions.ExpectCheckedAsync(largeInput, false, "large input");
        await page.ExpectAttributeAsync(smallInput, "tabindex", "0");

        page.AssertNoErrors();
    }
}
