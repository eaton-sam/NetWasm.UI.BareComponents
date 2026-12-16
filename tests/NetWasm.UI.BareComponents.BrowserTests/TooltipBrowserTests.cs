using Xunit;

namespace NetWasm.UI.BareComponents.BrowserTests;

/// <summary>
/// Overlays / Tooltip: hovering opens after the delay (the provider's shared delay and the
/// per-tooltip override), keyboard focus opens at once, Escape closes, the trigger points at
/// the open content with <c>aria-describedby</c>, and one provider tooltip closes the previous.
/// </summary>
[Collection("Browser")]
public sealed class TooltipBrowserTests
{
    private readonly SiteFixture fixture;

    public TooltipBrowserTests(SiteFixture fixture)
    {
        this.fixture = fixture;
    }

    [Fact]
    public async Task Hover_opens_after_delay_keyboard_focus_is_instant_Escape_closes_and_aria_describedby_points_at_content()
    {
        await using var page = await fixture.OpenAsync("/components/tooltip");
        await BrowserAssertions.AssertComponentPageAsync(page, "Tooltip", "tooltip");

        var blocks = page.Page.Locator(".bc-tooltip-demo-block");
        Assert.Equal(2, await blocks.CountAsync());

        // Provider toolbar: Bold, Italic, Underline; shared 300 ms delay and skip window.
        var toolbar = blocks.Nth(0);
        var provider = toolbar.Locator("[data-slot=tooltip-provider]");
        Assert.Equal(1, await provider.CountAsync());
        var triggers = toolbar.Locator("[data-slot=tooltip-trigger]");
        var contents = toolbar.Locator("[data-slot=tooltip-content]");
        Assert.Equal(3, await triggers.CountAsync());
        Assert.Equal(3, await contents.CountAsync());
        var boldTrigger = triggers.Nth(0);
        var italicTrigger = triggers.Nth(1);
        var underlineTrigger = triggers.Nth(2);
        var boldContent = contents.Nth(0);
        var italicContent = contents.Nth(1);
        var underlineContent = contents.Nth(2);

        await page.ExpectAttributeAsync(boldTrigger, "aria-label", "Bold");
        await page.ExpectAttributeAsync(italicTrigger, "aria-label", "Italic");
        await page.ExpectAttributeAsync(underlineTrigger, "aria-label", "Underline");
        await page.ExpectAttributeAsync(boldContent, "role", "tooltip");
        await page.ExpectAttributeAsync(boldContent, "data-state", "closed");
        await page.ExpectAttributeAsync(boldTrigger, "aria-describedby", null);
        var boldContentId = await boldContent.GetAttributeAsync("id");
        var italicContentId = await italicContent.GetAttributeAsync("id");
        Assert.False(string.IsNullOrEmpty(boldContentId));
        Assert.False(string.IsNullOrEmpty(italicContentId));

        // Hovering Bold opens it only after the provider's 300 ms delay.
        await page.HoverAsync(boldTrigger);
        Assert.Equal("closed", await boldContent.GetAttributeAsync("data-state"));
        await BrowserAssertions.ExpectTextContainsAsync(boldContent, "Bold", "Bold tooltip text");
        await page.ExpectAttributeAsync(boldContent, "data-state", "delayed-open");
        await page.ExpectAttributeAsync(boldTrigger, "data-state", "delayed-open");
        await page.ExpectAttributeAsync(boldTrigger, "aria-describedby", boldContentId);
        Assert.True(await boldContent.EvaluateAsync<bool>("el => el.matches(':popover-open')"), "The open tooltip should be a shown popover.");
        await BrowserAssertions.ExpectTextContainsAsync(boldContent, "Bold", "Bold tooltip text");
        await OverlayBrowserHelpers.AssertPlacedAdjacentAsync(page, boldTrigger, boldContent, expectedSide: null, expectedAlign: null);

        // Moving to Italic inside the provider's skip window opens it at once and closes Bold.
        await page.HoverAsync(italicTrigger);
        await page.ExpectAttributeAsync(italicContent, "data-state", "instant-open");
        await page.ExpectAttributeAsync(italicTrigger, "aria-describedby", italicContentId);
        await page.ExpectAttributeAsync(boldContent, "data-state", "closed");
        await page.ExpectAttributeAsync(boldTrigger, "aria-describedby", null);

        // Leaving the pointer closes the tooltip.
        await page.Page.Mouse.MoveAsync(4, 4);
        await page.ExpectAttributeAsync(italicContent, "data-state", "closed");
        await page.ExpectAttributeAsync(italicTrigger, "aria-describedby", null);

        // The standalone quick tooltip (DelayMs 150): hover opens after the delay.
        var quickBlock = blocks.Nth(1);
        var quickTrigger = quickBlock.Locator("[data-slot=tooltip-trigger]");
        var quickContent = quickBlock.Locator("[data-slot=tooltip-content]");
        var quickContentId = await quickContent.GetAttributeAsync("id");
        Assert.False(string.IsNullOrEmpty(quickContentId));
        await page.ExpectAttributeAsync(quickContent, "data-state", "closed");
        await page.ExpectAttributeAsync(quickTrigger, "aria-describedby", null);

        await page.HoverAsync(quickTrigger);
        Assert.Equal("closed", await quickContent.GetAttributeAsync("data-state"));
        await Task.Delay(40);
        Assert.Equal("closed", await quickContent.GetAttributeAsync("data-state"));
        await page.ExpectAttributeAsync(quickContent, "data-state", "delayed-open");
        await page.ExpectAttributeAsync(quickTrigger, "data-state", "delayed-open");
        await page.ExpectAttributeAsync(quickTrigger, "aria-describedby", quickContentId);
        await page.ExpectAttributeAsync(quickContent, "role", "tooltip");
        await page.ExpectAttributeAsync(quickContent, "data-side", "right");
        Assert.True(await quickContent.EvaluateAsync<bool>("el => el.matches(':popover-open')"), "The quick tooltip should be a shown popover.");
        await OverlayBrowserHelpers.AssertPlacedAdjacentAsync(page, quickTrigger, quickContent, expectedSide: "right", expectedAlign: "center");
        Assert.False(await quickContent.EvaluateAsync<bool>("el => el.contains(document.activeElement)"), "A tooltip must never take focus.");

        // Escape closes the open tooltip and removes aria-describedby.
        await page.PressAsync("Escape");
        await page.ExpectAttributeAsync(quickContent, "data-state", "closed");
        await page.ExpectAttributeAsync(quickTrigger, "aria-describedby", null);
        Assert.False(await quickContent.EvaluateAsync<bool>("el => el.matches(':popover-open')"), "Escape should close the tooltip.");
        await page.Page.Mouse.MoveAsync(4, 4);

        // Keyboard focus (Tab from the previous toolbar trigger) opens the tooltip instantly.
        await underlineTrigger.FocusAsync();
        await page.WaitForFramesAsync(1);
        await page.ExpectAttributeAsync(underlineContent, "data-state", "instant-open");
        await page.PressAsync("Tab");
        await BrowserAssertions.ExpectFocusedAsync(page, quickTrigger, "the quick tooltip trigger after Tab");
        await page.ExpectAttributeAsync(quickContent, "data-state", "instant-open");
        await page.ExpectAttributeAsync(quickTrigger, "data-state", "instant-open");
        await page.ExpectAttributeAsync(quickTrigger, "aria-describedby", quickContentId);
        Assert.False(await quickContent.EvaluateAsync<bool>("el => el.contains(document.activeElement)"), "A tooltip must never take focus.");

        // Escape closes the keyboard-opened tooltip without moving focus off the trigger.
        await page.PressAsync("Escape");
        await page.ExpectAttributeAsync(quickContent, "data-state", "closed");
        await page.ExpectAttributeAsync(quickTrigger, "aria-describedby", null);
        await BrowserAssertions.ExpectFocusedAsync(page, quickTrigger, "the quick tooltip trigger after Escape");

        page.AssertNoErrors();
    }
}
