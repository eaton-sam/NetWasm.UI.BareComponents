using System.Globalization;
using Microsoft.Playwright;
using Xunit;
using Xunit.Sdk;

namespace NetWasm.UI.BareComponents.BrowserTests;

/// <summary>
/// Shared helpers for the pointer, date and color browser tests: reading numeric attributes
/// and CSS custom properties, replacing a field's text through the keyboard, clicking a point
/// directly (for disabled controls), and scrolling an element into view before measuring it.
/// </summary>
internal static class InteractionBrowserHelpers
{
    /// <summary>Reads a numeric attribute from a locator's element.</summary>
    /// <param name="target">The element locator.</param>
    /// <param name="name">The attribute name.</param>
    public static async Task<double> ReadNumberAsync(ILocator target, string name)
    {
        var raw = await target.GetAttributeAsync(name);
        if (raw is null)
        {
            throw new XunitException("Expected attribute '" + name + "' to be present.");
        }

        return ParseNumber(raw, name);
    }

    /// <summary>Waits until a numeric attribute is within <paramref name="tolerance"/> of <paramref name="expected"/> and returns the value read.</summary>
    /// <param name="target">The element locator.</param>
    /// <param name="name">The attribute name.</param>
    /// <param name="expected">The expected value.</param>
    /// <param name="tolerance">The allowed absolute difference.</param>
    /// <param name="description">Optional description used in failure messages.</param>
    public static async Task<double> ExpectNumberNearAsync(ILocator target, string name, double expected, double tolerance, string? description = null)
    {
        var label = description ?? name;
        var deadline = DateTime.UtcNow.AddSeconds(5);
        string? raw = null;
        double actual = double.NaN;
        while (DateTime.UtcNow < deadline)
        {
            raw = await target.GetAttributeAsync(name);
            if (raw is not null && double.TryParse(TrimUnits(raw), NumberStyles.Float, CultureInfo.InvariantCulture, out actual))
            {
                if (Math.Abs(actual - expected) <= tolerance)
                {
                    return actual;
                }
            }

            await Task.Delay(25);
        }

        throw new XunitException(
            "Expected " + label + " to be near " + expected.ToString(CultureInfo.InvariantCulture) +
            " (+/-" + tolerance.ToString(CultureInfo.InvariantCulture) + "), but it was '" + (raw ?? "(absent)") + "'.");
    }

    /// <summary>Reads a CSS custom property from an element's inline style as a number (stripping a trailing %, deg or px).</summary>
    /// <param name="target">The element locator.</param>
    /// <param name="name">The custom property name, for example <c>--nwui-slider-thumb-position</c>.</param>
    public static async Task<double> ReadStyleVarAsync(ILocator target, string name)
    {
        var raw = await target.EvaluateAsync<string>("el => el.style.getPropertyValue('" + name + "')");
        return ParseNumber(raw, name);
    }

    /// <summary>Waits until a CSS custom property is within <paramref name="tolerance"/> of <paramref name="expected"/>.</summary>
    /// <param name="target">The element locator.</param>
    /// <param name="name">The custom property name.</param>
    /// <param name="expected">The expected value.</param>
    /// <param name="tolerance">The allowed absolute difference.</param>
    /// <param name="description">Optional description used in failure messages.</param>
    public static async Task ExpectStyleVarNearAsync(ILocator target, string name, double expected, double tolerance, string? description = null)
    {
        var label = description ?? name;
        var deadline = DateTime.UtcNow.AddSeconds(5);
        string? raw = null;
        double actual = double.NaN;
        while (DateTime.UtcNow < deadline)
        {
            raw = await target.EvaluateAsync<string>("el => el.style.getPropertyValue('" + name + "')");
            if (!string.IsNullOrEmpty(raw) && double.TryParse(TrimUnits(raw), NumberStyles.Float, CultureInfo.InvariantCulture, out actual))
            {
                if (Math.Abs(actual - expected) <= tolerance)
                {
                    return;
                }
            }

            await Task.Delay(25);
        }

        throw new XunitException(
            "Expected " + label + " to be near " + expected.ToString(CultureInfo.InvariantCulture) +
            " (+/-" + tolerance.ToString(CultureInfo.InvariantCulture) + "), but it was '" + (raw ?? "(absent)") + "'.");
    }

    /// <summary>Reads an attribute from the currently focused element.</summary>
    /// <param name="page">The open browser page.</param>
    /// <param name="name">The attribute name.</param>
    public static Task<string?> ActiveAttributeAsync(BrowserPage page, string name) =>
        page.Page.EvaluateAsync<string?>("() => document.activeElement ? document.activeElement.getAttribute('" + name + "') : null");

    /// <summary>Waits until the focused element has the expected attribute value.</summary>
    /// <param name="page">The open browser page.</param>
    /// <param name="name">The attribute name.</param>
    /// <param name="expected">The expected value, or null when the attribute must be absent.</param>
    public static async Task ExpectActiveAttributeAsync(BrowserPage page, string name, string? expected)
    {
        var deadline = DateTime.UtcNow.AddSeconds(5);
        string? actual = null;
        while (DateTime.UtcNow < deadline)
        {
            actual = await ActiveAttributeAsync(page, name);
            if (actual == expected)
            {
                return;
            }

            await Task.Delay(25);
        }

        throw new XunitException(
            "Expected the focused element's '" + name + "' attribute to be " +
            (expected is null ? "absent" : "'" + expected + "'") + ", but it was " +
            (actual is null ? "absent" : "'" + actual + "'") + ".");
    }

    /// <summary>Focuses an input, selects its current text with Ctrl+A and types <paramref name="text"/> over it.</summary>
    /// <param name="page">The open browser page.</param>
    /// <param name="target">The input locator.</param>
    /// <param name="text">The replacement text.</param>
    public static async Task ReplaceTextAsync(BrowserPage page, ILocator target, string text)
    {
        await target.ClickAsync();
        await page.Page.Keyboard.PressAsync("Control+A");
        await page.Page.Keyboard.TypeAsync(text);
        await page.WaitForFramesAsync(1);
    }

    /// <summary>Clicks a viewport point directly (for controls that Playwright's actionability checks refuse, such as disabled buttons).</summary>
    /// <param name="page">The open browser page.</param>
    /// <param name="x">The viewport x.</param>
    /// <param name="y">The viewport y.</param>
    public static async Task ClickPointAsync(BrowserPage page, double x, double y)
    {
        await page.Page.Mouse.ClickAsync((float)x, (float)y);
        await page.WaitForFramesAsync(1);
    }

    /// <summary>
    /// Waits until the window's scroll position has stopped changing for three animation frames.
    /// Keyboard arrow presses can start a page scroll that is still settling (NwUi 0.21 has no
    /// per-key preventDefault, issue #78); measuring rects before it settles reads stale geometry.
    /// </summary>
    /// <param name="page">The open browser page.</param>
    public static async Task WaitForScrollSettledAsync(BrowserPage page)
    {
        await page.Page.EvaluateAsync(
            "() => new Promise(resolve => { let lx = window.scrollX; let ly = window.scrollY; let stable = 0; const step = () => { if (window.scrollX === lx && window.scrollY === ly) { if (++stable >= 3) { resolve(true); return; } } else { lx = window.scrollX; ly = window.scrollY; stable = 0; } requestAnimationFrame(step); }; requestAnimationFrame(step); })");
    }

    /// <summary>Centers an element in the viewport, waits a frame for the scroll to apply and lets any keyboard scroll settle.</summary>
    /// <param name="page">The open browser page.</param>
    /// <param name="target">The element locator.</param>
    public static async Task CenterInViewportAsync(BrowserPage page, ILocator target)
    {
        await WaitForScrollSettledAsync(page);
        await target.EvaluateAsync("el => el.scrollIntoView({ block: 'center', inline: 'center' })");
        await page.WaitForFramesAsync(1);
        await WaitForScrollSettledAsync(page);
    }

    /// <summary>Scrolls an element into view, waits a frame and then reads its bounding rectangle.</summary>
    /// <param name="page">The open browser page.</param>
    /// <param name="target">The element locator.</param>
    public static async Task<ElementRect> ScrollAndRectAsync(BrowserPage page, ILocator target)
    {
        await WaitForScrollSettledAsync(page);
        await target.ScrollIntoViewIfNeededAsync();
        await page.WaitForFramesAsync(1);
        await WaitForScrollSettledAsync(page);
        return await page.RectAsync(target);
    }

    private static double ParseNumber(string? raw, string name)
    {
        if (raw is not null && double.TryParse(TrimUnits(raw), NumberStyles.Float, CultureInfo.InvariantCulture, out var value))
        {
            return value;
        }

        throw new XunitException("Expected '" + name + "' to be numeric, but it was '" + (raw ?? "(null)") + "'.");
    }

    private static string TrimUnits(string text)
    {
        var trimmed = text.Trim();
        if (trimmed.EndsWith("deg", StringComparison.Ordinal))
        {
            return trimmed.Substring(0, trimmed.Length - 3).Trim();
        }

        if (trimmed.EndsWith("px", StringComparison.Ordinal))
        {
            return trimmed.Substring(0, trimmed.Length - 2).Trim();
        }

        if (trimmed.EndsWith("%", StringComparison.Ordinal))
        {
            return trimmed.Substring(0, trimmed.Length - 1).Trim();
        }

        return trimmed;
    }
}
