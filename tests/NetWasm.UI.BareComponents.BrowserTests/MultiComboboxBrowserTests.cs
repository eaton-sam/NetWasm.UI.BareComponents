using Microsoft.Playwright;
using Xunit;

namespace NetWasm.UI.BareComponents.BrowserTests;

/// <summary>
/// Navigation / MultiCombobox: picking an option with Enter adds a chip and keeps the list open,
/// a chip's remove button deletes its value and returns focus to the input, Backspace in an
/// empty input removes the last value, disabled options are inert, and the empty message shows
/// while nothing matches.
/// </summary>
[Collection("Browser")]
public sealed class MultiComboboxBrowserTests
{
    private readonly SiteFixture fixture;

    public MultiComboboxBrowserTests(SiteFixture fixture)
    {
        this.fixture = fixture;
    }

    [Fact]
    public async Task Enter_adds_chip_chip_remove_deletes_backspace_removes_last()
    {
        await using var page = await fixture.OpenAsync("/components/multi-combobox");
        await BrowserAssertions.AssertComponentPageAsync(page, "MultiCombobox", "multi-combobox");

        const string inputSelector = ".bc-multi-combobox-demo [data-slot=multi-combobox-input]";
        var demo = page.Page.Locator(".bc-multi-combobox-demo");
        var roots = demo.Locator("[data-slot=multi-combobox]");
        Assert.Equal(1, await roots.CountAsync());
        var root = roots.First;
        var label = demo.Locator("[data-slot=multi-combobox-label]");
        var chips = demo.Locator("[data-slot=multi-combobox-chips]");
        var input = demo.Locator("[data-slot=multi-combobox-input]");
        var content = demo.Locator("[data-slot=multi-combobox-content]");
        var items = demo.Locator("[data-slot=multi-combobox-item]");
        var empty = demo.Locator("[data-slot=multi-combobox-empty]");
        var note = demo.Locator(".bc-multi-combobox-demo-note");

        // Initial state: one C# chip, closed listbox with the unfiltered option list.
        await page.ExpectAttributeAsync(root, "data-state", "closed");
        await page.ExpectAttributeAsync(label, "for", await input.GetAttributeAsync("id"));
        await page.ExpectAttributeAsync(content, "aria-labelledby", await label.GetAttributeAsync("id"));
        await page.ExpectAttributeAsync(input, "role", "combobox");
        await page.ExpectAttributeAsync(input, "aria-autocomplete", "list");
        await page.ExpectAttributeAsync(input, "aria-expanded", "false");
        await page.ExpectAttributeAsync(input, "data-state", "closed");
        await page.ExpectAttributeAsync(input, "aria-activedescendant", null);
        await page.ExpectAttributeAsync(input, "aria-controls", await content.GetAttributeAsync("id"));
        await BrowserAssertions.ExpectInputValueAsync(input, "", "multi combobox input");
        await page.ExpectAttributeAsync(content, "role", "listbox");
        await page.ExpectAttributeAsync(content, "aria-multiselectable", "true");
        await page.ExpectAttributeAsync(content, "data-state", "closed");
        await page.ExpectAttributeAsync(content, "popover", "manual");
        Assert.False(
            await content.EvaluateAsync<bool>("el => el.matches(':popover-open')"),
            "Expected the multi combobox list popover to start closed.");

        await page.ExpectAttributeAsync(chips, "data-slot", "multi-combobox-chips");
        var chipList = demo.Locator("[data-slot=multi-combobox-chip]");
        Assert.Equal(1, await chipList.CountAsync());
        var csChip = demo.Locator("[data-slot=multi-combobox-chip][data-slot-value=cs]");
        await page.ExpectAttributeAsync(csChip, "data-value", "cs");
        await BrowserAssertions.ExpectTextContainsAsync(csChip, "C#", "C# chip");
        var csRemove = csChip.Locator("[data-slot=multi-combobox-chip-remove]");
        await page.ExpectAttributeAsync(csRemove, "type", "button");
        await page.ExpectAttributeAsync(csRemove, "aria-label", "Remove C#");

        Assert.Equal(5, await items.CountAsync());
        var cs = demo.Locator("[data-slot=multi-combobox-item][data-slot-value=cs]");
        var fs = demo.Locator("[data-slot=multi-combobox-item][data-slot-value=fs]");
        var go = demo.Locator("[data-slot=multi-combobox-item][data-slot-value=go]");
        var rust = demo.Locator("[data-slot=multi-combobox-item][data-slot-value=rs]");
        var ts = demo.Locator("[data-slot=multi-combobox-item][data-slot-value=ts]");
        await page.ExpectAttributeAsync(cs, "role", "option");
        await page.ExpectAttributeAsync(cs, "aria-selected", "true");
        await page.ExpectAttributeAsync(cs, "data-state", "checked");
        foreach (var option in new[] { go, rust, ts })
        {
            await page.ExpectAttributeAsync(option, "aria-selected", "false");
            await page.ExpectAttributeAsync(option, "data-state", "unchecked");
        }

        await page.ExpectAttributeAsync(fs, "aria-selected", "false");
        await page.ExpectAttributeAsync(fs, "data-state", "unchecked");
        await page.ExpectAttributeAsync(fs, "aria-disabled", "true");
        await page.ExpectAttributeAsync(fs, "data-disabled", "");
        await page.ExpectAttributeAsync(empty, "hidden", "");
        await BrowserAssertions.ExpectTextContainsAsync(note, "Values: C#.", "multi combobox note");

        // Clicking the input opens the list on the first enabled option (C#).
        await page.ClickAsync(input);
        await page.ExpectAttributeAsync(input, "aria-expanded", "true");
        await page.ExpectAttributeAsync(input, "data-state", "open");
        await page.ExpectAttributeAsync(root, "data-state", "open");
        await page.ExpectAttributeAsync(content, "data-state", "open");
        Assert.True(
            await content.EvaluateAsync<bool>("el => el.matches(':popover-open')"),
            "Expected the multi combobox list popover to be open.");
        await page.ExpectAttributeAsync(cs, "data-highlighted", "");
        await page.ExpectAttributeAsync(input, "aria-activedescendant", await cs.GetAttributeAsync("id"));
        await BrowserAssertions.ExpectFocusedAsync(page, input, "input after clicking it");

        // The disabled F# option is inert: clicking it adds no chip and keeps the list open.
        await page.ClickAsync(fs, new LocatorClickOptions { Force = true });
        await page.ExpectAttributeAsync(input, "aria-expanded", "true");
        await page.ExpectAttributeAsync(content, "data-state", "open");
        await page.ExpectAttributeAsync(fs, "aria-selected", "false");
        await page.ExpectAttributeAsync(fs, "data-state", "unchecked");
        Assert.Equal(1, await chipList.CountAsync());
        await BrowserAssertions.ExpectTextContainsAsync(note, "Values: C#.", "multi combobox note");
        await BrowserAssertions.ExpectFocusedAsync(page, input, "input after clicking the disabled option");

        // Typing filters to Go; Enter adds it as a chip, empties the input and keeps the list open.
        await page.TypeAsync(inputSelector, "g");
        await page.ExpectAttributeAsync(input, "aria-expanded", "true");
        await page.ExpectAttributeAsync(content, "data-state", "open");
        await BrowserAssertions.ExpectInputValueAsync(input, "g", "multi combobox query");
        Assert.Equal(1, await items.CountAsync());
        await BrowserAssertions.ExpectTextAsync(go, "Go", "filtered Go option");
        await page.ExpectAttributeAsync(go, "data-highlighted", "");
        await page.PressAsync("Enter");
        await BrowserAssertions.ExpectInputValueAsync(input, "", "multi combobox input after Enter");
        await page.ExpectAttributeAsync(input, "aria-expanded", "true");
        await page.ExpectAttributeAsync(content, "data-state", "open");
        Assert.Equal(5, await items.CountAsync());
        Assert.Equal(2, await chipList.CountAsync());
        await page.ExpectAttributeAsync(csChip, "data-slot-value", "cs");
        var goChip = demo.Locator("[data-slot=multi-combobox-chip][data-slot-value=go]");
        await page.ExpectAttributeAsync(goChip, "data-value", "go");
        await BrowserAssertions.ExpectTextContainsAsync(goChip, "Go", "Go chip");
        await page.ExpectAttributeAsync(
            goChip.Locator("[data-slot=multi-combobox-chip-remove]"),
            "aria-label",
            "Remove Go");
        await page.ExpectAttributeAsync(cs, "aria-selected", "true");
        await page.ExpectAttributeAsync(cs, "data-state", "checked");
        await page.ExpectAttributeAsync(go, "aria-selected", "true");
        await page.ExpectAttributeAsync(go, "data-state", "checked");
        await page.ExpectAttributeAsync(go, "data-highlighted", "");
        await page.ExpectAttributeAsync(input, "aria-activedescendant", await go.GetAttributeAsync("id"));
        await BrowserAssertions.ExpectFocusedAsync(page, input, "input after Enter adds a chip");
        await BrowserAssertions.ExpectTextContainsAsync(note, "Values: C#, Go.", "multi combobox note");

        // Backspace in the empty input removes the last value (Go), leaving C#.
        await page.PressAsync("Backspace");
        Assert.Equal(1, await chipList.CountAsync());
        await page.ExpectAttributeAsync(csChip, "data-slot-value", "cs");
        await page.ExpectAttributeAsync(go, "aria-selected", "false");
        await page.ExpectAttributeAsync(go, "data-state", "unchecked");
        await page.ExpectAttributeAsync(cs, "aria-selected", "true");
        await BrowserAssertions.ExpectInputValueAsync(input, "", "multi combobox input after Backspace");
        await BrowserAssertions.ExpectTextContainsAsync(note, "Values: C#.", "multi combobox note");
        await BrowserAssertions.ExpectFocusedAsync(page, input, "input after Backspace removes a chip");

        // A chip's remove button deletes its value, keeps focus in the input and the list open.
        await page.ClickAsync(csRemove);
        Assert.Equal(0, await chipList.CountAsync());
        await page.ExpectAttributeAsync(cs, "aria-selected", "false");
        await page.ExpectAttributeAsync(cs, "data-state", "unchecked");
        await page.ExpectAttributeAsync(input, "aria-expanded", "true");
        await page.ExpectAttributeAsync(content, "data-state", "open");
        await BrowserAssertions.ExpectInputValueAsync(input, "", "multi combobox input after chip remove");
        await BrowserAssertions.ExpectTextContainsAsync(note, "Values: (none).", "multi combobox note");
        await BrowserAssertions.ExpectFocusedAsync(page, input, "input after chip remove");

        // Backspace with no values left changes nothing.
        await page.PressAsync("Backspace");
        Assert.Equal(0, await chipList.CountAsync());
        await BrowserAssertions.ExpectTextContainsAsync(note, "Values: (none).", "multi combobox note");

        // The empty message appears while nothing matches; Escape closes then clears.
        await page.TypeAsync(inputSelector, "zzz");
        await page.ExpectAttributeAsync(input, "aria-expanded", "true");
        await page.ExpectAttributeAsync(content, "data-state", "open");
        Assert.Equal(0, await items.CountAsync());
        await page.ExpectAttributeAsync(empty, "hidden", null);
        await page.ExpectAttributeAsync(input, "aria-activedescendant", null);
        Assert.True(await empty.IsVisibleAsync(), "Expected the multi combobox empty message to be visible.");
        await BrowserAssertions.ExpectTextAsync(empty, "No language matches your search", "multi combobox empty");
        await page.PressAsync("Escape");
        await page.ExpectAttributeAsync(input, "aria-expanded", "false");
        await page.ExpectAttributeAsync(content, "data-state", "closed");
        await BrowserAssertions.ExpectInputValueAsync(input, "zzz", "multi combobox input after closing the list");
        await page.PressAsync("Escape");
        await BrowserAssertions.ExpectInputValueAsync(input, "", "multi combobox input after the second Escape");

        page.AssertNoErrors();
    }
}
