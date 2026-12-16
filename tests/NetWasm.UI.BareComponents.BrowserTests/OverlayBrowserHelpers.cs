using Microsoft.Playwright;
using Xunit;

namespace NetWasm.UI.BareComponents.BrowserTests;

/// <summary>
/// Shared assertions for the overlay browser tests: the placement state attributes and the
/// geometry they describe.
/// </summary>
internal static class OverlayBrowserHelpers
{
    /// <summary>
    /// Asserts a floating panel publishes valid <c>data-side</c>/<c>data-align</c> attributes and
    /// that its rectangle is adjacent to the trigger on the side it reports (with an optional
    /// exact side and alignment when the demo's placement is deterministic).
    /// </summary>
    /// <param name="page">The open browser page.</param>
    /// <param name="trigger">The anchor/trigger locator.</param>
    /// <param name="content">The floating panel locator.</param>
    /// <param name="expectedSide">An exact expected <c>data-side</c>, or null to accept any valid side.</param>
    /// <param name="expectedAlign">An exact expected <c>data-align</c>, or null to accept any valid alignment.</param>
    public static async Task AssertPlacedAdjacentAsync(
        BrowserPage page,
        ILocator trigger,
        ILocator content,
        string? expectedSide = null,
        string? expectedAlign = null)
    {
        var side = await content.GetAttributeAsync("data-side");
        var align = await content.GetAttributeAsync("data-align");
        Assert.True(side is "top" or "right" or "bottom" or "left", "Expected data-side to be a placement side, but it was '" + (side ?? "(null)") + "'.");
        Assert.True(align is "start" or "center" or "end", "Expected data-align to be a placement alignment, but it was '" + (align ?? "(null)") + "'.");
        if (expectedSide is not null)
        {
            Assert.Equal(expectedSide, side);
        }

        if (expectedAlign is not null)
        {
            Assert.Equal(expectedAlign, align);
        }

        var triggerRect = await page.RectAsync(trigger);
        var contentRect = await page.RectAsync(content);
        Assert.True(contentRect.Width > 0 && contentRect.Height > 0, "The open panel must have a non-empty box.");

        const double gapTolerance = 24;
        const double edgeTolerance = 2.5;
        switch (side)
        {
            case "top":
                Assert.True(
                    contentRect.Bottom <= triggerRect.Top + 1,
                    "A top panel must sit above its trigger; panel bottom " + contentRect.Bottom + ", trigger top " + triggerRect.Top + ".");
                Assert.InRange(triggerRect.Top - contentRect.Bottom, 0, gapTolerance);
                break;
            case "bottom":
                Assert.True(
                    contentRect.Top >= triggerRect.Bottom - 1,
                    "A bottom panel must sit below its trigger; panel top " + contentRect.Top + ", trigger bottom " + triggerRect.Bottom + ".");
                Assert.InRange(contentRect.Top - triggerRect.Bottom, 0, gapTolerance);
                break;
            case "left":
                Assert.True(
                    contentRect.Right <= triggerRect.Left + 1,
                    "A left panel must sit left of its trigger; panel right " + contentRect.Right + ", trigger left " + triggerRect.Left + ".");
                Assert.InRange(triggerRect.Left - contentRect.Right, 0, gapTolerance);
                break;
            case "right":
                Assert.True(
                    contentRect.Left >= triggerRect.Right - 1,
                    "A right panel must sit right of its trigger; panel left " + contentRect.Left + ", trigger right " + triggerRect.Right + ".");
                Assert.InRange(contentRect.Left - triggerRect.Right, 0, gapTolerance);
                break;
        }

        if (expectedAlign is "start")
        {
            if (side is "top" or "bottom")
            {
                Assert.InRange(contentRect.Left - triggerRect.Left, -edgeTolerance, edgeTolerance);
            }
            else
            {
                Assert.InRange(contentRect.Top - triggerRect.Top, -edgeTolerance, edgeTolerance);
            }
        }
        else if (expectedAlign is "center")
        {
            if (side is "top" or "bottom")
            {
                Assert.InRange(contentRect.CenterX - triggerRect.CenterX, -edgeTolerance, edgeTolerance);
            }
            else
            {
                Assert.InRange(contentRect.CenterY - triggerRect.CenterY, -edgeTolerance, edgeTolerance);
            }
        }
    }
}
