using Xunit;

namespace NetWasm.UI.BareComponents.BrowserTests;

/// <summary>
/// Overlays / AlertDialog: the content has <c>role="alertdialog"</c>, focus starts on Cancel,
/// a backdrop click does not dismiss it, Cancel closes, and Action runs its handler then
/// closes; Escape cancels too and focus returns to the trigger.
/// </summary>
[Collection("Browser")]
public sealed class AlertDialogBrowserTests
{
    private readonly SiteFixture fixture;

    public AlertDialogBrowserTests(SiteFixture fixture)
    {
        this.fixture = fixture;
    }

    [Fact]
    public async Task Backdrop_does_not_close_Cancel_and_Action_close_and_focus_starts_on_Cancel()
    {
        await using var page = await fixture.OpenAsync("/components/alert-dialog");
        await BrowserAssertions.AssertComponentPageAsync(page, "Alert Dialog", "alert-dialog");

        var blocks = page.Page.Locator(".bc-alert-dialog-demo-block");
        Assert.Equal(3, await blocks.CountAsync());

        // Controlled deletion confirmation.
        var controlled = blocks.Nth(0);
        var root = controlled.Locator("[data-slot=alert-dialog]");
        var trigger = controlled.Locator("[data-slot=alert-dialog-trigger]");
        var content = controlled.Locator("[data-slot=alert-dialog-content]");
        var cancel = content.Locator("[data-slot=alert-dialog-cancel]");
        var action = content.Locator("[data-slot=alert-dialog-action]");
        var status = controlled.Locator(".bc-alert-dialog-demo-note").Last;

        await page.ExpectAttributeAsync(root, "data-state", "closed");
        await page.ExpectAttributeAsync(trigger, "aria-haspopup", "dialog");
        await page.ExpectAttributeAsync(trigger, "aria-expanded", "false");
        await page.ExpectAttributeAsync(content, "role", "alertdialog");
        await page.ExpectAttributeAsync(content, "aria-modal", "true");
        await page.ExpectAttributeAsync(content, "data-state", "closed");
        Assert.Equal(
            await content.Locator("[data-slot=alert-dialog-title]").GetAttributeAsync("id"),
            await content.GetAttributeAsync("aria-labelledby"));
        Assert.Equal(
            await content.Locator("[data-slot=alert-dialog-description]").GetAttributeAsync("id"),
            await content.GetAttributeAsync("aria-describedby"));
        Assert.False(await content.EvaluateAsync<bool>("el => el.matches(':modal')"), "A closed alert dialog must not be modal.");

        // Opening focuses Cancel and publishes the role/state.
        await page.ClickAsync(trigger);
        await page.ExpectAttributeAsync(content, "data-state", "open");
        await page.ExpectAttributeAsync(trigger, "aria-expanded", "true");
        await page.ExpectAttributeAsync(root, "data-state", "open");
        Assert.True(await content.EvaluateAsync<bool>("el => el.matches(':modal')"), "An open alert dialog must be modal.");
        await BrowserAssertions.ExpectFocusedAsync(page, cancel, "the Cancel button when the alert dialog opens");
        await BrowserAssertions.ExpectTextContainsAsync(status, "Last open change: opened by the user.", "alert dialog status");

        // Clicking the backdrop does not close it.
        var dialogRect = await page.RectAsync(content);
        var backdropX = dialogRect.Left > 20 ? 8 : dialogRect.Right + 8;
        var backdropY = dialogRect.Top > 20 ? 8 : dialogRect.Bottom + 8;
        await page.Page.Mouse.ClickAsync((float)backdropX, (float)backdropY);
        await page.WaitForFramesAsync(2);
        await page.ExpectAttributeAsync(content, "data-state", "open");
        await page.ExpectAttributeAsync(trigger, "aria-expanded", "true");
        Assert.True(await content.EvaluateAsync<bool>("el => el.matches(':modal')"), "A backdrop click must not dismiss an alert dialog.");
        await BrowserAssertions.ExpectTextContainsAsync(status, "Last choice: none yet.", "alert dialog status");
        await BrowserAssertions.ExpectTextContainsAsync(status, "Deletions confirmed: 0.", "alert dialog status");
        await BrowserAssertions.ExpectTextContainsAsync(status, "Last open change: opened by the user.", "alert dialog status");

        // Cancel closes without running the action, and focus returns to the trigger.
        await page.ClickAsync(cancel);
        await page.ExpectAttributeAsync(content, "data-state", "closed");
        await page.ExpectAttributeAsync(trigger, "aria-expanded", "false");
        await page.ExpectAttributeAsync(root, "data-state", "closed");
        Assert.False(await content.EvaluateAsync<bool>("el => el.matches(':modal')"), "Cancel should close the alert dialog.");
        await BrowserAssertions.ExpectFocusedAsync(page, trigger, "the alert dialog trigger after Cancel");
        await BrowserAssertions.ExpectTextContainsAsync(status, "Last choice: kept.", "alert dialog status");
        await BrowserAssertions.ExpectTextContainsAsync(status, "Deletions confirmed: 0.", "alert dialog status");
        await BrowserAssertions.ExpectTextContainsAsync(status, "Last open change: closed by the user.", "alert dialog status");

        // Action runs the caller's handler and closes.
        await page.ClickAsync(trigger);
        await page.ExpectAttributeAsync(content, "data-state", "open");
        await BrowserAssertions.ExpectFocusedAsync(page, cancel, "the Cancel button on reopen");
        await page.ClickAsync(action);
        await page.ExpectAttributeAsync(content, "data-state", "closed");
        await page.ExpectAttributeAsync(trigger, "aria-expanded", "false");
        await page.ExpectAttributeAsync(root, "data-state", "closed");
        await BrowserAssertions.ExpectFocusedAsync(page, trigger, "the alert dialog trigger after Action");
        await BrowserAssertions.ExpectTextContainsAsync(status, "Last choice: deleted.", "alert dialog status");
        await BrowserAssertions.ExpectTextContainsAsync(status, "Deletions confirmed: 1.", "alert dialog status");
        await BrowserAssertions.ExpectTextContainsAsync(status, "Last open change: closed by the user.", "alert dialog status");

        // Escape cancels (closes) too, returning focus to the trigger.
        await page.ClickAsync(trigger);
        await page.ExpectAttributeAsync(content, "data-state", "open");
        await page.PressAsync("Escape");
        await page.ExpectAttributeAsync(content, "data-state", "closed");
        await page.ExpectAttributeAsync(trigger, "aria-expanded", "false");
        await BrowserAssertions.ExpectFocusedAsync(page, trigger, "the alert dialog trigger after Escape");

        // Uncontrolled publish dialog: Action increments the publish count and closes.
        var uncontrolled = blocks.Nth(1);
        var publishTrigger = uncontrolled.Locator("[data-slot=alert-dialog-trigger]");
        var publishContent = uncontrolled.Locator("[data-slot=alert-dialog-content]");
        var publishCancel = publishContent.Locator("[data-slot=alert-dialog-cancel]");
        var publishAction = publishContent.Locator("[data-slot=alert-dialog-action]");
        var publishStatus = uncontrolled.Locator(".bc-alert-dialog-demo-note").Last;
        await page.ExpectAttributeAsync(publishContent, "data-state", "closed");

        await page.ClickAsync(publishTrigger);
        await page.ExpectAttributeAsync(publishContent, "data-state", "open");
        await page.ExpectAttributeAsync(publishTrigger, "aria-expanded", "true");
        await BrowserAssertions.ExpectFocusedAsync(page, publishCancel, "the Cancel button on the uncontrolled alert dialog");
        await page.ClickAsync(publishAction);
        await page.ExpectAttributeAsync(publishContent, "data-state", "closed");
        await page.ExpectAttributeAsync(publishTrigger, "aria-expanded", "false");
        await BrowserAssertions.ExpectFocusedAsync(page, publishTrigger, "the uncontrolled alert dialog trigger after Publish");
        await BrowserAssertions.ExpectTextContainsAsync(publishStatus, "Publishes confirmed: 1.", "publish status");

        // Cancel on reopen closes without publishing again.
        await page.ClickAsync(publishTrigger);
        await page.ExpectAttributeAsync(publishContent, "data-state", "open");
        await page.ClickAsync(publishCancel);
        await page.ExpectAttributeAsync(publishContent, "data-state", "closed");
        await BrowserAssertions.ExpectTextContainsAsync(publishStatus, "Publishes confirmed: 1.", "publish status");

        // CloseOnBackdrop opts in: a backdrop click closes and reports once.
        var backdrop = blocks.Nth(2);
        var backdropTrigger = backdrop.Locator("[data-slot=alert-dialog-trigger]");
        var backdropContent = backdrop.Locator("[data-slot=alert-dialog-content]");
        var backdropStatus = backdrop.Locator(".bc-alert-dialog-demo-note").Last;
        await page.ExpectAttributeAsync(backdropContent, "data-state", "closed");
        await page.ClickAsync(backdropTrigger);
        await page.ExpectAttributeAsync(backdropContent, "data-state", "open");
        await BrowserAssertions.ExpectTextContainsAsync(backdropStatus, "Backdrop status: opened by the user.", "backdrop status");
        var optInRect = await page.RectAsync(backdropContent);
        var optInX = optInRect.Left > 20 ? 8 : optInRect.Right + 8;
        var optInY = optInRect.Top > 20 ? 8 : optInRect.Bottom + 8;
        await page.Page.Mouse.ClickAsync((float)optInX, (float)optInY);
        await page.WaitForFramesAsync(2);
        await page.ExpectAttributeAsync(backdropContent, "data-state", "closed");
        await page.ExpectAttributeAsync(backdropTrigger, "aria-expanded", "false");
        await BrowserAssertions.ExpectTextContainsAsync(backdropStatus, "Backdrop status: closed by the user.", "backdrop status");
        await BrowserAssertions.ExpectTextContainsAsync(backdropStatus, "Closes reported: 1.", "backdrop report count");
        await BrowserAssertions.ExpectFocusedAsync(page, backdropTrigger, "the alert dialog trigger after a backdrop close");

        page.AssertNoErrors();
    }
}
