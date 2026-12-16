using Microsoft.Playwright;
using Xunit;

namespace NetWasm.UI.BareComponents.BrowserTests;

/// <summary>
/// Navigation / Steps: Next and Back navigate and swap the single mounted panel, a trigger click
/// jumps directly, the item parts publish <c>data-state="complete"|"current"|"upcoming"</c> with
/// Kobalte's boolean trio, Prev/Next disable at the ends, the arrow keys move focus only
/// (manual activation), and the vertical steps use the up/down arrows.
/// </summary>
[Collection("Browser")]
public sealed class StepsBrowserTests
{
    private readonly SiteFixture fixture;

    public StepsBrowserTests(SiteFixture fixture)
    {
        this.fixture = fixture;
    }

    private static async Task ExpectItemStatesAsync(BrowserPage page, ILocator root, string[] expected)
    {
        var items = root.Locator("[data-slot=steps-item]");
        Assert.Equal(expected.Length, await items.CountAsync());
        for (var i = 0; i < expected.Length; i++)
        {
            var item = items.Nth(i);
            var state = expected[i];
            await page.ExpectAttributeAsync(item, "data-state", state);
            await page.ExpectAttributeAsync(item, "data-slot-value", (i + 1).ToString());
            await page.ExpectAttributeAsync(item, "data-complete", state == "complete" ? "" : null);
            await page.ExpectAttributeAsync(item, "data-current", state == "current" ? "" : null);
            await page.ExpectAttributeAsync(item, "data-incomplete", state == "upcoming" ? "" : null);
            var trigger = item.Locator("[data-slot=steps-trigger]");
            await page.ExpectAttributeAsync(trigger, "data-state", state);
            await page.ExpectAttributeAsync(trigger, "aria-current", state == "current" ? "step" : null);
            var indicator = item.Locator("[data-slot=steps-indicator]");
            await page.ExpectAttributeAsync(indicator, "data-state", state);
        }
    }

    [Fact]
    public async Task Next_back_jump_and_data_state_complete_current_upcoming()
    {
        await using var page = await fixture.OpenAsync("/components/steps");
        await BrowserAssertions.AssertComponentPageAsync(page, "Steps", "steps");

        var demo = page.Page.Locator(".bc-steps-demo");
        var roots = demo.Locator("[data-slot=steps]");
        Assert.Equal(2, await roots.CountAsync());
        var note = demo.Locator(".bc-steps-demo-note");

        // Horizontal controlled wizard starts at step 1.
        var first = roots.Nth(0);
        await page.ExpectAttributeAsync(first, "data-orientation", "horizontal");
        var list = first.Locator("[data-slot=steps-list]");
        Assert.Equal("OL", await list.EvaluateAsync<string>("el => el.tagName"));
        await page.ExpectAttributeAsync(list, "data-orientation", "horizontal");

        var items = first.Locator("[data-slot=steps-item]");
        Assert.Equal(3, await items.CountAsync());
        Assert.Equal("horizontal", await items.First.GetAttributeAsync("data-orientation"));
        var triggers = first.Locator("[data-slot=steps-trigger]");
        Assert.Equal(3, await triggers.CountAsync());
        foreach (var trigger in new[] { triggers.Nth(0), triggers.Nth(1), triggers.Nth(2) })
        {
            await page.ExpectAttributeAsync(trigger, "type", "button");
        }

        await ExpectItemStatesAsync(page, first, new[] { "current", "upcoming", "upcoming" });
        var indicators = first.Locator("[data-slot=steps-indicator]");
        Assert.Equal(new[] { "1", "2", "3" }, (await indicators.AllTextContentsAsync()).Select(t => t.Trim()).ToArray());
        var titles = first.Locator("[data-slot=steps-title]");
        Assert.Equal(new[] { "Account", "Profile", "Confirm" }, (await titles.AllTextContentsAsync()).Select(t => t.Trim()).ToArray());
        var descriptions = first.Locator("[data-slot=steps-description]");
        Assert.Equal(3, await descriptions.CountAsync());
        await BrowserAssertions.ExpectTextAsync(descriptions.Nth(0), "Name and email", "first step description");
        await BrowserAssertions.ExpectTextAsync(descriptions.Nth(1), "Details and avatar", "second step description");
        await BrowserAssertions.ExpectTextAsync(descriptions.Nth(2), "Review and finish", "third step description");
        var separators = first.Locator("[data-slot=steps-separator]");
        Assert.Equal(2, await separators.CountAsync());
        await page.ExpectAttributeAsync(separators.Nth(0), "data-state", "current");
        await page.ExpectAttributeAsync(separators.Nth(1), "data-state", "upcoming");

        var prev = first.Locator("[data-slot=steps-prev]");
        var next = first.Locator("[data-slot=steps-next]");
        await page.ExpectAttributeAsync(prev, "disabled", "");
        await page.ExpectAttributeAsync(prev, "data-disabled", "");
        await page.ExpectAttributeAsync(next, "disabled", null);
        await page.ExpectAttributeAsync(next, "data-disabled", null);
        Assert.True(await prev.IsDisabledAsync());
        Assert.False(await next.IsDisabledAsync());

        // Only the current step's panel is mounted, linked to its trigger.
        var contents = first.Locator("[data-slot=steps-content]");
        Assert.Equal(1, await contents.CountAsync());
        var content = contents.First;
        var accountContentId = await triggers.Nth(0).GetAttributeAsync("aria-controls");
        Assert.NotNull(accountContentId);
        await page.ExpectAttributeAsync(content, "id", accountContentId);
        await page.ExpectAttributeAsync(content, "aria-labelledby", await triggers.Nth(0).GetAttributeAsync("id"));
        await page.ExpectAttributeAsync(content, "data-current", "");
        await page.ExpectAttributeAsync(triggers.Nth(0), "aria-current", "step");
        await page.ExpectAttributeAsync(triggers.Nth(0), "tabindex", "0");
        foreach (var trigger in new[] { triggers.Nth(1), triggers.Nth(2) })
        {
            await page.ExpectAttributeAsync(trigger, "aria-current", null);
            await page.ExpectAttributeAsync(trigger, "aria-controls", null);
            await page.ExpectAttributeAsync(trigger, "tabindex", "-1");
        }

        await BrowserAssertions.ExpectTextContainsAsync(content, "The account form lives here.", "step 1 panel");
        await BrowserAssertions.ExpectTextContainsAsync(note, "Step 1 of 3.", "steps note");

        // Next advances to step 2 and swaps the panel; the states and ids follow.
        await page.ClickAsync(next);
        await BrowserAssertions.ExpectTextContainsAsync(note, "Step 2 of 3.", "steps note");
        await ExpectItemStatesAsync(page, first, new[] { "complete", "current", "upcoming" });
        await page.ExpectAttributeAsync(separators.Nth(0), "data-state", "complete");
        await page.ExpectAttributeAsync(separators.Nth(1), "data-state", "current");
        Assert.Equal(1, await contents.CountAsync());
        content = first.Locator("[data-slot=steps-content]");
        var profileContentId = await triggers.Nth(1).GetAttributeAsync("aria-controls");
        Assert.NotNull(profileContentId);
        await page.ExpectAttributeAsync(content, "id", profileContentId);
        await page.ExpectAttributeAsync(content, "aria-labelledby", await triggers.Nth(1).GetAttributeAsync("id"));
        await page.ExpectAttributeAsync(content, "data-current", "");
        await page.ExpectAttributeAsync(triggers.Nth(1), "aria-current", "step");
        await page.ExpectAttributeAsync(triggers.Nth(1), "tabindex", "0");
        await page.ExpectAttributeAsync(triggers.Nth(0), "aria-current", null);
        await page.ExpectAttributeAsync(triggers.Nth(0), "aria-controls", null);
        await page.ExpectAttributeAsync(triggers.Nth(0), "tabindex", "-1");
        await BrowserAssertions.ExpectTextContainsAsync(content, "The profile form lives here.", "step 2 panel");
        await page.ExpectAttributeAsync(prev, "disabled", null);
        await page.ExpectAttributeAsync(next, "disabled", null);

        // Next again reaches the last step: Next disables there.
        await page.ClickAsync(next);
        await BrowserAssertions.ExpectTextContainsAsync(note, "Step 3 of 3.", "steps note");
        await ExpectItemStatesAsync(page, first, new[] { "complete", "complete", "current" });
        Assert.Equal(1, await contents.CountAsync());
        content = first.Locator("[data-slot=steps-content]");
        var confirmContentId = await triggers.Nth(2).GetAttributeAsync("aria-controls");
        Assert.NotNull(confirmContentId);
        await page.ExpectAttributeAsync(content, "id", confirmContentId);
        await page.ExpectAttributeAsync(content, "aria-labelledby", await triggers.Nth(2).GetAttributeAsync("id"));
        await BrowserAssertions.ExpectTextContainsAsync(content, "Review everything, then finish.", "step 3 panel");
        await page.ExpectAttributeAsync(next, "disabled", "");
        await page.ExpectAttributeAsync(next, "data-disabled", "");
        Assert.True(await next.IsDisabledAsync());
        await page.ExpectAttributeAsync(prev, "disabled", null);

        // Back walks to step 2 and then step 1.
        await page.ClickAsync(prev);
        await BrowserAssertions.ExpectTextContainsAsync(note, "Step 2 of 3.", "steps note");
        await ExpectItemStatesAsync(page, first, new[] { "complete", "current", "upcoming" });
        await BrowserAssertions.ExpectTextContainsAsync(first.Locator("[data-slot=steps-content]").First, "The profile form lives here.", "step 2 panel");
        await page.ExpectAttributeAsync(next, "disabled", null);

        await page.ClickAsync(prev);
        await BrowserAssertions.ExpectTextContainsAsync(note, "Step 1 of 3.", "steps note");
        await ExpectItemStatesAsync(page, first, new[] { "current", "upcoming", "upcoming" });
        await BrowserAssertions.ExpectTextContainsAsync(first.Locator("[data-slot=steps-content]").First, "The account form lives here.", "step 1 panel");
        await page.ExpectAttributeAsync(prev, "disabled", "");
        Assert.True(await prev.IsDisabledAsync());

        // Clicking a trigger jumps directly to that step.
        await page.ClickAsync(triggers.Nth(1));
        await BrowserAssertions.ExpectTextContainsAsync(note, "Step 2 of 3.", "steps note");
        await ExpectItemStatesAsync(page, first, new[] { "complete", "current", "upcoming" });
        await BrowserAssertions.ExpectTextContainsAsync(first.Locator("[data-slot=steps-content]").First, "The profile form lives here.", "step 2 panel");

        await page.ClickAsync(triggers.Nth(2));
        await BrowserAssertions.ExpectTextContainsAsync(note, "Step 3 of 3.", "steps note");
        await ExpectItemStatesAsync(page, first, new[] { "complete", "complete", "current" });
        await BrowserAssertions.ExpectTextContainsAsync(first.Locator("[data-slot=steps-content]").First, "Review everything, then finish.", "step 3 panel");

        await page.ClickAsync(triggers.Nth(0));
        await BrowserAssertions.ExpectTextContainsAsync(note, "Step 1 of 3.", "steps note");
        await ExpectItemStatesAsync(page, first, new[] { "current", "upcoming", "upcoming" });
        await BrowserAssertions.ExpectTextContainsAsync(first.Locator("[data-slot=steps-content]").First, "The account form lives here.", "step 1 panel");

        // Arrow keys, Home and End move focus only (manual activation), moving the tab stop.
        await triggers.Nth(0).FocusAsync();
        await page.PressAsync("ArrowRight");
        await BrowserAssertions.ExpectFocusedAsync(page, triggers.Nth(1), "Profile trigger after ArrowRight");
        await page.ExpectAttributeAsync(triggers.Nth(1), "tabindex", "0");
        await page.ExpectAttributeAsync(triggers.Nth(0), "tabindex", "-1");
        await ExpectItemStatesAsync(page, first, new[] { "current", "upcoming", "upcoming" });
        await BrowserAssertions.ExpectTextContainsAsync(note, "Step 1 of 3.", "steps note");
        await BrowserAssertions.ExpectTextContainsAsync(first.Locator("[data-slot=steps-content]").First, "The account form lives here.", "step 1 panel");

        await page.PressAsync("ArrowRight");
        await BrowserAssertions.ExpectFocusedAsync(page, triggers.Nth(2), "Confirm trigger after ArrowRight");
        await page.ExpectAttributeAsync(triggers.Nth(2), "tabindex", "0");
        await ExpectItemStatesAsync(page, first, new[] { "current", "upcoming", "upcoming" });

        await page.PressAsync("ArrowRight");
        await BrowserAssertions.ExpectFocusedAsync(page, triggers.Nth(0), "Account trigger after ArrowRight wraps");
        await page.ExpectAttributeAsync(triggers.Nth(0), "tabindex", "0");
        await ExpectItemStatesAsync(page, first, new[] { "current", "upcoming", "upcoming" });

        await page.PressAsync("ArrowLeft");
        await BrowserAssertions.ExpectFocusedAsync(page, triggers.Nth(2), "Confirm trigger after ArrowLeft wraps");
        await page.PressAsync("Home");
        await BrowserAssertions.ExpectFocusedAsync(page, triggers.Nth(0), "Account trigger after Home");
        await page.PressAsync("End");
        await BrowserAssertions.ExpectFocusedAsync(page, triggers.Nth(2), "Confirm trigger after End");
        await ExpectItemStatesAsync(page, first, new[] { "current", "upcoming", "upcoming" });
        await BrowserAssertions.ExpectTextContainsAsync(note, "Step 1 of 3.", "steps note");

        // Enter on the focused trigger activates it (manual activation).
        await page.PressAsync("Home");
        await BrowserAssertions.ExpectFocusedAsync(page, triggers.Nth(0), "Account trigger after Home");
        await page.PressAsync("ArrowRight");
        await BrowserAssertions.ExpectFocusedAsync(page, triggers.Nth(1), "Profile trigger after ArrowRight");
        await page.PressAsync("Enter");
        await BrowserAssertions.ExpectTextContainsAsync(note, "Step 2 of 3.", "steps note");
        await ExpectItemStatesAsync(page, first, new[] { "complete", "current", "upcoming" });
        await BrowserAssertions.ExpectTextContainsAsync(first.Locator("[data-slot=steps-content]").First, "The profile form lives here.", "step 2 panel");

        // Vertical uncontrolled wizard starts on step 2 and uses the up/down arrows.
        var vertical = roots.Nth(1);
        await page.ExpectAttributeAsync(vertical, "data-orientation", "vertical");
        var verticalList = vertical.Locator("[data-slot=steps-list]");
        await page.ExpectAttributeAsync(verticalList, "data-orientation", "vertical");
        var verticalItems = vertical.Locator("[data-slot=steps-item]");
        Assert.Equal(3, await verticalItems.CountAsync());
        for (var i = 0; i < 3; i++)
        {
            await page.ExpectAttributeAsync(verticalItems.Nth(i), "data-orientation", "vertical");
        }

        await ExpectItemStatesAsync(page, vertical, new[] { "complete", "current", "upcoming" });
        var verticalTriggers = vertical.Locator("[data-slot=steps-trigger]");
        Assert.Equal(3, await verticalTriggers.CountAsync());
        await page.ExpectAttributeAsync(verticalTriggers.Nth(0), "aria-current", null);
        await page.ExpectAttributeAsync(verticalTriggers.Nth(1), "aria-current", "step");
        await page.ExpectAttributeAsync(verticalTriggers.Nth(1), "tabindex", "0");
        await page.ExpectAttributeAsync(verticalTriggers.Nth(2), "aria-current", null);
        await page.ExpectAttributeAsync(verticalTriggers.Nth(2), "tabindex", "-1");
        var verticalContent = vertical.Locator("[data-slot=steps-content]");
        Assert.Equal(1, await verticalContent.CountAsync());
        await BrowserAssertions.ExpectTextContainsAsync(verticalContent.First, "Second panel, and the one this example starts on.", "vertical step 2 panel");

        await verticalTriggers.Nth(1).FocusAsync();
        await page.PressAsync("ArrowDown");
        await BrowserAssertions.ExpectFocusedAsync(page, verticalTriggers.Nth(2), "End trigger after ArrowDown");
        await page.ExpectAttributeAsync(verticalTriggers.Nth(2), "tabindex", "0");
        await ExpectItemStatesAsync(page, vertical, new[] { "complete", "current", "upcoming" });
        await BrowserAssertions.ExpectTextContainsAsync(verticalContent.First, "Second panel, and the one this example starts on.", "vertical step 2 panel");

        // The wrong axis does nothing on vertical steps.
        await page.PressAsync("ArrowRight");
        await BrowserAssertions.ExpectFocusedAsync(page, verticalTriggers.Nth(2), "End trigger after ArrowRight on vertical steps");
        await page.PressAsync("Home");
        await BrowserAssertions.ExpectFocusedAsync(page, verticalTriggers.Nth(0), "Start trigger after Home");
        await page.PressAsync("End");
        await BrowserAssertions.ExpectFocusedAsync(page, verticalTriggers.Nth(2), "End trigger after End");
        await ExpectItemStatesAsync(page, vertical, new[] { "complete", "current", "upcoming" });

        // The vertical wizard's own Back/Next buttons navigate independently of the first one.
        var verticalPrev = vertical.Locator("[data-slot=steps-prev]");
        var verticalNext = vertical.Locator("[data-slot=steps-next]");
        await page.ExpectAttributeAsync(verticalPrev, "disabled", null);
        await page.ExpectAttributeAsync(verticalNext, "disabled", null);
        await page.ClickAsync(verticalNext);
        await ExpectItemStatesAsync(page, vertical, new[] { "complete", "complete", "current" });
        await page.ExpectAttributeAsync(verticalNext, "disabled", "");
        await BrowserAssertions.ExpectTextContainsAsync(verticalContent.First, "Third panel. Up and down arrows move focus between the triggers here.", "vertical step 3 panel");
        await page.ClickAsync(verticalPrev);
        await ExpectItemStatesAsync(page, vertical, new[] { "complete", "current", "upcoming" });
        await BrowserAssertions.ExpectTextContainsAsync(verticalContent.First, "Second panel, and the one this example starts on.", "vertical step 2 panel");

        // The first wizard was left on its own step 2 and was not affected.
        await ExpectItemStatesAsync(page, first, new[] { "complete", "current", "upcoming" });
        await BrowserAssertions.ExpectTextContainsAsync(first.Locator("[data-slot=steps-content]").First, "The profile form lives here.", "step 2 panel");

        page.AssertNoErrors();
    }
}
