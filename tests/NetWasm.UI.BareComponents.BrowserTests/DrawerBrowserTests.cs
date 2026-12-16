using Xunit;

namespace NetWasm.UI.BareComponents.BrowserTests;

/// <summary>
/// Known issue 3 from <c>BROWSER_TEST_PLAN.md</c>: the snap-point drawer must stay on screen at
/// every snap point (including after it was dismissed and reopened), and dragging the panel must
/// never start a text selection. The old dismiss path left a controlled active snap point at 0 so
/// the reopened drawer was open yet translated fully offscreen, and the drag had no
/// <c>user-select: none</c> while it was tracking the pointer.
/// </summary>
[Collection("Browser")]
public sealed class DrawerBrowserTests
{
    private readonly SiteFixture fixture;

    public DrawerBrowserTests(SiteFixture fixture)
    {
        this.fixture = fixture;
    }

    [Fact]
    public async Task Snap_drawer_stays_in_the_viewport_and_dragging_does_not_select_text()
    {
        await using var page = await fixture.OpenAsync("/components/drawer");
        var block = page.Page.Locator(".bc-drawer-demo-block").Nth(1);
        var trigger = block.Locator("[data-slot=drawer-trigger]");
        var content = block.Locator("[data-slot=drawer-content]");
        var viewport = page.Page.ViewportSize;
        Assert.NotNull(viewport);
        var width = viewport!.Width;
        var height = viewport.Height;

        await page.ClickAsync(trigger);
        await page.ExpectAttributeAsync(content, "data-state", "open");
        await page.ExpectAttributeAsync(content, "data-snap-point", "1");
        await page.WaitForFramesAsync(12);

        // Snap 1 (fully open): the bottom sheet is fully inside the viewport, pinned to the bottom edge.
        var full = await page.RectAsync(content);
        Assert.True(full.Width > 0 && full.Height > 0, "The open drawer must have a non-empty box.");
        Assert.InRange(full.Left, -1, 1);
        Assert.InRange(full.Right, width - 1, width + 1);
        Assert.InRange(full.Top, 0, height - 1);
        Assert.InRange(full.Bottom, height - 1, height + 1);

        // Drag the title text down 150px: no text selection may appear at any point of the drag.
        var titleBox = await block.Locator("[data-slot=drawer-title]").BoundingBoxAsync();
        Assert.NotNull(titleBox);
        var startX = titleBox!.X + 18;
        var startY = titleBox.Y + 8;
        var selectionDuringDrag = new List<string>();
        var sawSwiping = false;
        await page.DragAsync(startX, startY, startX, startY + 150, steps: 6, onStep: async () =>
        {
            var state = await page.Page.EvaluateAsync<string>(
                "() => { const s = window.getSelection(); const text = s ? s.toString() : ''; const collapsed = !s || s.isCollapsed; return (collapsed ? 'collapsed|' : 'range|') + text; }");
            selectionDuringDrag.Add(state);
            if (await content.GetAttributeAsync("data-swiping") is not null)
            {
                sawSwiping = true;
            }

            var rect = await page.RectAsync(content);
            Assert.True(rect.Top < height && rect.Bottom > 0, "During the drag the drawer must remain visible in the viewport, but its rect was " + Dump(rect) + ".");
            Assert.InRange(rect.Left, -1, 1);
            Assert.InRange(rect.Right, width - 1, width + 1);
        });

        Assert.True(sawSwiping, "Expected the drag to publish data-swiping while following the pointer.");
        foreach (var state in selectionDuringDrag)
        {
            Assert.True(state == "collapsed|", "Dragging the drawer must not create a text selection; selection was '" + state + "'.");
        }

        // Release settles at the half snap (0.5): its visible part is half the sheet, pinned to the bottom.
        await page.ExpectAttributeAsync(content, "data-snap-point", "0.5");
        await page.WaitForFramesAsync(16);
        Assert.Equal("collapsed|", await page.Page.EvaluateAsync<string>(
            "() => { const s = window.getSelection(); const text = s ? s.toString() : ''; const collapsed = !s || s.isCollapsed; return (collapsed ? 'collapsed|' : 'range|') + text; }"));

        var half = await page.RectAsync(content);
        var visibleTop = Math.Max(half.Top, 0);
        var visibleBottom = Math.Min(half.Bottom, height);
        var visibleHeight = visibleBottom - visibleTop;
        Assert.InRange(visibleHeight, (full.Height / 2) - 2, (full.Height / 2) + 2);
        Assert.InRange(half.Top, 0, height - 1);
        Assert.True(half.Bottom >= height - 1, "The half-open bottom sheet must still be pinned to the bottom edge; rect was " + Dump(half) + ".");
        Assert.InRange(half.Left, -1, 1);
        Assert.InRange(half.Right, width - 1, width + 1);

        // Drag the half-open sheet most of the way down to dismiss it (snap point 0 closes the drawer).
        var dismissStartY = Math.Max(half.Top, 0) + 24;
        await page.DragAsync(width / 2, dismissStartY, width / 2, dismissStartY + 135, steps: 5);
        await page.ExpectAttributeAsync(content, "data-state", "closed");

        // Reopening must show the drawer at a visible snap point (fully open), not offscreen at snap 0.
        await page.ClickAsync(trigger);
        await page.ExpectAttributeAsync(content, "data-state", "open");
        await page.ExpectAttributeAsync(content, "data-snap-point", "1");
        await page.WaitForFramesAsync(12);
        var reopened = await page.RectAsync(content);
        Assert.True(reopened.Width > 0 && reopened.Height > 0, "The reopened drawer must be visible, but its rect was " + Dump(reopened) + ".");
        Assert.InRange(reopened.Left, -1, 1);
        Assert.InRange(reopened.Right, width - 1, width + 1);
        Assert.InRange(reopened.Top, 0, height - 1);
        Assert.InRange(reopened.Bottom, height - 1, height + 1);

        // Escape still closes the drawer.
        await page.PressAsync("Escape");
        await page.ExpectAttributeAsync(content, "data-state", "closed");

        page.AssertNoErrors();
    }

    private static string Dump(ElementRect r) =>
        $"x={r.X:F1},y={r.Y:F1},w={r.Width:F1},h={r.Height:F1},right={r.Right:F1},bottom={r.Bottom:F1}";
}
