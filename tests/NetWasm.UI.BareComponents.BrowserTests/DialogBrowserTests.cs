using Microsoft.Playwright;
using Xunit;

namespace NetWasm.UI.BareComponents.BrowserTests;

/// <summary>
/// Overlays / Dialog: the trigger opens the native modal dialog (<c>:modal</c>), focus moves
/// into the dialog, Escape and a backdrop click close it, and focus returns to the trigger.
/// The uncontrolled dialog's close button closes it and restores focus too.
/// </summary>
[Collection("Browser")]
public sealed class DialogBrowserTests
{
    private readonly SiteFixture fixture;

    public DialogBrowserTests(SiteFixture fixture)
    {
        this.fixture = fixture;
    }

    [Fact]
    public async Task Opens_modally_closes_on_Escape_and_backdrop_and_restores_focus()
    {
        await using var page = await fixture.OpenAsync("/components/dialog");
        await BrowserAssertions.AssertComponentPageAsync(page, "Dialog", "dialog");

        var blocks = page.Page.Locator(".bc-dialog-demo-block");
        Assert.Equal(2, await blocks.CountAsync());

        // Controlled edit-profile dialog.
        var controlled = blocks.Nth(0);
        var root = controlled.Locator("[data-slot=dialog]");
        var trigger = controlled.Locator("[data-slot=dialog-trigger]");
        var content = controlled.Locator("[data-slot=dialog-content]");
        var status = controlled.Locator(".bc-dialog-demo-note").Last;
        var title = content.Locator("[data-slot=dialog-title]");
        var description = content.Locator("[data-slot=dialog-description]");

        await page.ExpectAttributeAsync(root, "data-state", "closed");
        await page.ExpectAttributeAsync(trigger, "type", "button");
        await page.ExpectAttributeAsync(trigger, "aria-haspopup", "dialog");
        await page.ExpectAttributeAsync(trigger, "aria-expanded", "false");
        await page.ExpectAttributeAsync(trigger, "data-state", "closed");
        await page.ExpectAttributeAsync(content, "aria-modal", "true");
        await page.ExpectAttributeAsync(content, "data-state", "closed");
        Assert.Equal(await content.GetAttributeAsync("id"), await trigger.GetAttributeAsync("aria-controls"));
        Assert.Equal(await title.GetAttributeAsync("id"), await content.GetAttributeAsync("aria-labelledby"));
        Assert.Equal(await description.GetAttributeAsync("id"), await content.GetAttributeAsync("aria-describedby"));
        Assert.False(await content.EvaluateAsync<bool>("el => el.matches(':modal')"), "A closed dialog must not be modal.");
        Assert.False(await content.IsVisibleAsync(), "A closed dialog must be hidden.");

        // Clicking the trigger opens the modal dialog and moves focus into it.
        await page.ClickAsync(trigger);
        await page.ExpectAttributeAsync(content, "data-state", "open");
        await page.ExpectAttributeAsync(trigger, "aria-expanded", "true");
        await page.ExpectAttributeAsync(trigger, "data-state", "open");
        await page.ExpectAttributeAsync(root, "data-state", "open");
        Assert.True(await content.EvaluateAsync<bool>("el => el.matches(':modal')"), "An open dialog must be in the modal state.");
        Assert.True(await content.IsVisibleAsync(), "The open dialog must be visible.");
        await BrowserAssertions.ExpectFocusedAsync(page, controlled.Locator("#bc-dialog-name"), "the first field in the dialog");
        await BrowserAssertions.ExpectTextContainsAsync(status, "Last open change: opened by the user.", "dialog status");

        // Escape closes it and focus returns to the trigger.
        await page.PressAsync("Escape");
        await page.ExpectAttributeAsync(content, "data-state", "closed");
        await page.ExpectAttributeAsync(trigger, "aria-expanded", "false");
        await page.ExpectAttributeAsync(trigger, "data-state", "closed");
        await page.ExpectAttributeAsync(root, "data-state", "closed");
        Assert.False(await content.EvaluateAsync<bool>("el => el.matches(':modal')"), "A closed dialog must not be modal.");
        await BrowserAssertions.ExpectFocusedAsync(page, trigger, "the dialog trigger after Escape");
        await BrowserAssertions.ExpectTextContainsAsync(status, "Last open change: closed by the user.", "dialog status");

        // Reopen and click the backdrop (outside the dialog's box): it closes and returns focus.
        await page.ClickAsync(trigger);
        await page.ExpectAttributeAsync(content, "data-state", "open");
        var dialogRect = await page.RectAsync(content);
        var backdropX = dialogRect.Left > 20 ? 8 : dialogRect.Right + 8;
        var backdropY = dialogRect.Top > 20 ? 8 : dialogRect.Bottom + 8;
        await page.Page.Mouse.ClickAsync((float)backdropX, (float)backdropY);
        await page.WaitForFramesAsync(2);
        await page.ExpectAttributeAsync(content, "data-state", "closed");
        await page.ExpectAttributeAsync(trigger, "aria-expanded", "false");
        Assert.False(await content.EvaluateAsync<bool>("el => el.matches(':modal')"), "The backdrop click should have closed the modal dialog.");
        await BrowserAssertions.ExpectFocusedAsync(page, trigger, "the dialog trigger after a backdrop click");
        await BrowserAssertions.ExpectTextContainsAsync(status, "Last open change: closed by the user.", "dialog status");

        // Uncontrolled About dialog: opens, the close button closes it, focus returns.
        var uncontrolled = blocks.Nth(1);
        var aboutRoot = uncontrolled.Locator("[data-slot=dialog]");
        var aboutTrigger = uncontrolled.Locator("[data-slot=dialog-trigger]");
        var aboutContent = uncontrolled.Locator("[data-slot=dialog-content]");
        await page.ExpectAttributeAsync(aboutRoot, "data-state", "closed");

        await page.ClickAsync(aboutTrigger);
        await page.ExpectAttributeAsync(aboutContent, "data-state", "open");
        await page.ExpectAttributeAsync(aboutTrigger, "aria-expanded", "true");
        await page.ExpectAttributeAsync(aboutTrigger, "data-state", "open");
        await page.ExpectAttributeAsync(aboutRoot, "data-state", "open");
        Assert.True(await aboutContent.EvaluateAsync<bool>("el => el.matches(':modal')"), "The uncontrolled dialog must be modal while open.");

        await page.ClickAsync(aboutContent.Locator("[data-slot=dialog-close]"));
        await page.ExpectAttributeAsync(aboutContent, "data-state", "closed");
        await page.ExpectAttributeAsync(aboutTrigger, "aria-expanded", "false");
        await page.ExpectAttributeAsync(aboutTrigger, "data-state", "closed");
        await page.ExpectAttributeAsync(aboutRoot, "data-state", "closed");
        Assert.False(await aboutContent.EvaluateAsync<bool>("el => el.matches(':modal')"), "The close button should have closed the dialog.");
        await BrowserAssertions.ExpectFocusedAsync(page, aboutTrigger, "the uncontrolled dialog trigger after Close");

        page.AssertNoErrors();
    }
}
