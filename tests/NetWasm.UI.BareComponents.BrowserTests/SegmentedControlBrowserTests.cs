using Microsoft.Playwright;
using Xunit;

namespace NetWasm.UI.BareComponents.BrowserTests;

/// <summary>
/// Forms / SegmentedControl: clicking a segment selects it (<c>data-state="active"</c>,
/// <c>aria-checked</c> and roving tabindex all follow), arrow keys move and select, and a
/// disabled segment is inert.
/// </summary>
[Collection("Browser")]
public sealed class SegmentedControlBrowserTests
{
    private readonly SiteFixture fixture;

    public SegmentedControlBrowserTests(SiteFixture fixture)
    {
        this.fixture = fixture;
    }

    [Fact]
    public async Task Click_selects_segment_and_disabled_segment_is_inert()
    {
        await using var page = await fixture.OpenAsync("/components/segmented-control");
        await BrowserAssertions.AssertComponentPageAsync(page, "Segmented Control", "segmented-control");

        var demo = page.Page.Locator(".bc-segmented-control-demo");
        var controls = demo.Locator("[data-slot=segmented-control]");
        Assert.Equal(2, await controls.CountAsync());
        var notes = demo.Locator(".bc-segmented-control-demo-note");

        // Horizontal controlled control starts on list.
        var group = controls.Nth(0);
        await page.ExpectAttributeAsync(group, "role", "radiogroup");
        await page.ExpectAttributeAsync(group, "aria-orientation", "horizontal");
        await page.ExpectAttributeAsync(group, "data-orientation", "horizontal");
        var items = group.Locator("[data-slot=segmented-control-item]");
        Assert.Equal(3, await items.CountAsync());
        var list = group.Locator("[data-slot-value=list]");
        var grid = group.Locator("[data-slot-value=grid]");
        var board = group.Locator("[data-slot-value=board]");
        await page.ExpectAttributeAsync(list, "role", "radio");
        await page.ExpectAttributeAsync(list, "data-state", "active");
        await page.ExpectAttributeAsync(list, "aria-checked", "true");
        await page.ExpectAttributeAsync(list, "data-checked", "");
        await page.ExpectAttributeAsync(list, "tabindex", "0");
        await page.ExpectAttributeAsync(grid, "data-state", "inactive");
        await page.ExpectAttributeAsync(grid, "aria-checked", "false");
        await page.ExpectAttributeAsync(grid, "data-checked", null);
        await page.ExpectAttributeAsync(grid, "tabindex", "-1");
        await page.ExpectAttributeAsync(board, "data-state", "inactive");
        await BrowserAssertions.ExpectTextContainsAsync(notes.Nth(0), "View: list.", "view note");

        // Clicking Grid picks it and moves the active/checked state and tab stop.
        await page.ClickAsync(grid);
        await page.ExpectAttributeAsync(grid, "data-state", "active");
        await page.ExpectAttributeAsync(grid, "aria-checked", "true");
        await page.ExpectAttributeAsync(grid, "data-checked", "");
        await page.ExpectAttributeAsync(grid, "tabindex", "0");
        await page.ExpectAttributeAsync(list, "data-state", "inactive");
        await page.ExpectAttributeAsync(list, "aria-checked", "false");
        await page.ExpectAttributeAsync(list, "data-checked", null);
        await page.ExpectAttributeAsync(list, "tabindex", "-1");
        await page.ExpectAttributeAsync(board, "data-state", "inactive");
        await BrowserAssertions.ExpectTextContainsAsync(notes.Nth(0), "View: grid.", "view note");

        // ArrowRight moves focus and selects Board.
        await page.PressAsync("ArrowRight");
        await BrowserAssertions.ExpectFocusedAsync(page, board, "board segment");
        await page.ExpectAttributeAsync(board, "data-state", "active");
        await page.ExpectAttributeAsync(board, "aria-checked", "true");
        await page.ExpectAttributeAsync(board, "data-checked", "");
        await page.ExpectAttributeAsync(board, "tabindex", "0");
        await page.ExpectAttributeAsync(grid, "data-state", "inactive");
        await page.ExpectAttributeAsync(grid, "aria-checked", "false");
        await page.ExpectAttributeAsync(grid, "tabindex", "-1");
        await BrowserAssertions.ExpectTextContainsAsync(notes.Nth(0), "View: board.", "view note");

        // Vertical control: compact is initially active; the spacious item is disabled and inert.
        var vertical = controls.Nth(1);
        await page.ExpectAttributeAsync(vertical, "aria-orientation", "vertical");
        await page.ExpectAttributeAsync(vertical, "data-orientation", "vertical");
        var comfortable = vertical.Locator("[data-slot-value=comfortable]");
        var compact = vertical.Locator("[data-slot-value=compact]");
        var spacious = vertical.Locator("[data-slot-value=spacious]");
        await page.ExpectAttributeAsync(compact, "data-state", "active");
        await page.ExpectAttributeAsync(compact, "aria-checked", "true");
        await page.ExpectAttributeAsync(compact, "tabindex", "0");
        await page.ExpectAttributeAsync(comfortable, "data-state", "inactive");
        await page.ExpectAttributeAsync(spacious, "data-state", "inactive");
        await page.ExpectAttributeAsync(spacious, "aria-checked", "false");
        await page.ExpectAttributeAsync(spacious, "data-disabled", "");
        await page.ExpectAttributeAsync(spacious, "data-checked", null);
        Assert.True(await spacious.IsDisabledAsync());

        await page.ClickAsync(spacious, new LocatorClickOptions { Force = true });
        await page.ExpectAttributeAsync(compact, "data-state", "active");
        await page.ExpectAttributeAsync(compact, "aria-checked", "true");
        await page.ExpectAttributeAsync(spacious, "data-state", "inactive");
        await page.ExpectAttributeAsync(spacious, "aria-checked", "false");

        // Clicking Comfortable works in the vertical control too.
        await page.ClickAsync(comfortable);
        await page.ExpectAttributeAsync(comfortable, "data-state", "active");
        await page.ExpectAttributeAsync(comfortable, "aria-checked", "true");
        await page.ExpectAttributeAsync(compact, "data-state", "inactive");
        await page.ExpectAttributeAsync(compact, "aria-checked", "false");

        page.AssertNoErrors();
    }
}
