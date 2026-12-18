using Microsoft.Playwright;
using Xunit;

namespace NetWasm.UI.BareComponents.BrowserTests;

/// <summary>
/// Forms / FileField: the controlled file list renders its items, Clear all empties the
/// controlled list through <c>OnFilesChange</c>, the clear button leaves the tree and the file
/// input's <c>name</c> is removed with the list (so a form no longer submits the stale pick).
/// </summary>
[Collection("Browser")]
public sealed class FileFieldBrowserTests
{
    private readonly SiteFixture fixture;

    public FileFieldBrowserTests(SiteFixture fixture)
    {
        this.fixture = fixture;
    }

    [Fact]
    public async Task Clear_empties_controlled_list_and_input_name_leaves()
    {
        await using var page = await fixture.OpenAsync("/components/file-field");
        await BrowserAssertions.AssertComponentPageAsync(page, "File Field", "file-field");

        var demo = page.Page.Locator(".bc-file-field-demo");
        var fields = demo.Locator("[data-slot=file-field]");
        Assert.Equal(2, await fields.CountAsync());
        var field = fields.Nth(0);

        var input = field.Locator("input[data-slot=file-field-input]");
        var trigger = field.Locator("[data-slot=file-field-trigger]");
        var dropZone = field.Locator("[data-slot=file-field-dropzone]");
        var list = field.Locator("[data-slot=file-field-list]");
        var description = field.Locator("[data-slot=file-field-description]");

        await page.ExpectAttributeAsync(field, "role", "group");
        await page.ExpectAttributeAsync(input, "id", "bc-file-attachments");
        await page.ExpectAttributeAsync(input, "type", "file");
        await page.ExpectAttributeAsync(input, "name", "attachments");
        await page.ExpectAttributeAsync(input, "accept", ".txt,.png,.pdf");
        await page.ExpectAttributeAsync(input, "multiple", "");
        await page.ExpectAttributeAsync(input, "aria-hidden", "true");
        await page.ExpectAttributeAsync(input, "tabindex", "-1");
        await page.ExpectAttributeAsync(trigger, "type", "button");
        await page.ExpectAttributeAsync(dropZone, "role", "button");
        await page.ExpectAttributeAsync(dropZone, "data-dragging", "false");
        await page.ExpectAttributeAsync(dropZone, "tabindex", "0");
        await page.ExpectAttributeAsync(description, "id", "bc-file-attachments-description");
        await BrowserAssertions.ExpectTextAsync(description, "Currently held: 2 files", "description");

        // Both controlled files render in the list.
        var items = list.Locator("[data-slot=file-field-item]");
        Assert.Equal(2, await items.CountAsync());
        await BrowserAssertions.ExpectTextAsync(items.Nth(0), "notes.txt - 2048 bytes", "first file");
        await BrowserAssertions.ExpectTextAsync(items.Nth(1), "photo.png - 1536000 bytes", "second file");

        var clear = field.Locator("[data-slot=file-field-clear]");
        Assert.Equal(1, await clear.CountAsync());
        await page.ExpectAttributeAsync(clear, "aria-label", "Clear files");
        await BrowserAssertions.ExpectTextAsync(clear, "Clear all", "clear button");

        // Clear all empties the list, removes the clear button and drops the input's name.
        await page.ClickAsync(clear);
        Assert.Equal(0, await list.Locator("[data-slot=file-field-item]").CountAsync());
        Assert.Equal(0, await field.Locator("[data-slot=file-field-clear]").CountAsync());
        await BrowserAssertions.ExpectTextAsync(description, "Currently held: 0 files", "description");
        await page.ExpectAttributeAsync(input, "name", null);

        // The single-file default list is independent and still shows its avatar.
        var single = fields.Nth(1);
        var singleItems = single.Locator("[data-slot=file-field-item]");
        Assert.Equal(1, await singleItems.CountAsync());
        await BrowserAssertions.ExpectTextContainsAsync(singleItems.Nth(0), "avatar.png", "avatar item");

        page.AssertNoErrors();
    }

    [Fact]
    public async Task Picking_a_file_updates_the_controlled_list()
    {
        await using var page = await fixture.OpenAsync("/components/file-field");
        await BrowserAssertions.AssertComponentPageAsync(page, "File Field", "file-field");

        var field = page.Page.Locator(".bc-file-field-demo [data-slot=file-field]").Nth(0);
        var input = field.Locator("input[data-slot=file-field-input]");
        var list = field.Locator("[data-slot=file-field-list]");
        var description = field.Locator("[data-slot=file-field-description]");

        await input.SetInputFilesAsync(new[]
        {
            new FilePayload
            {
                Name = "picked.txt",
                MimeType = "text/plain",
                Buffer = new byte[] { 104, 105 },
            },
        });

        var items = list.Locator("[data-slot=file-field-item]");
        Assert.Equal(3, await items.CountAsync());
        await BrowserAssertions.ExpectTextContainsAsync(items.Nth(2), "picked.txt - 2 bytes", "picked file");
        await BrowserAssertions.ExpectTextAsync(description, "Currently held: 3 files", "description");
        await page.ExpectAttributeAsync(input, "name", "attachments");

        page.AssertNoErrors();
    }
}
