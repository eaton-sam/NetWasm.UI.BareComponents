using Microsoft.Playwright;
using Xunit;

namespace NetWasm.UI.BareComponents.BrowserTests;

/// <summary>
/// Overlays / DropdownMenu: the trigger opens the menu in the top layer, ArrowDown/ArrowUp move
/// between the items (skipping the disabled one), Enter selects and closes, the checkbox item
/// toggles and stays open through KeepOpen, the radio group checks one item and closes, the Share
/// submenu opens to the right (hover and placement) and selecting inside it closes the whole tree,
/// and Escape closes and returns focus to the trigger.
/// </summary>
[Collection("Browser")]
public sealed class DropdownMenuBrowserTests
{
    private readonly SiteFixture fixture;

    public DropdownMenuBrowserTests(SiteFixture fixture)
    {
        this.fixture = fixture;
    }

    [Fact]
    public async Task Opens_arrows_select_checkbox_radio_submenu_and_Escape_restores_focus()
    {
        await using var page = await fixture.OpenAsync("/components/dropdown-menu");
        await BrowserAssertions.AssertComponentPageAsync(page, "Dropdown Menu", "dropdown-menu");

        var blocks = page.Page.Locator(".bc-dropdown-menu-demo-block");
        Assert.Equal(2, await blocks.CountAsync());
        var block = blocks.Nth(0);
        var root = block.Locator("[data-slot=dropdown-menu]");
        var trigger = block.Locator("[data-slot=dropdown-menu-trigger]");
        var content = block.Locator("[data-slot=dropdown-menu-content]");
        var note = block.Locator(".bc-dropdown-menu-demo-note").Last;

        // Initial closed state and menu-button wiring.
        await page.ExpectAttributeAsync(root, "data-state", "closed");
        await page.ExpectAttributeAsync(trigger, "type", "button");
        await page.ExpectAttributeAsync(trigger, "aria-haspopup", "menu");
        await page.ExpectAttributeAsync(trigger, "aria-expanded", "false");
        await page.ExpectAttributeAsync(trigger, "data-state", "closed");
        await page.ExpectAttributeAsync(content, "role", "menu");
        await page.ExpectAttributeAsync(content, "popover", "auto");
        await page.ExpectAttributeAsync(content, "data-state", "closed");
        await page.ExpectAttributeAsync(content, "data-side", "bottom");
        await page.ExpectAttributeAsync(content, "data-align", "start");
        var contentId = await content.GetAttributeAsync("id");
        Assert.False(string.IsNullOrEmpty(contentId));
        Assert.Equal(contentId, await trigger.GetAttributeAsync("aria-controls"));
        Assert.Equal(await trigger.GetAttributeAsync("id"), await content.GetAttributeAsync("aria-labelledby"));
        Assert.False(await content.EvaluateAsync<bool>("el => el.matches(':popover-open')"), "A closed dropdown menu must not be open.");
        await BrowserAssertions.ExpectTextContainsAsync(note, "Last action: none yet", "dropdown status");

        var items = content.Locator("[data-slot=dropdown-menu-item]");
        Assert.Equal(5, await items.CountAsync());
        var newItem = items.Nth(0);
        var openItem = items.Nth(1);
        var saveItem = items.Nth(2);
        var emailItem = items.Nth(3);
        await page.ExpectAttributeAsync(newItem, "role", "menuitem");
        await page.ExpectAttributeAsync(openItem, "role", "menuitem");
        await page.ExpectAttributeAsync(openItem, "aria-disabled", "true");
        await page.ExpectAttributeAsync(openItem, "data-disabled", "");
        await page.ExpectAttributeAsync(newItem, "aria-disabled", null);
        await page.ExpectAttributeAsync(saveItem, "data-slot", "dropdown-menu-item");

        // Clicking the trigger opens the menu; ArrowDown reaches the first item, then skips the
        // disabled Open row to Save.
        await page.ClickAsync(trigger);
        await page.ExpectAttributeAsync(root, "data-state", "open");
        await page.ExpectAttributeAsync(trigger, "aria-expanded", "true");
        await page.ExpectAttributeAsync(trigger, "data-state", "open");
        await page.ExpectAttributeAsync(content, "data-state", "open");
        Assert.True(await content.EvaluateAsync<bool>("el => el.matches(':popover-open')"), "The open dropdown menu should be a shown popover.");
        await page.PressAsync("ArrowDown");
        await BrowserAssertions.ExpectFocusedAsync(page, newItem, "the first menu item after ArrowDown");
        await page.ExpectAttributeAsync(newItem, "data-highlighted", "");
        await page.ExpectAttributeAsync(newItem, "tabindex", "0");
        await page.PressAsync("ArrowDown");
        await BrowserAssertions.ExpectFocusedAsync(page, saveItem, "Save after ArrowDown skips the disabled Open item");
        await page.ExpectAttributeAsync(saveItem, "data-highlighted", "");
        await page.ExpectAttributeAsync(saveItem, "tabindex", "0");
        await page.ExpectAttributeAsync(newItem, "data-highlighted", null);
        await page.ExpectAttributeAsync(openItem, "data-highlighted", null);
        await page.ExpectAttributeAsync(openItem, "tabindex", "-1");

        // Escape closes the menu and returns focus to the trigger.
        await page.PressAsync("Escape");
        await page.ExpectAttributeAsync(root, "data-state", "closed");
        await page.ExpectAttributeAsync(trigger, "aria-expanded", "false");
        await page.ExpectAttributeAsync(trigger, "data-state", "closed");
        await page.ExpectAttributeAsync(content, "data-state", "closed");
        Assert.False(await content.EvaluateAsync<bool>("el => el.matches(':popover-open')"), "Escape should close the dropdown menu.");
        await BrowserAssertions.ExpectFocusedAsync(page, trigger, "the dropdown trigger after Escape");
        await BrowserAssertions.ExpectTextContainsAsync(note, "Last action: none yet", "dropdown status after Escape");

        // Reopen and select Save with Enter: the item runs, the menu closes and focus returns.
        await page.ClickAsync(trigger);
        await page.ExpectAttributeAsync(content, "data-state", "open");
        await page.PressAsync("ArrowDown");
        await page.PressAsync("ArrowDown");
        await BrowserAssertions.ExpectFocusedAsync(page, saveItem, "Save before Enter");
        await page.PressAsync("Enter");
        await page.ExpectAttributeAsync(content, "data-state", "closed");
        await page.ExpectAttributeAsync(root, "data-state", "closed");
        await page.ExpectAttributeAsync(trigger, "aria-expanded", "false");
        await BrowserAssertions.ExpectFocusedAsync(page, trigger, "the dropdown trigger after Enter selected Save");
        await BrowserAssertions.ExpectTextContainsAsync(note, "Last action: Save", "dropdown status after Save");

        // The checkbox item starts checked, toggles both ways and stays open through KeepOpen.
        var checkbox = content.Locator("[data-slot=dropdown-menu-checkbox-item]");
        var checkboxIndicator = checkbox.Locator("[data-slot=dropdown-menu-item-indicator]");
        await page.ExpectAttributeAsync(checkbox, "role", "menuitemcheckbox");
        await page.ExpectAttributeAsync(checkbox, "aria-checked", "true");
        await page.ExpectAttributeAsync(checkbox, "data-state", "checked");
        await page.ExpectAttributeAsync(checkboxIndicator, "hidden", null);
        await page.ClickAsync(trigger);
        await page.ExpectAttributeAsync(content, "data-state", "open");
        await page.ClickAsync(checkbox);
        await page.ExpectAttributeAsync(checkbox, "aria-checked", "false");
        await page.ExpectAttributeAsync(checkbox, "data-state", "unchecked");
        await page.ExpectAttributeAsync(checkboxIndicator, "hidden", "");
        await page.ExpectAttributeAsync(content, "data-state", "open");
        await BrowserAssertions.ExpectTextContainsAsync(note, "Last action: Word wrap off", "dropdown status after unchecking Word wrap");
        await page.ClickAsync(checkbox);
        await page.ExpectAttributeAsync(checkbox, "aria-checked", "true");
        await page.ExpectAttributeAsync(checkbox, "data-state", "checked");
        await page.ExpectAttributeAsync(checkboxIndicator, "hidden", null);
        await page.ExpectAttributeAsync(content, "data-state", "open");
        await BrowserAssertions.ExpectTextContainsAsync(note, "Last action: Word wrap on", "dropdown status after checking Word wrap");

        // The radio items share one controlled value; clicking the other checks it and closes
        // the menu (the demo's radio items do not set KeepOpen).
        var radios = content.Locator("[data-slot=dropdown-menu-radio-item]");
        Assert.Equal(2, await radios.CountAsync());
        var radio100 = radios.Nth(0);
        var radio200 = radios.Nth(1);
        await page.ExpectAttributeAsync(radio100, "role", "menuitemradio");
        await page.ExpectAttributeAsync(radio100, "aria-checked", "true");
        await page.ExpectAttributeAsync(radio100, "data-state", "checked");
        await page.ExpectAttributeAsync(radio200, "aria-checked", "false");
        await page.ExpectAttributeAsync(radio200, "data-state", "unchecked");
        await page.ClickAsync(radio200);
        await page.ExpectAttributeAsync(radio200, "aria-checked", "true");
        await page.ExpectAttributeAsync(radio200, "data-state", "checked");
        await page.ExpectAttributeAsync(radio100, "aria-checked", "false");
        await page.ExpectAttributeAsync(radio100, "data-state", "unchecked");
        await page.ExpectAttributeAsync(content, "data-state", "closed");
        await page.ExpectAttributeAsync(root, "data-state", "closed");
        await BrowserAssertions.ExpectFocusedAsync(page, trigger, "the dropdown trigger after selecting a radio item");
        await BrowserAssertions.ExpectTextContainsAsync(note, "Last action: Zoom 200%", "dropdown status after Zoom");

        // The Share row opens its submenu on hover (after the hover delay), to the right of the
        // row; selecting an item inside closes the whole tree and restores focus.
        var subTrigger = content.Locator("[data-slot=dropdown-menu-sub-trigger]");
        var subContent = content.Locator("[data-slot=dropdown-menu-sub-content]");
        await page.ExpectAttributeAsync(subTrigger, "role", "menuitem");
        await page.ExpectAttributeAsync(subTrigger, "aria-haspopup", "menu");
        await page.ExpectAttributeAsync(subTrigger, "aria-expanded", "false");
        await page.ExpectAttributeAsync(subTrigger, "data-state", "closed");
        await page.ExpectAttributeAsync(subContent, "role", "menu");
        await page.ExpectAttributeAsync(subContent, "data-state", "closed");
        await page.ExpectAttributeAsync(subContent, "data-side", "right");
        await page.ExpectAttributeAsync(subContent, "data-align", "start");

        await page.ClickAsync(trigger);
        await page.ExpectAttributeAsync(content, "data-state", "open");
        await page.HoverAsync(subTrigger);
        await page.ExpectAttributeAsync(subContent, "data-state", "open");
        await page.ExpectAttributeAsync(subTrigger, "aria-expanded", "true");
        await page.ExpectAttributeAsync(subTrigger, "data-state", "open");
        await page.ExpectAttributeAsync(content, "data-state", "open");
        Assert.True(await subContent.EvaluateAsync<bool>("el => el.matches(':popover-open')"), "The open submenu should be a shown popover.");
        await page.WaitForFramesAsync(2);
        await OverlayBrowserHelpers.AssertPlacedAdjacentAsync(page, subTrigger, subContent, expectedSide: "right", expectedAlign: "start");
        await BrowserAssertions.ExpectTextContainsAsync(emailItem, "Email link", "submenu item");

        await page.HoverAsync(emailItem);
        await page.ClickAsync(emailItem);
        await page.ExpectAttributeAsync(content, "data-state", "closed");
        await page.ExpectAttributeAsync(subContent, "data-state", "closed");
        await page.ExpectAttributeAsync(subTrigger, "data-state", "closed");
        await page.ExpectAttributeAsync(root, "data-state", "closed");
        Assert.False(await content.EvaluateAsync<bool>("el => el.matches(':popover-open')"), "Selecting inside the submenu should close the whole menu.");
        await BrowserAssertions.ExpectTextContainsAsync(note, "Last action: Email link (from the Share submenu)", "dropdown status after submenu selection");
        await BrowserAssertions.ExpectFocusedAsync(page, trigger, "the dropdown trigger after selecting inside the submenu");

        page.AssertNoErrors();
    }
}
