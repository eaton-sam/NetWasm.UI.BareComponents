using Microsoft.Playwright;
using Xunit;

namespace NetWasm.UI.BareComponents.BrowserTests;

/// <summary>
/// Forms / Checkbox: clicking toggles the checked state on every part and the native input;
/// the indeterminate checkbox keeps its visual state while the flag is set (restoring the DOM
/// property after a click, as in Kobalte) and clears when the flag toggles; the disabled checkbox
/// ignores clicks.
/// </summary>
[Collection("Browser")]
public sealed class CheckboxBrowserTests
{
    private readonly SiteFixture fixture;

    public CheckboxBrowserTests(SiteFixture fixture)
    {
        this.fixture = fixture;
    }

    [Fact]
    public async Task Toggle_indeterminate_and_disabled_states()
    {
        await using var page = await fixture.OpenAsync("/components/checkbox");
        await BrowserAssertions.AssertComponentPageAsync(page, "Checkbox", "checkbox");

        var demo = page.Page.Locator(".bc-checkbox-demo");
        var roots = demo.Locator("[data-slot=checkbox]");
        Assert.Equal(3, await roots.CountAsync());
        var acceptedNote = demo.Locator("p.bc-checkbox-demo-note").First;

        // Accepted checkbox: unchecked initially; the control toggles it and updates the note.
        var accepted = roots.Nth(0);
        var acceptedInput = accepted.Locator("input[data-slot=checkbox-input]");
        var acceptedControl = accepted.Locator("[data-slot=checkbox-control]");
        await page.ExpectAttributeAsync(accepted, "data-unchecked", "");
        await page.ExpectAttributeAsync(accepted, "data-checked", null);
        await page.ExpectAttributeAsync(accepted, "data-indeterminate", null);
        await page.ExpectAttributeAsync(acceptedInput, "id", "bc-checkbox-accept");
        await page.ExpectAttributeAsync(acceptedInput, "name", "terms");
        await page.ExpectAttributeAsync(acceptedInput, "value", "yes");
        await BrowserAssertions.ExpectCheckedAsync(acceptedInput, false, "accepted input");
        Assert.Equal(0, await accepted.Locator("[data-slot=checkbox-indicator]").CountAsync());
        await BrowserAssertions.ExpectTextAsync(acceptedNote, "Accepted: no.", "accepted note");

        await page.ClickAsync(acceptedControl);
        await page.ExpectAttributeAsync(accepted, "data-checked", "");
        await page.ExpectAttributeAsync(accepted, "data-unchecked", null);
        await page.ExpectAttributeAsync(acceptedControl, "data-checked", "");
        await page.ExpectAttributeAsync(acceptedInput, "data-checked", "");
        await BrowserAssertions.ExpectCheckedAsync(acceptedInput, true, "accepted input");
        var indicator = accepted.Locator("[data-slot=checkbox-indicator]");
        Assert.Equal(1, await indicator.CountAsync());
        await page.ExpectAttributeAsync(indicator, "data-checked", "");
        await BrowserAssertions.ExpectTextAsync(acceptedNote, "Accepted: yes.", "accepted note");

        // Clicking the native label toggles it back through the input's change event.
        await page.ClickAsync(accepted.Locator("[data-slot=checkbox-label]"));
        await page.ExpectAttributeAsync(accepted, "data-unchecked", "");
        await page.ExpectAttributeAsync(accepted, "data-checked", null);
        await BrowserAssertions.ExpectCheckedAsync(acceptedInput, false, "accepted input");
        Assert.Equal(0, await accepted.Locator("[data-slot=checkbox-indicator]").CountAsync());
        await BrowserAssertions.ExpectTextAsync(acceptedNote, "Accepted: no.", "accepted note");

        // Indeterminate checkbox: flag wins over checked, input.indeterminate stays set after a click.
        var some = roots.Nth(1);
        var someInput = some.Locator("input[data-slot=checkbox-input]");
        var someControl = some.Locator("[data-slot=checkbox-control]");
        await page.ExpectAttributeAsync(some, "data-indeterminate", "");
        await page.ExpectAttributeAsync(some, "data-checked", null);
        await page.ExpectAttributeAsync(some, "data-unchecked", null);
        await BrowserAssertions.ExpectCheckedAsync(someInput, false, "indeterminate input");
        Assert.True(await someInput.EvaluateAsync<bool>("el => el.indeterminate"));
        var someIndicator = some.Locator("[data-slot=checkbox-indicator]");
        Assert.Equal(1, await someIndicator.CountAsync());
        await page.ExpectAttributeAsync(someIndicator, "data-indeterminate", "");

        await page.ClickAsync(someControl);
        // The click toggles the checked state, but the indeterminate flag still decides the visuals.
        await page.ExpectAttributeAsync(some, "data-indeterminate", "");
        await BrowserAssertions.ExpectCheckedAsync(someInput, true, "indeterminate input");
        Assert.True(await someInput.EvaluateAsync<bool>("el => el.indeterminate"));

        // Toggling the demo's indeterminate flag clears it and shows the now-checked state.
        var toggleIndeterminate = demo.Locator(".bc-checkbox-demo-button");
        await page.ClickAsync(toggleIndeterminate);
        await page.ExpectAttributeAsync(some, "data-indeterminate", null);
        await page.ExpectAttributeAsync(some, "data-checked", "");
        await page.ExpectAttributeAsync(some, "data-unchecked", null);
        await BrowserAssertions.ExpectCheckedAsync(someInput, true, "indeterminate input");
        Assert.False(await someInput.EvaluateAsync<bool>("el => el.indeterminate"));
        someIndicator = some.Locator("[data-slot=checkbox-indicator]");
        await page.ExpectAttributeAsync(someIndicator, "data-checked", "");

        // Setting the flag again makes it indeterminate again regardless of the checked value.
        await page.ClickAsync(toggleIndeterminate);
        await page.ExpectAttributeAsync(some, "data-indeterminate", "");
        await page.ExpectAttributeAsync(some, "data-checked", null);
        Assert.True(await someInput.EvaluateAsync<bool>("el => el.indeterminate"));

        // Disabled checkbox starts checked, publishes data-disabled and ignores clicks.
        var locked = roots.Nth(2);
        var lockedInput = locked.Locator("input[data-slot=checkbox-input]");
        var lockedControl = locked.Locator("[data-slot=checkbox-control]");
        await page.ExpectAttributeAsync(locked, "data-disabled", "");
        await page.ExpectAttributeAsync(locked, "data-checked", "");
        await page.ExpectAttributeAsync(locked, "data-unchecked", null);
        await page.ExpectAttributeAsync(lockedControl, "data-disabled", "");
        Assert.True(await lockedInput.IsDisabledAsync());
        await page.ExpectAttributeAsync(lockedInput, "aria-disabled", "true");
        await BrowserAssertions.ExpectCheckedAsync(lockedInput, true, "locked input");
        await page.ClickAsync(lockedControl);
        await page.ExpectAttributeAsync(locked, "data-checked", "");
        await page.ExpectAttributeAsync(locked, "data-unchecked", null);
        await BrowserAssertions.ExpectCheckedAsync(lockedInput, true, "locked input");

        page.AssertNoErrors();
    }
}
