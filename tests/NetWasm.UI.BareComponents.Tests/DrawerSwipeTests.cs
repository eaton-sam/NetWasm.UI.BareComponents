using System;
using System.Collections.Generic;
using NetWasm.UI;
using NetWasm.UI.Dom;
using NetWasm.UI.Reactive;
using NetWasm.UI.Testing;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents.Tests;

/// <summary>
/// Covers the drawer's swipe-to-dismiss and snap points (ported from Kobalte's drawer machine,
/// minus velocity/breakpoints/damping): the offset CSS variables and <c>data-swipe</c>/
/// <c>data-swiping</c> during a drag, threshold dismiss and short-release reset, per-placement
/// direction clamping, the interactive-element/backdrop/non-primary guards,
/// <c>Dismissible=false</c>, snap settling (nearest on release, dismiss below the first point —
/// with or without an explicit closed point), pixel snap points, controlled active snap points,
/// the open reset, <c>pointercancel</c>, and caller attributes alongside the swipe variables.
/// Rects are given with <see cref="TestRenderer.SetRect"/> (the fake host's layout), which also
/// fires the content's resize observation.
/// </summary>
public class DrawerSwipeTests
{
    private static Drawer MakeDrawer(
        List<bool> openChanges,
        List<DrawerSnapPoint> snapChanges,
        Signal<bool>? open = null,
        string placement = "right",
        bool dismissible = true,
        IReadOnlyList<DrawerSnapPoint>? snapPoints = null,
        Signal<DrawerSnapPoint>? activeSnapPoint = null,
        DrawerSnapPoint? defaultActiveSnapPoint = null,
        Content[]? contentAttributes = null) => new()
    {
        Open = open,
        Dismissible = dismissible,
        Placement = placement,
        SnapPoints = snapPoints,
        ActiveSnapPoint = activeSnapPoint,
        DefaultActiveSnapPoint = defaultActiveSnapPoint,
        OnOpenChange = openChanges.Add,
        OnActiveSnapPointChange = snapChanges.Add,
        ChildContent = new Slot(() => new Content[]
        {
            new DrawerTrigger { ChildContent = new Slot(() => Text("Open")) },
            new DrawerContent
            {
                Attributes = contentAttributes ?? Array.Empty<Content>(),
                ChildContent = new Slot(() => new Content[]
                {
                    new DrawerTitle { ChildContent = new Slot(() => Text("Settings")) },
                    new DrawerDescription { ChildContent = new Slot(() => Text("Adjust the drawer.")) },
                    new DrawerClose { Attributes = [Class("close")], ChildContent = new Slot(() => Text("Close")) },
                }),
            },
        }),
    };

    private static DrawerSnapPoint[] ThreeSnaps() =>
        [DrawerSnapPoint.Fraction(0), DrawerSnapPoint.Fraction(0.5), DrawerSnapPoint.Fraction(1)];

    [Fact]
    public void Swiping_right_publishes_the_offset_state_and_variables_and_dismisses_past_the_midpoint()
    {
        var openChanges = new List<bool>();
        var snapChanges = new List<DrawerSnapPoint>();
        var open = new Signal<bool>(true);
        using var r = TestRenderer.Render(MakeDrawer(openChanges, snapChanges, open));
        var content = r.Find("dialog[data-slot=drawer-content]");
        r.SetRect(content, new Rect(400, 0, 400, 600));

        Assert.Equal("true", content.GetAttribute("data-dismissible"));
        Assert.Equal("1", content.GetAttribute("data-snap-point"));
        Assert.Null(content.GetAttribute("data-swipe"));
        Assert.Null(content.GetAttribute("data-swiping"));
        Assert.Contains("--nwui-drawer-swipe:0px", content.GetAttribute("style"));
        Assert.Contains("--nwui-drawer-snap-offset:0px", content.GetAttribute("style"));
        Assert.Contains("--nwui-drawer-snap-size:400px", content.GetAttribute("style"));

        TestKit.PointerDownAt(r, content, 500, 100);
        TestKit.PointerMove(r, content, 580, 100);
        Assert.Equal("start", content.GetAttribute("data-swipe"));
        Assert.Equal("", content.GetAttribute("data-swiping"));
        Assert.Contains("--nwui-drawer-swipe:80px", content.GetAttribute("style"));

        TestKit.PointerMove(r, content, 760, 100);
        Assert.Equal("move", content.GetAttribute("data-swipe"));
        Assert.Contains("--nwui-drawer-swipe:260px", content.GetAttribute("style"));

        TestKit.PointerUp(r, content, 760, 100);
        Assert.False(open.Value);
        Assert.Equal([false], openChanges);
        Assert.Equal([DrawerSnapPoint.Fraction(0)], snapChanges);
        Assert.Equal("end", content.GetAttribute("data-swipe"));
        Assert.Null(content.GetAttribute("data-swiping"));
        Assert.Equal("closed", content.GetAttribute("data-state"));
        Assert.Null(content.GetAttribute("data-snap-point"));
    }

    [Fact]
    public void Releasing_short_of_the_midpoint_settles_back_open()
    {
        var openChanges = new List<bool>();
        var snapChanges = new List<DrawerSnapPoint>();
        var open = new Signal<bool>(true);
        using var r = TestRenderer.Render(MakeDrawer(openChanges, snapChanges, open));
        var content = r.Find("dialog");
        r.SetRect(content, new Rect(400, 0, 400, 600));

        TestKit.PointerDownAt(r, content, 500, 100);
        TestKit.PointerMove(r, content, 580, 100);
        TestKit.PointerUp(r, content, 580, 100);

        Assert.True(open.Value);
        Assert.Empty(openChanges);
        Assert.Empty(snapChanges);
        Assert.Equal("cancel", content.GetAttribute("data-swipe"));
        Assert.Null(content.GetAttribute("data-swiping"));
        Assert.Contains("--nwui-drawer-swipe:0px", content.GetAttribute("style"));
    }

    [Fact]
    public void Releasing_exactly_at_the_midpoint_settles_at_the_more_open_snap()
    {
        var openChanges = new List<bool>();
        var snapChanges = new List<DrawerSnapPoint>();
        var open = new Signal<bool>(true);
        using var r = TestRenderer.Render(MakeDrawer(openChanges, snapChanges, open));
        var content = r.Find("dialog");
        r.SetRect(content, new Rect(400, 0, 400, 600));

        // 200px of 400px: equidistant from the closed and open offsets; the tie goes open.
        TestKit.PointerDownAt(r, content, 500, 100);
        TestKit.PointerMove(r, content, 700, 100);
        Assert.Contains("--nwui-drawer-swipe:200px", content.GetAttribute("style"));
        TestKit.PointerUp(r, content, 700, 100);

        Assert.True(open.Value);
        Assert.Equal("cancel", content.GetAttribute("data-swipe"));
        Assert.Empty(snapChanges);
    }

    [Fact]
    public void A_press_without_a_move_ends_silently()
    {
        var openChanges = new List<bool>();
        var snapChanges = new List<DrawerSnapPoint>();
        var open = new Signal<bool>(true);
        using var r = TestRenderer.Render(MakeDrawer(openChanges, snapChanges, open));
        var content = r.Find("dialog");
        r.SetRect(content, new Rect(400, 0, 400, 600));

        TestKit.PointerDownAt(r, content, 500, 100);
        TestKit.PointerUp(r, content, 500, 100);

        Assert.True(open.Value);
        Assert.Null(content.GetAttribute("data-swipe"));
        Assert.Null(content.GetAttribute("data-swiping"));
    }

    [Fact]
    public void Rightward_drags_clamp_at_both_ends()
    {
        var openChanges = new List<bool>();
        var snapChanges = new List<DrawerSnapPoint>();
        var open = new Signal<bool>(true);
        using var r = TestRenderer.Render(MakeDrawer(openChanges, snapChanges, open));
        var content = r.Find("dialog");
        r.SetRect(content, new Rect(400, 0, 400, 600));

        TestKit.PointerDownAt(r, content, 600, 100);
        // Against the dismiss direction: clamped at the open position, never negative.
        TestKit.PointerMove(r, content, 300, 100);
        Assert.Equal("start", content.GetAttribute("data-swipe"));
        Assert.Contains("--nwui-drawer-swipe:0px", content.GetAttribute("style"));

        // Past the closed position: clamped at the drawer size, no overshoot.
        TestKit.PointerMove(r, content, 1400, 100);
        Assert.Contains("--nwui-drawer-swipe:400px", content.GetAttribute("style"));

        TestKit.PointerUp(r, content, 1400, 100);
        Assert.False(open.Value);
        Assert.Equal("end", content.GetAttribute("data-swipe"));
    }

    [Fact]
    public void Leftward_dismissal_drags_left_and_clamps()
    {
        var openChanges = new List<bool>();
        var snapChanges = new List<DrawerSnapPoint>();
        var open = new Signal<bool>(true);
        using var r = TestRenderer.Render(MakeDrawer(openChanges, snapChanges, open, placement: "left"));
        var content = r.Find("dialog");
        r.SetRect(content, new Rect(0, 0, 400, 600));

        TestKit.PointerDownAt(r, content, 200, 100);
        // Dragging right is toward open: clamped at 0.
        TestKit.PointerMove(r, content, 320, 100);
        Assert.Contains("--nwui-drawer-swipe:0px", content.GetAttribute("style"));

        TestKit.PointerMove(r, content, 60, 100);
        Assert.Contains("--nwui-drawer-swipe:140px", content.GetAttribute("style"));

        TestKit.PointerMove(r, content, -500, 100);
        Assert.Contains("--nwui-drawer-swipe:400px", content.GetAttribute("style"));

        TestKit.PointerUp(r, content, -500, 100);
        Assert.False(open.Value);
    }

    [Fact]
    public void Bottomward_dismissal_drags_down_and_clamps()
    {
        var openChanges = new List<bool>();
        var snapChanges = new List<DrawerSnapPoint>();
        var open = new Signal<bool>(true);
        using var r = TestRenderer.Render(MakeDrawer(openChanges, snapChanges, open, placement: "bottom"));
        var content = r.Find("dialog");
        r.SetRect(content, new Rect(0, 400, 800, 400));

        TestKit.PointerDownAt(r, content, 100, 500);
        // Dragging up is toward open: clamped at 0.
        TestKit.PointerMove(r, content, 100, 350);
        Assert.Contains("--nwui-drawer-swipe:0px", content.GetAttribute("style"));

        TestKit.PointerMove(r, content, 100, 650);
        Assert.Contains("--nwui-drawer-swipe:150px", content.GetAttribute("style"));

        TestKit.PointerUp(r, content, 100, 650);
        Assert.True(open.Value);
        Assert.Equal("cancel", content.GetAttribute("data-swipe"));
    }

    [Fact]
    public void Topward_dismissal_drags_up_and_clamps()
    {
        var openChanges = new List<bool>();
        var snapChanges = new List<DrawerSnapPoint>();
        var open = new Signal<bool>(true);
        using var r = TestRenderer.Render(MakeDrawer(openChanges, snapChanges, open, placement: "top"));
        var content = r.Find("dialog");
        r.SetRect(content, new Rect(0, 0, 800, 400));

        TestKit.PointerDownAt(r, content, 100, 200);
        // Dragging down is toward open: clamped at 0.
        TestKit.PointerMove(r, content, 100, 340);
        Assert.Contains("--nwui-drawer-swipe:0px", content.GetAttribute("style"));

        TestKit.PointerMove(r, content, 100, 60);
        Assert.Contains("--nwui-drawer-swipe:140px", content.GetAttribute("style"));

        TestKit.PointerUp(r, content, 100, 60);
        Assert.True(open.Value);
        Assert.Equal("cancel", content.GetAttribute("data-swipe"));
    }

    [Fact]
    public void ADrag_starting_on_the_close_button_never_starts_and_its_click_still_closes()
    {
        var openChanges = new List<bool>();
        var snapChanges = new List<DrawerSnapPoint>();
        var open = new Signal<bool>(true);
        using var r = TestRenderer.Render(MakeDrawer(openChanges, snapChanges, open));
        var content = r.Find("dialog");
        r.SetRect(content, new Rect(400, 0, 400, 600));
        var close = r.Find(".close");

        TestKit.PointerDownAt(r, close, 700, 100);
        TestKit.PointerMove(r, content, 780, 100);
        Assert.Null(content.GetAttribute("data-swipe"));
        Assert.Null(content.GetAttribute("data-swiping"));
        TestKit.PointerUp(r, content, 780, 100);
        Assert.True(open.Value);

        // The click was not eaten by the would-be swipe.
        r.Click(close);
        Assert.False(open.Value);
        Assert.Equal([false], openChanges);
    }

    [Fact]
    public void A_backdrop_press_never_starts_a_swipe()
    {
        var openChanges = new List<bool>();
        var snapChanges = new List<DrawerSnapPoint>();
        var open = new Signal<bool>(true);
        using var r = TestRenderer.Render(MakeDrawer(openChanges, snapChanges, open));
        var content = r.Find("dialog");
        r.SetRect(content, new Rect(400, 0, 400, 600));

        // Outside the panel's box (400..800): the press belongs to the backdrop path.
        TestKit.PointerDownAt(r, content, 10, 300);
        TestKit.PointerMove(r, content, 300, 300);
        Assert.Null(content.GetAttribute("data-swipe"));
        TestKit.PointerUp(r, content, 300, 300);
        Assert.True(open.Value);
    }

    [Fact]
    public void ANon_primary_button_never_starts_a_swipe()
    {
        var openChanges = new List<bool>();
        var snapChanges = new List<DrawerSnapPoint>();
        var open = new Signal<bool>(true);
        using var r = TestRenderer.Render(MakeDrawer(openChanges, snapChanges, open));
        var content = r.Find("dialog");
        r.SetRect(content, new Rect(400, 0, 400, 600));

        r.Dispatch(content, new DomEvent("pointerdown", button: 2, clientX: 500, clientY: 100) { PointerType = "mouse" });
        TestKit.PointerMove(r, content, 790, 100);
        Assert.Null(content.GetAttribute("data-swipe"));
        TestKit.PointerUp(r, content, 790, 100);
        Assert.True(open.Value);
    }

    [Fact]
    public void Dismissible_false_ignores_drags_entirely()
    {
        var openChanges = new List<bool>();
        var snapChanges = new List<DrawerSnapPoint>();
        var open = new Signal<bool>(true);
        using var r = TestRenderer.Render(MakeDrawer(openChanges, snapChanges, open, dismissible: false));
        var content = r.Find("dialog");
        r.SetRect(content, new Rect(400, 0, 400, 600));

        Assert.Equal("false", content.GetAttribute("data-dismissible"));

        TestKit.PointerDownAt(r, content, 500, 100);
        TestKit.PointerMove(r, content, 790, 100);
        Assert.Null(content.GetAttribute("data-swipe"));
        Assert.Null(content.GetAttribute("data-swiping"));
        Assert.Contains("--nwui-drawer-swipe:0px", content.GetAttribute("style"));
        TestKit.PointerUp(r, content, 790, 100);

        Assert.True(open.Value);
        Assert.Empty(openChanges);
        Assert.Empty(snapChanges);
    }

    [Fact]
    public void Pointercancel_settles_back_without_dismissing_or_changing_the_snap()
    {
        var openChanges = new List<bool>();
        var snapChanges = new List<DrawerSnapPoint>();
        var open = new Signal<bool>(true);
        using var r = TestRenderer.Render(MakeDrawer(
            openChanges, snapChanges, open, placement: "bottom", snapPoints: ThreeSnaps()));
        var content = r.Find("dialog");
        r.SetRect(content, new Rect(0, 200, 800, 600));

        TestKit.PointerDownAt(r, content, 100, 300);
        // 550px of 600px: a release here would dismiss, a cancel never does.
        TestKit.PointerMove(r, content, 100, 850);
        Assert.Contains("--nwui-drawer-swipe:550px", content.GetAttribute("style"));

        TestKit.PointerCancel(r, content, 100, 850);
        Assert.True(open.Value);
        Assert.Empty(openChanges);
        Assert.Empty(snapChanges);
        Assert.Equal("cancel", content.GetAttribute("data-swipe"));
        Assert.Null(content.GetAttribute("data-swiping"));
        Assert.Equal("1", content.GetAttribute("data-snap-point"));
        Assert.Contains("--nwui-drawer-swipe:0px", content.GetAttribute("style"));
    }

    [Fact]
    public void The_initial_active_snap_is_published_with_its_attribute_and_variables()
    {
        var openChanges = new List<bool>();
        var snapChanges = new List<DrawerSnapPoint>();
        var open = new Signal<bool>(true);
        using var r = TestRenderer.Render(MakeDrawer(
            openChanges, snapChanges, open,
            placement: "bottom",
            snapPoints: ThreeSnaps(),
            defaultActiveSnapPoint: DrawerSnapPoint.Fraction(0.5)));
        var content = r.Find("dialog");
        r.SetRect(content, new Rect(0, 200, 800, 600));

        Assert.Equal("0.5", content.GetAttribute("data-snap-point"));
        Assert.Contains("--nwui-drawer-snap-size:300px", content.GetAttribute("style"));
        Assert.Contains("--nwui-drawer-snap-offset:300px", content.GetAttribute("style"));
        Assert.Contains("--nwui-drawer-swipe:300px", content.GetAttribute("style"));
        Assert.Empty(snapChanges);
    }

    [Fact]
    public void Releasing_snaps_to_the_nearest_snap_point_and_reports_it()
    {
        var openChanges = new List<bool>();
        var snapChanges = new List<DrawerSnapPoint>();
        var open = new Signal<bool>(true);
        using var r = TestRenderer.Render(MakeDrawer(
            openChanges, snapChanges, open, placement: "bottom", snapPoints: ThreeSnaps()));
        var content = r.Find("dialog");
        r.SetRect(content, new Rect(0, 200, 800, 600));

        // 250px of 600px: nearest offset is the half snap's 300px.
        TestKit.PointerDownAt(r, content, 100, 400);
        TestKit.PointerMove(r, content, 100, 650);
        Assert.Contains("--nwui-drawer-swipe:250px", content.GetAttribute("style"));
        TestKit.PointerUp(r, content, 100, 650);

        Assert.True(open.Value);
        Assert.Empty(openChanges);
        Assert.Equal([DrawerSnapPoint.Fraction(0.5)], snapChanges);
        Assert.Equal("0.5", content.GetAttribute("data-snap-point"));
        Assert.Equal("cancel", content.GetAttribute("data-swipe"));
        Assert.Contains("--nwui-drawer-snap-size:300px", content.GetAttribute("style"));
        Assert.Contains("--nwui-drawer-swipe:300px", content.GetAttribute("style"));
    }

    [Fact]
    public void Dragging_below_the_first_snap_point_dismisses()
    {
        var openChanges = new List<bool>();
        var snapChanges = new List<DrawerSnapPoint>();
        var open = new Signal<bool>(true);
        using var r = TestRenderer.Render(MakeDrawer(
            openChanges, snapChanges, open,
            placement: "bottom",
            snapPoints: ThreeSnaps(),
            defaultActiveSnapPoint: DrawerSnapPoint.Fraction(0.5)));
        var content = r.Find("dialog");
        r.SetRect(content, new Rect(0, 200, 800, 600));

        // From the half snap (offset 300) drag 350 more: clamped at the closed offset 600.
        TestKit.PointerDownAt(r, content, 100, 400);
        TestKit.PointerMove(r, content, 100, 750);
        Assert.Contains("--nwui-drawer-swipe:600px", content.GetAttribute("style"));
        TestKit.PointerUp(r, content, 100, 750);

        Assert.False(open.Value);
        Assert.Equal([DrawerSnapPoint.Fraction(0)], snapChanges);
        Assert.Equal([false], openChanges);
        Assert.Equal("end", content.GetAttribute("data-swipe"));
    }

    [Fact]
    public void Dragging_below_the_first_snap_point_dismisses_even_without_a_closed_point_in_the_list()
    {
        var openChanges = new List<bool>();
        var snapChanges = new List<DrawerSnapPoint>();
        var open = new Signal<bool>(true);
        using var r = TestRenderer.Render(MakeDrawer(
            openChanges, snapChanges, open,
            placement: "bottom",
            snapPoints: [DrawerSnapPoint.Fraction(0.5), DrawerSnapPoint.Fraction(1)]));
        var content = r.Find("dialog");
        r.SetRect(content, new Rect(0, 200, 800, 600));

        // 550px of 600px: nearer the implicit closed offset (600) than the first point's (300).
        TestKit.PointerDownAt(r, content, 100, 400);
        TestKit.PointerMove(r, content, 100, 950);
        Assert.Contains("--nwui-drawer-swipe:550px", content.GetAttribute("style"));
        TestKit.PointerUp(r, content, 100, 950);

        Assert.False(open.Value);
        Assert.Equal([DrawerSnapPoint.Fraction(0)], snapChanges);
        Assert.Equal([false], openChanges);
        Assert.Equal("end", content.GetAttribute("data-swipe"));
    }

    [Fact]
    public void Pixel_snap_points_publish_their_size_and_offset()
    {
        var openChanges = new List<bool>();
        var snapChanges = new List<DrawerSnapPoint>();
        var open = new Signal<bool>(true);
        using var r = TestRenderer.Render(MakeDrawer(
            openChanges, snapChanges, open,
            placement: "bottom",
            snapPoints: [DrawerSnapPoint.Fraction(0), DrawerSnapPoint.Pixels(200), DrawerSnapPoint.Fraction(1)],
            defaultActiveSnapPoint: DrawerSnapPoint.Pixels(200)));
        var content = r.Find("dialog");
        r.SetRect(content, new Rect(0, 200, 800, 600));

        Assert.Equal("200px", content.GetAttribute("data-snap-point"));
        Assert.Contains("--nwui-drawer-snap-size:200px", content.GetAttribute("style"));
        Assert.Contains("--nwui-drawer-snap-offset:400px", content.GetAttribute("style"));

        TestKit.PointerDownAt(r, content, 100, 300);
        TestKit.PointerMove(r, content, 100, 500);
        Assert.Contains("--nwui-drawer-swipe:600px", content.GetAttribute("style"));
        TestKit.PointerUp(r, content, 100, 500);

        Assert.False(open.Value);
        Assert.Equal([DrawerSnapPoint.Fraction(0)], snapChanges);
    }

    [Fact]
    public void A_controlled_active_snap_point_is_written_on_snap_and_follows_caller_writes_silently()
    {
        var openChanges = new List<bool>();
        var snapChanges = new List<DrawerSnapPoint>();
        var open = new Signal<bool>(true);
        var active = new Signal<DrawerSnapPoint>(DrawerSnapPoint.Fraction(1));
        using var r = TestRenderer.Render(MakeDrawer(
            openChanges, snapChanges, open,
            placement: "bottom",
            snapPoints: ThreeSnaps(),
            activeSnapPoint: active,
            defaultActiveSnapPoint: DrawerSnapPoint.Fraction(0.5)));
        var content = r.Find("dialog");
        r.SetRect(content, new Rect(0, 200, 800, 600));

        // Controlled: the default is ignored, the caller's signal rules.
        Assert.Equal("1", content.GetAttribute("data-snap-point"));

        TestKit.PointerDownAt(r, content, 100, 400);
        TestKit.PointerMove(r, content, 100, 650);
        TestKit.PointerUp(r, content, 100, 650);

        Assert.Equal(DrawerSnapPoint.Fraction(0.5), active.Value);
        Assert.Equal([DrawerSnapPoint.Fraction(0.5)], snapChanges);
        Assert.Equal("0.5", content.GetAttribute("data-snap-point"));

        // A caller write moves the drawer without reporting a user change.
        active.Value = DrawerSnapPoint.Fraction(1);
        Assert.Equal("1", content.GetAttribute("data-snap-point"));
        Assert.Contains("--nwui-drawer-swipe:0px", content.GetAttribute("style"));
        Assert.Equal([DrawerSnapPoint.Fraction(0.5)], snapChanges);
    }

    [Fact]
    public void Reopening_resets_a_controlled_active_snap_point_left_at_closed_to_the_default_silently()
    {
        var openChanges = new List<bool>();
        var snapChanges = new List<DrawerSnapPoint>();
        var open = new Signal<bool>(true);
        var active = new Signal<DrawerSnapPoint>(DrawerSnapPoint.Fraction(1));
        using var r = TestRenderer.Render(MakeDrawer(
            openChanges, snapChanges, open,
            placement: "bottom",
            snapPoints: ThreeSnaps(),
            activeSnapPoint: active));
        var content = r.Find("dialog");
        r.SetRect(content, new Rect(0, 200, 800, 600));

        // Drag most of the way down to dismiss: the user change writes the closed snap point 0
        // into the controlled signal and closes the drawer.
        TestKit.PointerDownAt(r, content, 100, 400);
        TestKit.PointerMove(r, content, 100, 950);
        TestKit.PointerUp(r, content, 100, 950);
        Assert.False(open.Value);
        Assert.Equal(DrawerSnapPoint.Fraction(0), active.Value);
        Assert.Equal([DrawerSnapPoint.Fraction(0)], snapChanges);
        Assert.Equal([false], openChanges);

        // Reopening re-seats the closed value at the default (fully open) without firing the
        // snap callback, so the open drawer is on screen instead of translated offscreen.
        open.Value = true;
        Assert.Equal(DrawerSnapPoint.Fraction(1), active.Value);
        Assert.Equal("1", content.GetAttribute("data-snap-point"));
        Assert.Contains("--nwui-drawer-swipe:0px", content.GetAttribute("style"));
        Assert.Equal([DrawerSnapPoint.Fraction(0)], snapChanges);
        Assert.Equal([false], openChanges);
    }

    [Fact]
    public void A_controlled_active_snap_point_at_an_open_snap_is_kept_when_the_drawer_opens()
    {
        var openChanges = new List<bool>();
        var snapChanges = new List<DrawerSnapPoint>();
        var open = new Signal<bool>(false);
        var active = new Signal<DrawerSnapPoint>(DrawerSnapPoint.Fraction(0.5));
        using var r = TestRenderer.Render(MakeDrawer(
            openChanges, snapChanges, open,
            placement: "bottom",
            snapPoints: ThreeSnaps(),
            activeSnapPoint: active));
        var content = r.Find("dialog");
        r.SetRect(content, new Rect(0, 200, 800, 600));

        open.Value = true;
        Assert.Equal(DrawerSnapPoint.Fraction(0.5), active.Value);
        Assert.Equal("0.5", content.GetAttribute("data-snap-point"));
        Assert.Contains("--nwui-drawer-swipe:300px", content.GetAttribute("style"));
        Assert.Empty(snapChanges);
        Assert.Empty(openChanges);
    }

    [Fact]
    public void Tracking_a_drag_suppresses_text_selection_until_the_pointer_is_released()
    {
        var openChanges = new List<bool>();
        var snapChanges = new List<DrawerSnapPoint>();
        var open = new Signal<bool>(true);
        using var r = TestRenderer.Render(MakeDrawer(openChanges, snapChanges, open));
        var content = r.Find("dialog");
        r.SetRect(content, new Rect(400, 0, 400, 600));

        Assert.DoesNotContain("user-select:none", content.GetAttribute("style"));
        Assert.DoesNotContain("-webkit-user-select:none", content.GetAttribute("style"));

        TestKit.PointerDownAt(r, content, 500, 100);
        Assert.Contains("user-select:none", content.GetAttribute("style"));
        Assert.Contains("-webkit-user-select:none", content.GetAttribute("style"));

        TestKit.PointerMove(r, content, 540, 100);
        Assert.Contains("user-select:none", content.GetAttribute("style"));

        TestKit.PointerUp(r, content, 540, 100);
        Assert.DoesNotContain("user-select:none", content.GetAttribute("style"));
        Assert.DoesNotContain("-webkit-user-select:none", content.GetAttribute("style"));

        // A press the swipe ignores (on the close button, or on the backdrop) does not guard selection.
        var close = r.Find(".close");
        TestKit.PointerDownAt(r, close, 700, 100);
        Assert.DoesNotContain("user-select:none", content.GetAttribute("style"));
        TestKit.PointerUp(r, close, 700, 100);

        TestKit.PointerDownAt(r, content, 10, 300);
        Assert.DoesNotContain("user-select:none", content.GetAttribute("style"));
        TestKit.PointerUp(r, content, 10, 300);
    }

    [Fact]
    public void Reopening_resets_an_uncontrolled_drawer_to_the_default_snap_point_silently()
    {
        var openChanges = new List<bool>();
        var snapChanges = new List<DrawerSnapPoint>();
        var open = new Signal<bool>(true);
        using var r = TestRenderer.Render(MakeDrawer(
            openChanges, snapChanges, open,
            placement: "bottom",
            snapPoints: ThreeSnaps(),
            defaultActiveSnapPoint: DrawerSnapPoint.Fraction(0.5)));
        var content = r.Find("dialog");
        r.SetRect(content, new Rect(0, 200, 800, 600));

        // Drag toward open and settle at the fully-open snap.
        TestKit.PointerDownAt(r, content, 100, 400);
        TestKit.PointerMove(r, content, 100, 200);
        Assert.Contains("--nwui-drawer-swipe:100px", content.GetAttribute("style"));
        TestKit.PointerUp(r, content, 100, 200);
        Assert.Equal([DrawerSnapPoint.Fraction(1)], snapChanges);
        Assert.Equal("1", content.GetAttribute("data-snap-point"));

        r.Click(r.Find(".close"));
        Assert.False(open.Value);

        // Reopening re-settles at the default snap point, without a snap callback.
        open.Value = true;
        Assert.Equal("0.5", content.GetAttribute("data-snap-point"));
        Assert.Contains("--nwui-drawer-swipe:300px", content.GetAttribute("style"));
        Assert.Equal([DrawerSnapPoint.Fraction(1)], snapChanges);
        Assert.Equal([false], openChanges);
    }

    [Fact]
    public void The_callers_style_and_attributes_still_land_alongside_the_swipe_variables()
    {
        var openChanges = new List<bool>();
        var snapChanges = new List<DrawerSnapPoint>();
        var open = new Signal<bool>(true);
        using var r = TestRenderer.Render(MakeDrawer(
            openChanges, snapChanges, open,
            contentAttributes: [Attr("data-testid", "swipe-content"), Attr("style", "color:red"), Class("sheet")]));
        var content = r.Find("[data-testid=swipe-content]");
        r.SetRect(content, new Rect(400, 0, 400, 600));

        Assert.Equal("drawer-content", content.GetAttribute("data-slot"));
        Assert.Equal("right", content.GetAttribute("data-placement"));
        Assert.Equal("sheet", content.GetAttribute("class"));
        var style = content.GetAttribute("style");
        Assert.Contains("color:red", style);
        Assert.Contains("--nwui-drawer-swipe:0px", style);
        Assert.Contains("--nwui-drawer-snap-size:400px", style);
    }

    [Fact]
    public void Snap_point_values_clamp_and_compare()
    {
        Assert.Equal(1, DrawerSnapPoint.Fraction(1.5).Value);
        Assert.Equal(0, DrawerSnapPoint.Fraction(-0.2).Value);
        Assert.Equal(0, DrawerSnapPoint.Pixels(-5).Value);
        Assert.Equal(200, DrawerSnapPoint.Pixels(200).Value);
        Assert.False(DrawerSnapPoint.Pixels(200).IsFraction);
        Assert.True(DrawerSnapPoint.Fraction(0.5).IsFraction);

        DrawerSnapPoint implicitFraction = 0.25;
        Assert.Equal(0.25, implicitFraction.Value);
        Assert.True(implicitFraction.IsFraction);

        Assert.Equal(DrawerSnapPoint.Fraction(0.5), DrawerSnapPoint.Fraction(0.5));
        Assert.NotEqual(DrawerSnapPoint.Fraction(0.5), DrawerSnapPoint.Pixels(0.5));
        Assert.Equal(
            DrawerSnapPoint.Fraction(0.5).GetHashCode(),
            DrawerSnapPoint.Fraction(0.5).GetHashCode());
    }
}
