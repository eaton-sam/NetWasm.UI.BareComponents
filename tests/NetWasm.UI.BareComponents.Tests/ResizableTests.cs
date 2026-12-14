using System;
using System.Collections.Generic;
using NetWasm.UI;
using NetWasm.UI.Reactive;
using NetWasm.UI.Testing;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents.Tests;

/// <summary>
/// Covers <see cref="Resizable"/>: markup/parts and handle ARIA, panel default and auto-equal
/// sizes with their CSS custom properties and <c>data-size</c>, drag resizing within both
/// neighbours' min/max (root-rect pixel mapping, <c>data-dragging</c> during and after), collapse
/// and expansion by overdrag threshold and by Enter/Space, keyboard arrows/Home/End/Shift,
/// vertical direction, controlled panel sizes (never written by the library, callbacks only for
/// user resizes), adjacent-only resizing among three panels, caller attributes, and
/// outside-root throwing.
/// </summary>
public class ResizableTests
{
    private static ResizablePanel Panel(
        string id,
        double? defaultSize = 50,
        double? minSize = null,
        double? maxSize = null,
        bool collapsible = false,
        double? collapsedSize = null,
        Signal<double>? size = null,
        Action<double>? onSizeChange = null,
        Content[]? attributes = null) => new()
    {
        Id = id,
        DefaultSize = defaultSize,
        MinSize = minSize,
        MaxSize = maxSize,
        Collapsible = collapsible,
        CollapsedSize = collapsedSize,
        Size = size,
        OnSizeChange = onSizeChange,
        Attributes = attributes ?? Array.Empty<Content>(),
        ChildContent = new Slot(() => Text(id)),
    };

    private static Resizable MakeGroup(params Content[] parts) => new()
    {
        ChildContent = new Slot(() => parts),
    };

    private static ResizableHandle Handle() => new();

    private static TestElement PanelById(TestRenderer r, string id) => r.Find("#" + id);

    private static TestElement RootOf(TestRenderer r) => r.Find("[data-slot=resizable]");

    private static void AssertPanelSize(TestRenderer r, string id, string size)
    {
        var panel = PanelById(r, id);
        Assert.Equal(size, panel.GetAttribute("data-size"));
        Assert.Contains("--nwui-panel-size:" + size + "%", panel.GetAttribute("style"));
    }

    [Fact]
    public void Renders_panels_and_a_separator_handle_with_aria()
    {
        var group = MakeGroup(
            Panel("left-panel"),
            Handle(),
            Panel("right-panel"));
        using var r = TestRenderer.Render(group);

        var root = RootOf(r);
        Assert.Equal("div", root.Tag);
        Assert.Equal("horizontal", root.GetAttribute("data-direction"));
        Assert.Equal("horizontal", root.GetAttribute("data-orientation"));
        Assert.False(root.HasAttribute("data-dragging"));

        AssertPanelSize(r, "left-panel", "50");
        AssertPanelSize(r, "right-panel", "50");
        Assert.Equal("resizable-panel", PanelById(r, "left-panel").GetAttribute("data-slot"));
        Assert.Equal("horizontal", PanelById(r, "left-panel").GetAttribute("data-orientation"));
        Assert.False(PanelById(r, "left-panel").HasAttribute("data-collapsed"));
        Assert.False(PanelById(r, "left-panel").HasAttribute("data-expanded"));

        var handle = r.Find("[data-slot=resizable-handle]");
        Assert.Equal("div", handle.Tag);
        Assert.Equal("separator", handle.GetAttribute("role"));
        Assert.Equal("0", handle.GetAttribute("tabindex"));
        Assert.Equal("horizontal", handle.GetAttribute("aria-orientation"));
        Assert.Equal("left-panel", handle.GetAttribute("aria-controls"));
        Assert.Equal("0", handle.GetAttribute("aria-valuemin"));
        Assert.Equal("100", handle.GetAttribute("aria-valuemax"));
        Assert.Equal("50", handle.GetAttribute("aria-valuenow"));
        Assert.Equal("50%", handle.GetAttribute("aria-valuetext"));
        Assert.Equal("idle", handle.GetAttribute("data-state"));
        Assert.False(handle.HasAttribute("data-dragging"));
    }

    [Fact]
    public void Panels_without_sizes_split_the_remainder_equally()
    {
        using (var r = TestRenderer.Render(MakeGroup(
            Panel("a", defaultSize: null),
            Handle(),
            Panel("b", defaultSize: null))))
        {
            AssertPanelSize(r, "a", "50");
            AssertPanelSize(r, "b", "50");
        }

        using (var r = TestRenderer.Render(MakeGroup(
            Panel("a", defaultSize: 60),
            Handle(),
            Panel("b", defaultSize: null))))
        {
            AssertPanelSize(r, "a", "60");
            AssertPanelSize(r, "b", "40");
        }
    }

    [Fact]
    public void Dragging_the_handle_resizes_both_neighbours_within_their_constraints()
    {
        var leftChanges = new List<double>();
        var rightChanges = new List<double>();
        var group = MakeGroup(
            Panel("left", minSize: 20, onSizeChange: leftChanges.Add),
            Handle(),
            Panel("right", minSize: 20, onSizeChange: rightChanges.Add));
        using var r = TestRenderer.Render(group);
        var root = RootOf(r);
        var handle = r.Find("[data-slot=resizable-handle]");
        r.SetRect(root, new NetWasm.UI.Dom.Rect(0, 0, 1000, 100));

        TestKit.PointerDownAt(r, handle, 500, 50);
        Assert.True(handle.HasAttribute("data-dragging"));
        Assert.Equal("dragging", handle.GetAttribute("data-state"));
        Assert.True(root.HasAttribute("data-dragging"));

        // +100px of 1000px is +10%.
        TestKit.PointerMove(r, handle, 600, 50);
        AssertPanelSize(r, "left", "60");
        AssertPanelSize(r, "right", "40");
        Assert.Equal(new double[] { 60 }, leftChanges);
        Assert.Equal(new double[] { 40 }, rightChanges);
        Assert.Equal("60", handle.GetAttribute("aria-valuenow"));

        // Far right: clamped by the right panel's minimum (20).
        TestKit.PointerMove(r, handle, 2000, 50);
        AssertPanelSize(r, "left", "80");
        AssertPanelSize(r, "right", "20");

        // Far left: clamped by the left panel's minimum (20).
        TestKit.PointerMove(r, handle, 0, 50);
        AssertPanelSize(r, "left", "20");
        AssertPanelSize(r, "right", "80");

        TestKit.PointerUp(r, handle, 0, 50);
        Assert.False(handle.HasAttribute("data-dragging"));
        Assert.Equal("idle", handle.GetAttribute("data-state"));
        Assert.False(root.HasAttribute("data-dragging"));
    }

    [Fact]
    public void Max_size_clamps_the_drag()
    {
        var group = MakeGroup(
            Panel("left", maxSize: 60),
            Handle(),
            Panel("right"));
        using var r = TestRenderer.Render(group);
        var handle = r.Find("[data-slot=resizable-handle]");
        r.SetRect(RootOf(r), new NetWasm.UI.Dom.Rect(0, 0, 1000, 100));

        TestKit.PointerDownAt(r, handle, 500, 50);
        TestKit.PointerMove(r, handle, 900, 50);
        AssertPanelSize(r, "left", "60");
        AssertPanelSize(r, "right", "40");
        TestKit.PointerUp(r, handle, 900, 50);
    }

    [Fact]
    public void Pointercancel_ends_the_drag_keeping_the_applied_sizes()
    {
        var group = MakeGroup(Panel("left"), Handle(), Panel("right"));
        using var r = TestRenderer.Render(group);
        var handle = r.Find("[data-slot=resizable-handle]");
        r.SetRect(RootOf(r), new NetWasm.UI.Dom.Rect(0, 0, 1000, 100));

        TestKit.PointerDownAt(r, handle, 500, 50);
        TestKit.PointerMove(r, handle, 600, 50);
        TestKit.PointerCancel(r, handle, 600, 50);
        Assert.False(handle.HasAttribute("data-dragging"));
        AssertPanelSize(r, "left", "60");
        AssertPanelSize(r, "right", "40");
    }

    [Fact]
    public void Keyboard_arrows_home_end_and_shift_resize_by_the_step_and_extremes()
    {
        var group = MakeGroup(
            Panel("left", minSize: 10),
            Handle(),
            Panel("right", minSize: 10));
        using var r = TestRenderer.Render(group);
        var handle = r.Find("[data-slot=resizable-handle]");
        r.Focus(handle);

        TestKit.Press(r, handle, "ArrowRight");
        AssertPanelSize(r, "left", "60");
        AssertPanelSize(r, "right", "40");

        TestKit.Press(r, handle, "ArrowLeft");
        AssertPanelSize(r, "left", "50");
        AssertPanelSize(r, "right", "50");

        // Shift+Arrow goes to the constraint extreme, like End.
        TestKit.Press(r, handle, "ArrowRight", EventModifiers.Shift);
        AssertPanelSize(r, "left", "90");
        AssertPanelSize(r, "right", "10");

        TestKit.Home(r, handle);
        AssertPanelSize(r, "left", "10");
        AssertPanelSize(r, "right", "90");

        TestKit.End(r, handle);
        AssertPanelSize(r, "left", "90");
        AssertPanelSize(r, "right", "10");
        Assert.Equal("90", handle.GetAttribute("aria-valuenow"));
        Assert.Equal("10", handle.GetAttribute("aria-valuemin"));
        Assert.Equal("90", handle.GetAttribute("aria-valuemax"));
    }

    [Fact]
    public void Enter_and_space_toggle_a_collapsible_preceding_panel()
    {
        var group = MakeGroup(
            Panel("left", minSize: 20, collapsible: true, collapsedSize: 0),
            Handle(),
            Panel("right"));
        using var r = TestRenderer.Render(group);
        var handle = r.Find("[data-slot=resizable-handle]");
        var left = PanelById(r, "left");
        Assert.True(left.HasAttribute("data-expanded"));
        Assert.False(left.HasAttribute("data-collapsed"));
        r.Focus(handle);

        TestKit.Enter(r, handle);
        AssertPanelSize(r, "left", "0");
        AssertPanelSize(r, "right", "100");
        Assert.True(left.HasAttribute("data-collapsed"));
        Assert.False(left.HasAttribute("data-expanded"));

        // Expanding lands on the panel's minimum.
        TestKit.Space(r, handle);
        AssertPanelSize(r, "left", "20");
        AssertPanelSize(r, "right", "80");
        Assert.False(left.HasAttribute("data-collapsed"));
        Assert.True(left.HasAttribute("data-expanded"));

        TestKit.Space(r, handle);
        AssertPanelSize(r, "left", "0");
        Assert.True(left.HasAttribute("data-collapsed"));

        // Dragging a collapsed panel out by at least the threshold expands it to its minimum.
        r.SetRect(RootOf(r), new NetWasm.UI.Dom.Rect(0, 0, 1000, 100));
        TestKit.PointerDownAt(r, handle, 100, 50);
        TestKit.PointerMove(r, handle, 200, 50);
        AssertPanelSize(r, "left", "20");
        AssertPanelSize(r, "right", "80");
        Assert.False(left.HasAttribute("data-collapsed"));
        TestKit.PointerUp(r, handle, 200, 50);
    }

    [Fact]
    public void Overdragging_past_the_minimum_by_the_threshold_collapses_the_panel()
    {
        var group = MakeGroup(
            Panel("left", minSize: 20, collapsible: true, collapsedSize: 0),
            Handle(),
            Panel("right"));
        using var r = TestRenderer.Render(group);
        var handle = r.Find("[data-slot=resizable-handle]");
        r.SetRect(RootOf(r), new NetWasm.UI.Dom.Rect(0, 0, 1000, 100));

        TestKit.PointerDownAt(r, handle, 500, 50);
        // Desired 18: only 2 past the minimum — clamps at the minimum, no collapse.
        TestKit.PointerMove(r, handle, 180, 50);
        AssertPanelSize(r, "left", "20");
        Assert.False(PanelById(r, "left").HasAttribute("data-collapsed"));

        // Desired 15: 5 past the minimum — collapses.
        TestKit.PointerMove(r, handle, 150, 50);
        AssertPanelSize(r, "left", "0");
        AssertPanelSize(r, "right", "100");
        Assert.True(PanelById(r, "left").HasAttribute("data-collapsed"));

        // Pulling back to within the threshold of the minimum expands to the minimum
        // (desired 18 from the drag-start snapshot: 2 short of the minimum, under the
        // collapse threshold, so the drag lands on the minimum instead of collapsed).
        TestKit.PointerMove(r, handle, 180, 50);
        AssertPanelSize(r, "left", "20");
        AssertPanelSize(r, "right", "80");

        TestKit.PointerUp(r, handle, 700, 50);
    }

    [Fact]
    public void Vertical_direction_drags_on_y_and_steps_with_up_down()
    {
        var group = new Resizable
        {
            Direction = "vertical",
            ChildContent = new Slot(() => new Content[]
            {
                Panel("top"),
                Handle(),
                Panel("bottom"),
            }),
        };
        using var r = TestRenderer.Render(group);
        Assert.Equal("vertical", RootOf(r).GetAttribute("data-direction"));
        var handle = r.Find("[data-slot=resizable-handle]");
        Assert.Equal("vertical", handle.GetAttribute("aria-orientation"));
        r.SetRect(RootOf(r), new NetWasm.UI.Dom.Rect(0, 0, 100, 1000));

        TestKit.PointerDownAt(r, handle, 50, 500);
        TestKit.PointerMove(r, handle, 50, 600);
        AssertPanelSize(r, "top", "60");
        AssertPanelSize(r, "bottom", "40");
        TestKit.PointerUp(r, handle, 50, 600);

        r.Focus(handle);
        TestKit.Press(r, handle, "ArrowDown");
        AssertPanelSize(r, "top", "70");
        TestKit.Press(r, handle, "ArrowUp");
        AssertPanelSize(r, "top", "60");
        // Horizontal arrows do nothing in a vertical group.
        TestKit.Press(r, handle, "ArrowRight");
        AssertPanelSize(r, "top", "60");
    }

    [Fact]
    public void A_controlled_panel_size_is_never_written_by_the_library()
    {
        var leftSignal = new Signal<double>(50);
        var leftChanges = new List<double>();
        var writeBack = false;
        var group = MakeGroup(
            Panel("left", size: leftSignal, onSizeChange: v =>
            {
                leftChanges.Add(v);
                if (writeBack) leftSignal.Value = v;
            }),
            Handle(),
            Panel("right"));
        using var r = TestRenderer.Render(group);
        var handle = r.Find("[data-slot=resizable-handle]");
        r.Focus(handle);

        // Rejected: the callback fires but the caller's signal and rendering stay.
        TestKit.Press(r, handle, "ArrowRight");
        Assert.Equal(new double[] { 60 }, leftChanges);
        Assert.Equal(50, leftSignal.Peek());
        AssertPanelSize(r, "left", "50");

        // A caller write moves the panel without a new callback.
        leftSignal.Value = 30;
        Assert.Single(leftChanges);
        AssertPanelSize(r, "left", "30");

        writeBack = true;
        TestKit.Press(r, handle, "ArrowRight");
        Assert.Equal(new double[] { 60, 40 }, leftChanges);
        Assert.Equal(40, leftSignal.Peek());
        AssertPanelSize(r, "left", "40");
    }

    [Fact]
    public void Only_the_adjacent_pair_resizes_and_handle_aria_sums_preceding_panels()
    {
        var group = MakeGroup(
            Panel("one", defaultSize: 50, minSize: 10),
            Handle(),
            Panel("two", defaultSize: 25),
            Handle(),
            Panel("three", defaultSize: 25));
        using var r = TestRenderer.Render(group);
        var handles = r.FindAll("[data-slot=resizable-handle]");
        Assert.Equal(2, handles.Count);

        Assert.Equal("50", handles[0].GetAttribute("aria-valuenow"));
        Assert.Equal("10", handles[0].GetAttribute("aria-valuemin"));
        Assert.Equal("75", handles[1].GetAttribute("aria-valuenow"));
        Assert.Equal("one", handles[0].GetAttribute("aria-controls"));
        Assert.Equal("two", handles[1].GetAttribute("aria-controls"));

        // Dragging the second handle leaves the first panel alone.
        r.SetRect(RootOf(r), new NetWasm.UI.Dom.Rect(0, 0, 1000, 100));
        TestKit.PointerDownAt(r, handles[1], 750, 50);
        TestKit.PointerMove(r, handles[1], 850, 50);
        AssertPanelSize(r, "one", "50");
        AssertPanelSize(r, "two", "35");
        AssertPanelSize(r, "three", "15");
        TestKit.PointerUp(r, handles[1], 850, 50);
    }

    [Fact]
    public void The_callers_attributes_land_on_the_root_and_panels()
    {
        var group = MakeGroup(
            Panel("left", attributes: new Content[] { Attr("data-testid", "left-one"), Attr("style", "color:red") }),
            Handle(),
            Panel("right", attributes: new Content[] { Attr("data-testid", "right-one") }));
        group.Attributes = new Content[] { Attr("data-testid", "the-group"), Class("custom") };
        using var r = TestRenderer.Render(group);

        var root = r.Find("[data-testid=the-group]");
        Assert.Equal("resizable", root.GetAttribute("data-slot"));
        Assert.Equal("custom", root.GetAttribute("class"));

        var left = r.Find("[data-testid=left-one]");
        Assert.Equal("left", left.GetAttribute("id"));
        Assert.Contains("color:red", left.GetAttribute("style"));
        Assert.Contains("--nwui-panel-size:50%", left.GetAttribute("style"));
        Assert.Equal("right-one", r.Find("#right").GetAttribute("data-testid"));
    }

    [Fact]
    public void Parts_outside_a_Resizable_throw_the_context_error()
    {
        Assert.Throws<InvalidOperationException>(() =>
            TestRenderer.Render(new ResizablePanel()));
        Assert.Throws<InvalidOperationException>(() =>
            TestRenderer.Render(new ResizableHandle()));
    }
}
