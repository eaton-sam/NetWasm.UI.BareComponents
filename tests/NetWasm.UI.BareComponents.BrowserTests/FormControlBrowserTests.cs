using Microsoft.Playwright;
using Xunit;

namespace NetWasm.UI.BareComponents.BrowserTests;

/// <summary>
/// Forms / FormControl: the required and disabled fields publish their wiring, and the email
/// field's live validation renders the error part and <c>aria-invalid</c> while invalid and
/// removes both when a valid address is typed.
/// </summary>
[Collection("Browser")]
public sealed class FormControlBrowserTests
{
    private readonly SiteFixture fixture;

    public FormControlBrowserTests(SiteFixture fixture)
    {
        this.fixture = fixture;
    }

    [Fact]
    public async Task Invalid_email_shows_error_and_aria_invalid_and_valid_clears_both()
    {
        await using var page = await fixture.OpenAsync("/components/form-control");
        await BrowserAssertions.AssertComponentPageAsync(page, "FormControl", "form-control");

        var demo = page.Page.Locator(".bc-form-control-demo");
        var fields = demo.Locator("[data-slot=form-control]");
        Assert.Equal(3, await fields.CountAsync());
        var status = demo.Locator(".bc-form-control-demo-status");

        // Required name field: label association, required indicator and description id wiring.
        var nameField = fields.Nth(0);
        await page.ExpectAttributeAsync(nameField, "data-required", "");
        await page.ExpectAttributeAsync(nameField, "data-invalid", null);
        await page.ExpectAttributeAsync(nameField, "data-disabled", null);
        var nameLabel = nameField.Locator("[data-slot=form-control-label]");
        await page.ExpectAttributeAsync(nameLabel, "for", "bc-fc-name");
        await page.ExpectAttributeAsync(nameLabel, "id", "bc-fc-name-label");
        var requiredIndicator = nameField.Locator("[data-slot=form-control-required-indicator]");
        Assert.Equal(1, await requiredIndicator.CountAsync());
        await BrowserAssertions.ExpectTextAsync(requiredIndicator, "*", "required indicator");
        var nameDescription = nameField.Locator("[data-slot=form-control-description]");
        await page.ExpectAttributeAsync(nameDescription, "id", "bc-fc-name-description");
        await BrowserAssertions.ExpectTextAsync(nameDescription, "As it appears on your passport.", "name description");
        var nameInput = nameField.Locator("#bc-fc-name");
        await page.ExpectAttributeAsync(nameInput, "aria-describedby", "bc-fc-name-description");
        Assert.True(await nameInput.EvaluateAsync<bool>("el => el.required"));

        // Email field starts invalid: the error part is rendered, referenced and announced.
        var emailField = fields.Nth(1);
        var emailInput = emailField.Locator("#bc-fc-email");
        var emailError = emailField.Locator("[data-slot=form-control-error]");
        await page.ExpectAttributeAsync(emailField, "data-invalid", "");
        await page.ExpectAttributeAsync(emailInput, "aria-invalid", "true");
        await page.ExpectAttributeAsync(emailInput, "aria-describedby", "bc-fc-email-description bc-fc-email-error");
        Assert.Equal(1, await emailError.CountAsync());
        await page.ExpectAttributeAsync(emailError, "id", "bc-fc-email-error");
        await page.ExpectAttributeAsync(emailError, "role", "alert");
        await BrowserAssertions.ExpectTextAsync(emailError, "Enter a valid email address.", "email error");
        await BrowserAssertions.ExpectTextAsync(
            status,
            "Email is invalid: the error part is rendered and referenced by aria-describedby.",
            "status");

        // A valid address clears the error part and updates both ARIA attributes.
        await emailInput.FillAsync("ada@example.com");
        await page.WaitForFramesAsync(1);
        await page.ExpectAttributeAsync(emailField, "data-invalid", null);
        await page.ExpectAttributeAsync(emailInput, "aria-invalid", "false");
        await page.ExpectAttributeAsync(emailInput, "aria-describedby", "bc-fc-email-description");
        Assert.Equal(0, await emailField.Locator("[data-slot=form-control-error]").CountAsync());
        await BrowserAssertions.ExpectTextAsync(
            status,
            "Email looks valid: the error part left the tree.",
            "status");

        // An invalid address brings the error part and aria-invalid back live.
        await emailInput.FillAsync("ada@example");
        await page.WaitForFramesAsync(1);
        await page.ExpectAttributeAsync(emailField, "data-invalid", "");
        await page.ExpectAttributeAsync(emailInput, "aria-invalid", "true");
        await page.ExpectAttributeAsync(emailInput, "aria-describedby", "bc-fc-email-description bc-fc-email-error");
        emailError = emailField.Locator("[data-slot=form-control-error]");
        Assert.Equal(1, await emailError.CountAsync());
        await BrowserAssertions.ExpectTextAsync(emailError, "Enter a valid email address.", "email error");

        // The disabled field is marked and ignores typing.
        var companyField = fields.Nth(2);
        await page.ExpectAttributeAsync(companyField, "data-disabled", "");
        await page.ExpectAttributeAsync(companyField.Locator("[data-slot=form-control-label]"), "data-disabled", "");
        await page.ExpectAttributeAsync(companyField.Locator("[data-slot=form-control-description]"), "data-disabled", "");
        var companyInput = companyField.Locator("#bc-fc-company");
        Assert.True(await companyInput.IsDisabledAsync());
        await BrowserAssertions.ExpectInputValueAsync(companyInput, "Analytical Engines Ltd", "company input");
        await page.ClickAsync(companyInput, new LocatorClickOptions { Force = true });
        await page.Page.Keyboard.TypeAsync("XYZ");
        await page.WaitForFramesAsync(1);
        await BrowserAssertions.ExpectInputValueAsync(companyInput, "Analytical Engines Ltd", "company input");

        page.AssertNoErrors();
    }
}
