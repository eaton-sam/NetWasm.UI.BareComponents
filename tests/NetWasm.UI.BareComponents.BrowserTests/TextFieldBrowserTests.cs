using Microsoft.Playwright;
using Xunit;

namespace NetWasm.UI.BareComponents.BrowserTests;

/// <summary>
/// Forms / TextField: live validation updates the error part and the input's
/// <c>aria-describedby</c> (description id always, error id only while the error is rendered),
/// controlled editing updates the live description, the textarea keeps its default value, and
/// a disabled field ignores typing.
/// </summary>
[Collection("Browser")]
public sealed class TextFieldBrowserTests
{
    private readonly SiteFixture fixture;

    public TextFieldBrowserTests(SiteFixture fixture)
    {
        this.fixture = fixture;
    }

    [Fact]
    public async Task Live_validation_aria_describedby_and_disabled_ignore_typing()
    {
        await using var page = await fixture.OpenAsync("/components/text-field");
        await BrowserAssertions.AssertComponentPageAsync(page, "Text Field", "text-field");

        var demo = page.Page.Locator(".bc-text-field-demo");
        var fields = demo.Locator("[data-slot=text-field]");
        Assert.Equal(4, await fields.CountAsync());
        var status = demo.Locator(".bc-text-field-demo-status");

        // Required name field wires its label, description and live value readout.
        var nameField = fields.Nth(0);
        await page.ExpectAttributeAsync(nameField, "data-required", "");
        await page.ExpectAttributeAsync(nameField, "data-invalid", null);
        await page.ExpectAttributeAsync(nameField, "data-disabled", null);
        var nameLabel = nameField.Locator("[data-slot=text-field-label]");
        await page.ExpectAttributeAsync(nameLabel, "for", "bc-tf-name");
        await page.ExpectAttributeAsync(nameLabel, "id", "bc-tf-name-label");
        Assert.Equal(1, await nameField.Locator("[data-slot=form-control-required-indicator]").CountAsync());
        var nameInput = nameField.Locator("#bc-tf-name");
        var nameDescription = nameField.Locator("[data-slot=text-field-description]");
        await page.ExpectAttributeAsync(nameDescription, "id", "bc-tf-name-description");
        await page.ExpectAttributeAsync(nameInput, "aria-describedby", "bc-tf-name-description");
        await page.ExpectAttributeAsync(nameInput, "aria-required", "true");
        await BrowserAssertions.ExpectInputValueAsync(nameInput, "Ada", "name input");
        await BrowserAssertions.ExpectTextAsync(
            nameDescription,
            "As it appears on your passport. Current value: Ada",
            "name description");

        await nameInput.FillAsync("Adas");
        await page.WaitForFramesAsync(1);
        await BrowserAssertions.ExpectInputValueAsync(nameInput, "Adas", "name input");
        await BrowserAssertions.ExpectTextAsync(
            nameDescription,
            "As it appears on your passport. Current value: Adas",
            "name description");

        // Email field starts invalid: both the description and error ids are referenced.
        var emailField = fields.Nth(1);
        var emailInput = emailField.Locator("#bc-tf-email");
        var emailDescription = emailField.Locator("[data-slot=text-field-description]");
        var emailError = emailField.Locator("[data-slot=text-field-error]");
        await page.ExpectAttributeAsync(emailField, "data-invalid", "");
        await page.ExpectAttributeAsync(emailInput, "aria-invalid", "true");
        await page.ExpectAttributeAsync(emailDescription, "id", "bc-tf-email-description");
        await page.ExpectAttributeAsync(emailError, "id", "bc-tf-email-error");
        await page.ExpectAttributeAsync(emailError, "role", "alert");
        await page.ExpectAttributeAsync(
            emailInput,
            "aria-describedby",
            "bc-tf-email-description bc-tf-email-error");
        await BrowserAssertions.ExpectTextAsync(
            status,
            "Email: invalid, so its error part is rendered.",
            "status");

        // A valid address clears the error part, its id from aria-describedby and data-invalid.
        await emailInput.FillAsync("ada@example.com");
        await page.WaitForFramesAsync(1);
        await page.ExpectAttributeAsync(emailField, "data-invalid", null);
        await page.ExpectAttributeAsync(emailInput, "aria-invalid", null);
        await page.ExpectAttributeAsync(emailInput, "aria-describedby", "bc-tf-email-description");
        Assert.Equal(0, await emailField.Locator("[data-slot=text-field-error]").CountAsync());
        await BrowserAssertions.ExpectTextAsync(
            status,
            "Email: valid, so no error part is rendered.",
            "status");

        // Typing an invalid address again restores the error and its describedby id live.
        await emailInput.FillAsync("ada@example");
        await page.WaitForFramesAsync(1);
        await page.ExpectAttributeAsync(emailField, "data-invalid", "");
        await page.ExpectAttributeAsync(emailInput, "aria-invalid", "true");
        await page.ExpectAttributeAsync(
            emailInput,
            "aria-describedby",
            "bc-tf-email-description bc-tf-email-error");
        Assert.Equal(1, await emailField.Locator("[data-slot=text-field-error]").CountAsync());

        // The textarea keeps its default value and updates the controlled state.
        var bioField = fields.Nth(2);
        var bioTextArea = bioField.Locator("textarea[data-slot=text-field-textarea]");
        await page.ExpectAttributeAsync(bioTextArea, "rows", "3");
        await BrowserAssertions.ExpectInputValueAsync(bioTextArea, "Notes for the Analytical Engine.", "bio textarea");
        await page.ExpectAttributeAsync(bioTextArea, "aria-describedby", null);

        // Disabled field publishes the flag on the root and parts and ignores typing.
        var disabledField = fields.Nth(3);
        await page.ExpectAttributeAsync(disabledField, "data-disabled", "");
        await page.ExpectAttributeAsync(disabledField.Locator("[data-slot=text-field-label]"), "data-disabled", "");
        await page.ExpectAttributeAsync(disabledField.Locator("[data-slot=text-field-description]"), "data-disabled", "");
        var disabledInput = disabledField.Locator("#bc-tf-disabled");
        Assert.True(await disabledInput.IsDisabledAsync());
        await page.ExpectAttributeAsync(disabledInput, "aria-disabled", "true");
        await BrowserAssertions.ExpectInputValueAsync(disabledInput, "Locked", "disabled input");
        await page.ClickAsync(disabledInput, new LocatorClickOptions { Force = true });
        await page.Page.Keyboard.TypeAsync("XYZ");
        await page.WaitForFramesAsync(1);
        await BrowserAssertions.ExpectInputValueAsync(disabledInput, "Locked", "disabled input");

        page.AssertNoErrors();
    }
}
