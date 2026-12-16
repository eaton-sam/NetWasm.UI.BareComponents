using System.Globalization;
using Microsoft.Playwright;
using Xunit;

namespace NetWasm.UI.BareComponents.BrowserTests;

/// <summary>
/// Date &amp; time / Calendar: clicking a day and the status callback, arrow/Home/End/Page
/// keyboard movement (including month paging), disabled weekends skipped by arrows and ignored
/// by clicks, and the two-month controlled window clamped to its min/max.
/// </summary>
[Collection("Browser")]
public sealed class CalendarBrowserTests
{
    private readonly SiteFixture fixture;

    public CalendarBrowserTests(SiteFixture fixture)
    {
        this.fixture = fixture;
    }

    [Fact]
    public async Task Click_keyboard_paging_disabled_dates_and_min_max()
    {
        await using var page = await fixture.OpenAsync("/components/calendar");
        await BrowserAssertions.AssertComponentPageAsync(page, "Calendar", "calendar");

        var blocks = page.Page.Locator(".bc-calendar-demo-block");
        Assert.Equal(2, await blocks.CountAsync());

        // Single month, uncontrolled, starts on today with today selected.
        var basic = blocks.Nth(0);
        var basicRoot = basic.Locator("[data-slot=calendar]");
        var basicTitle = basic.Locator("[data-slot=calendar-title]");
        var basicNote = basic.Locator(".bc-calendar-demo-note");
        var selected = basic.Locator("[data-slot=calendar-cell][data-selected]");
        Assert.Equal(1, await selected.CountAsync());
        var selectedIso = await selected.First.GetAttributeAsync("data-value");
        Assert.NotNull(selectedIso);
        await page.ExpectAttributeAsync(basicRoot, "role", "group");
        await BrowserAssertions.ExpectTextContainsAsync(basicNote, "Last change: none yet (today is selected)", "calendar note");

        var initialDate = DateTime.ParseExact(selectedIso!, "yyyy-MM-dd", CultureInfo.InvariantCulture);
        var clickDay = initialDate.Day == 10 ? 11 : 10;
        var clickDate = new DateTime(initialDate.Year, initialDate.Month, clickDay);
        var clickIso = clickDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var clickCell = basic.Locator("[data-slot=calendar-cell][data-value='" + clickIso + "']").First;
        await page.ClickAsync(clickCell);
        await page.ExpectAttributeAsync(basic.Locator("[data-slot=calendar-cell][data-selected]").First, "data-value", clickIso);
        await BrowserAssertions.ExpectTextContainsAsync(basicNote, "Last change: changed by the user to " + clickIso, "calendar note after click");

        // Keyboard: arrows move focus without selecting; Enter selects.
        await clickCell.FocusAsync();
        var nextDate = clickDate.AddDays(1);
        var nextIso = nextDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        await page.PressAsync("ArrowRight");
        await InteractionBrowserHelpers.ExpectActiveAttributeAsync(page, "data-value", nextIso);
        await page.ExpectAttributeAsync(basic.Locator("[data-slot=calendar-cell][data-selected]").First, "data-value", clickIso);
        await page.PressAsync("Enter");
        await page.ExpectAttributeAsync(basic.Locator("[data-slot=calendar-cell][data-selected]").First, "data-value", nextIso);
        await BrowserAssertions.ExpectTextContainsAsync(basicNote, "Last change: changed by the user to " + nextIso, "calendar note after Enter");

        // PageDown pages to the next month on the same day; PageUp comes back; Home/End jump to the week bounds.
        var nextMonth = nextDate.AddMonths(1);
        var nextMonthIso = nextMonth.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        await page.PressAsync("PageDown");
        await InteractionBrowserHelpers.ExpectActiveAttributeAsync(page, "data-value", nextMonthIso);
        await BrowserAssertions.ExpectTextAsync(basicTitle, nextMonth.ToString("MMMM yyyy", CultureInfo.InvariantCulture), "calendar title after PageDown");
        await page.PressAsync("PageUp");
        await InteractionBrowserHelpers.ExpectActiveAttributeAsync(page, "data-value", nextIso);
        await BrowserAssertions.ExpectTextAsync(basicTitle, nextDate.ToString("MMMM yyyy", CultureInfo.InvariantCulture), "calendar title after PageUp");

        await page.PressAsync("Home");
        var sunday = nextDate.AddDays(-(int)nextDate.DayOfWeek);
        await InteractionBrowserHelpers.ExpectActiveAttributeAsync(page, "data-value", sunday.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        await page.PressAsync("End");
        var saturday = sunday.AddDays(6);
        await InteractionBrowserHelpers.ExpectActiveAttributeAsync(page, "data-value", saturday.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

        // Two months, controlled, clamped to January-June 2024 with weekends disabled.
        var controlled = blocks.Nth(1);
        var cRoot = controlled.Locator("[data-slot=calendar]");
        var cTitle = controlled.Locator("[data-slot=calendar-title]");
        var cNote = controlled.Locator(".bc-calendar-demo-note");
        var cPrev = controlled.Locator("[data-slot=calendar-prev]");
        var cNext = controlled.Locator("[data-slot=calendar-next]");
        var grids = controlled.Locator("[data-slot=calendar-grid]");
        Assert.Equal(2, await grids.CountAsync());
        await page.ExpectAttributeAsync(cRoot, "aria-label", "January 2024 to February 2024");
        await BrowserAssertions.ExpectTextAsync(cTitle, "January 2024 to February 2024", "controlled calendar title");
        await page.ExpectAttributeAsync(grids.Nth(0), "data-month", "2024-01-01");
        await page.ExpectAttributeAsync(grids.Nth(1), "data-month", "2024-02-01");
        await page.ExpectAttributeAsync(cPrev, "disabled", "");
        await page.ExpectAttributeAsync(cNext, "disabled", null);
        await page.ExpectAttributeAsync(controlled.Locator("[data-slot=calendar-cell][data-selected]").First, "data-value", "2024-01-15");
        await BrowserAssertions.ExpectTextContainsAsync(cNote, "Last change: none yet", "controlled calendar note");

        // Weekend days and out-of-range filler days are disabled; clicking a disabled Saturday does nothing.
        var saturdayJan = controlled.Locator("[data-slot=calendar-cell][data-value='2024-01-06']").First;
        await page.ExpectAttributeAsync(saturdayJan, "disabled", "");
        await page.ExpectAttributeAsync(saturdayJan, "data-disabled", "");
        var saturdayRect = await InteractionBrowserHelpers.ScrollAndRectAsync(page, saturdayJan);
        await InteractionBrowserHelpers.ClickPointAsync(page, saturdayRect.CenterX, saturdayRect.CenterY);
        await page.ExpectAttributeAsync(controlled.Locator("[data-slot=calendar-cell][data-selected]").First, "data-value", "2024-01-15");
        await BrowserAssertions.ExpectTextContainsAsync(cNote, "Last change: none yet", "controlled calendar note after disabled click");

        var dec31 = controlled.Locator("[data-slot=calendar-cell][data-value='2023-12-31']").First;
        await page.ExpectAttributeAsync(dec31, "disabled", "");

        // Clicking an enabled Wednesday selects it.
        var wednesday = controlled.Locator("[data-slot=calendar-cell][data-value='2024-01-17']").First;
        await page.ClickAsync(wednesday);
        await page.ExpectAttributeAsync(controlled.Locator("[data-slot=calendar-cell][data-selected]").First, "data-value", "2024-01-17");
        await BrowserAssertions.ExpectTextContainsAsync(cNote, "Last change: changed by the user to 2024-01-17", "controlled calendar note after click");

        // Keyboard skips the disabled weekend: Friday -> Monday.
        var friday = controlled.Locator("[data-slot=calendar-cell][data-value='2024-01-19']").First;
        await friday.FocusAsync();
        await page.PressAsync("ArrowRight");
        await InteractionBrowserHelpers.ExpectActiveAttributeAsync(page, "data-value", "2024-01-22");
        await page.PressAsync("ArrowLeft");
        await InteractionBrowserHelpers.ExpectActiveAttributeAsync(page, "data-value", "2024-01-19");
        await page.PressAsync("PageDown");
        await InteractionBrowserHelpers.ExpectActiveAttributeAsync(page, "data-value", "2024-02-19");

        // Paging window is clamped to the minimum and maximum months.
        await page.ClickAsync(cNext);
        await BrowserAssertions.ExpectTextAsync(cTitle, "March 2024 to April 2024", "controlled calendar title after next");
        await page.ExpectAttributeAsync(cPrev, "disabled", null);
        await page.ClickAsync(cNext);
        await BrowserAssertions.ExpectTextAsync(cTitle, "May 2024 to June 2024", "controlled calendar title at max");
        await page.ExpectAttributeAsync(cNext, "disabled", "");
        await page.ExpectAttributeAsync(cNext, "data-disabled", "");
        var jul1 = controlled.Locator("[data-slot=calendar-cell][data-value='2024-07-01']").First;
        await page.ExpectAttributeAsync(jul1, "disabled", "");

        page.AssertNoErrors();
    }
}
