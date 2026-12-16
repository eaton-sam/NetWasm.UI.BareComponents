using Microsoft.Playwright;
using Xunit;

namespace NetWasm.UI.BareComponents.BrowserTests;

/// <summary>
/// Forms / ToggleGroup: single mode replaces the pressed item (and releases on a second click),
/// multiple mode toggles independently, arrow keys move focus without changing the selection,
/// Space selects the focused item and disabled items are skipped/inert.
/// </summary>
[Collection("Browser")]
public sealed class ToggleGroupBrowserTests
{
    private readonly SiteFixture fixture;

    public ToggleGroupBrowserTests(SiteFixture fixture)
    {
        this.fixture = fixture;
    }

    [Fact]
    public async Task Single_multiple_arrow_focus_only_and_space_selection()
    {
        await using var page = await fixture.OpenAsync("/components/toggle-group");
        await BrowserAssertions.AssertComponentPageAsync(page, "Toggle Group", "toggle-group");

        var demo = page.Page.Locator(".bc-toggle-group-demo");
        var groups = demo.Locator("[data-slot=toggle-group]");
        Assert.Equal(3, await groups.CountAsync());
        var notes = demo.Locator(".bc-toggle-group-demo-note");

        // Single group: center is selected initially.
        var single = groups.Nth(0);
        await page.ExpectAttributeAsync(single, "data-orientation", "horizontal");
        var singleItems = single.Locator("[data-slot=toggle-group-item]");
        Assert.Equal(3, await singleItems.CountAsync());
        var left = single.Locator("[data-slot-value=left]");
        var center = single.Locator("[data-slot-value=center]");
        var right = single.Locator("[data-slot-value=right]");
        await page.ExpectAttributeAsync(center, "aria-pressed", "true");
        await page.ExpectAttributeAsync(center, "data-pressed", "");
        await page.ExpectAttributeAsync(left, "aria-pressed", "false");
        await page.ExpectAttributeAsync(left, "data-pressed", null);
        await page.ExpectAttributeAsync(right, "aria-pressed", "false");
        await page.ExpectAttributeAsync(right, "data-pressed", null);
        await BrowserAssertions.ExpectTextContainsAsync(notes.Nth(0), "Selected: center.", "single group note");

        // Single mode: clicking left replaces center, clicking right replaces left.
        await page.ClickAsync(left);
        await page.ExpectAttributeAsync(left, "aria-pressed", "true");
        await page.ExpectAttributeAsync(left, "data-pressed", "");
        await page.ExpectAttributeAsync(center, "aria-pressed", "false");
        await page.ExpectAttributeAsync(center, "data-pressed", null);
        await page.ExpectAttributeAsync(right, "aria-pressed", "false");
        await BrowserAssertions.ExpectTextContainsAsync(notes.Nth(0), "Selected: left.", "single group note");

        await page.ClickAsync(right);
        await page.ExpectAttributeAsync(right, "aria-pressed", "true");
        await page.ExpectAttributeAsync(right, "data-pressed", "");
        await page.ExpectAttributeAsync(left, "aria-pressed", "false");
        await page.ExpectAttributeAsync(left, "data-pressed", null);
        await page.ExpectAttributeAsync(center, "aria-pressed", "false");
        await BrowserAssertions.ExpectTextContainsAsync(notes.Nth(0), "Selected: right.", "single group note");

        // Clicking the selected item again releases the selection.
        await page.ClickAsync(right);
        await page.ExpectAttributeAsync(right, "aria-pressed", "false");
        await page.ExpectAttributeAsync(right, "data-pressed", null);
        await page.ExpectAttributeAsync(left, "aria-pressed", "false");
        await page.ExpectAttributeAsync(center, "aria-pressed", "false");
        await BrowserAssertions.ExpectTextContainsAsync(notes.Nth(0), "Selected: none.", "single group note");

        // Select right again, then ArrowLeft moves focus to center without selecting it.
        await page.ClickAsync(right);
        await page.ExpectAttributeAsync(right, "aria-pressed", "true");
        await BrowserAssertions.ExpectTextContainsAsync(notes.Nth(0), "Selected: right.", "single group note");
        await page.PressAsync("ArrowLeft");
        await BrowserAssertions.ExpectFocusedAsync(page, center, "center toggle item after ArrowLeft");
        await page.ExpectAttributeAsync(center, "aria-pressed", "false");
        await page.ExpectAttributeAsync(right, "aria-pressed", "true");
        await page.ExpectAttributeAsync(right, "data-pressed", "");
        await BrowserAssertions.ExpectTextContainsAsync(notes.Nth(0), "Selected: right.", "single group note");

        // Space activates the focused item and selects it.
        await page.PressAsync(" ");
        await page.ExpectAttributeAsync(center, "aria-pressed", "true");
        await page.ExpectAttributeAsync(center, "data-pressed", "");
        await page.ExpectAttributeAsync(right, "aria-pressed", "false");
        await BrowserAssertions.ExpectTextContainsAsync(notes.Nth(0), "Selected: center.", "single group note");

        // Multiple group: bold starts pressed; clicking italic keeps both pressed.
        var multiple = groups.Nth(1);
        await page.ExpectAttributeAsync(multiple, "data-orientation", "horizontal");
        var bold = multiple.Locator("[data-slot-value=bold]");
        var italic = multiple.Locator("[data-slot-value=italic]");
        var underline = multiple.Locator("[data-slot-value=underline]");
        await page.ExpectAttributeAsync(bold, "aria-pressed", "true");
        await page.ExpectAttributeAsync(bold, "data-pressed", "");
        await page.ExpectAttributeAsync(italic, "aria-pressed", "false");
        await BrowserAssertions.ExpectTextContainsAsync(notes.Nth(1), "Pressed: bold.", "multiple group note");

        await page.ClickAsync(italic);
        await page.ExpectAttributeAsync(bold, "aria-pressed", "true");
        await page.ExpectAttributeAsync(bold, "data-pressed", "");
        await page.ExpectAttributeAsync(italic, "aria-pressed", "true");
        await page.ExpectAttributeAsync(italic, "data-pressed", "");
        await BrowserAssertions.ExpectTextContainsAsync(notes.Nth(1), "Pressed: bold, italic.", "multiple group note");

        // Clicking bold removes only bold; clicking italic removes italic (multiple mode toggles).
        await page.ClickAsync(bold);
        await page.ExpectAttributeAsync(bold, "aria-pressed", "false");
        await page.ExpectAttributeAsync(bold, "data-pressed", null);
        await page.ExpectAttributeAsync(italic, "aria-pressed", "true");
        await BrowserAssertions.ExpectTextContainsAsync(notes.Nth(1), "Pressed: italic.", "multiple group note");

        await page.ClickAsync(italic);
        await page.ExpectAttributeAsync(italic, "aria-pressed", "false");
        await page.ExpectAttributeAsync(italic, "data-pressed", null);
        await BrowserAssertions.ExpectTextContainsAsync(notes.Nth(1), "Pressed: none.", "multiple group note");

        // Disabled item publishes data-disabled, is disabled and cannot be pressed.
        await page.ExpectAttributeAsync(underline, "data-disabled", "");
        await page.ExpectAttributeAsync(underline, "aria-pressed", "false");
        await page.ExpectAttributeAsync(underline, "data-pressed", null);
        Assert.True(await underline.IsDisabledAsync());
        await page.ClickAsync(underline, new LocatorClickOptions { Force = true });
        await page.ExpectAttributeAsync(underline, "aria-pressed", "false");
        await page.ExpectAttributeAsync(underline, "data-pressed", null);
        await BrowserAssertions.ExpectTextContainsAsync(notes.Nth(1), "Pressed: none.", "multiple group note");

        // Vertical group publishes its orientation.
        var vertical = groups.Nth(2);
        await page.ExpectAttributeAsync(vertical, "data-orientation", "vertical");
        await page.ExpectAttributeAsync(vertical, "aria-label", null);

        page.AssertNoErrors();
    }
}
