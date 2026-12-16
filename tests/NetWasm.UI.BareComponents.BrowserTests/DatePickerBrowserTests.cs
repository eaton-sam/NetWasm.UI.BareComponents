using Xunit;

namespace NetWasm.UI.BareComponents.BrowserTests;

/// <summary>
/// Date &amp; time / DatePicker: the trigger opens the calendar popover, picking a day commits
/// the value and closes while returning focus to the trigger, Escape closes and restores focus,
/// the segmented input shares the value, and the page-controlled open state reports only user
/// changes.
/// </summary>
[Collection("Browser")]
public sealed class DatePickerBrowserTests
{
    private readonly SiteFixture fixture;

    public DatePickerBrowserTests(SiteFixture fixture)
    {
        this.fixture = fixture;
    }

    [Fact]
    public async Task Trigger_opens_pick_commits_and_closes_Escape_and_controlled_open()
    {
        await using var page = await fixture.OpenAsync("/components/date-picker");
        await BrowserAssertions.AssertComponentPageAsync(page, "Date Picker", "date-picker");

        var blocks = page.Page.Locator(".bc-date-picker-demo-block");
        Assert.Equal(2, await blocks.CountAsync());

        // Field plus calendar popover sharing one controlled value.
        var block = blocks.Nth(0);
        var root = block.Locator("[data-slot=date-picker]");
        var trigger = block.Locator("[data-slot=date-picker-trigger]");
        var content = block.Locator("[data-slot=date-picker-content]");
        var valueText = block.Locator("[data-slot=date-picker-value]");
        var note = block.Locator(".bc-date-picker-demo-note");
        var hidden = block.Locator("[data-slot=date-picker-hidden-input]");
        var daySegment = block.Locator("[data-slot=date-field-segment][data-type=day]");

        await page.ExpectAttributeAsync(root, "role", "group");
        await page.ExpectAttributeAsync(root, "data-state", "closed");
        await page.ExpectAttributeAsync(trigger, "aria-haspopup", "dialog");
        await page.ExpectAttributeAsync(trigger, "aria-expanded", "false");
        await page.ExpectAttributeAsync(trigger, "data-state", "closed");
        await page.ExpectAttributeAsync(content, "role", "dialog");
        await page.ExpectAttributeAsync(content, "popover", "auto");
        await page.ExpectAttributeAsync(content, "data-state", "closed");
        await BrowserAssertions.ExpectTextAsync(valueText, "2024-01-15", "date-picker value text");
        await BrowserAssertions.ExpectInputValueAsync(hidden, "2024-01-15", "date-picker hidden input");
        await BrowserAssertions.ExpectTextContainsAsync(note, "Last change: none yet", "date-picker note");
        Assert.False(await content.EvaluateAsync<bool>("el => el.matches(':popover-open')"), "A closed date picker must not be open.");

        // The trigger opens the calendar popover placed below its trigger.
        await page.ClickAsync(trigger);
        await page.ExpectAttributeAsync(root, "data-state", "open");
        await page.ExpectAttributeAsync(trigger, "aria-expanded", "true");
        await page.ExpectAttributeAsync(trigger, "data-state", "open");
        await page.ExpectAttributeAsync(content, "data-state", "open");
        Assert.True(await content.EvaluateAsync<bool>("el => el.matches(':popover-open')"), "The date picker calendar should be open.");
        await OverlayBrowserHelpers.AssertPlacedAdjacentAsync(page, trigger, content, expectedSide: null, expectedAlign: "start");
        await BrowserAssertions.ExpectTextAsync(content.Locator("[data-slot=calendar-title]"), "January 2024", "date-picker calendar title");
        await page.ExpectAttributeAsync(content.Locator("[data-slot=calendar-prev]"), "disabled", "");
        await page.ExpectAttributeAsync(content.Locator("[data-slot=calendar-cell][data-selected]"), "data-value", "2024-01-15");

        // Picking a day commits the value, closes the panel and returns focus to the trigger.
        await page.ClickAsync(content.Locator("[data-slot=calendar-cell][data-value='2024-01-20']").First);
        await page.ExpectAttributeAsync(content, "data-state", "closed");
        await page.ExpectAttributeAsync(trigger, "aria-expanded", "false");
        await page.ExpectAttributeAsync(root, "data-state", "closed");
        Assert.False(await content.EvaluateAsync<bool>("el => el.matches(':popover-open')"), "Picking a day should close the date picker.");
        await BrowserAssertions.ExpectFocusedAsync(page, trigger, "the date-picker trigger after picking a day");
        await BrowserAssertions.ExpectTextAsync(valueText, "2024-01-20", "date-picker value text after pick");
        await BrowserAssertions.ExpectInputValueAsync(hidden, "2024-01-20", "date-picker hidden input after pick");
        await BrowserAssertions.ExpectTextContainsAsync(note, "Last change: 2024-01-20", "date-picker note after pick");
        await BrowserAssertions.ExpectInputValueAsync(daySegment, "20", "date-picker day segment after pick");

        // Escape closes and returns focus without changing the value.
        await page.ClickAsync(trigger);
        await page.ExpectAttributeAsync(content, "data-state", "open");
        await page.PressAsync("Escape");
        await page.ExpectAttributeAsync(content, "data-state", "closed");
        await page.ExpectAttributeAsync(trigger, "aria-expanded", "false");
        await page.ExpectAttributeAsync(root, "data-state", "closed");
        Assert.False(await content.EvaluateAsync<bool>("el => el.matches(':popover-open')"), "Escape should close the date picker.");
        await BrowserAssertions.ExpectFocusedAsync(page, trigger, "the date-picker trigger after Escape");
        await BrowserAssertions.ExpectTextContainsAsync(note, "Last change: 2024-01-20", "date-picker note after Escape");

        // The segmented input shares the same value and does not open the popover.
        await InteractionBrowserHelpers.ReplaceTextAsync(page, daySegment, "14");
        await BrowserAssertions.ExpectInputValueAsync(hidden, "2024-01-14", "date-picker hidden input after typing");
        await BrowserAssertions.ExpectTextAsync(valueText, "2024-01-14", "date-picker value text after typing");
        await BrowserAssertions.ExpectTextContainsAsync(note, "Last change: 2024-01-14", "date-picker note after typing");
        await page.ExpectAttributeAsync(content, "data-state", "closed");

        // Trigger-only picker with the open state controlled by the page.
        var controlled = blocks.Nth(1);
        var cRoot = controlled.Locator("[data-slot=date-picker]");
        var cTrigger = controlled.Locator("[data-slot=date-picker-trigger]");
        var cContent = controlled.Locator("[data-slot=date-picker-content]");
        var cValueText = controlled.Locator("[data-slot=date-picker-value]");
        var cNote = controlled.Locator(".bc-date-picker-demo-note");
        var buttons = controlled.Locator(".bc-date-picker-demo-button");
        await BrowserAssertions.ExpectTextAsync(cValueText, "2024-01-15", "controlled date-picker value text");
        await BrowserAssertions.ExpectTextContainsAsync(cNote, "Last open change: none yet", "controlled date-picker note");

        // Page writes open directly: the UI follows and no user callback fires.
        await page.ClickAsync(buttons.Nth(0));
        await page.ExpectAttributeAsync(cContent, "data-state", "open");
        await page.ExpectAttributeAsync(cTrigger, "aria-expanded", "true");
        await BrowserAssertions.ExpectTextContainsAsync(cNote, "Last open change: none yet", "controlled date-picker note after page open");

        // Clicking the page close button outside the open auto popover light-dismisses it first,
        // which is a user close and reports; the button's write then closes the already closed state.
        await page.ClickAsync(buttons.Nth(1));
        await page.ExpectAttributeAsync(cContent, "data-state", "closed");
        await page.ExpectAttributeAsync(cTrigger, "aria-expanded", "false");
        await BrowserAssertions.ExpectTextContainsAsync(cNote, "Last open change: closed by the user", "controlled date-picker note after outside click");

        // Reopen from the page and write the close directly (no pointer gesture outside the panel):
        // the popover closes without firing the user callback.
        await page.ClickAsync(buttons.Nth(0));
        await page.ExpectAttributeAsync(cContent, "data-state", "open");
        await BrowserAssertions.ExpectTextContainsAsync(cNote, "Last open change: closed by the user", "controlled date-picker note after reopening from page");
        await buttons.Nth(1).EvaluateAsync("el => el.click()");
        await page.WaitForFramesAsync(1);
        await page.ExpectAttributeAsync(cContent, "data-state", "closed");
        await page.ExpectAttributeAsync(cTrigger, "aria-expanded", "false");
        await BrowserAssertions.ExpectTextContainsAsync(cNote, "Last open change: closed by the user", "controlled date-picker note after programmatic close");

        // User trigger open reports; Escape reports the close and restores focus.
        await page.ClickAsync(cTrigger);
        await page.ExpectAttributeAsync(cContent, "data-state", "open");
        await BrowserAssertions.ExpectTextContainsAsync(cNote, "Last open change: opened by the user", "controlled date-picker note after user open");
        await page.PressAsync("Escape");
        await page.ExpectAttributeAsync(cContent, "data-state", "closed");
        await page.ExpectAttributeAsync(cRoot, "data-state", "closed");
        await BrowserAssertions.ExpectTextContainsAsync(cNote, "Last open change: closed by the user", "controlled date-picker note after Escape");
        await BrowserAssertions.ExpectFocusedAsync(page, cTrigger, "the controlled date-picker trigger after Escape");

        // Picking a day in the controlled-open picker commits, closes and reports through the handler.
        await page.ClickAsync(cTrigger);
        await page.ExpectAttributeAsync(cContent, "data-state", "open");
        await page.ClickAsync(cContent.Locator("[data-slot=calendar-cell][data-value='2024-01-18']").First);
        await page.ExpectAttributeAsync(cContent, "data-state", "closed");
        await page.ExpectAttributeAsync(cTrigger, "aria-expanded", "false");
        await BrowserAssertions.ExpectTextContainsAsync(cNote, "Last open change: closed by the user", "controlled date-picker note after pick");
        await BrowserAssertions.ExpectTextAsync(cValueText, "2024-01-18", "controlled date-picker value text after pick");

        page.AssertNoErrors();
    }
}
