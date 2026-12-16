using Xunit;

namespace NetWasm.UI.BareComponents.BrowserTests;

/// <summary>
/// Date &amp; time / DateField: typing through the month/day/year segments with focus advance,
/// ArrowLeft/Right between segments, ArrowUp/Down and Page/Home/End edits, the invalid out-of-bounds
/// state with the raw segments kept, and the caller-driven invalid/disabled states.
/// </summary>
[Collection("Browser")]
public sealed class DateFieldBrowserTests
{
    private readonly SiteFixture fixture;

    public DateFieldBrowserTests(SiteFixture fixture)
    {
        this.fixture = fixture;
    }

    [Fact]
    public async Task Type_segments_keys_invalid_state_and_caller_invalid()
    {
        await using var page = await fixture.OpenAsync("/components/date-field");
        await BrowserAssertions.AssertComponentPageAsync(page, "Date Field", "date-field");

        var blocks = page.Page.Locator(".bc-date-field-demo-block");
        Assert.Equal(3, await blocks.CountAsync());

        var block = blocks.Nth(0);
        var root = block.Locator("[data-slot=date-field]");
        var note = block.Locator(".bc-date-field-demo-note");
        var hidden = root.Locator("[data-slot=date-field-hidden-input]");
        var month = root.Locator("[data-slot=date-field-segment][data-type=month]");
        var day = root.Locator("[data-slot=date-field-segment][data-type=day]");
        var year = root.Locator("[data-slot=date-field-segment][data-type=year]");

        await page.ExpectAttributeAsync(root, "role", "group");
        await page.ExpectAttributeAsync(root, "data-invalid", null);
        await BrowserAssertions.ExpectInputValueAsync(month, "1", "month segment");
        await BrowserAssertions.ExpectInputValueAsync(day, "15", "day segment");
        await BrowserAssertions.ExpectInputValueAsync(year, "2024", "year segment");
        await BrowserAssertions.ExpectInputValueAsync(hidden, "2024-01-15", "date hidden input");
        await BrowserAssertions.ExpectTextContainsAsync(note, "Last change: none yet", "date-field note");

        // Real typing: select the month's digit and type 3 / 14 / 2024; focus advances on each full segment.
        await InteractionBrowserHelpers.ReplaceTextAsync(page, month, "3142024");
        await BrowserAssertions.ExpectInputValueAsync(month, "3", "month after typing");
        await BrowserAssertions.ExpectInputValueAsync(day, "14", "day after typing");
        await BrowserAssertions.ExpectInputValueAsync(year, "2024", "year after typing");
        await BrowserAssertions.ExpectInputValueAsync(hidden, "2024-03-14", "hidden input after typing");
        await BrowserAssertions.ExpectTextContainsAsync(note, "Last change: 2024-03-14", "date-field note after typing");
        await page.ExpectAttributeAsync(root, "data-invalid", null);

        // ArrowLeft/Right move focus between segments without editing.
        await month.FocusAsync();
        await page.PressAsync("ArrowRight");
        await BrowserAssertions.ExpectFocusedAsync(page, day, "day segment after ArrowRight");
        await page.PressAsync("ArrowRight");
        await BrowserAssertions.ExpectFocusedAsync(page, year, "year segment after ArrowRight");
        await page.PressAsync("ArrowLeft");
        await BrowserAssertions.ExpectFocusedAsync(page, day, "day segment after ArrowLeft");
        await page.PressAsync("ArrowLeft");
        await BrowserAssertions.ExpectFocusedAsync(page, month, "month segment after ArrowLeft");

        // Arrow/Page/Home/End edits on the month segment.
        await page.PressAsync("ArrowUp");
        await BrowserAssertions.ExpectInputValueAsync(month, "4", "month after ArrowUp");
        await BrowserAssertions.ExpectTextContainsAsync(note, "Last change: 2024-04-14", "date-field note after ArrowUp");
        await page.PressAsync("ArrowDown");
        await BrowserAssertions.ExpectTextContainsAsync(note, "Last change: 2024-03-14", "date-field note after ArrowDown");
        await page.PressAsync("PageDown");
        await BrowserAssertions.ExpectInputValueAsync(month, "1", "month after PageDown");
        await BrowserAssertions.ExpectTextContainsAsync(note, "Last change: 2024-01-14", "date-field note after PageDown");
        await page.PressAsync("PageUp");
        await BrowserAssertions.ExpectTextContainsAsync(note, "Last change: 2024-03-14", "date-field note after PageUp");
        await page.PressAsync("Home");
        await BrowserAssertions.ExpectInputValueAsync(month, "1", "month after Home");
        await page.PressAsync("End");
        await BrowserAssertions.ExpectInputValueAsync(month, "12", "month after End");
        await BrowserAssertions.ExpectTextContainsAsync(note, "Last change: 2024-12-14", "date-field note after month End");

        // Day Home/End bounds.
        await day.FocusAsync();
        await page.PressAsync("Home");
        await BrowserAssertions.ExpectInputValueAsync(day, "1", "day after Home");
        await BrowserAssertions.ExpectTextContainsAsync(note, "Last change: 2024-12-01", "date-field note after day Home");
        await page.PressAsync("End");
        await BrowserAssertions.ExpectInputValueAsync(day, "31", "day after End");
        await BrowserAssertions.ExpectTextContainsAsync(note, "Last change: 2024-12-31", "date-field note after day End");

        // Out-of-bounds year 2025: the raw text stays, the field publishes invalid, and the value is null.
        await InteractionBrowserHelpers.ReplaceTextAsync(page, year, "2025");
        await BrowserAssertions.ExpectInputValueAsync(year, "2025", "year after out-of-range typing");
        await BrowserAssertions.ExpectInputValueAsync(hidden, "", "hidden input while invalid");
        await page.ExpectAttributeAsync(root, "data-invalid", "");
        await page.ExpectAttributeAsync(root, "aria-invalid", "true");
        await page.ExpectAttributeAsync(year, "aria-invalid", "true");
        await BrowserAssertions.ExpectTextContainsAsync(note, "Last change: cleared or incomplete", "date-field note while invalid");

        // Back in 2024: the field recovers.
        await InteractionBrowserHelpers.ReplaceTextAsync(page, year, "2024");
        await BrowserAssertions.ExpectInputValueAsync(hidden, "2024-12-31", "hidden input after fixing year");
        await page.ExpectAttributeAsync(root, "data-invalid", null);
        await BrowserAssertions.ExpectTextContainsAsync(note, "Last change: 2024-12-31", "date-field note after fixing year");

        // Caller-driven invalid prop shows the error part and ARIA state.
        var callerBlock = blocks.Nth(1);
        var callerRoot = callerBlock.Locator("[data-slot=date-field]");
        var toggle = callerBlock.Locator(".bc-date-field-demo-button");
        await page.ExpectAttributeAsync(callerRoot, "data-invalid", null);
        Assert.Equal(0, await callerBlock.Locator("[data-slot=date-field-error]").CountAsync());
        await page.ClickAsync(toggle);
        await page.ExpectAttributeAsync(callerRoot, "data-invalid", "");
        await page.ExpectAttributeAsync(callerRoot, "aria-invalid", "true");
        var error = callerBlock.Locator("[data-slot=date-field-error]");
        Assert.Equal(1, await error.CountAsync());
        await BrowserAssertions.ExpectTextAsync(error, "That date is no longer available.", "date-field error");
        await page.ClickAsync(toggle);
        await page.ExpectAttributeAsync(callerRoot, "data-invalid", null);
        Assert.Equal(0, await callerBlock.Locator("[data-slot=date-field-error]").CountAsync());

        // Disabled field blocks input and publishes disabled state on every segment.
        var disabledBlock = blocks.Nth(2);
        var disabledRoot = disabledBlock.Locator("[data-slot=date-field]");
        await page.ExpectAttributeAsync(disabledRoot, "data-disabled", "");
        var disabledSegments = disabledRoot.Locator("[data-slot=date-field-segment]");
        Assert.Equal(3, await disabledSegments.CountAsync());
        for (var i = 0; i < 3; i++)
        {
            var segment = disabledSegments.Nth(i);
            await page.ExpectAttributeAsync(segment, "disabled", "");
            await page.ExpectAttributeAsync(segment, "data-disabled", "");
            await page.ExpectAttributeAsync(segment, "aria-disabled", "true");
        }

        var lockedDay = disabledRoot.Locator("[data-slot=date-field-segment][data-type=day]");
        var lockedRect = await InteractionBrowserHelpers.ScrollAndRectAsync(page, lockedDay);
        await InteractionBrowserHelpers.ClickPointAsync(page, lockedRect.CenterX, lockedRect.CenterY);
        await BrowserAssertions.ExpectInputValueAsync(lockedDay, "15", "disabled day segment after a click");

        page.AssertNoErrors();
    }
}
