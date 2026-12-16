using System.Globalization;
using Microsoft.Playwright;
using Xunit;

namespace NetWasm.UI.BareComponents.BrowserTests;

/// <summary>
/// Known issue 1 from <c>BROWSER_TEST_PLAN.md</c>: a context menu must open only on a right click,
/// a touch/pen long press, Shift+F10 or the ContextMenu key. A plain left click (and the button's
/// synthetic Enter/Space/ArrowDown/ArrowUp dropdown activations) must do nothing; the composed
/// <c>MenuTrigger</c> click toggle previously opened it.
/// </summary>
[Collection("Browser")]
public sealed class ContextMenuBrowserTests
{
    private readonly SiteFixture fixture;

    public ContextMenuBrowserTests(SiteFixture fixture)
    {
        this.fixture = fixture;
    }

    [Fact]
    public async Task Only_context_menu_gestures_open_the_menu()
    {
        await using var page = await fixture.OpenAsync("/components/context-menu");
        await BrowserAssertions.AssertComponentPageAsync(page, "Context Menu", "context-menu");

        var block = page.Page.Locator(".bc-context-menu-demo-block").First;
        var trigger = block.Locator("[data-slot=context-menu-trigger]");
        var content = block.Locator("[data-slot=context-menu-content]");

        await page.ExpectAttributeAsync(content, "data-state", "closed");

        // A plain left click (twice) does nothing: it neither opens nor toggles anything.
        await page.ClickAsync(trigger);
        await page.ExpectAttributeAsync(content, "data-state", "closed");
        await page.ExpectAttributeAsync(trigger, "aria-expanded", "false");
        Assert.False(await content.EvaluateAsync<bool>("el => el.matches(':popover-open')"));
        await page.ClickAsync(trigger);
        await page.ExpectAttributeAsync(content, "data-state", "closed");

        // Enter/Space (which synthesize a button click) and the dropdown ArrowDown/ArrowUp keys
        // are not context-menu openings either.
        await page.PressAsync("Enter", ".bc-context-menu-demo-block:first-child [data-slot=context-menu-trigger]");
        await page.ExpectAttributeAsync(content, "data-state", "closed");
        await page.PressAsync(" ", ".bc-context-menu-demo-block:first-child [data-slot=context-menu-trigger]");
        await page.ExpectAttributeAsync(content, "data-state", "closed");
        await page.PressAsync("ArrowDown", ".bc-context-menu-demo-block:first-child [data-slot=context-menu-trigger]");
        await page.ExpectAttributeAsync(content, "data-state", "closed");
        await page.PressAsync("ArrowUp", ".bc-context-menu-demo-block:first-child [data-slot=context-menu-trigger]");
        await page.ExpectAttributeAsync(content, "data-state", "closed");

        // Right click opens at the pointer.
        var box = await trigger.BoundingBoxAsync();
        Assert.NotNull(box);
        var clickX = box!.X + 44;
        var clickY = box.Y + 31;
        await page.Page.Mouse.MoveAsync((float)clickX, (float)clickY);
        await page.Page.Mouse.DownAsync(new MouseDownOptions { Button = MouseButton.Right });
        await page.Page.Mouse.UpAsync(new MouseUpOptions { Button = MouseButton.Right });
        await page.ExpectAttributeAsync(content, "data-state", "open");
        await page.ExpectAttributeAsync(trigger, "aria-expanded", "true");
        Assert.True(await content.EvaluateAsync<bool>("el => el.matches(':popover-open')"));
        var anchorX = double.Parse(await content.GetAttributeAsync("data-anchor-x") ?? "", CultureInfo.InvariantCulture);
        var anchorY = double.Parse(await content.GetAttributeAsync("data-anchor-y") ?? "", CultureInfo.InvariantCulture);
        Assert.InRange(Math.Abs(anchorX - clickX), 0, 3);
        Assert.InRange(Math.Abs(anchorY - clickY), 0, 3);

        // Escape closes it and focus returns to the visible trigger.
        await page.PressAsync("Escape");
        await page.ExpectAttributeAsync(content, "data-state", "closed");
        await page.ExpectFocusedAsync(".bc-context-menu-demo-block:first-child [data-slot=context-menu-trigger]");

        // A touch long press opens it at the press point.
        await trigger.EvaluateAsync(
            "el => el.dispatchEvent(new PointerEvent('pointerdown', { bubbles: true, button: 0, clientX: 120, clientY: 140, pointerType: 'touch' }))");
        await page.ExpectAttributeAsync(content, "data-state", "open");
        Assert.Equal("120", await content.GetAttributeAsync("data-anchor-x"));
        Assert.Equal("140", await content.GetAttributeAsync("data-anchor-y"));
        await trigger.EvaluateAsync(
            "el => el.dispatchEvent(new PointerEvent('pointerup', { bubbles: true, button: 0, pointerType: 'touch' }))");

        // The click that follows the long press does not toggle it shut.
        await page.ClickAsync(trigger);
        await page.ExpectAttributeAsync(content, "data-state", "open");
        await page.PressAsync("Escape");
        await page.ExpectAttributeAsync(content, "data-state", "closed");

        // Shift+F10 opens it anchored at the trigger's top-left corner.
        await trigger.FocusAsync();
        await page.Page.Keyboard.PressAsync("Shift+F10");
        await page.ExpectAttributeAsync(content, "data-state", "open");
        await page.PressAsync("Escape");
        await page.ExpectAttributeAsync(content, "data-state", "closed");

        // The ContextMenu key opens it too.
        await trigger.FocusAsync();
        await page.Page.Keyboard.PressAsync("ContextMenu");
        await page.ExpectAttributeAsync(content, "data-state", "open");
        await page.PressAsync("Escape");
        await page.ExpectAttributeAsync(content, "data-state", "closed");

        page.AssertNoErrors();
    }

    [Fact]
    public async Task Submenu_opens_to_the_right_and_selecting_inside_closes_the_whole_menu()
    {
        await using var page = await fixture.OpenAsync("/components/context-menu");
        await BrowserAssertions.AssertComponentPageAsync(page, "Context Menu", "context-menu");

        var block = page.Page.Locator(".bc-context-menu-demo-block").First;
        var trigger = block.Locator("[data-slot=context-menu-trigger]");
        var content = block.Locator("[data-slot=context-menu-content]");
        var note = block.Locator(".bc-context-menu-demo-note").Last;

        var subTrigger = content.Locator("[data-slot=context-menu-sub-trigger]");
        var subContent = content.Locator("[data-slot=context-menu-sub-content]");
        var emailItem = subContent.Locator("[data-slot=context-menu-item]").Nth(0);
        var copyItem = subContent.Locator("[data-slot=context-menu-item]").Nth(1);
        await page.ExpectAttributeAsync(content, "data-state", "closed");
        await page.ExpectAttributeAsync(subTrigger, "aria-haspopup", "menu");
        await page.ExpectAttributeAsync(subTrigger, "aria-expanded", "false");
        await page.ExpectAttributeAsync(subTrigger, "data-state", "closed");
        await page.ExpectAttributeAsync(subContent, "role", "menu");
        await page.ExpectAttributeAsync(subContent, "data-state", "closed");
        await page.ExpectAttributeAsync(subContent, "data-side", "right");
        await page.ExpectAttributeAsync(subContent, "data-align", "start");
        await BrowserAssertions.ExpectTextAsync(emailItem, "Email link", "submenu first item");
        await BrowserAssertions.ExpectTextAsync(copyItem, "Copy link", "submenu second item");
        await BrowserAssertions.ExpectTextContainsAsync(note, "Last action: none yet", "context menu status");

        // Right click opens the menu at the pointer.
        var box = await trigger.BoundingBoxAsync();
        Assert.NotNull(box);
        await page.Page.Mouse.MoveAsync((float)(box!.X + 44), (float)(box.Y + 31));
        await page.Page.Mouse.DownAsync(new MouseDownOptions { Button = MouseButton.Right });
        await page.Page.Mouse.UpAsync(new MouseUpOptions { Button = MouseButton.Right });
        await page.ExpectAttributeAsync(content, "data-state", "open");
        await page.ExpectAttributeAsync(trigger, "aria-expanded", "true");

        // Hovering Share opens the submenu to the right of its row.
        await page.HoverAsync(subTrigger);
        await page.ExpectAttributeAsync(subContent, "data-state", "open");
        await page.ExpectAttributeAsync(subTrigger, "aria-expanded", "true");
        await page.ExpectAttributeAsync(subTrigger, "data-state", "open");
        await page.ExpectAttributeAsync(content, "data-state", "open");
        Assert.True(await subContent.EvaluateAsync<bool>("el => el.matches(':popover-open')"), "The open submenu should be a shown popover.");
        await page.WaitForFramesAsync(2);
        await OverlayBrowserHelpers.AssertPlacedAdjacentAsync(page, subTrigger, subContent, expectedSide: "right", expectedAlign: "start");

        // Selecting inside the submenu runs the item, closes the whole tree and restores focus.
        await page.HoverAsync(emailItem);
        await page.ClickAsync(emailItem);
        await page.ExpectAttributeAsync(subContent, "data-state", "closed");
        await page.ExpectAttributeAsync(subTrigger, "data-state", "closed");
        await page.ExpectAttributeAsync(content, "data-state", "closed");
        await page.ExpectAttributeAsync(trigger, "aria-expanded", "false");
        Assert.False(await content.EvaluateAsync<bool>("el => el.matches(':popover-open')"), "Selecting inside the submenu should close the context menu.");
        Assert.False(await subContent.EvaluateAsync<bool>("el => el.matches(':popover-open')"), "Selecting inside the submenu should close the submenu.");
        await BrowserAssertions.ExpectTextContainsAsync(note, "Last action: Email link (from the Share submenu)", "context menu status after submenu selection");
        await BrowserAssertions.ExpectFocusedAsync(page, trigger, "the context menu trigger after selecting inside the submenu");

        page.AssertNoErrors();
    }
}
