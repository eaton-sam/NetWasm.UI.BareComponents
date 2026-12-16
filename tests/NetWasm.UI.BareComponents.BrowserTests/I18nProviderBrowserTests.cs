using Xunit;

namespace NetWasm.UI.BareComponents.BrowserTests;

/// <summary>
/// Infrastructure / I18nProvider: English fallback labels change to the pseudo-locale dictionary
/// when the demo switches providers, and switch back to English defaults afterwards. The demo's
/// Steps buttons show the labels as visible text; the rating items, password toggle and
/// breadcrumbs expose them as accessible names.
/// </summary>
[Collection("Browser")]
public sealed class I18nProviderBrowserTests
{
    private readonly SiteFixture fixture;

    public I18nProviderBrowserTests(SiteFixture fixture)
    {
        this.fixture = fixture;
    }

    [Fact]
    public async Task Switching_the_dictionary_changes_the_rendered_labels()
    {
        await using var page = await fixture.OpenAsync("/components/i18n-provider");

        var buttons = page.Page.Locator(".bc-i18n-provider-demo-button");
        Assert.Equal(2, await buttons.CountAsync());
        var note = page.Page.Locator(".bc-i18n-provider-demo-note");
        var box = page.Page.Locator(".bc-i18n-provider-demo-box");

        // English defaults (no provider): built-in English labels.
        await BrowserAssertions.ExpectTextContainsAsync(note, "Current mode: English defaults (no provider)", "i18n mode note");
        var englishBreadcrumbs = box.Locator("[data-slot=breadcrumbs]");
        await page.ExpectAttributeAsync(englishBreadcrumbs, "aria-label", "Breadcrumbs");
        var englishRatingItems = box.Locator("[data-slot=rating-item]");
        Assert.Equal(5, await englishRatingItems.CountAsync());
        for (var i = 0; i < 5; i++)
        {
            var expected = i == 0 ? "1 star" : (i + 1) + " stars";
            await page.ExpectAttributeAsync(englishRatingItems.Nth(i), "aria-label", expected);
        }

        var englishToggle = box.Locator("[data-slot=password-input-toggle]");
        await page.ExpectAttributeAsync(englishToggle, "aria-label", "Show password");
        await BrowserAssertions.ExpectTextAsync(box.Locator(".bc-i18n-provider-steps-prev"), "Previous", "English steps prev");
        await BrowserAssertions.ExpectTextAsync(box.Locator(".bc-i18n-provider-steps-next"), "Next", "English steps next");
        await page.ClickAsync(englishToggle);
        await page.ExpectAttributeAsync(englishToggle, "aria-label", "Hide password");

        // Switch to the pseudo-locale dictionary.
        await page.ClickAsync(buttons.Nth(1));
        await BrowserAssertions.AssertComponentPageAsync(page, "I18nProvider", "i18n-provider");
        var provider = page.Page.Locator("[data-slot=i18n-provider]");
        await page.ExpectAttributeAsync(provider, "data-locale", "x-pseudo");
        await BrowserAssertions.ExpectTextContainsAsync(note, "Current mode: x-pseudo dictionary (entries end in ~x)", "i18n mode note after pseudo");
        var pseudoBox = page.Page.Locator(".bc-i18n-provider-demo-box");
        await page.ExpectAttributeAsync(pseudoBox.Locator("[data-slot=breadcrumbs]"), "aria-label", "Breadcrumbs~x");
        var pseudoRatingItems = pseudoBox.Locator("[data-slot=rating-item]");
        Assert.Equal(5, await pseudoRatingItems.CountAsync());
        for (var i = 0; i < 5; i++)
        {
            var expected = i == 0 ? "1 star~x" : (i + 1) + " stars~x";
            await page.ExpectAttributeAsync(pseudoRatingItems.Nth(i), "aria-label", expected);
        }

        var pseudoToggle = pseudoBox.Locator("[data-slot=password-input-toggle]");
        await page.ExpectAttributeAsync(pseudoToggle, "aria-label", "Show password~x");
        await BrowserAssertions.ExpectTextAsync(pseudoBox.Locator(".bc-i18n-provider-steps-prev"), "Previous~x", "pseudo steps prev");
        await BrowserAssertions.ExpectTextAsync(pseudoBox.Locator(".bc-i18n-provider-steps-next"), "Next~x", "pseudo steps next");
        await page.ClickAsync(pseudoToggle);
        await page.ExpectAttributeAsync(pseudoToggle, "aria-label", "Hide password~x");

        // Switching back restores the English defaults and removes the provider.
        await page.ClickAsync(buttons.Nth(0));
        await BrowserAssertions.ExpectTextContainsAsync(note, "Current mode: English defaults (no provider)", "i18n mode note after English");
        Assert.Equal(0, await page.Page.Locator("[data-slot=i18n-provider]").CountAsync());
        var restoredBox = page.Page.Locator(".bc-i18n-provider-demo-box");
        await page.ExpectAttributeAsync(restoredBox.Locator("[data-slot=breadcrumbs]"), "aria-label", "Breadcrumbs");
        await page.ExpectAttributeAsync(restoredBox.Locator("[data-slot=rating-item]").First, "aria-label", "1 star");
        await page.ExpectAttributeAsync(restoredBox.Locator("[data-slot=password-input-toggle]"), "aria-label", "Show password");
        await BrowserAssertions.ExpectTextAsync(restoredBox.Locator(".bc-i18n-provider-steps-prev"), "Previous", "restored steps prev");
        await BrowserAssertions.ExpectTextAsync(restoredBox.Locator(".bc-i18n-provider-steps-next"), "Next", "restored steps next");

        page.AssertNoErrors();
    }
}
