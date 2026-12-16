using Microsoft.Playwright;
using Xunit;

namespace NetWasm.UI.BareComponents.BrowserTests;

/// <summary>
/// Navigation / Select: the trigger opens the listbox in the top layer, the arrow keys move
/// through the options (skipping the disabled one), typing on the open list and on the closed
/// trigger jumps by typeahead, Enter picks and closes, Escape closes without picking, and a
/// disabled option cannot be picked.
/// </summary>
[Collection("Browser")]
public sealed class SelectBrowserTests
{
    private readonly SiteFixture fixture;

    public SelectBrowserTests(SiteFixture fixture)
    {
        this.fixture = fixture;
    }

    [Fact]
    public async Task Opens_moves_picks_escape_typeahead_and_skips_disabled()
    {
        await using var page = await fixture.OpenAsync("/components/select");
        await BrowserAssertions.AssertComponentPageAsync(page, "Select", "select");

        var demo = page.Page.Locator(".bc-select-demo");
        var roots = demo.Locator("[data-slot=select]");
        Assert.Equal(1, await roots.CountAsync());
        var root = roots.First;
        var trigger = demo.Locator("[data-slot=select-trigger]");
        var value = demo.Locator("[data-slot=select-value]");
        var content = demo.Locator("[data-slot=select-content]");
        var items = demo.Locator("[data-slot=select-item]");
        var note = demo.Locator(".bc-select-demo-note");

        // Initial closed state, placeholder and the option list wiring.
        await page.ExpectAttributeAsync(root, "data-state", "closed");
        await page.ExpectAttributeAsync(trigger, "role", "combobox");
        await page.ExpectAttributeAsync(trigger, "aria-haspopup", "listbox");
        await page.ExpectAttributeAsync(trigger, "aria-expanded", "false");
        await page.ExpectAttributeAsync(trigger, "data-state", "closed");
        await page.ExpectAttributeAsync(trigger, "data-placeholder", "");
        await page.ExpectAttributeAsync(trigger, "aria-label", "Country");
        await BrowserAssertions.ExpectTextAsync(value, "Pick a country", "select value");
        await page.ExpectAttributeAsync(content, "role", "listbox");
        await page.ExpectAttributeAsync(content, "data-state", "closed");
        await page.ExpectAttributeAsync(trigger, "aria-controls", await content.GetAttributeAsync("id"));
        await page.ExpectAttributeAsync(content, "aria-labelledby", await trigger.GetAttributeAsync("id"));

        var group = demo.Locator("[data-slot=select-group]");
        await page.ExpectAttributeAsync(group, "role", "group");
        var label = demo.Locator("[data-slot=select-label]");
        await page.ExpectAttributeAsync(label, "id", await group.GetAttributeAsync("aria-labelledby"));
        await BrowserAssertions.ExpectTextAsync(label, "Nordic", "select group label");
        await page.ExpectAttributeAsync(demo.Locator("[data-slot=select-separator]"), "aria-hidden", "true");

        Assert.Equal(4, await items.CountAsync());
        var sweden = demo.Locator("[data-slot=select-item][data-slot-value=se]");
        var iceland = demo.Locator("[data-slot=select-item][data-slot-value=is]");
        var norway = demo.Locator("[data-slot=select-item][data-slot-value=no]");
        var unitedStates = demo.Locator("[data-slot=select-item][data-slot-value=us]");
        foreach (var item in new[] { sweden, norway, unitedStates })
        {
            await page.ExpectAttributeAsync(item, "role", "option");
            await page.ExpectAttributeAsync(item, "aria-selected", "false");
            await page.ExpectAttributeAsync(item, "data-state", "unchecked");
            await page.ExpectAttributeAsync(item, "data-disabled", null);
            await page.ExpectAttributeAsync(item, "data-highlighted", null);
        }

        await page.ExpectAttributeAsync(iceland, "aria-disabled", "true");
        await page.ExpectAttributeAsync(iceland, "data-disabled", "");
        await page.ExpectAttributeAsync(iceland, "aria-selected", "false");
        await BrowserAssertions.ExpectTextContainsAsync(note, "Selected: (none).", "select note");

        // Clicking the trigger opens the list and focuses the first enabled option.
        await page.ClickAsync(trigger);
        await page.ExpectAttributeAsync(trigger, "aria-expanded", "true");
        await page.ExpectAttributeAsync(trigger, "data-state", "open");
        await page.ExpectAttributeAsync(root, "data-state", "open");
        await page.ExpectAttributeAsync(content, "data-state", "open");
        Assert.True(
            await content.EvaluateAsync<bool>("el => el.matches(':popover-open')"),
            "Expected the select list popover to be open.");
        await page.ExpectAttributeAsync(sweden, "data-highlighted", "");
        await page.ExpectAttributeAsync(sweden, "tabindex", "0");
        await BrowserAssertions.ExpectFocusedAsync(page, sweden, "first enabled option after opening");

        // ArrowDown skips the disabled Iceland option and moves to Norway.
        await page.PressAsync("ArrowDown");
        await BrowserAssertions.ExpectFocusedAsync(page, norway, "Norway option after ArrowDown");
        await page.ExpectAttributeAsync(norway, "data-highlighted", "");
        await page.ExpectAttributeAsync(norway, "tabindex", "0");
        await page.ExpectAttributeAsync(sweden, "data-highlighted", null);
        await page.ExpectAttributeAsync(sweden, "tabindex", "-1");
        await page.ExpectAttributeAsync(iceland, "data-highlighted", null);
        await page.ExpectAttributeAsync(trigger, "aria-expanded", "true");

        // Escape closes without picking and returns focus to the trigger.
        await page.PressAsync("Escape");
        await page.ExpectAttributeAsync(trigger, "aria-expanded", "false");
        await page.ExpectAttributeAsync(trigger, "data-state", "closed");
        await page.ExpectAttributeAsync(root, "data-state", "closed");
        await page.ExpectAttributeAsync(content, "data-state", "closed");
        Assert.False(
            await content.EvaluateAsync<bool>("el => el.matches(':popover-open')"),
            "Expected the select list popover to be closed.");
        await BrowserAssertions.ExpectFocusedAsync(page, trigger, "trigger after Escape");
        await page.ExpectAttributeAsync(trigger, "data-placeholder", "");
        await BrowserAssertions.ExpectTextAsync(value, "Pick a country", "select value");
        await page.ExpectAttributeAsync(sweden, "aria-selected", "false");
        await page.ExpectAttributeAsync(norway, "aria-selected", "false");
        await BrowserAssertions.ExpectTextContainsAsync(note, "Selected: (none).", "select note");

        // ArrowDown on the closed trigger opens the list on the first enabled option.
        await trigger.FocusAsync();
        await page.PressAsync("ArrowDown");
        await page.ExpectAttributeAsync(trigger, "aria-expanded", "true");
        await page.ExpectAttributeAsync(content, "data-state", "open");
        await BrowserAssertions.ExpectFocusedAsync(page, sweden, "option after ArrowDown on the trigger");

        // In-list typeahead jumps to Norway (skipping the disabled Iceland), Enter picks it.
        await page.PressAsync("n");
        await BrowserAssertions.ExpectFocusedAsync(page, norway, "Norway option after typing 'n'");
        await page.ExpectAttributeAsync(norway, "data-highlighted", "");
        await page.ExpectAttributeAsync(sweden, "data-highlighted", null);
        await page.PressAsync("Enter");
        await page.ExpectAttributeAsync(trigger, "aria-expanded", "false");
        await page.ExpectAttributeAsync(trigger, "data-state", "closed");
        await page.ExpectAttributeAsync(content, "data-state", "closed");
        await page.ExpectAttributeAsync(trigger, "data-placeholder", null);
        await BrowserAssertions.ExpectTextAsync(trigger, "Norway", "select trigger");
        await page.ExpectAttributeAsync(norway, "aria-selected", "true");
        await page.ExpectAttributeAsync(norway, "data-state", "checked");
        await page.ExpectAttributeAsync(sweden, "aria-selected", "false");
        await page.ExpectAttributeAsync(sweden, "data-state", "unchecked");
        await BrowserAssertions.ExpectFocusedAsync(page, trigger, "trigger after picking with Enter");
        await BrowserAssertions.ExpectTextContainsAsync(note, "Selected: Norway.", "select note");

        // Reopening starts on the selected option; ArrowUp skips the disabled option; Escape keeps it.
        await page.ClickAsync(trigger);
        await page.ExpectAttributeAsync(trigger, "aria-expanded", "true");
        await BrowserAssertions.ExpectFocusedAsync(page, norway, "selected option after reopening");
        await page.ExpectAttributeAsync(norway, "data-highlighted", "");
        await page.ExpectAttributeAsync(norway, "tabindex", "0");
        await page.PressAsync("ArrowUp");
        await BrowserAssertions.ExpectFocusedAsync(page, sweden, "Sweden option after ArrowUp skips Iceland");
        await page.ExpectAttributeAsync(sweden, "data-highlighted", "");
        await page.ExpectAttributeAsync(norway, "data-highlighted", null);
        await page.PressAsync("Escape");
        await page.ExpectAttributeAsync(trigger, "aria-expanded", "false");
        await page.ExpectAttributeAsync(content, "data-state", "closed");
        await BrowserAssertions.ExpectTextAsync(trigger, "Norway", "select trigger");
        await page.ExpectAttributeAsync(norway, "aria-selected", "true");
        await page.ExpectAttributeAsync(sweden, "aria-selected", "false");
        await BrowserAssertions.ExpectTextContainsAsync(note, "Selected: Norway.", "select note");
        await BrowserAssertions.ExpectFocusedAsync(page, trigger, "trigger after Escape without picking");

        // A disabled option cannot be picked; clicking an enabled one picks it and closes the list.
        await page.ClickAsync(trigger);
        await page.ExpectAttributeAsync(trigger, "aria-expanded", "true");
        await page.ClickAsync(iceland, new LocatorClickOptions { Force = true });
        await page.ExpectAttributeAsync(trigger, "aria-expanded", "true");
        await page.ExpectAttributeAsync(content, "data-state", "open");
        await BrowserAssertions.ExpectTextAsync(trigger, "Norway", "select trigger after clicking the disabled option");
        await page.ExpectAttributeAsync(norway, "aria-selected", "true");
        await page.ExpectAttributeAsync(iceland, "aria-selected", "false");
        await BrowserAssertions.ExpectTextContainsAsync(note, "Selected: Norway.", "select note");

        await page.ClickAsync(unitedStates);
        await page.ExpectAttributeAsync(trigger, "aria-expanded", "false");
        await page.ExpectAttributeAsync(content, "data-state", "closed");
        await page.ExpectAttributeAsync(trigger, "data-placeholder", null);
        await BrowserAssertions.ExpectTextAsync(trigger, "United States", "select trigger");
        await page.ExpectAttributeAsync(unitedStates, "aria-selected", "true");
        await page.ExpectAttributeAsync(unitedStates, "data-state", "checked");
        await page.ExpectAttributeAsync(norway, "aria-selected", "false");
        await page.ExpectAttributeAsync(norway, "data-state", "unchecked");
        await BrowserAssertions.ExpectFocusedAsync(page, trigger, "trigger after clicking an option");
        await BrowserAssertions.ExpectTextContainsAsync(note, "Selected: United States.", "select note");

        // Typing on the closed trigger picks the next matching option without opening the list.
        await trigger.FocusAsync();
        await page.PressAsync("s");
        await page.ExpectAttributeAsync(trigger, "aria-expanded", "false");
        await page.ExpectAttributeAsync(content, "data-state", "closed");
        await BrowserAssertions.ExpectTextAsync(trigger, "Sweden", "select trigger after closed-trigger typeahead");
        await page.ExpectAttributeAsync(sweden, "aria-selected", "true");
        await page.ExpectAttributeAsync(sweden, "data-state", "checked");
        await page.ExpectAttributeAsync(unitedStates, "aria-selected", "false");
        await page.ExpectAttributeAsync(unitedStates, "data-state", "unchecked");
        await BrowserAssertions.ExpectFocusedAsync(page, trigger, "trigger after typeahead");
        await BrowserAssertions.ExpectTextContainsAsync(note, "Selected: Sweden.", "select note");

        // Caller-driven buttons update the controlled value without opening the list.
        var demoButtons = demo.Locator("button.bc-select-demo-button");
        Assert.Equal(2, await demoButtons.CountAsync());
        await page.ClickAsync(demoButtons.Nth(1));
        await BrowserAssertions.ExpectTextAsync(trigger, "United States", "select trigger after demo button");
        await page.ExpectAttributeAsync(unitedStates, "aria-selected", "true");
        await page.ExpectAttributeAsync(trigger, "aria-expanded", "false");
        await BrowserAssertions.ExpectTextContainsAsync(note, "Selected: United States.", "select note");

        await page.ClickAsync(demoButtons.Nth(0));
        await BrowserAssertions.ExpectTextAsync(trigger, "Sweden", "select trigger after demo button");
        await page.ExpectAttributeAsync(sweden, "aria-selected", "true");
        await page.ExpectAttributeAsync(unitedStates, "aria-selected", "false");
        await BrowserAssertions.ExpectTextContainsAsync(note, "Selected: Sweden.", "select note");

        page.AssertNoErrors();
    }
}
