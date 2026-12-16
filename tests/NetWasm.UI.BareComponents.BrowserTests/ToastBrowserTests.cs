using Microsoft.Playwright;
using Xunit;

namespace NetWasm.UI.BareComponents.BrowserTests;

/// <summary>
/// Overlays / Toast: <c>ToastProvider.Show</c> renders a toast with its parts and ARIA, F6 moves
/// focus to the region, the action button runs its callback and dismisses, the close button
/// dismisses and returns focus to the region, a promise toast updates in place to success, and
/// hovering a timed toast pauses its timer past the full duration.
/// </summary>
[Collection("Browser")]
public sealed class ToastBrowserTests
{
    private readonly SiteFixture fixture;

    public ToastBrowserTests(SiteFixture fixture)
    {
        this.fixture = fixture;
    }

    [Fact]
    public async Task Show_action_close_and_F6_focus_the_region()
    {
        await using var page = await fixture.OpenAsync("/components/toast");
        await BrowserAssertions.AssertComponentPageAsync(page, "Toast", "toast-provider");

        var block = page.Page.Locator(".bc-toast-demo-block");
        var buttons = block.Locator(".bc-toast-demo-row button");
        var note = block.Locator(".bc-toast-demo-note").Last;
        var region = page.Page.Locator("[data-slot=toast-region]");
        var list = page.Page.Locator("[data-slot=toast-list]");
        var toasts = page.Page.Locator("[data-slot=toast]");

        Assert.Equal(8, await buttons.CountAsync());
        await page.ExpectAttributeAsync(region, "role", "region");
        await page.ExpectAttributeAsync(region, "aria-label", "Notifications (F6)");
        await page.ExpectAttributeAsync(region, "tabindex", "-1");
        await page.ExpectAttributeAsync(list, "data-slot", "toast-list");
        Assert.Equal(0, await toasts.CountAsync());
        await BrowserAssertions.ExpectTextContainsAsync(note, "Last action: none yet", "toast status");

        // Saved: show a toast with its default parts and ARIA.
        await page.ClickAsync(buttons.Nth(0));
        var savedToast = toasts.First;
        await BrowserAssertions.ExpectTextAsync(savedToast.Locator("[data-slot=toast-title]"), "Saved", "saved toast title");
        await BrowserAssertions.ExpectTextAsync(savedToast.Locator("[data-slot=toast-description]"), "Your changes were saved.", "saved toast description");
        await page.ExpectAttributeAsync(savedToast, "role", "status");
        await page.ExpectAttributeAsync(savedToast, "aria-live", "polite");
        await page.ExpectAttributeAsync(savedToast, "aria-atomic", "true");
        await page.ExpectAttributeAsync(savedToast, "data-state", "open");
        await page.ExpectAttributeAsync(savedToast, "data-swipe-direction", "right");
        var titleId = await savedToast.Locator("[data-slot=toast-title]").GetAttributeAsync("id");
        var descriptionId = await savedToast.Locator("[data-slot=toast-description]").GetAttributeAsync("id");
        Assert.False(string.IsNullOrEmpty(titleId));
        Assert.False(string.IsNullOrEmpty(descriptionId));
        await page.ExpectAttributeAsync(savedToast, "aria-labelledby", titleId);
        await page.ExpectAttributeAsync(savedToast, "aria-describedby", descriptionId);
        var progress = savedToast.Locator("[data-slot=toast-progress]");
        await page.ExpectAttributeAsync(progress, "aria-hidden", "true");
        var fill = savedToast.Locator("[data-slot=toast-progress-fill]");
        var percentage = await fill.GetAttributeAsync("data-percentage");
        Assert.False(string.IsNullOrEmpty(percentage));
        Assert.EndsWith("%", percentage, StringComparison.Ordinal);
        Assert.Contains("--toast-progress-fill-width:", await fill.GetAttributeAsync("style") ?? "", StringComparison.Ordinal);
        var closeLabel = await savedToast.Locator("[data-slot=toast-close]").GetAttributeAsync("aria-label");
        Assert.Equal("Close", closeLabel);

        // F6 moves focus to the toast region.
        await page.PressAsync("F6");
        await BrowserAssertions.ExpectFocusedAsync(page, region, "the toast region after F6");

        // Show a toast with an Undo action: the action runs, its toast closes and focus moves to
        // the region; the first toast stays.
        await page.ClickAsync(buttons.Nth(1));
        await WaitForToastCountAsync(page, 2);
        var undoToast = toasts.Filter(new LocatorFilterOptions { HasText = "Message deleted" });
        await BrowserAssertions.ExpectTextAsync(undoToast.Locator("[data-slot=toast-title]"), "Message deleted", "undo toast title");
        await BrowserAssertions.ExpectTextAsync(undoToast.Locator("[data-slot=toast-description]"), "The conversation was moved to trash.", "undo toast description");
        var action = undoToast.Locator("[data-slot=toast-action]");
        await BrowserAssertions.ExpectTextAsync(action, "Undo", "toast action label");
        await page.ExpectAttributeAsync(action, "type", "button");
        await page.ClickAsync(action);
        await BrowserAssertions.ExpectTextContainsAsync(note, "Last action: Undo was clicked", "toast status after Undo");
        await page.ExpectAttributeAsync(undoToast, "data-state", "closing");
        await WaitForToastCountAsync(page, 1);
        await BrowserAssertions.ExpectFocusedAsync(page, region, "the toast region after the action dismissed its toast");

        // The close button dismisses the remaining toast and returns focus to the region.
        var remaining = toasts.First;
        await page.ClickAsync(remaining.Locator("[data-slot=toast-close]"));
        await page.ExpectAttributeAsync(remaining, "data-state", "closing");
        await WaitForToastCountAsync(page, 0);
        Assert.Equal(0, await toasts.CountAsync());
        await BrowserAssertions.ExpectFocusedAsync(page, region, "the toast region after the close button dismissed the toast");

        page.AssertNoErrors();
    }

    [Fact]
    public async Task Promise_resolves_to_success_and_hover_pauses_the_timer()
    {
        await using var page = await fixture.OpenAsync("/components/toast");
        await BrowserAssertions.AssertComponentPageAsync(page, "Toast", "toast-provider");

        var block = page.Page.Locator(".bc-toast-demo-block");
        var buttons = block.Locator(".bc-toast-demo-row button");
        var region = page.Page.Locator("[data-slot=toast-region]");
        var toasts = page.Page.Locator("[data-slot=toast]");
        var promiseButton = buttons.Filter(new LocatorFilterOptions { HasText = "Promise (saves)" });

        // The promise shows a persistent loading toast first.
        await page.ClickAsync(promiseButton);
        var toast = toasts.First;
        await BrowserAssertions.ExpectTextAsync(toast.Locator("[data-slot=toast-title]"), "Working", "loading toast title");
        await BrowserAssertions.ExpectTextAsync(toast.Locator("[data-slot=toast-description]"), "Saving your changes...", "loading toast description");
        await page.ExpectAttributeAsync(toast, "data-state", "open");
        await page.ExpectAttributeAsync(toast, "aria-live", "polite");
        var loadingTitleId = await toast.Locator("[data-slot=toast-title]").GetAttributeAsync("id");
        Assert.False(string.IsNullOrEmpty(loadingTitleId));
        Assert.Equal(0, await toast.Locator("[data-slot=toast-progress]").CountAsync());

        // When the fake save settles (~1.2 s) the same toast updates in place to the success options.
        await BrowserAssertions.ExpectTextAsync(toast.Locator("[data-slot=toast-title]"), "Saved", "promise success title");
        await BrowserAssertions.ExpectTextAsync(toast.Locator("[data-slot=toast-description]"), "Your changes were saved to the server.", "promise success description");
        await page.ExpectAttributeAsync(toast, "data-state", "open");
        Assert.Equal(1, await toasts.CountAsync());
        Assert.Equal(loadingTitleId, await toast.Locator("[data-slot=toast-title]").GetAttributeAsync("id"));
        Assert.True(
            await toast.Locator("[data-slot=toast-progress]").CountAsync() > 0,
            "The settled success toast should publish a progress indicator for its 4000 ms duration.");

        // Hovering the toast pauses its timer: it stays open well past its 4000 ms duration.
        await page.HoverAsync(toast);
        await Task.Delay(4300);
        Assert.Equal(1, await toasts.CountAsync());
        await page.ExpectAttributeAsync(toast, "data-state", "open");
        await BrowserAssertions.ExpectTextAsync(toast.Locator("[data-slot=toast-title]"), "Saved", "paused toast title");

        // Leaving and closing dismisses it cleanly and returns focus to the region.
        await page.Page.Mouse.MoveAsync(4, 4);
        await page.ClickAsync(toast.Locator("[data-slot=toast-close]"));
        await page.ExpectAttributeAsync(toast, "data-state", "closing");
        await WaitForToastCountAsync(page, 0);
        await BrowserAssertions.ExpectFocusedAsync(page, region, "the toast region after closing the promise toast");

        page.AssertNoErrors();
    }

    private static Task WaitForToastCountAsync(BrowserPage page, int count) =>
        page.Page.WaitForFunctionAsync(
            "count => document.querySelectorAll('[data-slot=toast]').length === count",
            count,
            new PageWaitForFunctionOptions { Timeout = 5000 });
}
