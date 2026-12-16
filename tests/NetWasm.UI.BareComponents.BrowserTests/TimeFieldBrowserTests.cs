using Xunit;

namespace NetWasm.UI.BareComponents.BrowserTests;

/// <summary>
/// Date &amp; time / TimeField: typing across the 24-hour segments, segment spin with wraparound,
/// the 12-hour hour range and AM/PM segment (arrow toggle and typing a/p), and the disabled field.
/// </summary>
[Collection("Browser")]
public sealed class TimeFieldBrowserTests
{
    private readonly SiteFixture fixture;

    public TimeFieldBrowserTests(SiteFixture fixture)
    {
        this.fixture = fixture;
    }

    [Fact]
    public async Task Segment_typing_spin_ampm_toggle_and_hour12()
    {
        await using var page = await fixture.OpenAsync("/components/time-field");
        await BrowserAssertions.AssertComponentPageAsync(page, "Time Field", "time-field");

        var blocks = page.Page.Locator(".bc-time-field-demo-block");
        Assert.Equal(3, await blocks.CountAsync());

        // 24-hour uncontrolled alarm.
        var block = blocks.Nth(0);
        var root = block.Locator("[data-slot=time-field]");
        var note = block.Locator(".bc-time-field-demo-note");
        var hidden = root.Locator("[data-slot=time-field-hidden-input]");
        var hour = root.Locator("[data-slot=time-field-segment][data-type=hour]");
        var minute = root.Locator("[data-slot=time-field-segment][data-type=minute]");
        var second = root.Locator("[data-slot=time-field-segment][data-type=second]");
        Assert.Equal(3, await root.Locator("[data-slot=time-field-segment]").CountAsync());
        await page.ExpectAttributeAsync(root, "role", "group");
        await page.ExpectAttributeAsync(hour, "aria-valuemin", "0");
        await page.ExpectAttributeAsync(hour, "aria-valuemax", "23");
        await page.ExpectAttributeAsync(hour, "aria-valuenow", "9");
        await BrowserAssertions.ExpectInputValueAsync(hour, "9", "hour segment");
        await BrowserAssertions.ExpectInputValueAsync(minute, "05", "minute segment");
        await BrowserAssertions.ExpectInputValueAsync(second, "03", "second segment");
        await BrowserAssertions.ExpectInputValueAsync(hidden, "09:05:03", "time hidden input");
        await BrowserAssertions.ExpectTextContainsAsync(note, "Last change: none yet", "time-field note");

        // Real typing across the segments: 14 / 25 / 30.
        await InteractionBrowserHelpers.ReplaceTextAsync(page, hour, "142530");
        await BrowserAssertions.ExpectInputValueAsync(hour, "14", "hour after typing");
        await BrowserAssertions.ExpectInputValueAsync(minute, "25", "minute after typing");
        await BrowserAssertions.ExpectInputValueAsync(second, "30", "second after typing");
        await BrowserAssertions.ExpectInputValueAsync(hidden, "14:25:30", "hidden input after typing");
        await BrowserAssertions.ExpectTextContainsAsync(note, "Last change: 14:25:30", "time-field note after typing");

        // ArrowLeft/Right move focus between segments.
        await hour.FocusAsync();
        await page.PressAsync("ArrowRight");
        await BrowserAssertions.ExpectFocusedAsync(page, minute, "minute segment after ArrowRight");
        await page.PressAsync("ArrowRight");
        await BrowserAssertions.ExpectFocusedAsync(page, second, "second segment after ArrowRight");
        await page.PressAsync("ArrowLeft");
        await BrowserAssertions.ExpectFocusedAsync(page, minute, "minute segment after ArrowLeft");

        // Segment spin wraps around the bounds: 23 up goes to 0, 0 down goes to 23.
        await hour.FocusAsync();
        await page.PressAsync("End");
        await BrowserAssertions.ExpectInputValueAsync(hour, "23", "hour after End");
        await BrowserAssertions.ExpectInputValueAsync(hidden, "23:25:30", "hidden input after hour End");
        await page.PressAsync("ArrowUp");
        await BrowserAssertions.ExpectInputValueAsync(hour, "0", "hour after wrap up");
        await BrowserAssertions.ExpectInputValueAsync(hidden, "00:25:30", "hidden input after wrap up");
        await BrowserAssertions.ExpectTextContainsAsync(note, "Last change: 00:25:30", "time-field note after wrap");
        await page.PressAsync("ArrowDown");
        await BrowserAssertions.ExpectInputValueAsync(hour, "23", "hour after wrap down");
        await page.PressAsync("Home");
        await BrowserAssertions.ExpectInputValueAsync(hour, "0", "hour after Home");
        await page.PressAsync("PageUp");
        await BrowserAssertions.ExpectInputValueAsync(hour, "2", "hour after PageUp");

        // 12-hour controlled field: four segments, a 1..12 hour and the AM/PM segment.
        var startBlock = blocks.Nth(1);
        var startRoot = startBlock.Locator("[data-slot=time-field]");
        var startNote = startBlock.Locator(".bc-time-field-demo-note");
        var startHidden = startRoot.Locator("[data-slot=time-field-hidden-input]");
        var startHour = startRoot.Locator("[data-slot=time-field-segment][data-type=hour]");
        var startPeriod = startRoot.Locator("[data-slot=time-field-segment][data-type=dayPeriod]");
        Assert.Equal(4, await startRoot.Locator("[data-slot=time-field-segment]").CountAsync());
        await page.ExpectAttributeAsync(startHour, "aria-valuemin", "1");
        await page.ExpectAttributeAsync(startHour, "aria-valuemax", "12");
        await page.ExpectAttributeAsync(startHour, "aria-valuenow", "2");
        await BrowserAssertions.ExpectInputValueAsync(startHour, "2", "12-hour hour segment");
        await BrowserAssertions.ExpectInputValueAsync(startPeriod, "PM", "AM/PM segment");
        await page.ExpectAttributeAsync(startPeriod, "aria-valuenow", "12");
        await BrowserAssertions.ExpectInputValueAsync(startHidden, "14:30:00", "12-hour hidden input");
        await BrowserAssertions.ExpectTextContainsAsync(startNote, "Last change: none yet", "12-hour note");

        // Arrow toggle on AM/PM.
        await startPeriod.FocusAsync();
        await page.PressAsync("ArrowDown");
        await BrowserAssertions.ExpectInputValueAsync(startPeriod, "AM", "AM/PM after ArrowDown");
        await BrowserAssertions.ExpectInputValueAsync(startHidden, "02:30:00", "hidden input after PM->AM");
        await BrowserAssertions.ExpectTextContainsAsync(startNote, "Last change: 2:30 AM", "12-hour note after AM");
        await page.PressAsync("ArrowUp");
        await BrowserAssertions.ExpectInputValueAsync(startPeriod, "PM", "AM/PM after ArrowUp");
        await BrowserAssertions.ExpectInputValueAsync(startHidden, "14:30:00", "hidden input after AM->PM");
        await BrowserAssertions.ExpectTextContainsAsync(startNote, "Last change: 2:30 PM", "12-hour note after PM");

        // Typing a/p on the period segment.
        await InteractionBrowserHelpers.ReplaceTextAsync(page, startPeriod, "a");
        await BrowserAssertions.ExpectInputValueAsync(startPeriod, "AM", "AM/PM after typing a");
        await BrowserAssertions.ExpectInputValueAsync(startHidden, "02:30:00", "hidden input after typing a");
        await BrowserAssertions.ExpectTextContainsAsync(startNote, "Last change: 2:30 AM", "12-hour note after typing a");
        await InteractionBrowserHelpers.ReplaceTextAsync(page, startPeriod, "p");
        await BrowserAssertions.ExpectInputValueAsync(startPeriod, "PM", "AM/PM after typing p");
        await BrowserAssertions.ExpectInputValueAsync(startHidden, "14:30:00", "hidden input after typing p");
        await BrowserAssertions.ExpectTextContainsAsync(startNote, "Last change: 2:30 PM", "12-hour note after typing p");

        // Hour bounds on the 12-hour clock.
        await startHour.FocusAsync();
        await page.PressAsync("End");
        await BrowserAssertions.ExpectInputValueAsync(startHour, "12", "12-hour hour after End");
        await BrowserAssertions.ExpectInputValueAsync(startHidden, "12:30:00", "hidden input after 12-hour End");
        await page.PressAsync("Home");
        await BrowserAssertions.ExpectInputValueAsync(startHour, "1", "12-hour hour after Home");
        await BrowserAssertions.ExpectInputValueAsync(startHidden, "13:30:00", "hidden input after 12-hour Home");
        await BrowserAssertions.ExpectTextContainsAsync(startNote, "Last change: 1:30 PM", "12-hour note after Home");

        // Disabled field.
        var lockedBlock = blocks.Nth(2);
        var lockedRoot = lockedBlock.Locator("[data-slot=time-field]");
        await page.ExpectAttributeAsync(lockedRoot, "data-disabled", "");
        var locketSegments = lockedRoot.Locator("[data-slot=time-field-segment]");
        Assert.Equal(3, await locketSegments.CountAsync());
        for (var i = 0; i < 3; i++)
        {
            var segment = locketSegments.Nth(i);
            await page.ExpectAttributeAsync(segment, "disabled", "");
            await page.ExpectAttributeAsync(segment, "data-disabled", "");
            await page.ExpectAttributeAsync(segment, "aria-disabled", "true");
        }

        var lockedHour = lockedRoot.Locator("[data-slot=time-field-segment][data-type=hour]");
        var lockedRect = await InteractionBrowserHelpers.ScrollAndRectAsync(page, lockedHour);
        await InteractionBrowserHelpers.ClickPointAsync(page, lockedRect.CenterX, lockedRect.CenterY);
        await BrowserAssertions.ExpectInputValueAsync(lockedHour, "9", "disabled hour segment after click");

        page.AssertNoErrors();
    }
}
