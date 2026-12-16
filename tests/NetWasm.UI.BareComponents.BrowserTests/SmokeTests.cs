using System.Text;
using Xunit;

namespace NetWasm.UI.BareComponents.BrowserTests;

/// <summary>
/// Milestone 1 smoke tests: the four core routes of the published docs site load, render their
/// heading, and report no console errors, page errors or failed requests. The component page
/// also carries the live demo panel, at least one code block and at least one API table.
/// </summary>
[Collection("Browser")]
public sealed class SmokeTests
{
    private readonly SiteFixture fixture;

    public SmokeTests(SiteFixture fixture)
    {
        this.fixture = fixture;
    }

    [Fact]
    public async Task Home_page_renders_its_heading_and_code_block_without_errors()
    {
        await using var page = await fixture.OpenAsync("/");

        await AssertSingleHeadingAsync(page, "BareComponents");
        Assert.True(await page.Page.Locator("pre").CountAsync() > 0, "Expected at least one code block on /.");
        page.AssertNoErrors();
    }

    [Fact]
    public async Task Components_index_lists_family_links_without_errors()
    {
        await using var page = await fixture.OpenAsync("/components");

        await AssertSingleHeadingAsync(page, "Components");
        var links = await page.Page.Locator("main a[href^='/components/']").CountAsync();
        Assert.True(links >= 50, "Expected the component index to link to the families; found " + links + ".");
        page.AssertNoErrors();
    }

    [Fact]
    public async Task Api_index_renders_without_errors()
    {
        await using var page = await fixture.OpenAsync("/api");

        await AssertSingleHeadingAsync(page, "API reference");
        var links = await page.Page.Locator("main a[href^='/api/']").CountAsync();
        Assert.True(links > 0, "Expected the API index to link to documented types.");
        page.AssertNoErrors();
    }

    [Fact]
    public async Task Button_page_renders_demo_code_and_api_table_without_errors()
    {
        await using var page = await fixture.OpenAsync("/components/button");

        await AssertSingleHeadingAsync(page, "Button");
        Assert.True(await page.Page.Locator("[data-slot=button]").CountAsync() > 0, "Expected the Button demo root (data-slot=\"button\").");
        Assert.True(await page.Page.Locator("pre").CountAsync() > 0, "Expected at least one code block on /components/button.");
        Assert.True(await page.Page.Locator("table").CountAsync() > 0, "Expected at least one API table on /components/button.");
        page.AssertNoErrors();
    }

    private static async Task AssertSingleHeadingAsync(BrowserPage page, string expected)
    {
        var headings = page.Page.Locator("h1");
        Assert.Equal(1, await headings.CountAsync());
        Assert.Equal(expected, (await headings.First.TextContentAsync())?.Trim());
    }
}

/// <summary>The coverage guard: every family linked from <c>/components</c> is in <see cref="BrowserTestCatalog.All"/> (and vice versa).</summary>
[Collection("Browser")]
public sealed class CoverageGuardTests
{
    private readonly SiteFixture fixture;

    public CoverageGuardTests(SiteFixture fixture)
    {
        this.fixture = fixture;
    }

    [Fact]
    public async Task Every_family_link_on_the_components_index_is_in_the_browser_test_catalog()
    {
        await using var page = await fixture.OpenAsync("/components");

        var hrefs = await page.Page.EvaluateAsync<string[]>(
            "() => Array.from(document.querySelectorAll('main a[href]')).map(a => a.getAttribute('href') ?? '')");

        var siteSlugs = new HashSet<string>(StringComparer.Ordinal);
        foreach (var href in hrefs)
        {
            const string prefix = "/components/";
            if (!href.StartsWith(prefix, StringComparison.Ordinal))
            {
                continue;
            }

            var slug = href.Substring(prefix.Length).Trim('/');
            if (slug.Length > 0)
            {
                siteSlugs.Add(slug);
            }
        }

        Assert.NotEmpty(siteSlugs);
        var catalog = new HashSet<string>(BrowserTestCatalog.All, StringComparer.Ordinal);

        var missing = new List<string>();
        foreach (var slug in siteSlugs)
        {
            if (!catalog.Contains(slug))
            {
                missing.Add(slug);
            }
        }

        missing.Sort(StringComparer.Ordinal);
        Assert.True(missing.Count == 0, "Families on /components missing from BrowserTestCatalog.All: " + string.Join(", ", missing));

        var stale = new List<string>();
        foreach (var slug in catalog)
        {
            if (!siteSlugs.Contains(slug))
            {
                stale.Add(slug);
            }
        }

        stale.Sort(StringComparer.Ordinal);
        Assert.True(stale.Count == 0, "BrowserTestCatalog.All lists slugs the site no longer has: " + string.Join(", ", stale));

        page.AssertNoErrors();
    }
}
