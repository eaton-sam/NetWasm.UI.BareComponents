using Xunit;

namespace NetWasm.UI.BareComponents.BrowserTests;

/// <summary>
/// Pointer / Resizable: dragging a handle resizes both panes with live <c>data-dragging</c>,
/// keyboard arrows and Enter collapse/expand, min/max clamping and overdrag collapse, the
/// controlled size readout/CSS variable, and the nested vertical split's handle.
/// </summary>
[Collection("Browser")]
public sealed class ResizableBrowserTests
{
    private readonly SiteFixture fixture;

    public ResizableBrowserTests(SiteFixture fixture)
    {
        this.fixture = fixture;
    }

    [Fact]
    public async Task Drag_keyboard_collapse_clamp_and_vertical_nested_panes()
    {
        await using var page = await fixture.OpenAsync("/components/resizable");
        await BrowserAssertions.AssertComponentPageAsync(page, "Resizable", "resizable");

        var blocks = page.Page.Locator(".bc-resizable-demo-block");
        Assert.Equal(2, await blocks.CountAsync());

        var block = blocks.Nth(0);
        var root = block.Locator("[data-slot=resizable]").First;
        var handle = root.Locator("[data-slot=resizable-handle]");
        var left = root.Locator(".bc-resizable-panel-start");
        var right = root.Locator(".bc-resizable-panel-end");
        var note = block.Locator(".bc-resizable-demo-note");

        await page.ExpectAttributeAsync(root, "data-direction", "horizontal");
        await page.ExpectAttributeAsync(left, "data-size", "55");
        await page.ExpectAttributeAsync(right, "data-size", "45");
        await page.ExpectAttributeAsync(handle, "role", "separator");
        await page.ExpectAttributeAsync(handle, "aria-valuemin", "0");
        await page.ExpectAttributeAsync(handle, "aria-valuemax", "85");
        await page.ExpectAttributeAsync(handle, "aria-valuenow", "55");
        await page.ExpectAttributeAsync(handle, "aria-valuetext", "55%");
        await BrowserAssertions.ExpectTextContainsAsync(note, "Sizes now: left 55% · right 45%", "resizable note");
        await InteractionBrowserHelpers.ExpectStyleVarNearAsync(left, "--nwui-panel-size", 55, 0.01, "left panel size");
        await InteractionBrowserHelpers.ExpectStyleVarNearAsync(right, "--nwui-panel-size", 45, 0.01, "right panel size");

        // Drag the handle right by 20% of the root's width. Center the root and read both
        // rects fresh: the arrow keys below can scroll the page (NwUi 0.21 cannot prevent
        // per-key default actions, issue #78), so geometry read before them may be stale.
        async Task<(ElementRect Root, ElementRect Handle)> PrepareDragAsync()
        {
            await InteractionBrowserHelpers.CenterInViewportAsync(page, root);
            return (await page.RectAsync(root), await page.RectAsync(handle));
        }

        var (rootRect, handleRect) = await PrepareDragAsync();
        var sawDragging = false;
        await page.DragAsync(
            handleRect.CenterX,
            handleRect.CenterY,
            handleRect.CenterX + (rootRect.Width * 0.20),
            handleRect.CenterY,
            steps: 8,
            onStep: async () =>
            {
                if (await root.GetAttributeAsync("data-dragging") is not null
                    && await handle.GetAttributeAsync("data-dragging") is not null
                    && await handle.GetAttributeAsync("data-state") == "dragging")
                {
                    sawDragging = true;
                }
            });

        Assert.True(sawDragging, "Expected data-dragging on the root and handle and data-state=\"dragging\" during the drag.");
        await page.ExpectAttributeAsync(root, "data-dragging", null);
        await page.ExpectAttributeAsync(handle, "data-dragging", null);
        await page.ExpectAttributeAsync(handle, "data-state", "idle");
        await page.ExpectAttributeAsync(left, "data-size", "75");
        await page.ExpectAttributeAsync(right, "data-size", "25");
        await page.ExpectAttributeAsync(handle, "aria-valuenow", "75");
        await BrowserAssertions.ExpectTextContainsAsync(note, "Sizes now: left 75% · right 25%", "resizable note after drag");
        await InteractionBrowserHelpers.ExpectStyleVarNearAsync(left, "--nwui-panel-size", 75, 0.01, "left panel in drag");
        await InteractionBrowserHelpers.ExpectStyleVarNearAsync(right, "--nwui-panel-size", 25, 0.01, "right panel in drag");

        // Keyboard: arrows step, End/Home and Shift+Arrow go to the extremes, Enter/Space toggles collapse.
        await handle.FocusAsync();
        await page.PressAsync("End");
        await page.ExpectAttributeAsync(left, "data-size", "85");
        await page.ExpectAttributeAsync(right, "data-size", "15");
        await page.ExpectAttributeAsync(handle, "aria-valuenow", "85");
        await page.PressAsync("ArrowRight");
        await page.ExpectAttributeAsync(left, "data-size", "85");
        await page.PressAsync("ArrowLeft");
        await page.ExpectAttributeAsync(left, "data-size", "75");
        await page.ExpectAttributeAsync(right, "data-size", "25");
        await page.PressAsync("Enter");
        await page.ExpectAttributeAsync(left, "data-size", "0");
        await page.ExpectAttributeAsync(right, "data-size", "100");
        await page.ExpectAttributeAsync(left, "data-collapsed", "");
        await page.ExpectAttributeAsync(left, "data-expanded", null);
        await page.ExpectAttributeAsync(handle, "aria-valuenow", "0");
        await BrowserAssertions.ExpectTextContainsAsync(note, "Sizes now: left 0% · right 100%", "resizable note after collapse");
        await page.PressAsync("Enter");
        await page.ExpectAttributeAsync(left, "data-size", "20");
        await page.ExpectAttributeAsync(right, "data-size", "80");
        await page.ExpectAttributeAsync(left, "data-collapsed", null);
        await page.ExpectAttributeAsync(left, "data-expanded", "");
        await page.ExpectAttributeAsync(handle, "aria-valuenow", "20");

        // Drag far right clamps to the right panel's minimum; dragging far left collapses the collapsible panel.
        var (clampRootRect, clampHandleRect) = await PrepareDragAsync();
        await page.DragAsync(
            clampHandleRect.CenterX,
            clampHandleRect.CenterY,
            clampRootRect.Right + 100,
            clampHandleRect.CenterY,
            steps: 6);
        await page.ExpectAttributeAsync(left, "data-size", "85");
        await page.ExpectAttributeAsync(right, "data-size", "15");
        await page.ExpectAttributeAsync(left, "data-collapsed", null);

        (clampRootRect, clampHandleRect) = await PrepareDragAsync();
        await page.DragAsync(
            clampHandleRect.CenterX,
            clampHandleRect.CenterY,
            clampRootRect.Left - 100,
            clampHandleRect.CenterY,
            steps: 6);
        await page.ExpectAttributeAsync(left, "data-size", "0");
        await page.ExpectAttributeAsync(right, "data-size", "100");
        await page.ExpectAttributeAsync(left, "data-collapsed", "");
        await BrowserAssertions.ExpectTextContainsAsync(note, "Sizes now: left 0% · right 100%", "resizable note after overdrag collapse");

        // Three panes with a nested vertical split: arrows and a drag work on Y.
        var nestedBlock = blocks.Nth(1);
        var nested = nestedBlock.Locator("[data-slot=resizable][data-direction=vertical]");
        Assert.Equal(1, await nested.CountAsync());
        var nestedHandle = nested.Locator("[data-slot=resizable-handle]");
        var nestedPanels = nested.Locator("[data-slot=resizable-panel]");
        Assert.Equal(2, await nestedPanels.CountAsync());
        var editor = nestedPanels.Nth(0);
        var preview = nestedPanels.Nth(1);
        await page.ExpectAttributeAsync(nestedHandle, "aria-orientation", "vertical");
        await page.ExpectAttributeAsync(editor, "data-size", "60");
        await page.ExpectAttributeAsync(preview, "data-size", "40");

        await nestedHandle.FocusAsync();
        await page.PressAsync("ArrowDown");
        await page.ExpectAttributeAsync(editor, "data-size", "70");
        await page.ExpectAttributeAsync(preview, "data-size", "30");

        await InteractionBrowserHelpers.CenterInViewportAsync(page, nested);
        var nestedRect = await page.RectAsync(nested);
        var nestedHandleRect = await page.RectAsync(nestedHandle);
        await page.DragAsync(
            nestedHandleRect.CenterX,
            nestedHandleRect.CenterY,
            nestedHandleRect.CenterX,
            nestedHandleRect.CenterY - (nestedRect.Height * 0.20),
            steps: 6);
        await InteractionBrowserHelpers.ExpectNumberNearAsync(editor, "data-size", 50, 1, "nested editor after drag");
        await InteractionBrowserHelpers.ExpectNumberNearAsync(preview, "data-size", 50, 1, "nested preview after drag");

        page.AssertNoErrors();
    }
}
