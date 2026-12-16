using Microsoft.Playwright;
using Xunit;
using Xunit.Sdk;

namespace NetWasm.UI.BareComponents.BrowserTests;

/// <summary>Shared per-page and interaction assertions used by the component browser tests.</summary>
internal static class BrowserAssertions
{
    /// <summary>
    /// Asserts the per-page basics every component route must render: exactly one <c>h1</c> with
    /// the family name, the live demo root (<c>data-slot</c> of the family root), at least one code
    /// block and at least one API table.
    /// </summary>
    /// <param name="page">The open browser page.</param>
    /// <param name="familyName">The expected page heading text.</param>
    /// <param name="rootSlot">The family root's <c>data-slot</c> value.</param>
    public static async Task AssertComponentPageAsync(BrowserPage page, string familyName, string rootSlot)
    {
        var headings = page.Page.Locator("h1");
        Assert.Equal(1, await headings.CountAsync());
        Assert.Equal(familyName, (await headings.First.TextContentAsync())?.Trim());

        var roots = page.Page.Locator("[data-slot=" + rootSlot + "]");
        Assert.True(
            await roots.CountAsync() > 0,
            "Expected the " + familyName + " demo root (data-slot=\"" + rootSlot + "\").");
        Assert.True(
            await page.Page.Locator("pre").CountAsync() > 0,
            "Expected at least one code block on the " + familyName + " page.");
        Assert.True(
            await page.Page.Locator("table").CountAsync() > 0,
            "Expected at least one API table on the " + familyName + " page.");
    }

    /// <summary>Asserts a locator's trimmed text equals <paramref name="expected"/>, polling briefly for reactive updates.</summary>
    /// <param name="target">The target locator.</param>
    /// <param name="expected">The expected trimmed text.</param>
    /// <param name="description">Optional description used in failure messages.</param>
    public static async Task ExpectTextAsync(ILocator target, string expected, string? description = null)
    {
        var label = description ?? "element";
        var deadline = DateTime.UtcNow.AddSeconds(5);
        string? actual = null;
        while (DateTime.UtcNow < deadline)
        {
            actual = (await target.TextContentAsync())?.Trim();
            if (string.Equals(actual, expected, StringComparison.Ordinal))
            {
                return;
            }

            await Task.Delay(25);
        }

        throw new XunitException(
            "Expected text of '" + label + "' to be '" + expected + "', but it was '" +
            (actual ?? "(null)") + "'.");
    }

    /// <summary>Asserts a locator's trimmed text contains <paramref name="expected"/>, polling briefly for reactive updates.</summary>
    /// <param name="target">The target locator.</param>
    /// <param name="expected">The expected substring.</param>
    /// <param name="description">Optional description used in failure messages.</param>
    public static async Task ExpectTextContainsAsync(ILocator target, string expected, string? description = null)
    {
        var label = description ?? "element";
        var deadline = DateTime.UtcNow.AddSeconds(5);
        string? actual = null;
        while (DateTime.UtcNow < deadline)
        {
            actual = (await target.TextContentAsync())?.Trim();
            if (actual is not null && actual.IndexOf(expected, StringComparison.Ordinal) >= 0)
            {
                return;
            }

            await Task.Delay(25);
        }

        throw new XunitException(
            "Expected text of '" + label + "' to contain '" + expected + "', but it was '" +
            (actual ?? "(null)") + "'.");
    }

    /// <summary>Asserts a checkbox or radio input's DOM <c>checked</c> property equals <paramref name="expected"/>, polling briefly for reactive updates.</summary>
    /// <param name="target">The input locator.</param>
    /// <param name="expected">The expected checked property.</param>
    /// <param name="description">Optional description used in failure messages.</param>
    public static async Task ExpectCheckedAsync(ILocator target, bool expected, string? description = null)
    {
        var label = description ?? "input";
        var deadline = DateTime.UtcNow.AddSeconds(5);
        bool? actual = null;
        while (DateTime.UtcNow < deadline)
        {
            actual = await target.IsCheckedAsync();
            if (actual == expected)
            {
                return;
            }

            await Task.Delay(25);
        }

        throw new XunitException(
            "Expected checked of '" + label + "' to be " + (expected ? "true" : "false") +
            ", but it was " + (actual.HasValue ? (actual.Value ? "true" : "false") : "(null)") + ".");
    }

    /// <summary>Asserts an input or textarea's current value equals <paramref name="expected"/>, polling briefly for reactive updates.</summary>
    /// <param name="target">The input or textarea locator.</param>
    /// <param name="expected">The expected value.</param>
    /// <param name="description">Optional description used in failure messages.</param>
    public static async Task ExpectInputValueAsync(ILocator target, string expected, string? description = null)
    {
        var label = description ?? "input";
        var deadline = DateTime.UtcNow.AddSeconds(5);
        string? actual = null;
        while (DateTime.UtcNow < deadline)
        {
            actual = await target.InputValueAsync();
            if (string.Equals(actual, expected, StringComparison.Ordinal))
            {
                return;
            }

            await Task.Delay(25);
        }

        throw new XunitException(
            "Expected value of '" + label + "' to be '" + expected + "', but it was '" +
            (actual ?? "(null)") + "'.");
    }

    /// <summary>Asserts a locator's element has keyboard focus, polling briefly for synchronous updates.</summary>
    /// <param name="page">The open browser page.</param>
    /// <param name="target">The element locator that must be focused.</param>
    /// <param name="description">Optional description used in failure messages.</param>
    public static async Task ExpectFocusedAsync(BrowserPage page, ILocator target, string? description = null)
    {
        var label = description ?? "element";
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (DateTime.UtcNow < deadline)
        {
            if (await target.EvaluateAsync<bool>("el => document.activeElement === el"))
            {
                return;
            }

            await Task.Delay(25);
        }

        var active = await page.Page.EvaluateAsync<string>(
            "() => { const a = document.activeElement; if (!a) return '(none)'; return a.tagName.toLowerCase() + (a.id ? '#' + a.id : '') + (a.getAttribute('data-slot') ? ' [' + a.getAttribute('data-slot') + ']' : ''); }");
        throw new XunitException("Expected focus on '" + label + "', but the active element is " + active + ".");
    }

    /// <summary>Clicks a link that navigates to another route and waits for the new route's heading.</summary>
    /// <param name="page">The browser page.</param>
    /// <param name="link">The link locator to click.</param>
    /// <param name="expectedPath">The expected <c>location.pathname</c> after navigation.</param>
    /// <param name="expectedHeading">The expected <c>h1</c> text on the destination page.</param>
    public static async Task NavigateViaLinkAsync(BrowserPage page, ILocator link, string expectedPath, string expectedHeading)
    {
        await link.ClickAsync();
        await page.Page.WaitForURLAsync("**" + expectedPath, new PageWaitForURLOptions { Timeout = 30_000 });
        await page.Page.WaitForFunctionAsync(
            "(heading) => (document.querySelector('h1')?.textContent ?? '').trim() === heading",
            expectedHeading,
            new PageWaitForFunctionOptions { Timeout = 30_000 });
        await page.WaitForFramesAsync(1);
    }
}
