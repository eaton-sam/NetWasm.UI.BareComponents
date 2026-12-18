using Microsoft.Playwright;
using Xunit;

namespace NetWasm.UI.BareComponents.BrowserTests;

/// <summary>
/// Overlays / Menubar: one menu open at a time, ArrowLeft/ArrowRight switch the open menu from
/// inside it and move focus to the next menu's first item, hovering another trigger while a menu
/// is open switches after the delay (and hovering while closed opens nothing), and Escape closes
/// with focus restored to the trigger.
/// </summary>
[Collection("Browser")]
public sealed class MenubarBrowserTests
{
    private readonly SiteFixture fixture;

    public MenubarBrowserTests(SiteFixture fixture)
    {
        this.fixture = fixture;
    }

    [Fact]
    public async Task Arrows_and_hover_switch_the_open_menu_and_only_one_is_open()
    {
        await using var page = await fixture.OpenAsync("/components/menubar");
        await BrowserAssertions.AssertComponentPageAsync(page, "Menubar", "menubar");

        var blocks = page.Page.Locator(".bc-menubar-demo-block");
        Assert.Equal(3, await blocks.CountAsync());
        var block = blocks.Nth(0);
        var root = block.Locator("[data-slot=menubar]");
        var triggers = block.Locator("[data-slot=menubar-trigger]");
        var contents = block.Locator("[data-slot=menubar-content]");
        var note = block.Locator(".bc-menubar-demo-note").Last;
        Assert.Equal(3, await triggers.CountAsync());
        Assert.Equal(3, await contents.CountAsync());

        var fileTrigger = triggers.Nth(0);
        var editTrigger = triggers.Nth(1);
        var viewTrigger = triggers.Nth(2);
        var fileContent = contents.Nth(0);
        var editContent = contents.Nth(1);
        var viewContent = contents.Nth(2);
        var undoItem = editContent.Locator("[data-slot=menubar-item]").Nth(0);
        var fileNewItem = fileContent.Locator("[data-slot=menubar-item]").Nth(0);

        // Initial roving tabindex and closed state.
        await page.ExpectAttributeAsync(root, "role", "menubar");
        await page.ExpectAttributeAsync(root, "data-orientation", "horizontal");
        await page.ExpectAttributeAsync(root, "aria-orientation", "horizontal");
        await page.ExpectAttributeAsync(root, "data-state", "closed");
        await page.ExpectAttributeAsync(fileTrigger, "role", "menuitem");
        await page.ExpectAttributeAsync(fileTrigger, "aria-haspopup", "menu");
        await page.ExpectAttributeAsync(fileTrigger, "aria-expanded", "false");
        await page.ExpectAttributeAsync(fileTrigger, "data-state", "closed");
        await page.ExpectAttributeAsync(fileTrigger, "tabindex", "0");
        await page.ExpectAttributeAsync(editTrigger, "tabindex", "-1");
        await page.ExpectAttributeAsync(viewTrigger, "tabindex", "-1");
        await page.ExpectAttributeAsync(fileContent, "data-state", "closed");
        await page.ExpectAttributeAsync(editContent, "data-state", "closed");
        await page.ExpectAttributeAsync(viewContent, "data-state", "closed");
        await BrowserAssertions.ExpectTextContainsAsync(note, "Last action: none yet", "menubar status");

        // Clicking File opens its menu and only its menu.
        await page.ClickAsync(fileTrigger);
        await page.ExpectAttributeAsync(fileContent, "data-state", "open");
        await page.ExpectAttributeAsync(fileContent, "data-side", "bottom");
        await page.ExpectAttributeAsync(fileTrigger, "aria-expanded", "true");
        await page.ExpectAttributeAsync(fileTrigger, "data-state", "open");
        await page.ExpectAttributeAsync(root, "data-state", "open");
        await page.ExpectAttributeAsync(editContent, "data-state", "closed");
        await page.ExpectAttributeAsync(viewContent, "data-state", "closed");
        Assert.True(await fileContent.EvaluateAsync<bool>("el => el.matches(':popover-open')"), "The open menubar menu should be a shown popover.");

        // ArrowRight from inside the open menu switches to Edit and focuses its first item.
        await page.PressAsync("ArrowRight");
        await page.ExpectAttributeAsync(editContent, "data-state", "open");
        await page.ExpectAttributeAsync(fileContent, "data-state", "closed");
        await page.ExpectAttributeAsync(editTrigger, "aria-expanded", "true");
        await page.ExpectAttributeAsync(editTrigger, "data-state", "open");
        await page.ExpectAttributeAsync(fileTrigger, "aria-expanded", "false");
        await page.ExpectAttributeAsync(fileTrigger, "data-state", "closed");
        await page.ExpectAttributeAsync(viewContent, "data-state", "closed");
        Assert.True(await editContent.EvaluateAsync<bool>("el => el.matches(':popover-open')"), "The Edit menu should be a shown popover after switching.");
        Assert.False(await fileContent.EvaluateAsync<bool>("el => el.matches(':popover-open')"), "The File menu should be closed after switching.");
        await BrowserAssertions.ExpectFocusedAsync(page, undoItem, "Edit's first item after ArrowRight switched the open menu");
        await page.ExpectAttributeAsync(undoItem, "data-highlighted", "");

        // ArrowLeft switches back to File and focuses its first item.
        await page.PressAsync("ArrowLeft");
        await page.ExpectAttributeAsync(fileContent, "data-state", "open");
        await page.ExpectAttributeAsync(editContent, "data-state", "closed");
        await page.ExpectAttributeAsync(fileTrigger, "aria-expanded", "true");
        await page.ExpectAttributeAsync(editTrigger, "aria-expanded", "false");
        await BrowserAssertions.ExpectFocusedAsync(page, fileNewItem, "File's first item after ArrowLeft switched the open menu");
        await page.ExpectAttributeAsync(fileNewItem, "data-highlighted", "");
        Assert.True(await fileContent.EvaluateAsync<bool>("el => el.matches(':popover-open')"), "The File menu should be a shown popover after switching back.");

        // Escape closes and returns focus to the File trigger.
        await page.PressAsync("Escape");
        await page.ExpectAttributeAsync(fileContent, "data-state", "closed");
        await page.ExpectAttributeAsync(root, "data-state", "closed");
        await page.ExpectAttributeAsync(fileTrigger, "aria-expanded", "false");
        await page.ExpectAttributeAsync(fileTrigger, "data-state", "closed");
        await BrowserAssertions.ExpectFocusedAsync(page, fileTrigger, "the File trigger after Escape");

        // With nothing open, hovering another trigger opens nothing.
        await page.HoverAsync(editTrigger);
        await Task.Delay(250);
        await page.ExpectAttributeAsync(editContent, "data-state", "closed");
        await page.ExpectAttributeAsync(root, "data-state", "closed");

        // With File open, hovering Edit switches the open menu after the delay and moves focus
        // into Edit's first item; File closes so only one menu is open.
        await page.ClickAsync(fileTrigger);
        await page.ExpectAttributeAsync(fileContent, "data-state", "open");
        await page.HoverAsync(editTrigger);
        await page.ExpectAttributeAsync(editContent, "data-state", "open");
        await page.ExpectAttributeAsync(fileContent, "data-state", "closed");
        await page.ExpectAttributeAsync(editTrigger, "data-state", "open");
        await page.ExpectAttributeAsync(fileTrigger, "data-state", "closed");
        await page.ExpectAttributeAsync(viewContent, "data-state", "closed");
        await page.ExpectAttributeAsync(root, "data-state", "open");
        Assert.True(await editContent.EvaluateAsync<bool>("el => el.matches(':popover-open')"), "The hovered Edit menu should be a shown popover.");
        Assert.False(await fileContent.EvaluateAsync<bool>("el => el.matches(':popover-open')"), "The File menu should close when hover switches to Edit.");
        await BrowserAssertions.ExpectFocusedAsync(page, undoItem, "Edit's first item after the hover switch");
        await page.ExpectAttributeAsync(undoItem, "data-highlighted", "");

        // Clicking View closes Edit and opens View: still only one menu open.
        await page.ClickAsync(viewTrigger);
        await page.ExpectAttributeAsync(viewContent, "data-state", "open");
        await page.ExpectAttributeAsync(editContent, "data-state", "closed");
        await page.ExpectAttributeAsync(fileContent, "data-state", "closed");
        await page.ExpectAttributeAsync(viewTrigger, "aria-expanded", "true");
        await page.ExpectAttributeAsync(editTrigger, "aria-expanded", "false");

        page.AssertNoErrors();
    }

    [Fact]
    public async Task Vertical_menubar_ArrowUp_and_ArrowDown_move_triggers_and_switch_the_open_menu()
    {
        await using var page = await fixture.OpenAsync("/components/menubar");
        await BrowserAssertions.AssertComponentPageAsync(page, "Menubar", "menubar");

        var block = page.Page.Locator(".bc-menubar-demo-block").Nth(2);
        var root = block.Locator("[data-slot=menubar]");
        var triggers = block.Locator("[data-slot=menubar-trigger]");
        var contents = block.Locator("[data-slot=menubar-content]");
        Assert.Equal(3, await triggers.CountAsync());
        Assert.Equal(3, await contents.CountAsync());

        var fileTrigger = triggers.Nth(0);
        var editTrigger = triggers.Nth(1);
        var viewTrigger = triggers.Nth(2);
        var fileContent = contents.Nth(0);
        var editContent = contents.Nth(1);

        await page.ExpectAttributeAsync(root, "data-orientation", "vertical");
        await page.ExpectAttributeAsync(root, "aria-orientation", "vertical");
        await page.ExpectAttributeAsync(root, "data-state", "closed");

        // ArrowUp/ArrowDown move between triggers, skipping the disabled View and wrapping,
        // and do not open a menu on their own.
        await fileTrigger.FocusAsync();
        await page.PressAsync("ArrowDown");
        await BrowserAssertions.ExpectFocusedAsync(page, editTrigger, "Edit after ArrowDown in the vertical trigger row");
        await page.PressAsync("ArrowDown");
        await BrowserAssertions.ExpectFocusedAsync(page, fileTrigger, "File after wrapping past the disabled View trigger");
        await page.PressAsync("ArrowUp");
        await BrowserAssertions.ExpectFocusedAsync(page, editTrigger, "Edit after ArrowUp in the vertical trigger row");
        await page.ExpectAttributeAsync(fileContent, "data-state", "closed");
        await page.ExpectAttributeAsync(editContent, "data-state", "closed");
        await page.ExpectAttributeAsync(viewTrigger, "tabindex", "-1");

        // With File open, ArrowDown on a trigger switches the open menu to Edit and focus
        // returns to the Edit trigger on the next tick.
        await page.ClickAsync(fileTrigger);
        await page.ExpectAttributeAsync(fileContent, "data-state", "open");
        await fileTrigger.FocusAsync();
        await page.PressAsync("ArrowDown");
        await page.ExpectAttributeAsync(fileContent, "data-state", "closed");
        await page.ExpectAttributeAsync(editContent, "data-state", "open");
        await page.ExpectAttributeAsync(editTrigger, "aria-expanded", "true");
        await page.ExpectAttributeAsync(fileTrigger, "aria-expanded", "false");
        await BrowserAssertions.ExpectFocusedAsync(page, editTrigger, "Edit trigger after ArrowDown switched the open vertical menu");

        // ArrowLeft/ArrowRight keep their horizontal meaning (switching menus from the row).
        await page.PressAsync("ArrowRight");
        await page.ExpectAttributeAsync(editContent, "data-state", "closed");
        await page.ExpectAttributeAsync(fileContent, "data-state", "open");
        await BrowserAssertions.ExpectFocusedAsync(page, fileTrigger, "File trigger after ArrowRight wrapped in the vertical trigger row");

        page.AssertNoErrors();
    }
}
