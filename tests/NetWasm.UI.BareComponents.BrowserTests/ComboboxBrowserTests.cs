using Microsoft.Playwright;
using Xunit;

namespace NetWasm.UI.BareComponents.BrowserTests;

/// <summary>
/// Navigation / Combobox: typing filters the caller-rendered options and opens the listbox,
/// arrow keys move the highlighted option skipping the disabled one, Enter picks, Escape closes
/// the list and then clears the input and value, the empty message shows while nothing matches,
/// and a disabled option cannot be picked.
/// </summary>
[Collection("Browser")]
public sealed class ComboboxBrowserTests
{
    private readonly SiteFixture fixture;

    public ComboboxBrowserTests(SiteFixture fixture)
    {
        this.fixture = fixture;
    }

    [Fact]
    public async Task Typing_filters_enter_picks_escape_clears_empty_message_and_disabled_skipped()
    {
        await using var page = await fixture.OpenAsync("/components/combobox");
        await BrowserAssertions.AssertComponentPageAsync(page, "Combobox", "combobox");

        const string inputSelector = ".bc-combobox-demo [data-slot=combobox-input]";
        var demo = page.Page.Locator(".bc-combobox-demo");
        var roots = demo.Locator("[data-slot=combobox]");
        Assert.Equal(1, await roots.CountAsync());
        var root = roots.First;
        var label = demo.Locator("[data-slot=combobox-label]");
        var input = demo.Locator("[data-slot=combobox-input]");
        var content = demo.Locator("[data-slot=combobox-content]");
        var empty = demo.Locator("[data-slot=combobox-empty]");
        var note = demo.Locator(".bc-combobox-demo-note");

        // Initial closed state: label, input, listbox and the unfiltered option list.
        await page.ExpectAttributeAsync(root, "data-state", "closed");
        await page.ExpectAttributeAsync(label, "for", await input.GetAttributeAsync("id"));
        await page.ExpectAttributeAsync(content, "aria-labelledby", await label.GetAttributeAsync("id"));
        await page.ExpectAttributeAsync(input, "type", "text");
        await page.ExpectAttributeAsync(input, "role", "combobox");
        await page.ExpectAttributeAsync(input, "aria-autocomplete", "list");
        await page.ExpectAttributeAsync(input, "aria-expanded", "false");
        await page.ExpectAttributeAsync(input, "data-state", "closed");
        await page.ExpectAttributeAsync(input, "autocomplete", "off");
        await page.ExpectAttributeAsync(input, "aria-activedescendant", null);
        await page.ExpectAttributeAsync(input, "aria-controls", await content.GetAttributeAsync("id"));
        await BrowserAssertions.ExpectInputValueAsync(input, "", "combobox input");
        await page.ExpectAttributeAsync(content, "role", "listbox");
        await page.ExpectAttributeAsync(content, "data-state", "closed");
        await page.ExpectAttributeAsync(content, "popover", "manual");
        Assert.False(
            await content.EvaluateAsync<bool>("el => el.matches(':popover-open')"),
            "Expected the combobox list popover to start closed.");

        var items = demo.Locator("[data-slot=combobox-item]");
        Assert.Equal(5, await items.CountAsync());
        var rawTexts = await items.AllTextContentsAsync();
        var texts = new string[rawTexts.Count];
        for (var i = 0; i < rawTexts.Count; i++)
        {
            texts[i] = rawTexts[i].Trim();
        }

        Assert.Equal(new[] { "C#", "F#", "Go", "Rust", "TypeScript" }, texts);
        foreach (var item in new[] { "cs", "go", "rs", "ts" })
        {
            var option = demo.Locator("[data-slot=combobox-item][data-slot-value=" + item + "]");
            await page.ExpectAttributeAsync(option, "role", "option");
            await page.ExpectAttributeAsync(option, "aria-selected", "false");
            await page.ExpectAttributeAsync(option, "data-state", "unchecked");
            await page.ExpectAttributeAsync(option, "data-disabled", null);
            await page.ExpectAttributeAsync(option, "data-highlighted", null);
        }

        var fs = demo.Locator("[data-slot=combobox-item][data-slot-value=fs]");
        await page.ExpectAttributeAsync(fs, "aria-disabled", "true");
        await page.ExpectAttributeAsync(fs, "data-disabled", "");
        await page.ExpectAttributeAsync(empty, "hidden", "");
        await page.ExpectAttributeAsync(empty, "data-slot", "combobox-empty");
        await BrowserAssertions.ExpectTextAsync(empty, "No language matches your search", "combobox empty");
        await BrowserAssertions.ExpectTextContainsAsync(note, "Value: (none).", "combobox note");

        // Typing filters the options and opens the list on the first match.
        await page.TypeAsync(inputSelector, "r");
        await page.ExpectAttributeAsync(input, "aria-expanded", "true");
        await page.ExpectAttributeAsync(input, "data-state", "open");
        await page.ExpectAttributeAsync(root, "data-state", "open");
        await page.ExpectAttributeAsync(content, "data-state", "open");
        Assert.True(
            await content.EvaluateAsync<bool>("el => el.matches(':popover-open')"),
            "Expected the combobox list popover to be open after typing.");
        await BrowserAssertions.ExpectInputValueAsync(input, "r", "combobox input");
        Assert.Equal(2, await items.CountAsync());
        var rust = demo.Locator("[data-slot=combobox-item][data-slot-value=rs]");
        var typeScript = demo.Locator("[data-slot=combobox-item][data-slot-value=ts]");
        await BrowserAssertions.ExpectTextAsync(rust, "Rust", "filtered Rust option");
        await BrowserAssertions.ExpectTextAsync(typeScript, "TypeScript", "filtered TypeScript option");
        await page.ExpectAttributeAsync(rust, "data-highlighted", "");
        await page.ExpectAttributeAsync(typeScript, "data-highlighted", null);
        await page.ExpectAttributeAsync(input, "aria-activedescendant", await rust.GetAttributeAsync("id"));
        await page.ExpectAttributeAsync(empty, "hidden", "");
        await BrowserAssertions.ExpectFocusedAsync(page, input, "input stays focused while filtering");
        await BrowserAssertions.ExpectTextContainsAsync(note, "Value: (none).", "combobox note");

        // Arrow keys move the highlighted option; Enter picks it, puts its text in the input
        // and closes the list, with focus still in the input.
        await page.PressAsync("ArrowDown");
        await page.ExpectAttributeAsync(typeScript, "data-highlighted", "");
        await page.ExpectAttributeAsync(rust, "data-highlighted", null);
        await page.ExpectAttributeAsync(input, "aria-activedescendant", await typeScript.GetAttributeAsync("id"));
        await page.PressAsync("ArrowUp");
        await page.ExpectAttributeAsync(rust, "data-highlighted", "");
        await page.ExpectAttributeAsync(typeScript, "data-highlighted", null);
        await page.ExpectAttributeAsync(input, "aria-activedescendant", await rust.GetAttributeAsync("id"));

        await page.PressAsync("Enter");
        await page.ExpectAttributeAsync(input, "aria-expanded", "false");
        await page.ExpectAttributeAsync(input, "data-state", "closed");
        await page.ExpectAttributeAsync(content, "data-state", "closed");
        Assert.False(
            await content.EvaluateAsync<bool>("el => el.matches(':popover-open')"),
            "Expected the combobox list popover to close after picking.");
        await page.ExpectAttributeAsync(input, "aria-activedescendant", null);
        await BrowserAssertions.ExpectInputValueAsync(input, "Rust", "combobox input after picking");
        await BrowserAssertions.ExpectFocusedAsync(page, input, "input after picking");
        await BrowserAssertions.ExpectTextContainsAsync(note, "Value: Rust.", "combobox note");
        Assert.Equal(1, await items.CountAsync());
        await page.ExpectAttributeAsync(rust, "aria-selected", "true");
        await page.ExpectAttributeAsync(rust, "data-state", "checked");

        // Escape on the closed input clears the text and the value.
        await page.PressAsync("Escape");
        await BrowserAssertions.ExpectInputValueAsync(input, "", "combobox input after Escape clears");
        await BrowserAssertions.ExpectTextContainsAsync(note, "Value: (none).", "combobox note");
        Assert.Equal(5, await items.CountAsync());
        await page.ExpectAttributeAsync(rust, "aria-selected", "false");
        await page.ExpectAttributeAsync(rust, "data-state", "unchecked");
        await BrowserAssertions.ExpectFocusedAsync(page, input, "input after Escape clears");

        // Typing "g" opens the list with only Go; Escape first closes the list (keeping the
        // text), a second Escape empties the input.
        await page.TypeAsync(inputSelector, "g");
        await page.ExpectAttributeAsync(input, "aria-expanded", "true");
        await page.ExpectAttributeAsync(content, "data-state", "open");
        Assert.Equal(1, await items.CountAsync());
        var go = demo.Locator("[data-slot=combobox-item][data-slot-value=go]");
        await BrowserAssertions.ExpectTextAsync(go, "Go", "filtered Go option");
        await page.ExpectAttributeAsync(go, "data-highlighted", "");
        await page.PressAsync("Escape");
        await page.ExpectAttributeAsync(input, "aria-expanded", "false");
        await page.ExpectAttributeAsync(content, "data-state", "closed");
        await BrowserAssertions.ExpectInputValueAsync(input, "g", "combobox input after closing the list");
        await BrowserAssertions.ExpectTextContainsAsync(note, "Value: (none).", "combobox note");
        await page.PressAsync("Escape");
        await BrowserAssertions.ExpectInputValueAsync(input, "", "combobox input after the second Escape");
        await BrowserAssertions.ExpectTextContainsAsync(note, "Value: (none).", "combobox note");

        // The empty message appears (and the list stays open) when nothing matches.
        await page.TypeAsync(inputSelector, "zzz");
        await page.ExpectAttributeAsync(input, "aria-expanded", "true");
        await page.ExpectAttributeAsync(content, "data-state", "open");
        Assert.Equal(0, await items.CountAsync());
        await page.ExpectAttributeAsync(empty, "hidden", null);
        await page.ExpectAttributeAsync(input, "aria-activedescendant", null);
        Assert.True(await empty.IsVisibleAsync(), "Expected the combobox empty message to be visible.");
        await BrowserAssertions.ExpectTextAsync(empty, "No language matches your search", "combobox empty");
        await page.PressAsync("Escape");
        await page.ExpectAttributeAsync(content, "data-state", "closed");
        await page.PressAsync("Escape");
        await BrowserAssertions.ExpectInputValueAsync(input, "", "combobox input after clearing the empty query");

        // ArrowDown opens on C#, ArrowDown skips the disabled F# to Go; the disabled option
        // cannot be picked by a click, while Go can.
        await input.FocusAsync();
        await page.PressAsync("ArrowDown");
        await page.ExpectAttributeAsync(input, "aria-expanded", "true");
        await page.ExpectAttributeAsync(content, "data-state", "open");
        Assert.Equal(5, await items.CountAsync());
        var cs = demo.Locator("[data-slot=combobox-item][data-slot-value=cs]");
        await page.ExpectAttributeAsync(cs, "data-highlighted", "");
        await page.ExpectAttributeAsync(fs, "data-highlighted", null);
        await page.ExpectAttributeAsync(input, "aria-activedescendant", await cs.GetAttributeAsync("id"));
        await page.PressAsync("ArrowDown");
        await page.ExpectAttributeAsync(go, "data-highlighted", "");
        await page.ExpectAttributeAsync(fs, "data-highlighted", null);
        await page.ExpectAttributeAsync(cs, "data-highlighted", null);
        await page.ExpectAttributeAsync(input, "aria-activedescendant", await go.GetAttributeAsync("id"));

        await page.ClickAsync(fs, new LocatorClickOptions { Force = true });
        await page.ExpectAttributeAsync(input, "aria-expanded", "true");
        await page.ExpectAttributeAsync(content, "data-state", "open");
        await page.ExpectAttributeAsync(fs, "aria-selected", "false");
        await BrowserAssertions.ExpectInputValueAsync(input, "", "combobox input after clicking the disabled option");
        await BrowserAssertions.ExpectTextContainsAsync(note, "Value: (none).", "combobox note");

        await page.ClickAsync(go);
        await page.ExpectAttributeAsync(input, "aria-expanded", "false");
        await page.ExpectAttributeAsync(content, "data-state", "closed");
        await BrowserAssertions.ExpectInputValueAsync(input, "Go", "combobox input after clicking Go");
        await BrowserAssertions.ExpectFocusedAsync(page, input, "input after clicking an option");
        await BrowserAssertions.ExpectTextContainsAsync(note, "Value: Go.", "combobox note");
        Assert.Equal(1, await items.CountAsync());
        await page.ExpectAttributeAsync(go, "aria-selected", "true");
        await page.ExpectAttributeAsync(go, "data-state", "checked");

        page.AssertNoErrors();
    }
}
