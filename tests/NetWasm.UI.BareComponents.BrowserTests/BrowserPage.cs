using System.Globalization;
using System.Text;
using Microsoft.Playwright;
using Xunit;
using Xunit.Sdk;

namespace NetWasm.UI.BareComponents.BrowserTests;

/// <summary>A bounding rectangle from <c>getBoundingClientRect()</c>.</summary>
public sealed class ElementRect
{
    /// <summary>The left edge in viewport pixels.</summary>
    public double X { get; set; }

    /// <summary>The top edge in viewport pixels.</summary>
    public double Y { get; set; }

    /// <summary>The width in pixels.</summary>
    public double Width { get; set; }

    /// <summary>The height in pixels.</summary>
    public double Height { get; set; }

    /// <summary>The left edge in viewport pixels.</summary>
    public double Left { get; set; }

    /// <summary>The top edge in viewport pixels.</summary>
    public double Top { get; set; }

    /// <summary>The right edge in viewport pixels.</summary>
    public double Right { get; set; }

    /// <summary>The bottom edge in viewport pixels.</summary>
    public double Bottom { get; set; }

    /// <summary>The center x in viewport pixels.</summary>
    public double CenterX => (Left + Right) / 2;

    /// <summary>The center y in viewport pixels.</summary>
    public double CenterY => (Top + Bottom) / 2;
}

/// <summary>
/// One browser context/page for a single test. Tracks console errors, uncaught page errors and
/// failed requests (HTTP status 400 or above, including 404s) so every test can assert a clean
/// page with <see cref="AssertNoErrors"/>. Also provides the shared interaction and assertion
/// helpers the browser test plan names (<see cref="ClickAsync"/>, <see cref="HoverAsync"/>,
/// <see cref="PressAsync"/>, <see cref="TypeAsync"/>, <see cref="DragAsync"/>,
/// <see cref="OpenOverlayAsync"/>, <see cref="ExpectFocusedAsync"/>,
/// <see cref="ExpectAttributeAsync"/>, <see cref="RectAsync"/>).
/// </summary>
public sealed class BrowserPage : IAsyncDisposable
{
    private readonly List<string> errors = new();
    private readonly object errorsGate = new();
    private bool closing;

    internal BrowserPage(SiteFixture fixture, IBrowserContext context, IPage page)
    {
        Fixture = fixture;
        Context = context;
        Page = page;

        Page.Console += (_, message) =>
        {
            if (message.Type == "error")
            {
                Record("console error: " + message.Text);
            }
        };
        Page.PageError += (_, error) => Record("page error: " + error);
        Page.RequestFailed += (_, request) =>
            Record("request failed: " + request.Method + " " + request.Url + " (" + (request.Failure ?? "unknown") + ")");
        Page.Response += (_, response) =>
        {
            if (response.Status >= 400)
            {
                Record("HTTP " + response.Status.ToString(CultureInfo.InvariantCulture) + ": " + response.Url);
            }
        };
    }

    /// <summary>The Playwright page.</summary>
    public IPage Page { get; }

    /// <summary>The browser context owned by this page.</summary>
    public IBrowserContext Context { get; }

    /// <summary>The shared fixture.</summary>
    public SiteFixture Fixture { get; }

    /// <summary>Every recorded error so far, in arrival order.</summary>
    public IReadOnlyList<string> Errors
    {
        get
        {
            lock (errorsGate)
            {
                return errors.ToArray();
            }
        }
    }

    /// <summary>Navigates to a route and waits for the WebAssembly app to render an <c>h1</c> or a <c>data-slot</c> part.</summary>
    /// <param name="path">The route path, for example <c>/components/button</c>.</param>
    public async Task OpenAsync(string path)
    {
        var url = path.StartsWith("http://", StringComparison.Ordinal) || path.StartsWith("https://", StringComparison.Ordinal)
            ? path
            : Fixture.BaseUrl + path;
        await Page.GotoAsync(url, new PageGotoOptions { WaitUntil = WaitUntilState.DOMContentLoaded });
        try
        {
            await Page.WaitForFunctionAsync(
                "() => { const app = document.querySelector('#app'); return !!app && !!app.querySelector('h1, [data-slot]'); }",
                null,
                new PageWaitForFunctionOptions { Timeout = 30_000 });
        }
        catch (TimeoutException)
        {
            var errors = Errors;
            var html = "";
            try
            {
                html = (await Page.ContentAsync()).Length > 500 ? (await Page.ContentAsync()).Substring(0, 500) : await Page.ContentAsync();
            }
            catch
            {
                // The page may be closed.
            }

            throw new XunitException(
                "The app did not render at " + url + ". Errors: " +
                (errors.Count == 0 ? "(none)" : string.Join(" | ", errors)) + " HTML: " + html);
        }

        await WaitForFramesAsync(2);
    }

    /// <summary>Waits for the given number of animation frames.</summary>
    /// <param name="count">The frame count.</param>
    public async Task WaitForFramesAsync(int count = 1)
    {
        await Page.EvaluateAsync(
            "count => new Promise(resolve => { const step = () => { if (--count <= 0) resolve(); else requestAnimationFrame(step); }; requestAnimationFrame(step); })",
            count);
    }

    /// <summary>Asserts the page produced no console errors, uncaught page errors or failed/4xx/5xx requests.</summary>
    public void AssertNoErrors()
    {
        var list = Errors;
        if (list.Count > 0)
        {
            throw new XunitException("The page reported errors:\n - " + string.Join("\n - ", list));
        }
    }

    /// <summary>Clicks a locator.</summary>
    /// <param name="target">The element to click.</param>
    /// <param name="options">Optional Playwright click options (button, modifiers, position).</param>
    public async Task ClickAsync(ILocator target, LocatorClickOptions? options = null)
    {
        await target.ClickAsync(options);
        await WaitForFramesAsync(1);
    }

    /// <summary>Clicks the first element matching a selector.</summary>
    /// <param name="selector">The CSS selector.</param>
    /// <param name="options">Optional Playwright click options.</param>
    public Task ClickAsync(string selector, LocatorClickOptions? options = null) =>
        ClickAsync(Page.Locator(selector).First, options);

    /// <summary>Hovers a locator.</summary>
    /// <param name="target">The element to hover.</param>
    public async Task HoverAsync(ILocator target)
    {
        await target.HoverAsync();
        await WaitForFramesAsync(1);
    }

    /// <summary>Hovers the first element matching a selector.</summary>
    /// <param name="selector">The CSS selector.</param>
    public Task HoverAsync(string selector) => HoverAsync(Page.Locator(selector).First);

    /// <summary>Presses a key, optionally with a selector that should be focused first.</summary>
    /// <param name="key">A Playwright key name such as <c>Enter</c>, <c>Shift+F10</c> or <c>Escape</c>.</param>
    /// <param name="selector">A CSS selector to focus first; null presses the key on the current focus.</param>
    public async Task PressAsync(string key, string? selector = null)
    {
        if (selector is not null)
        {
            await Page.Locator(selector).First.FocusAsync();
        }

        await Page.Keyboard.PressAsync(key);
        await WaitForFramesAsync(1);
    }

    /// <summary>Types text into a selector's field (focusing it first, then typing with the keyboard).</summary>
    /// <param name="selector">The field selector.</param>
    /// <param name="text">The text to type.</param>
    public async Task TypeAsync(string selector, string text)
    {
        var target = Page.Locator(selector).First;
        await target.FocusAsync();
        await Page.Keyboard.TypeAsync(text);
        await WaitForFramesAsync(1);
    }

    /// <summary>Drags the mouse from one viewport point to another in steps, with an optional per-step callback.</summary>
    /// <param name="fromX">The start x in viewport pixels.</param>
    /// <param name="fromY">The start y in viewport pixels.</param>
    /// <param name="toX">The end x in viewport pixels.</param>
    /// <param name="toY">The end y in viewport pixels.</param>
    /// <param name="steps">The number of intermediate moves.</param>
    /// <param name="onStep">Runs after each move while the button is still held; null for none.</param>
    public async Task DragAsync(double fromX, double fromY, double toX, double toY, int steps = 10, Func<Task>? onStep = null)
    {
        if (steps < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(steps));
        }

        await Page.Mouse.MoveAsync((float)fromX, (float)fromY);
        await Page.Mouse.DownAsync();
        for (var i = 1; i <= steps; i++)
        {
            var t = i / (double)steps;
            await Page.Mouse.MoveAsync(
                (float)(fromX + ((toX - fromX) * t)),
                (float)(fromY + ((toY - fromY) * t)));
            if (onStep is not null)
            {
                await onStep();
            }
        }

        await Page.Mouse.UpAsync();
        await WaitForFramesAsync(1);
    }

    /// <summary>Clicks a trigger and waits for the overlay to settle (two animation frames).</summary>
    /// <param name="triggerSelector">The trigger selector.</param>
    public async Task OpenOverlayAsync(string triggerSelector)
    {
        await ClickAsync(triggerSelector);
        await WaitForFramesAsync(2);
    }

    /// <summary>Asserts that the element matching <paramref name="selector"/> has keyboard focus.</summary>
    /// <param name="selector">The CSS selector of the element that should be focused.</param>
    public async Task ExpectFocusedAsync(string selector)
    {
        try
        {
            await Page.WaitForFunctionAsync(
                "(sel) => { const el = document.querySelector(sel); return !!el && document.activeElement === el; }",
                selector,
                new PageWaitForFunctionOptions { Timeout = 3000 });
        }
        catch (TimeoutException)
        {
            var active = await Page.EvaluateAsync<string>(
                "() => { const a = document.activeElement; if (!a) return '(none)'; const id = a.id ? '#' + a.id : ''; const cls = typeof a.className === 'string' && a.className ? '.' + a.className.trim().split(/\\s+/).join('.') : ''; return a.tagName.toLowerCase() + id + cls; }");
            throw new XunitException("Expected focus on '" + selector + "', but the active element is " + active + ".");
        }
    }

    /// <summary>Asserts an element's attribute equals <paramref name="value"/> (or is absent when null), waiting briefly for reactive updates.</summary>
    /// <param name="selector">The CSS selector.</param>
    /// <param name="name">The attribute name.</param>
    /// <param name="value">The expected value, or null when the attribute must be absent.</param>
    public Task ExpectAttributeAsync(string selector, string name, string? value) =>
        WaitForAttributeAsync(Page.Locator(selector).First, selector, name, value);

    /// <summary>Asserts a locator's element attribute equals <paramref name="value"/> (or is absent when null), waiting briefly for reactive updates.</summary>
    /// <param name="target">The element locator.</param>
    /// <param name="name">The attribute name.</param>
    /// <param name="value">The expected value, or null when the attribute must be absent.</param>
    /// <param name="description">Optional description used in failure messages.</param>
    public Task ExpectAttributeAsync(ILocator target, string name, string? value, string? description = null) =>
        WaitForAttributeAsync(target, description ?? name, name, value);

    private async Task WaitForAttributeAsync(ILocator target, string label, string name, string? value)
    {
        var deadline = DateTime.UtcNow.AddSeconds(5);
        string? actual = null;
        while (DateTime.UtcNow < deadline)
        {
            actual = await target.GetAttributeAsync(name);
            if (actual == value)
            {
                await WaitForFramesAsync(1);
                return;
            }

            await Task.Delay(25);
        }

        throw new XunitException(
            "Expected attribute '" + name + "' of '" + label + "' to be " +
            (value is null ? "absent" : "'" + value + "'") + ", but it was " +
            (actual is null ? "absent" : "'" + actual + "'") + ".");
    }

    /// <summary>Reads the bounding rectangle of the first element matching a selector.</summary>
    /// <param name="selector">The CSS selector.</param>
    public Task<ElementRect> RectAsync(string selector) => RectAsync(Page.Locator(selector).First);

    /// <summary>Reads the bounding rectangle of a locator's element.</summary>
    /// <param name="target">The element locator.</param>
    public Task<ElementRect> RectAsync(ILocator target) =>
        target.EvaluateAsync<ElementRect>(
            "el => { const r = el.getBoundingClientRect(); return { x: r.x, y: r.y, width: r.width, height: r.height, left: r.left, top: r.top, right: r.right, bottom: r.bottom }; }");

    /// <summary>Disposes the context after detaching error tracking, so cleanup does not count as a failure.</summary>
    public async ValueTask DisposeAsync()
    {
        closing = true;
        await Context.CloseAsync();
        await Context.DisposeAsync();
    }

    private void Record(string message)
    {
        if (closing)
        {
            return;
        }

        lock (errorsGate)
        {
            errors.Add(message);
        }
    }
}
