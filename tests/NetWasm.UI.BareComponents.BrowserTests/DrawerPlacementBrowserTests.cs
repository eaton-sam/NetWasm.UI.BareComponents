using Xunit;

namespace NetWasm.UI.BareComponents.BrowserTests;

/// <summary>
/// Overlays / Drawer placement (the snap-drag known issue is covered by
/// <see cref="DrawerBrowserTests"/>): each placement publishes <c>data-placement</c> and pins
/// the sheet to its viewport edge with a non-empty box inside the viewport; Escape closes it
/// and returns focus to the trigger.
/// </summary>
[Collection("Browser")]
public sealed class DrawerPlacementBrowserTests
{
    private readonly SiteFixture fixture;

    public DrawerPlacementBrowserTests(SiteFixture fixture)
    {
        this.fixture = fixture;
    }

    [Fact]
    public async Task Each_placement_pins_the_sheet_to_its_edge_and_Escape_closes()
    {
        await using var page = await fixture.OpenAsync("/components/drawer");
        await BrowserAssertions.AssertComponentPageAsync(page, "Drawer", "drawer");

        var block = page.Page.Locator(".bc-drawer-demo-block").Nth(0);
        var root = block.Locator("[data-slot=drawer]");
        var trigger = block.Locator("[data-slot=drawer-trigger]");
        var content = block.Locator("[data-slot=drawer-content]");
        var status = block.Locator(".bc-drawer-demo-row .bc-drawer-demo-note");
        var placementButtons = block.Locator(".bc-drawer-demo-button");
        var viewport = page.Page.ViewportSize;
        Assert.NotNull(viewport);
        var width = viewport!.Width;
        var height = viewport.Height;

        await page.ExpectAttributeAsync(content, "data-state", "closed");
        await page.ExpectAttributeAsync(trigger, "aria-haspopup", "dialog");
        await page.ExpectAttributeAsync(trigger, "aria-expanded", "false");
        await BrowserAssertions.ExpectTextContainsAsync(status, "Placement: right.", "drawer status");

        var placements = new[] { ("right", 0), ("left", 1), ("top", 2), ("bottom", 3) };
        foreach (var (placement, buttonIndex) in placements)
        {
            await page.ClickAsync(placementButtons.Nth(buttonIndex));
            await page.ExpectAttributeAsync(content, "data-placement", placement);
            await BrowserAssertions.ExpectTextContainsAsync(status, "Placement: " + placement + ".", "drawer status");

            await page.ClickAsync(trigger);
            await page.ExpectAttributeAsync(content, "data-state", "open");
            await page.ExpectAttributeAsync(trigger, "aria-expanded", "true");
            await page.ExpectAttributeAsync(root, "data-state", "open");
            await page.WaitForFramesAsync(4);

            var rect = await page.RectAsync(content);
            Assert.True(rect.Width > 0 && rect.Height > 0, "The " + placement + " drawer must have a non-empty box, but its rect was " + rect.Width + "x" + rect.Height + ".");
            Assert.True(rect.Left >= -2 && rect.Right <= width + 2, "The " + placement + " drawer must stay horizontally inside the viewport; left=" + rect.Left + ", right=" + rect.Right + ", viewport=" + width + ".");
            Assert.True(rect.Top >= -2 && rect.Bottom <= height + 2, "The " + placement + " drawer must stay vertically inside the viewport; top=" + rect.Top + ", bottom=" + rect.Bottom + ", viewport=" + height + ".");

            switch (placement)
            {
                case "right":
                    Assert.InRange(rect.Right, width - 2, width + 2);
                    Assert.InRange(rect.Left, width - 322, width - 318);
                    Assert.InRange(rect.Top, -2, 2);
                    Assert.InRange(rect.Bottom, height - 2, height + 2);
                    break;
                case "left":
                    Assert.InRange(rect.Left, -2, 2);
                    Assert.InRange(rect.Right, 318, 322);
                    Assert.InRange(rect.Top, -2, 2);
                    Assert.InRange(rect.Bottom, height - 2, height + 2);
                    break;
                case "top":
                    Assert.InRange(rect.Left, -2, 2);
                    Assert.InRange(rect.Right, width - 2, width + 2);
                    Assert.InRange(rect.Top, -2, 2);
                    Assert.InRange(rect.Bottom, 254, 258);
                    break;
                case "bottom":
                    Assert.InRange(rect.Left, -2, 2);
                    Assert.InRange(rect.Right, width - 2, width + 2);
                    Assert.InRange(rect.Bottom, height - 2, height + 2);
                    Assert.InRange(rect.Top, height - 322, height - 318);
                    break;
            }

            await page.PressAsync("Escape");
            await page.ExpectAttributeAsync(content, "data-state", "closed");
            await page.ExpectAttributeAsync(trigger, "aria-expanded", "false");
            await page.ExpectAttributeAsync(root, "data-state", "closed");
            await BrowserAssertions.ExpectFocusedAsync(page, trigger, "the drawer trigger after Escape (" + placement + ")");
            await BrowserAssertions.ExpectTextContainsAsync(status, "Last open change: closed by the user.", "drawer status");
        }

        page.AssertNoErrors();
    }
}
