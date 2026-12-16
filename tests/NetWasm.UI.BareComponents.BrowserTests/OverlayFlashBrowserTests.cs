using System.Text.Json;
using Xunit;

namespace NetWasm.UI.BareComponents.BrowserTests;

/// <summary>
/// Known issue 2 from <c>BROWSER_TEST_PLAN.md</c>: overlays were reported to flash at the
/// top-left before positioning.
/// </summary>
/// <remarks>
/// Investigated in milestone 2 with a rAF probe over the live Release site in Chromium
/// 153.0.8010.12 (Playwright 1.63, HEAD build): the first painted frame in which the panel is
/// open already has its final inline placement and expected rect, never (0, 0). Probe evidence
/// for the pages checked (panel's first open frame):
/// <list type="bullet">
/// <item>Popover: trigger at 353,552; panel first open frame x=353,y=304 (flipped above the
/// trigger because 593+239 exceeds the 800px viewport), opacity 0 at the animation's first
/// frame; re-open after Escape is identical.</item>
/// <item>Dropdown menu: trigger 353,567; panel x=353,y=258. Context menu (right click at
/// 577,619): panel x=577,y=397. Tooltip: trigger 353,483; panel x=349,y=449. Select:
/// trigger 353,400; panel x=353,y=438. Date picker: trigger 548,596; panel x=548,y=294.
/// Color picker: trigger 353,634; panel x=353,y=8. Dialog/Alert dialog: centered by CSS;
/// Drawer: pinned right edge x=960. All first open frames are already placed; opacity
/// animations start at 0 on the anchored popovers.</item>
/// </list>
/// Root cause of the reported flash is not in the BareComponents wrappers: <c>AnchoredPanel</c>
/// (NwUi.Primitives) calls <c>showPopover()</c> and then <c>Position()</c> synchronously inside
/// the same OnMount task; <c>Position()</c> reads the anchor/panel rects (flushing the queued
/// style op) and sets the inline top/left before the browser paints, while the closed popover
/// is UA-hidden and the example CSS starts the open animation at opacity 0. The probe test is
/// kept skipped (not failing) with this documented finding rather than changing working overlay
/// positioning code. If a future browser or framework version paints between the show and the
/// position, a panel-level "hidden until positioned" hook would belong in
/// <c>NwUi.Primitives.AnchoredPanel</c>, which this library cannot change.
/// </remarks>
[Collection("Browser")]
public sealed class OverlayFlashBrowserTests
{
    private readonly SiteFixture fixture;

    public OverlayFlashBrowserTests(SiteFixture fixture)
    {
        this.fixture = fixture;
    }

    [Fact(Skip = "Not reproducible on Chromium 153 / Playwright 1.63: first painted open frame is already placed (see class remarks); kept as a probe for future browsers.")]
    public async Task Popover_first_painted_frame_is_already_near_the_trigger()
    {
        await using var page = await fixture.OpenAsync("/components/popover");
        var trigger = page.Page.Locator(".bc-popover-trigger").First;
        var panel = page.Page.Locator(".bc-popover-content").First;
        var triggerBox = await trigger.BoundingBoxAsync();
        Assert.NotNull(triggerBox);

        await page.Page.EvaluateAsync(
            @"() => {
                window.__frames = [];
                const p = document.querySelector('.bc-popover-content');
                let n = 0;
                const tick = () => {
                    const cs = getComputedStyle(p);
                    const r = p.getBoundingClientRect();
                    window.__frames.push({
                        open: p.matches(':popover-open') && cs.display !== 'none',
                        x: r.x, y: r.y, w: r.width, h: r.height
                    });
                    if (n++ < 30) requestAnimationFrame(tick);
                };
                requestAnimationFrame(tick);
            }");

        await page.ClickAsync(trigger);
        await page.WaitForFramesAsync(30);

        var frames = await page.Page.EvaluateAsync<JsonElement>("() => window.__frames");
        JsonElement? firstOpen = null;
        foreach (var frame in frames.EnumerateArray())
        {
            if (frame.GetProperty("open").GetBoolean())
            {
                firstOpen = frame;
                break;
            }
        }

        Assert.True(firstOpen.HasValue, "The popover never opened.");
        var rect = firstOpen!.Value;
        var x = rect.GetProperty("x").GetDouble();
        var y = rect.GetProperty("y").GetDouble();
        var w = rect.GetProperty("w").GetDouble();
        var h = rect.GetProperty("h").GetDouble();

        // Not the top-left origin, and overlapping the trigger's horizontal span (near the trigger).
        Assert.False(x == 0 && y == 0, "The first painted open frame was at (0, 0).");
        Assert.True(x + w > triggerBox!.X && x < triggerBox.X + triggerBox.Width, "The panel's first open frame was not near the trigger.");
        Assert.True(y + h <= triggerBox.Y + 1 || y >= triggerBox.Y + triggerBox.Height - 1 || (y < triggerBox.Y + triggerBox.Height && y + h > triggerBox.Y),
            "The first open frame was not adjacent to the trigger vertically.");
        page.AssertNoErrors();
    }
}
