using Microsoft.Playwright;
using Xunit;

namespace NetWasm.UI.BareComponents.BrowserTests;

/// <summary>
/// Forms / CheckboxGroup: the select-all checkbox reflects some/all/none (indeterminate while
/// some items are checked), toggles the whole group none -> all and all -> none, and individual
/// items update the shared value readout; a disabled group ignores clicks.
/// </summary>
[Collection("Browser")]
public sealed class CheckboxGroupBrowserTests
{
    private readonly SiteFixture fixture;

    public CheckboxGroupBrowserTests(SiteFixture fixture)
    {
        this.fixture = fixture;
    }

    [Fact]
    public async Task Select_all_reflects_indeterminate_and_item_values_update()
    {
        await using var page = await fixture.OpenAsync("/components/checkbox-group");
        await BrowserAssertions.AssertComponentPageAsync(page, "Checkbox Group", "checkbox-group");

        var demo = page.Page.Locator(".bc-checkbox-group-demo");
        var groups = demo.Locator("[data-slot=checkbox-group]");
        Assert.Equal(2, await groups.CountAsync());
        var group = groups.Nth(0);
        var note = demo.Locator(".bc-checkbox-group-demo-note").First;

        var selectAll = group.Locator("[data-slot=checkbox-group-select-all]");
        var selectAllControl = selectAll.Locator("[data-slot=checkbox-control]");
        var selectAllInput = selectAll.Locator("input[data-slot=checkbox-input]");
        var itemRoots = group.Locator("[data-slot=checkbox]");
        Assert.Equal(3, await itemRoots.CountAsync());
        var appleInput = group.Locator("#bc-fruit-apple");
        var bananaInput = group.Locator("#bc-fruit-banana");
        var cherryInput = group.Locator("#bc-fruit-cherry");

        // Starts with banana alone: the select-all checkbox is indeterminate.
        var groupLabel = group.Locator("[data-slot=checkbox-group-label]");
        var groupLabelId = await groupLabel.GetAttributeAsync("id");
        Assert.False(string.IsNullOrEmpty(groupLabelId));
        await page.ExpectAttributeAsync(group, "aria-labelledby", groupLabelId);
        await page.ExpectAttributeAsync(group, "aria-describedby", await group.Locator("[data-slot=checkbox-group-description]").GetAttributeAsync("id"));
        await BrowserAssertions.ExpectTextContainsAsync(note, "Selected: banana.", "group note");
        await page.ExpectAttributeAsync(selectAll, "data-indeterminate", "");
        await page.ExpectAttributeAsync(selectAll, "data-checked", null);
        await page.ExpectAttributeAsync(selectAll, "data-unchecked", null);
        await BrowserAssertions.ExpectCheckedAsync(selectAllInput, false, "select all input");
        Assert.True(await selectAllInput.EvaluateAsync<bool>("el => el.indeterminate"));
        await page.ExpectAttributeAsync(itemRoots.Nth(0), "data-unchecked", "");
        await page.ExpectAttributeAsync(itemRoots.Nth(1), "data-checked", "");
        await page.ExpectAttributeAsync(itemRoots.Nth(2), "data-unchecked", "");
        await BrowserAssertions.ExpectCheckedAsync(appleInput, false, "apple input");
        await BrowserAssertions.ExpectCheckedAsync(bananaInput, true, "banana input");
        await BrowserAssertions.ExpectCheckedAsync(cherryInput, false, "cherry input");

        // Select all: checks every item (indeterminate clears, the select-all is checked).
        await page.ClickAsync(selectAllControl);
        await page.ExpectAttributeAsync(selectAll, "data-checked", "");
        await page.ExpectAttributeAsync(selectAll, "data-indeterminate", null);
        await page.ExpectAttributeAsync(selectAll, "data-unchecked", null);
        await BrowserAssertions.ExpectCheckedAsync(selectAllInput, true, "select all input");
        Assert.False(await selectAllInput.EvaluateAsync<bool>("el => el.indeterminate"));
        for (var i = 0; i < 3; i++)
        {
            await page.ExpectAttributeAsync(itemRoots.Nth(i), "data-checked", "");
            await page.ExpectAttributeAsync(itemRoots.Nth(i), "data-unchecked", null);
        }

        await BrowserAssertions.ExpectCheckedAsync(appleInput, true, "apple input");
        await BrowserAssertions.ExpectCheckedAsync(bananaInput, true, "banana input");
        await BrowserAssertions.ExpectCheckedAsync(cherryInput, true, "cherry input");
        await BrowserAssertions.ExpectTextContainsAsync(note, "Selected: banana, apple, cherry.", "group note");

        // Select all again: clears every item and the select-all checkbox is unchecked.
        await page.ClickAsync(selectAllControl);
        await page.ExpectAttributeAsync(selectAll, "data-unchecked", "");
        await page.ExpectAttributeAsync(selectAll, "data-checked", null);
        await page.ExpectAttributeAsync(selectAll, "data-indeterminate", null);
        await BrowserAssertions.ExpectCheckedAsync(selectAllInput, false, "select all input");
        Assert.False(await selectAllInput.EvaluateAsync<bool>("el => el.indeterminate"));
        for (var i = 0; i < 3; i++)
        {
            await page.ExpectAttributeAsync(itemRoots.Nth(i), "data-unchecked", "");
            await page.ExpectAttributeAsync(itemRoots.Nth(i), "data-checked", null);
        }

        await BrowserAssertions.ExpectCheckedAsync(appleInput, false, "apple input");
        await BrowserAssertions.ExpectCheckedAsync(bananaInput, false, "banana input");
        await BrowserAssertions.ExpectCheckedAsync(cherryInput, false, "cherry input");
        await BrowserAssertions.ExpectTextContainsAsync(note, "Selected: none.", "group note");

        // Checking one item makes the select-all indeterminate again and updates the readout.
        var bananaControl = itemRoots.Nth(1).Locator("[data-slot=checkbox-control]");
        await page.ClickAsync(bananaControl);
        await page.ExpectAttributeAsync(selectAll, "data-indeterminate", "");
        await page.ExpectAttributeAsync(selectAll, "data-checked", null);
        await page.ExpectAttributeAsync(selectAll, "data-unchecked", null);
        await BrowserAssertions.ExpectCheckedAsync(selectAllInput, false, "select all input");
        Assert.True(await selectAllInput.EvaluateAsync<bool>("el => el.indeterminate"));
        await page.ExpectAttributeAsync(itemRoots.Nth(1), "data-checked", "");
        await BrowserAssertions.ExpectCheckedAsync(bananaInput, true, "banana input");
        await BrowserAssertions.ExpectTextContainsAsync(note, "Selected: banana.", "group note");

        // The disabled group publishes data-disabled and ignores a forced click.
        var lockedGroup = groups.Nth(1);
        await page.ExpectAttributeAsync(lockedGroup, "data-disabled", "");
        await page.ExpectAttributeAsync(lockedGroup, "aria-disabled", "true");
        var lockedRoots = lockedGroup.Locator("[data-slot=checkbox]");
        Assert.Equal(2, await lockedRoots.CountAsync());
        var cheeseInput = lockedGroup.Locator("#bc-topping-cheese");
        Assert.True(await cheeseInput.IsDisabledAsync());
        await page.ExpectAttributeAsync(lockedRoots.Nth(0), "data-checked", "");
        await BrowserAssertions.ExpectCheckedAsync(cheeseInput, true, "cheese input");
        var cheeseControl = lockedRoots.Nth(0).Locator("[data-slot=checkbox-control]");
        await page.ClickAsync(cheeseControl);
        await page.ExpectAttributeAsync(lockedRoots.Nth(0), "data-checked", "");
        await BrowserAssertions.ExpectCheckedAsync(cheeseInput, true, "cheese input");

        page.AssertNoErrors();
    }
}
