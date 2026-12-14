using System;
using System.Collections.Generic;
using NetWasm.UI;
using NetWasm.UI.Dom;
using NetWasm.UI.Reactive;
using NetWasm.UI.Testing;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents.Tests;

/// <summary>
/// Covers <see cref="Slider"/>: markup/parts/ARIA, single and multi thumb, the
/// controlled/uncontrolled/callback triple (callback only for user changes, change-end on drag
/// release and blur), step snapping, min/max and neighbour/min-steps clamping, keyboard
/// (arrows, Shift and Page large steps, Home/End), horizontal/vertical orientation, inverted
/// and RTL mirroring, pointer drags on track and thumb with the track rect, range CSS variables,
/// hidden form inputs, disabled blocking, caller attributes and outside-root throwing.
/// </summary>
public class SliderTests
{
    private static Slider MakeSlider(
        List<IReadOnlyList<double>>? changes = null,
        List<IReadOnlyList<double>>? ends = null,
        Signal<IReadOnlyList<double>>? value = null,
        IReadOnlyList<double>? defaultValue = null,
        double min = 0,
        double max = 100,
        double step = 1,
        double minSteps = 0,
        string orientation = "horizontal",
        bool inverted = false,
        string? name = "volume",
        bool disabled = false,
        string? dir = null,
        Func<IReadOnlyList<double>, double, double, string>? formatter = null,
        bool includeLabel = true,
        Slot? valueLabelContent = null,
        int thumbCount = -1,
        Action<IReadOnlyList<double>>? onValueChange = null)
    {
        Action<IReadOnlyList<double>>? changeCallback = onValueChange
            ?? (changes is null ? null : new Action<IReadOnlyList<double>>(changes.Add));
        Action<IReadOnlyList<double>>? endCallback = ends is null
            ? null
            : new Action<IReadOnlyList<double>>(ends.Add);
        var count = thumbCount >= 0
            ? thumbCount
            : value?.Peek().Count ?? defaultValue?.Count ?? 1;
        var thumbs = new Content[count];
        for (var i = 0; i < count; i++)
        {
            var index = i;
            thumbs[i] = new SliderThumb { Index = index };
        }

        var trackChildren = new List<Content> { new SliderRange() };
        trackChildren.AddRange(thumbs);
        var parts = new List<Content>();
        if (includeLabel)
        {
            parts.Add(new SliderLabel { ChildContent = new Slot(() => Text("Volume")) });
        }

        parts.Add(new SliderTrack { ChildContent = new Slot(() => trackChildren.ToArray()) });
        parts.Add(new SliderValueLabel { ChildContent = valueLabelContent });
        var slider = new Slider
        {
            Value = value,
            DefaultValue = defaultValue,
            OnValueChange = changeCallback,
            OnChangeEnd = endCallback,
            Min = min,
            Max = max,
            Step = step,
            MinStepsBetweenThumbs = minSteps,
            Orientation = orientation,
            Inverted = inverted,
            Name = name,
            Disabled = disabled,
            GetValueLabel = formatter,
            ChildContent = new Slot(() => parts.ToArray()),
        };
        if (dir is not null) slider.Dir = new Signal<string?>(dir);
        return slider;
    }

    private static TestElement Thumb(TestRenderer r, int index = 0) =>
        r.FindAll("[data-slot=slider-thumb]")[index];

    private static TestElement Track(TestRenderer r) => r.Find("[data-slot=slider-track]");

    private static TestElement RootOf(TestRenderer r) => r.Find("[data-slot=slider]");

    [Fact]
    public void Renders_parts_and_aria_for_a_single_thumb()
    {
        var changes = new List<IReadOnlyList<double>>();
        using var r = TestRenderer.Render(MakeSlider(changes, defaultValue: new double[] { 20 }));

        var root = RootOf(r);
        Assert.Equal("div", root.Tag);
        Assert.Equal("group", root.GetAttribute("role"));
        Assert.Equal("horizontal", root.GetAttribute("data-orientation"));
        Assert.False(root.HasAttribute("data-disabled"));
        Assert.False(root.HasAttribute("data-dragging"));
        Assert.False(root.HasAttribute("data-inverted"));
        Assert.Equal("slider-track", Track(r).GetAttribute("data-slot"));
        Assert.Equal("slider-range", r.Find("[data-slot=slider-range]").GetAttribute("data-slot"));
        Assert.Equal("slider-label", r.Find("[data-slot=slider-label]").GetAttribute("data-slot"));
        Assert.Equal("slider-value-label", r.Find("[data-slot=slider-value-label]").GetAttribute("data-slot"));
        Assert.Equal("Volume", r.Find("[data-slot=slider-label]").Text);
        Assert.Equal("20", r.Find("[data-slot=slider-value-label]").Text);

        var thumb = Thumb(r);
        Assert.Equal("span", thumb.Tag);
        Assert.Equal("slider", thumb.GetAttribute("role"));
        Assert.Equal("0", thumb.GetAttribute("tabindex"));
        Assert.Equal("horizontal", thumb.GetAttribute("aria-orientation"));
        Assert.Equal("0", thumb.GetAttribute("aria-valuemin"));
        Assert.Equal("100", thumb.GetAttribute("aria-valuemax"));
        Assert.Equal("20", thumb.GetAttribute("aria-valuenow"));
        Assert.Equal("20", thumb.GetAttribute("aria-valuetext"));
        Assert.Equal("20", thumb.GetAttribute("data-value"));
        Assert.Equal("0", thumb.GetAttribute("data-index"));
        Assert.False(thumb.HasAttribute("data-dragging"));
        Assert.Contains("--nwui-slider-thumb-position:20%", thumb.GetAttribute("style"));
        Assert.Equal(
            r.Find("[data-slot=slider-label]").GetAttribute("id"),
            thumb.GetAttribute("aria-labelledby"));

        var rangeStyle = r.Find("[data-slot=slider-range]").GetAttribute("style");
        Assert.Contains("--nwui-slider-range-start:0%", rangeStyle);
        Assert.Contains("--nwui-slider-range-end:20%", rangeStyle);

        var hidden = r.Find("[data-slot=slider-hidden-input]");
        Assert.Equal("hidden", hidden.GetAttribute("type"));
        Assert.Equal("volume", hidden.GetAttribute("name"));
        Assert.Equal("20", hidden.GetProperty("value"));
        Assert.Empty(changes);
    }

    [Fact]
    public void Keyboard_arrows_page_home_end_and_shift_step_the_thumb()
    {
        var changes = new List<IReadOnlyList<double>>();
        using var r = TestRenderer.Render(MakeSlider(changes, defaultValue: new double[] { 20 }));
        var thumb = Thumb(r);
        r.Focus(thumb);

        TestKit.Press(r, thumb, "ArrowRight");
        Assert.Equal(new double[] { 21 }, changes[^1]);
        Assert.Equal("21", thumb.GetAttribute("aria-valuenow"));

        TestKit.Press(r, thumb, "ArrowUp");
        Assert.Equal(new double[] { 22 }, changes[^1]);

        // Shift+Arrow is a page step (a tenth of the 0..100 range).
        TestKit.Press(r, thumb, "ArrowRight", EventModifiers.Shift);
        Assert.Equal(new double[] { 32 }, changes[^1]);

        TestKit.Press(r, thumb, "PageDown");
        Assert.Equal(new double[] { 22 }, changes[^1]);

        TestKit.Press(r, thumb, "PageUp");
        Assert.Equal(new double[] { 32 }, changes[^1]);

        TestKit.Home(r, thumb);
        Assert.Equal(new double[] { 0 }, changes[^1]);
        Assert.Equal("0", r.Find("[data-slot=slider-hidden-input]").GetProperty("value"));

        TestKit.End(r, thumb);
        Assert.Equal(new double[] { 100 }, changes[^1]);

        // Clamped at Max: no further change or callback.
        var count = changes.Count;
        TestKit.Press(r, thumb, "ArrowRight");
        Assert.Equal(count, changes.Count);
        Assert.Equal("100", thumb.GetAttribute("aria-valuenow"));
    }

    [Fact]
    public void Keyboard_steps_snap_to_the_step_grid_and_clamp_to_min_max()
    {
        var changes = new List<IReadOnlyList<double>>();
        using var r = TestRenderer.Render(MakeSlider(
            changes, defaultValue: new double[] { 22 }, step: 5, min: 0, max: 50));
        var thumb = Thumb(r);
        r.Focus(thumb);

        // 22 is displayed as given; one step up snaps onto the 5-grid.
        Assert.Equal("22", thumb.GetAttribute("aria-valuenow"));
        TestKit.Press(r, thumb, "ArrowRight");
        Assert.Equal(new double[] { 25 }, changes[^1]);

        TestKit.End(r, thumb);
        Assert.Equal(new double[] { 50 }, changes[^1]);

        TestKit.Home(r, thumb);
        Assert.Equal(new double[] { 0 }, changes[^1]);

        var count = changes.Count;
        TestKit.Press(r, thumb, "ArrowLeft");
        Assert.Equal(count, changes.Count);
    }

    [Fact]
    public void Controlled_value_is_owned_by_the_caller_and_callbacks_fire_only_for_user_changes()
    {
        var value = new Signal<IReadOnlyList<double>>(new double[] { 20 });
        var changes = new List<IReadOnlyList<double>>();
        var writeBack = false;
        using var r = TestRenderer.Render(MakeSlider(value: value, onValueChange: v =>
        {
            changes.Add(v);
            if (writeBack) value.Value = v;
        }));
        var thumb = Thumb(r);
        r.Focus(thumb);

        // Rejected controlled change: the callback fires, the caller's value and rendering stay.
        TestKit.Press(r, thumb, "ArrowRight");
        Assert.Single(changes);
        Assert.Equal(new double[] { 21 }, changes[0]);
        Assert.Equal(new double[] { 20 }, value.Peek());
        Assert.Equal("20", thumb.GetAttribute("aria-valuenow"));

        // The caller writing the signal is not a user change: no callback, display follows.
        value.Value = new double[] { 50 };
        Assert.Single(changes);
        Assert.Equal("50", thumb.GetAttribute("aria-valuenow"));

        writeBack = true;
        TestKit.Press(r, thumb, "ArrowRight");
        Assert.Equal(2, changes.Count);
        Assert.Equal(new double[] { 51 }, value.Peek());
        Assert.Equal("51", thumb.GetAttribute("aria-valuenow"));
    }

    [Fact]
    public void Multi_thumb_keyboard_respects_neighbours_and_min_steps_between_thumbs()
    {
        var changes = new List<IReadOnlyList<double>>();
        using var r = TestRenderer.Render(MakeSlider(
            changes,
            defaultValue: new double[] { 20, 30, 80 },
            minSteps: 2,
            thumbCount: 3));
        var first = Thumb(r, 0);
        var middle = Thumb(r, 1);
        var last = Thumb(r, 2);

        // Every thumb is a tab stop (each is its own slider control).
        Assert.Equal("0", first.GetAttribute("tabindex"));
        Assert.Equal("0", middle.GetAttribute("tabindex"));
        Assert.Equal("0", last.GetAttribute("tabindex"));

        // The range spans the outermost thumbs.
        var rangeStyle = r.Find("[data-slot=slider-range]").GetAttribute("style");
        Assert.Contains("--nwui-slider-range-start:20%", rangeStyle);
        Assert.Contains("--nwui-slider-range-end:80%", rangeStyle);

        r.Focus(first);
        TestKit.End(r, first);
        Assert.Equal(new double[] { 28, 30, 80 }, changes[^1]);

        r.Focus(last);
        TestKit.Home(r, last);
        Assert.Equal(new double[] { 28, 30, 32 }, changes[^1]);

        // The middle thumb already sits at its neighbour-aware minimum (28 + 2 steps):
        // pressing left repeatedly changes nothing.
        var count = changes.Count;
        r.Focus(middle);
        for (var i = 0; i < 10; i++) TestKit.Press(r, middle, "ArrowLeft");
        Assert.Equal(count, changes.Count);
        Assert.Equal("30", middle.GetAttribute("aria-valuenow"));

        // One hidden input per thumb, in order.
        var hidden = r.FindAll("[data-slot=slider-hidden-input]");
        Assert.Equal(3, hidden.Count);
        Assert.Equal("28", hidden[0].GetProperty("value"));
        Assert.Equal("30", hidden[1].GetProperty("value"));
        Assert.Equal("32", hidden[2].GetProperty("value"));
    }

    [Fact]
    public void Pointer_down_on_the_track_dragging_and_release_updates_the_value()
    {
        var changes = new List<IReadOnlyList<double>>();
        var ends = new List<IReadOnlyList<double>>();
        using var r = TestRenderer.Render(MakeSlider(
            changes, ends, defaultValue: new double[] { 20 }));
        var track = Track(r);
        var thumb = Thumb(r);
        r.SetRect(track, new Rect(0, 0, 100, 10));

        TestKit.PointerDownAt(r, track, 60, 5);
        Assert.Equal(new double[] { 60 }, changes[^1]);
        Assert.Equal("60", thumb.GetAttribute("aria-valuenow"));
        Assert.True(RootOf(r).HasAttribute("data-dragging"));
        Assert.True(track.HasAttribute("data-dragging"));
        Assert.True(thumb.HasAttribute("data-dragging"));

        TestKit.PointerMove(r, track, 75, 5);
        Assert.Equal(new double[] { 75 }, changes[^1]);
        Assert.Equal(2, changes.Count);

        TestKit.PointerUp(r, track, 75, 5);
        Assert.False(RootOf(r).HasAttribute("data-dragging"));
        Assert.False(track.HasAttribute("data-dragging"));
        Assert.False(thumb.HasAttribute("data-dragging"));
        Assert.Single(ends);
        Assert.Equal(new double[] { 75 }, ends[0]);

        // Moving without a press does nothing.
        TestKit.PointerMove(r, track, 10, 5);
        Assert.Equal(2, changes.Count);
    }

    [Fact]
    public void Pointer_down_on_a_thumb_drags_that_thumb_and_snaps_to_the_step()
    {
        var changes = new List<IReadOnlyList<double>>();
        var ends = new List<IReadOnlyList<double>>();
        using var r = TestRenderer.Render(MakeSlider(
            changes, ends, defaultValue: new double[] { 20 }, step: 5));
        var track = Track(r);
        var thumb = Thumb(r);
        r.SetRect(track, new Rect(0, 0, 100, 10));

        TestKit.PointerDownAt(r, thumb, 63, 5);
        Assert.Equal(new double[] { 65 }, changes[^1]);
        Assert.True(thumb.HasAttribute("data-dragging"));

        TestKit.PointerMove(r, thumb, 62, 5);
        Assert.Equal(new double[] { 60 }, changes[^1]);

        // Past the end clamps to Max.
        TestKit.PointerMove(r, thumb, 250, 5);
        Assert.Equal(new double[] { 100 }, changes[^1]);

        TestKit.PointerUp(r, thumb, 250, 5);
        Assert.False(thumb.HasAttribute("data-dragging"));
        Assert.Equal(new double[] { 100 }, ends[^1]);
    }

    [Fact]
    public void Pointer_drag_on_the_track_picks_the_closest_thumb()
    {
        var changes = new List<IReadOnlyList<double>>();
        using var r = TestRenderer.Render(MakeSlider(
            changes, defaultValue: new double[] { 20, 80 }, thumbCount: 2));
        var track = Track(r);
        r.SetRect(track, new Rect(0, 0, 100, 10));

        TestKit.PointerDownAt(r, track, 70, 5);
        Assert.Equal(new double[] { 20, 70 }, changes[^1]);
        TestKit.PointerUp(r, track, 70, 5);

        TestKit.PointerDownAt(r, track, 25, 5);
        Assert.Equal(new double[] { 25, 70 }, changes[^1]);
        TestKit.PointerUp(r, track, 25, 5);
    }

    [Fact]
    public void Pointercancel_ends_the_drag()
    {
        var changes = new List<IReadOnlyList<double>>();
        var ends = new List<IReadOnlyList<double>>();
        using var r = TestRenderer.Render(MakeSlider(
            changes, ends, defaultValue: new double[] { 20 }));
        var track = Track(r);
        var thumb = Thumb(r);
        r.SetRect(track, new Rect(0, 0, 100, 10));

        TestKit.PointerDownAt(r, track, 60, 5);
        TestKit.PointerCancel(r, track, 60, 5);
        Assert.False(thumb.HasAttribute("data-dragging"));
        Assert.False(RootOf(r).HasAttribute("data-dragging"));
        Assert.Single(ends);
        Assert.Equal(new double[] { 60 }, ends[0]);
    }

    [Fact]
    public void Vertical_slider_drags_on_y_and_steps_with_up_down()
    {
        var changes = new List<IReadOnlyList<double>>();
        using var r = TestRenderer.Render(MakeSlider(
            changes, defaultValue: new double[] { 20 }, orientation: "vertical"));
        var track = Track(r);
        var thumb = Thumb(r);
        Assert.Equal("vertical", RootOf(r).GetAttribute("data-orientation"));
        Assert.Equal("vertical", thumb.GetAttribute("aria-orientation"));
        r.SetRect(track, new Rect(0, 0, 10, 100));

        // From the bottom: y=80 of 100 is 20% (unchanged), y=30 is 70%.
        TestKit.PointerDownAt(r, track, 5, 80);
        Assert.Empty(changes);
        TestKit.PointerMove(r, track, 5, 30);
        Assert.Equal(new double[] { 70 }, changes[^1]);
        TestKit.PointerUp(r, track, 5, 30);

        r.Focus(thumb);
        TestKit.Press(r, thumb, "ArrowDown");
        Assert.Equal(new double[] { 69 }, changes[^1]);
        TestKit.Press(r, thumb, "ArrowUp");
        Assert.Equal(new double[] { 70 }, changes[^1]);
    }

    [Fact]
    public void Inverted_slider_mirrors_the_pointer_axis()
    {
        var changes = new List<IReadOnlyList<double>>();
        using var r = TestRenderer.Render(MakeSlider(
            changes, defaultValue: new double[] { 20 }, inverted: true));
        Assert.Equal("true", RootOf(r).GetAttribute("data-inverted"));
        var track = Track(r);
        r.SetRect(track, new Rect(0, 0, 100, 10));

        // Inverted: the right edge is the minimum, so x=80 is 20% (unchanged), x=20 is 80%.
        TestKit.PointerDownAt(r, track, 80, 5);
        Assert.Empty(changes);
        TestKit.PointerMove(r, track, 20, 5);
        Assert.Equal(new double[] { 80 }, changes[^1]);
        TestKit.PointerUp(r, track, 20, 5);
    }

    [Fact]
    public void Rtl_dir_swaps_the_horizontal_arrows_and_mirrors_the_pointer()
    {
        var changes = new List<IReadOnlyList<double>>();
        using var r = TestRenderer.Render(MakeSlider(
            changes, defaultValue: new double[] { 20 }, dir: "rtl"));
        var track = Track(r);
        var thumb = Thumb(r);
        Assert.Equal("rtl", RootOf(r).GetAttribute("dir"));
        r.SetRect(track, new Rect(0, 0, 100, 10));
        r.Focus(thumb);

        TestKit.Press(r, thumb, "ArrowRight");
        Assert.Equal(new double[] { 19 }, changes[^1]);
        TestKit.Press(r, thumb, "ArrowLeft");
        Assert.Equal(new double[] { 20 }, changes[^1]);
        TestKit.Press(r, thumb, "ArrowUp");
        Assert.Equal(new double[] { 21 }, changes[^1]);

        // RTL pointer: the right edge is the minimum.
        TestKit.PointerDownAt(r, track, 80, 5);
        Assert.Equal(new double[] { 20 }, changes[^1]);
        TestKit.PointerMove(r, track, 20, 5);
        Assert.Equal(new double[] { 80 }, changes[^1]);
        TestKit.PointerUp(r, track, 20, 5);
    }

    [Fact]
    public void Disabled_blocks_keyboard_and_pointer_and_leaves_the_tab_order()
    {
        var changes = new List<IReadOnlyList<double>>();
        using var r = TestRenderer.Render(MakeSlider(
            changes, defaultValue: new double[] { 20 }, disabled: true));
        var track = Track(r);
        var thumb = Thumb(r);
        r.SetRect(track, new Rect(0, 0, 100, 10));

        Assert.True(RootOf(r).HasAttribute("data-disabled"));
        Assert.True(track.HasAttribute("data-disabled"));
        Assert.True(thumb.HasAttribute("data-disabled"));
        Assert.Equal("true", thumb.GetAttribute("aria-disabled"));
        Assert.Equal("-1", thumb.GetAttribute("tabindex"));
        Assert.True(r.Find("[data-slot=slider-hidden-input]").HasAttribute("disabled"));

        r.Focus(thumb);
        TestKit.Press(r, thumb, "ArrowRight");
        TestKit.End(r, thumb);
        TestKit.PointerDownAt(r, track, 60, 5);
        TestKit.PointerMove(r, track, 80, 5);
        TestKit.PointerUp(r, track, 80, 5);

        Assert.Empty(changes);
        Assert.Equal("20", thumb.GetAttribute("aria-valuenow"));
        Assert.False(thumb.HasAttribute("data-dragging"));
    }

    [Fact]
    public void Disabled_follows_its_signal()
    {
        var disabled = new Signal<bool>(false);
        var slider = MakeSlider(defaultValue: new double[] { 20 });
        slider.Disabled = disabled;
        using var r = TestRenderer.Render(slider);
        var thumb = Thumb(r);
        Assert.Equal("0", thumb.GetAttribute("tabindex"));

        disabled.Value = true;
        Assert.True(RootOf(r).HasAttribute("data-disabled"));
        Assert.Equal("true", thumb.GetAttribute("aria-disabled"));
        Assert.Equal("-1", thumb.GetAttribute("tabindex"));

        disabled.Value = false;
        Assert.False(RootOf(r).HasAttribute("data-disabled"));
        Assert.Null(thumb.GetAttribute("aria-disabled"));
        Assert.Equal("0", thumb.GetAttribute("tabindex"));
    }

    [Fact]
    public void Change_end_fires_on_blur_after_keyboard_changes_once()
    {
        var ends = new List<IReadOnlyList<double>>();
        using var r = TestRenderer.Render(MakeSlider(
            ends: ends, defaultValue: new double[] { 20 }));
        var thumb = Thumb(r);
        r.Focus(thumb);

        TestKit.Press(r, thumb, "ArrowRight");
        Assert.Empty(ends);

        r.Dispatch(thumb, new DomEvent("focusout"));
        Assert.Single(ends);
        Assert.Equal(new double[] { 21 }, ends[0]);

        r.Dispatch(thumb, new DomEvent("focusout"));
        Assert.Single(ends);
    }

    [Fact]
    public void Value_label_uses_the_custom_formatter_and_a_slot_overrides_it()
    {
        using (var r = TestRenderer.Render(MakeSlider(
            defaultValue: new double[] { 20, 80 },
            thumbCount: 2,
            formatter: (values, min, max) => values.Count + " thumbs between " + min + " and " + max)))
        {
            Assert.Equal("2 thumbs between 0 and 100", r.Find("[data-slot=slider-value-label]").Text);
        }

        using (var r = TestRenderer.Render(MakeSlider(
            defaultValue: new double[] { 20, 80 },
            thumbCount: 2)))
        {
            Assert.Equal("20, 80", r.Find("[data-slot=slider-value-label]").Text);
        }

        using (var r = TestRenderer.Render(MakeSlider(
            defaultValue: new double[] { 20 },
            valueLabelContent: new Slot(() => Text("custom")))))
        {
            Assert.Equal("custom", r.Find("[data-slot=slider-value-label]").Text);
        }
    }

    [Fact]
    public void Without_a_label_part_the_thumb_publishes_no_aria_labelledby()
    {
        using var r = TestRenderer.Render(MakeSlider(
            defaultValue: new double[] { 20 }, includeLabel: false));
        Assert.False(Thumb(r).HasAttribute("aria-labelledby"));
    }

    [Fact]
    public void Hidden_inputs_omit_the_name_attribute_when_name_is_null()
    {
        using var r = TestRenderer.Render(MakeSlider(
            defaultValue: new double[] { 10, 20 }, thumbCount: 2, name: null));
        var hidden = r.FindAll("[data-slot=slider-hidden-input]");
        Assert.Equal(2, hidden.Count);
        Assert.False(hidden[0].HasAttribute("name"));
        Assert.Equal("10", hidden[0].GetProperty("value"));
        Assert.Equal("20", hidden[1].GetProperty("value"));
    }

    [Fact]
    public void The_callers_attributes_land_on_the_root()
    {
        var slider = MakeSlider(defaultValue: new double[] { 20 });
        slider.Attributes = new Content[] { Attr("data-testid", "the-slider"), Class("custom") };
        using var r = TestRenderer.Render(slider);

        var root = r.Find("[data-testid=the-slider]");
        Assert.Equal("slider", root.GetAttribute("data-slot"));
        Assert.Equal("custom", root.GetAttribute("class"));
    }

    [Fact]
    public void Parts_outside_a_Slider_throw_the_context_error()
    {
        Assert.Throws<InvalidOperationException>(() =>
            TestRenderer.Render(new SliderTrack()));
        Assert.Throws<InvalidOperationException>(() =>
            TestRenderer.Render(new SliderThumb()));
        Assert.Throws<InvalidOperationException>(() =>
            TestRenderer.Render(new SliderRange()));
        Assert.Throws<InvalidOperationException>(() =>
            TestRenderer.Render(new SliderLabel()));
        Assert.Throws<InvalidOperationException>(() =>
            TestRenderer.Render(new SliderValueLabel()));
    }
}
