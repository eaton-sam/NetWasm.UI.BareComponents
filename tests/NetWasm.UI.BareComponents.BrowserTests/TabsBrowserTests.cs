using Microsoft.Playwright;
using Xunit;

namespace NetWasm.UI.BareComponents.BrowserTests;

/// <summary>
/// Navigation / Tabs: clicking and the arrow keys move and select (wrapping and skipping the
/// disabled tab), Home/End jump to the first and last enabled tab, the panels switch with the
/// selection, and the vertical tabs use the up/down arrows instead.
/// </summary>
[Collection("Browser")]
public sealed class TabsBrowserTests
{
    private readonly SiteFixture fixture;

    public TabsBrowserTests(SiteFixture fixture)
    {
        this.fixture = fixture;
    }

    [Fact]
    public async Task Click_and_arrows_select_tabs_switch_panels_and_skip_disabled()
    {
        await using var page = await fixture.OpenAsync("/components/tabs");
        await BrowserAssertions.AssertComponentPageAsync(page, "Tabs", "tabs");

        var demo = page.Page.Locator(".bc-tabs-demo");
        var roots = demo.Locator("[data-slot=tabs]");
        Assert.Equal(3, await roots.CountAsync());
        var note = demo.Locator(".bc-tabs-demo-status");

        // Horizontal controlled tabs: the first enabled tab is selected and is the tab stop.
        var horizontal = roots.Nth(0);
        await page.ExpectAttributeAsync(horizontal, "data-orientation", "horizontal");
        var list = horizontal.Locator("[data-slot=tabs-list]");
        await page.ExpectAttributeAsync(list, "role", "tablist");
        await page.ExpectAttributeAsync(list, "aria-orientation", "horizontal");

        var triggers = horizontal.Locator("[data-slot=tabs-trigger]");
        Assert.Equal(3, await triggers.CountAsync());
        var overview = horizontal.Locator("[data-slot=tabs-trigger][data-slot-value=overview]");
        var activity = horizontal.Locator("[data-slot=tabs-trigger][data-slot-value=activity]");
        var settings = horizontal.Locator("[data-slot=tabs-trigger][data-slot-value=settings]");
        foreach (var trigger in new[] { overview, activity })
        {
            await page.ExpectAttributeAsync(trigger, "type", "button");
            await page.ExpectAttributeAsync(trigger, "role", "tab");
            await page.ExpectAttributeAsync(trigger, "data-disabled", null);
        }

        // The indicator is a decorative span inside the list publishing the selected tab's geometry.
        var indicator = horizontal.Locator("[data-slot=tabs-indicator]");
        Assert.Equal("span", await indicator.EvaluateAsync<string>("el => el.tagName.toLowerCase()"));
        await page.ExpectAttributeAsync(indicator, "aria-hidden", "true");
        await page.ExpectAttributeAsync(indicator, "data-state", "active");
        await page.ExpectAttributeAsync(indicator, "data-value", "overview");
        await page.Page.WaitForFunctionAsync(
            "() => (document.querySelector('[aria-label=\"Account sections\"] [data-slot=tabs-indicator]')?.getAttribute('style') ?? '').includes('--nwui-tabs-indicator-width')");
        var indicatorStyle = await indicator.GetAttributeAsync("style") ?? "";
        Assert.Contains("--nwui-tabs-indicator-left", indicatorStyle);
        Assert.Contains("--nwui-tabs-indicator-width", indicatorStyle);

        await page.ExpectAttributeAsync(overview, "aria-selected", "true");
        await page.ExpectAttributeAsync(overview, "data-state", "active");
        await page.ExpectAttributeAsync(overview, "tabindex", "0");
        await page.ExpectAttributeAsync(activity, "aria-selected", "false");
        await page.ExpectAttributeAsync(activity, "data-state", "inactive");
        await page.ExpectAttributeAsync(activity, "tabindex", "-1");
        await page.ExpectAttributeAsync(settings, "aria-selected", "false");
        await page.ExpectAttributeAsync(settings, "data-state", "inactive");
        await page.ExpectAttributeAsync(settings, "data-disabled", "");
        await page.ExpectAttributeAsync(settings, "tabindex", "-1");
        Assert.True(await settings.IsDisabledAsync());
        await BrowserAssertions.ExpectTextContainsAsync(note, "Selected: overview.", "tabs note");

        // Panels are linked to their triggers and only the selected one is shown.
        var panels = horizontal.Locator("[data-slot=tabs-content]");
        Assert.Equal(3, await panels.CountAsync());
        var overviewPanel = panels.Nth(0);
        var activityPanel = panels.Nth(1);
        var settingsPanel = panels.Nth(2);
        await page.ExpectAttributeAsync(overviewPanel, "role", "tabpanel");
        await page.ExpectAttributeAsync(overviewPanel, "id", await overview.GetAttributeAsync("aria-controls"));
        await page.ExpectAttributeAsync(overviewPanel, "aria-labelledby", await overview.GetAttributeAsync("id"));
        await page.ExpectAttributeAsync(activityPanel, "id", await activity.GetAttributeAsync("aria-controls"));
        await page.ExpectAttributeAsync(activityPanel, "aria-labelledby", await activity.GetAttributeAsync("id"));
        await page.ExpectAttributeAsync(settingsPanel, "id", await settings.GetAttributeAsync("aria-controls"));
        await page.ExpectAttributeAsync(settingsPanel, "aria-labelledby", await settings.GetAttributeAsync("id"));

        await page.ExpectAttributeAsync(overviewPanel, "data-state", "active");
        await page.ExpectAttributeAsync(overviewPanel, "hidden", null);
        await page.ExpectAttributeAsync(activityPanel, "data-state", "inactive");
        await page.ExpectAttributeAsync(activityPanel, "hidden", "");
        await page.ExpectAttributeAsync(settingsPanel, "data-state", "inactive");
        await page.ExpectAttributeAsync(settingsPanel, "hidden", "");
        Assert.True(await overviewPanel.IsVisibleAsync(), "Expected the overview panel to be visible.");
        Assert.False(await activityPanel.IsVisibleAsync(), "Expected the activity panel to be hidden.");

        // Clicking a tab selects it and switches the panel.
        await page.ClickAsync(activity);
        await page.ExpectAttributeAsync(activity, "aria-selected", "true");
        await page.ExpectAttributeAsync(activity, "data-state", "active");
        await page.ExpectAttributeAsync(activity, "tabindex", "0");
        await page.ExpectAttributeAsync(overview, "aria-selected", "false");
        await page.ExpectAttributeAsync(overview, "data-state", "inactive");
        await page.ExpectAttributeAsync(overview, "tabindex", "-1");
        await page.ExpectAttributeAsync(settings, "aria-selected", "false");
        await page.ExpectAttributeAsync(overviewPanel, "data-state", "inactive");
        await page.ExpectAttributeAsync(overviewPanel, "hidden", "");
        await page.ExpectAttributeAsync(activityPanel, "data-state", "active");
        await page.ExpectAttributeAsync(activityPanel, "hidden", null);
        Assert.False(await overviewPanel.IsVisibleAsync(), "Expected the overview panel to be hidden.");
        Assert.True(await activityPanel.IsVisibleAsync(), "Expected the activity panel to be visible.");
        await page.ExpectAttributeAsync(indicator, "data-value", "activity");
        await BrowserAssertions.ExpectTextContainsAsync(note, "Selected: activity.", "tabs note");

        // Arrow keys move and select, wrapping around and skipping the disabled settings tab.
        await page.ClickAsync(overview);
        await BrowserAssertions.ExpectTextContainsAsync(note, "Selected: overview.", "tabs note");
        await overview.FocusAsync();
        await page.PressAsync("ArrowRight");
        await BrowserAssertions.ExpectFocusedAsync(page, activity, "activity tab after ArrowRight");
        await page.ExpectAttributeAsync(activity, "aria-selected", "true");
        await page.ExpectAttributeAsync(activity, "data-state", "active");
        await page.ExpectAttributeAsync(activity, "tabindex", "0");
        await page.ExpectAttributeAsync(overview, "aria-selected", "false");
        await page.ExpectAttributeAsync(overview, "tabindex", "-1");
        await page.ExpectAttributeAsync(activityPanel, "hidden", null);
        await page.ExpectAttributeAsync(overviewPanel, "hidden", "");
        await BrowserAssertions.ExpectTextContainsAsync(note, "Selected: activity.", "tabs note");

        await page.PressAsync("ArrowRight");
        await BrowserAssertions.ExpectFocusedAsync(page, overview, "overview tab after wrapping past the disabled tab");
        await page.ExpectAttributeAsync(overview, "aria-selected", "true");
        await page.ExpectAttributeAsync(overview, "data-state", "active");
        await page.ExpectAttributeAsync(overview, "tabindex", "0");
        await page.ExpectAttributeAsync(activity, "aria-selected", "false");
        await page.ExpectAttributeAsync(activity, "tabindex", "-1");
        await page.ExpectAttributeAsync(settings, "aria-selected", "false");
        await page.ExpectAttributeAsync(overviewPanel, "hidden", null);
        await page.ExpectAttributeAsync(activityPanel, "hidden", "");
        await BrowserAssertions.ExpectTextContainsAsync(note, "Selected: overview.", "tabs note");

        await page.PressAsync("ArrowLeft");
        await BrowserAssertions.ExpectFocusedAsync(page, activity, "activity tab after ArrowLeft wraps backwards");
        await page.ExpectAttributeAsync(activity, "aria-selected", "true");
        await page.ExpectAttributeAsync(overview, "aria-selected", "false");
        await page.ExpectAttributeAsync(settings, "aria-selected", "false");

        // Home and End jump to the first and last enabled tabs (settings is disabled).
        await page.PressAsync("Home");
        await BrowserAssertions.ExpectFocusedAsync(page, overview, "overview tab after Home");
        await page.ExpectAttributeAsync(overview, "aria-selected", "true");
        await page.ExpectAttributeAsync(activity, "aria-selected", "false");
        await page.PressAsync("End");
        await BrowserAssertions.ExpectFocusedAsync(page, activity, "activity tab after End");
        await page.ExpectAttributeAsync(activity, "aria-selected", "true");
        await page.ExpectAttributeAsync(overview, "aria-selected", "false");
        await page.ExpectAttributeAsync(settings, "aria-selected", "false");
        await BrowserAssertions.ExpectTextContainsAsync(note, "Selected: activity.", "tabs note");

        // A forced click on the disabled tab changes nothing.
        await page.ClickAsync(settings, new LocatorClickOptions { Force = true });
        await page.ExpectAttributeAsync(activity, "aria-selected", "true");
        await page.ExpectAttributeAsync(activity, "data-state", "active");
        await page.ExpectAttributeAsync(settings, "aria-selected", "false");
        await page.ExpectAttributeAsync(settings, "data-state", "inactive");
        await page.ExpectAttributeAsync(activityPanel, "hidden", null);
        await page.ExpectAttributeAsync(settingsPanel, "hidden", "");
        await BrowserAssertions.ExpectTextContainsAsync(note, "Selected: activity.", "tabs note");

        // Vertical tabs: up/down move and select; left/right do nothing.
        var vertical = roots.Nth(1);
        await page.ExpectAttributeAsync(vertical, "data-orientation", "vertical");
        var verticalList = vertical.Locator("[data-slot=tabs-list]");
        await page.ExpectAttributeAsync(verticalList, "role", "tablist");
        await page.ExpectAttributeAsync(verticalList, "aria-orientation", "vertical");
        var profile = vertical.Locator("[data-slot=tabs-trigger][data-slot-value=profile]");
        var notifications = vertical.Locator("[data-slot=tabs-trigger][data-slot-value=notifications]");
        var verticalIndicator = vertical.Locator("[data-slot=tabs-indicator]");
        Assert.Equal("span", await verticalIndicator.EvaluateAsync<string>("el => el.tagName.toLowerCase()"));
        await page.ExpectAttributeAsync(verticalIndicator, "data-orientation", "vertical");
        await page.ExpectAttributeAsync(verticalIndicator, "data-value", "profile");
        await page.Page.WaitForFunctionAsync(
            "() => (document.querySelector('[aria-label=\"Settings sections\"] [data-slot=tabs-indicator]')?.getAttribute('style') ?? '').includes('--nwui-tabs-indicator-height')");
        var verticalIndicatorStyle = await verticalIndicator.GetAttributeAsync("style") ?? "";
        Assert.Contains("--nwui-tabs-indicator-top", verticalIndicatorStyle);
        Assert.Contains("--nwui-tabs-indicator-height", verticalIndicatorStyle);

        await page.ExpectAttributeAsync(profile, "aria-selected", "true");
        await page.ExpectAttributeAsync(profile, "data-state", "active");
        await page.ExpectAttributeAsync(profile, "tabindex", "0");
        await page.ExpectAttributeAsync(notifications, "aria-selected", "false");
        await page.ExpectAttributeAsync(notifications, "data-state", "inactive");
        await page.ExpectAttributeAsync(notifications, "tabindex", "-1");
        var verticalPanels = vertical.Locator("[data-slot=tabs-content]");
        Assert.Equal(2, await verticalPanels.CountAsync());
        await page.ExpectAttributeAsync(verticalPanels.Nth(0), "hidden", null);
        await page.ExpectAttributeAsync(verticalPanels.Nth(1), "hidden", "");

        await profile.FocusAsync();
        await page.PressAsync("ArrowRight");
        await BrowserAssertions.ExpectFocusedAsync(page, profile, "profile tab after ArrowRight on vertical tabs");
        await page.ExpectAttributeAsync(profile, "aria-selected", "true");
        await page.ExpectAttributeAsync(notifications, "aria-selected", "false");

        await page.PressAsync("ArrowDown");
        await BrowserAssertions.ExpectFocusedAsync(page, notifications, "notifications tab after ArrowDown");
        await page.ExpectAttributeAsync(notifications, "aria-selected", "true");
        await page.ExpectAttributeAsync(notifications, "data-state", "active");
        await page.ExpectAttributeAsync(notifications, "tabindex", "0");
        await page.ExpectAttributeAsync(profile, "aria-selected", "false");
        await page.ExpectAttributeAsync(profile, "data-state", "inactive");
        await page.ExpectAttributeAsync(profile, "tabindex", "-1");
        await page.ExpectAttributeAsync(verticalPanels.Nth(0), "hidden", "");
        await page.ExpectAttributeAsync(verticalPanels.Nth(1), "hidden", null);
        Assert.True(await verticalPanels.Nth(1).IsVisibleAsync(), "Expected the notifications panel to be visible.");

        await page.PressAsync("ArrowUp");
        await BrowserAssertions.ExpectFocusedAsync(page, profile, "profile tab after ArrowUp");
        await page.ExpectAttributeAsync(profile, "aria-selected", "true");
        await page.ExpectAttributeAsync(notifications, "aria-selected", "false");
        await page.ExpectAttributeAsync(verticalPanels.Nth(0), "hidden", null);
        await page.ExpectAttributeAsync(verticalPanels.Nth(1), "hidden", "");
        await page.ExpectAttributeAsync(verticalIndicator, "data-value", "profile");

        // Manual activation: arrows move focus only; Enter selects the focused tab.
        var manual = roots.Nth(2);
        var manualList = manual.Locator("[data-slot=tabs-list]");
        await page.ExpectAttributeAsync(manualList, "aria-orientation", "horizontal");
        var draft = manual.Locator("[data-slot=tabs-trigger][data-slot-value=draft]");
        var review = manual.Locator("[data-slot=tabs-trigger][data-slot-value=review]");
        var published = manual.Locator("[data-slot=tabs-trigger][data-slot-value=published]");
        await page.ExpectAttributeAsync(draft, "aria-selected", "true");
        await page.ExpectAttributeAsync(review, "aria-selected", "false");
        await draft.FocusAsync();
        await page.PressAsync("ArrowRight");
        await BrowserAssertions.ExpectFocusedAsync(page, review, "review tab after ArrowRight in manual mode");
        await page.ExpectAttributeAsync(draft, "aria-selected", "true");
        await page.ExpectAttributeAsync(review, "aria-selected", "false");
        await page.PressAsync("Enter");
        await page.ExpectAttributeAsync(review, "aria-selected", "true");
        await page.ExpectAttributeAsync(draft, "aria-selected", "false");
        await page.ExpectAttributeAsync(review, "data-state", "active");
        await page.ExpectAttributeAsync(draft, "data-state", "inactive");
        await BrowserAssertions.ExpectFocusedAsync(page, review, "review tab after Enter in manual mode");
        await page.PressAsync("ArrowLeft");
        await BrowserAssertions.ExpectFocusedAsync(page, draft, "draft tab after ArrowLeft in manual mode");
        await page.ExpectAttributeAsync(review, "aria-selected", "true");
        await page.PressAsync(" ");
        await page.ExpectAttributeAsync(draft, "aria-selected", "true");
        await page.ExpectAttributeAsync(review, "aria-selected", "false");
        await page.PressAsync("ArrowRight");
        await BrowserAssertions.ExpectFocusedAsync(page, review, "review tab after ArrowRight in manual mode");
        await page.PressAsync("Tab");
        await page.ExpectAttributeAsync(draft, "aria-selected", "true");
        await page.ExpectAttributeAsync(review, "aria-selected", "false");
        await page.ExpectAttributeAsync(published, "aria-selected", "false");

        page.AssertNoErrors();
    }
}
