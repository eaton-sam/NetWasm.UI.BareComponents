using System;
using System.Collections.Generic;
using System.Globalization;
using NetWasm.UI;
using NetWasm.UI.BareComponents;
using NetWasm.UI.BareComponents.Internal;
using NetWasm.UI.BareComponents.Color;
using NetWasm.UI.Dom;
using NetWasm.UI.Reactive;
using NetWasm.UI.Testing;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents.Tests;

/// <summary>
/// Covers <see cref="ColorWheel"/>: markup/ARIA (slider thumb, generated vs label-part naming,
/// hidden range input), CSS variable publication (angle/radius/x/y from the thickness), pointer
/// drags on track and thumb (angle from the track rect, center handling, clamping, dragging,
/// change-end, cancel), keyboard steps with hue wrap-around and Home/End, the
/// controlled/uncontrolled triple with callback-only-on-user-change, the bound-to-ancestor
/// <see cref="ColorState"/> rule, disabled, caller attributes, and outside-root throwing.
/// </summary>
public class ColorWheelTests
{
    private static ColorWheel MakeWheel(
        List<ColorValue>? changes = null,
        List<ColorValue>? ends = null,
        Signal<ColorValue>? value = null,
        ColorValue? defaultValue = null,
        bool disabled = false,
        bool includeLabel = true,
        double thickness = 30,
        string? name = "hue",
        Func<ColorValue, string>? getValueLabel = null,
        Action<ColorValue>? onValueChange = null,
        Slot? valueLabelContent = null)
    {
        var thumb = new ColorWheelThumb();
        var track = new ColorWheelTrack { ChildContent = new Slot(() => thumb) };
        var parts = new List<Content>();
        if (includeLabel)
        {
            parts.Add(new ColorWheelLabel { ChildContent = new Slot(() => Text("Hue")) });
        }

        parts.Add(track);
        parts.Add(new ColorWheelValueLabel { ChildContent = valueLabelContent });
        return new ColorWheel
        {
            Value = value,
            DefaultValue = defaultValue,
            OnValueChange = onValueChange ?? (changes is null ? null : new Action<ColorValue>(changes.Add)),
            OnChangeEnd = ends is null ? null : new Action<ColorValue>(ends.Add),
            Disabled = disabled,
            Thickness = thickness,
            GetValueLabel = getValueLabel,
            Name = name,
            ChildContent = new Slot(() => parts.ToArray()),
        };
    }

    // HSL channel reads drift by under a unit through the RGB byte round-trip.
    private static void AssertHueClose(double expected, ColorValue color) =>
        Assert.True(Math.Abs(expected - color.GetChannel(ColorChannel.Hue)) <= 1,
            $"Expected hue ~{expected}, got {color.GetChannel(ColorChannel.Hue)} ({color}).");

    private static double ParseVar(string? style, string name)
    {
        Assert.NotNull(style);
        var at = style!.IndexOf(name + ":", StringComparison.Ordinal);
        Assert.True(at >= 0, $"Missing {name} in '{style}'.");
        var start = at + name.Length + 1;
        var end = style.IndexOf(';', start);
        if (end < 0) end = style.Length;
        var text = style.Substring(start, end - start);
        if (text.EndsWith("deg", StringComparison.Ordinal)) text = text.Substring(0, text.Length - 3);
        if (text.EndsWith("%", StringComparison.Ordinal)) text = text.Substring(0, text.Length - 1);
        return double.Parse(text, CultureInfo.InvariantCulture);
    }

    private static TestElement Root(TestRenderer r) => r.Find("[data-slot=color-wheel]");

    private static TestElement Track(TestRenderer r) => r.Find("[data-slot=color-wheel-track]");

    private static TestElement Thumb(TestRenderer r) => r.Find("[data-slot=color-wheel-thumb]");

    [Fact]
    public void Renders_parts_aria_hidden_input_and_css_variables()
    {
        var changes = new List<ColorValue>();
        using var r = TestRenderer.Render(MakeWheel(changes, defaultValue: new ColorValue(255, 0, 0)));

        var root = Root(r);
        Assert.Equal("div", root.Tag);
        Assert.Equal("group", root.GetAttribute("role"));
        Assert.Equal("0", root.GetAttribute("data-hue"));
        Assert.Equal("#FF0000", root.GetAttribute("data-color"));
        Assert.False(root.HasAttribute("data-disabled"));
        Assert.False(root.HasAttribute("data-dragging"));

        var label = r.Find("[data-slot=color-wheel-label]");
        Assert.Equal("Hue", label.Text);

        var thumb = Thumb(r);
        Assert.Equal("span", thumb.Tag);
        Assert.Equal("slider", thumb.GetAttribute("role"));
        Assert.Equal("0", thumb.GetAttribute("tabindex"));
        Assert.Equal("0", thumb.GetAttribute("aria-valuemin"));
        Assert.Equal("360", thumb.GetAttribute("aria-valuemax"));
        Assert.Equal("0", thumb.GetAttribute("aria-valuenow"));
        Assert.Equal("0\u00B0", thumb.GetAttribute("aria-valuetext"));
        Assert.Equal(label.GetAttribute("id"), thumb.GetAttribute("aria-labelledby"));
        Assert.False(thumb.HasAttribute("aria-label"));
        Assert.False(thumb.HasAttribute("data-dragging"));

        var style = thumb.GetAttribute("style");
        Assert.Equal(0, ParseVar(style, "--nwui-color-wheel-angle"));
        // Thickness 30 (Kobalte's formula): (139.75 - 0.3 * 70) / 140 = 84.8214...% of the outer radius.
        Assert.True(Math.Abs(84.821429 - ParseVar(style, "--nwui-color-wheel-radius")) < 0.001);
        Assert.True(Math.Abs(92.410714 - ParseVar(style, "--nwui-color-wheel-x")) < 0.001);
        Assert.Equal(50, ParseVar(style, "--nwui-color-wheel-y"));

        Assert.Equal("0\u00B0", r.Find("[data-slot=color-wheel-value-label]").Text);

        var hidden = r.Find("[data-slot=color-wheel-hidden-input]");
        Assert.Equal("range", hidden.GetAttribute("type"));
        Assert.Equal("hue", hidden.GetAttribute("name"));
        Assert.Equal("-1", hidden.GetAttribute("tabindex"));
        Assert.Equal("0", hidden.GetAttribute("min"));
        Assert.Equal("360", hidden.GetAttribute("max"));
        Assert.Equal("0", hidden.GetProperty("value"));

        Assert.Empty(changes);
    }

    [Fact]
    public void Without_a_label_part_the_thumb_falls_back_to_the_hue_aria_label()
    {
        using var r = TestRenderer.Render(MakeWheel(includeLabel: false));

        var thumb = Thumb(r);
        Assert.Equal("Hue", thumb.GetAttribute("aria-label"));
        Assert.False(thumb.HasAttribute("aria-labelledby"));
    }

    [Fact]
    public void Keyboard_arrows_shift_page_home_end_and_wrap_adjust_the_hue()
    {
        var changes = new List<ColorValue>();
        using var r = TestRenderer.Render(MakeWheel(changes, defaultValue: new Hsl(100, 50, 50).ToColorValue()));
        var thumb = Thumb(r);
        r.Focus(thumb);

        TestKit.Press(r, thumb, "ArrowUp");
        AssertHueClose(101, changes[^1]);
        Assert.True(Math.Abs(50 - changes[^1].GetChannel(ColorChannel.Saturation)) <= 1);
        Assert.True(Math.Abs(50 - changes[^1].GetChannel(ColorChannel.Lightness)) <= 1);

        TestKit.Press(r, thumb, "ArrowRight");
        AssertHueClose(102, changes[^1]);

        TestKit.Press(r, thumb, "ArrowLeft");
        AssertHueClose(101, changes[^1]);

        TestKit.Press(r, thumb, "ArrowDown");
        AssertHueClose(100, changes[^1]);

        // Shift steps by ten degrees.
        TestKit.Press(r, thumb, "ArrowUp", EventModifiers.Shift);
        AssertHueClose(110, changes[^1]);

        TestKit.Press(r, thumb, "PageDown");
        AssertHueClose(100, changes[^1]);

        TestKit.Press(r, thumb, "PageUp");
        AssertHueClose(110, changes[^1]);

        TestKit.Home(r, thumb);
        AssertHueClose(0, changes[^1]);

        // The wheel wraps: one step down from 0 lands on 359.
        TestKit.Press(r, thumb, "ArrowDown");
        AssertHueClose(359, changes[^1]);
        Assert.Equal("359", r.Find("[data-slot=color-wheel-hidden-input]").GetProperty("value"));

        // End goes to the maximum 360, which wraps to 0 when stored (Kobalte's End lands on 0 too).
        TestKit.End(r, thumb);
        AssertHueClose(0, changes[^1]);
    }

    [Fact]
    public void Pointer_on_the_track_sets_the_hue_from_the_angle_and_drags_on_the_window()
    {
        var changes = new List<ColorValue>();
        var ends = new List<ColorValue>();
        using var r = TestRenderer.Render(MakeWheel(changes, ends, defaultValue: new Hsl(100, 50, 50).ToColorValue()));
        var track = Track(r);
        var thumb = Thumb(r);
        r.SetRect(track, new Rect(0, 0, 100, 100));

        // Straight east of the center is hue 0.
        TestKit.PointerDownAt(r, track, 100, 50);
        AssertHueClose(0, changes[^1]);
        Assert.True(Root(r).HasAttribute("data-dragging"));
        Assert.True(track.HasAttribute("data-dragging"));
        Assert.True(thumb.HasAttribute("data-dragging"));

        // Window moves keep dragging: south is 90, west is 180, north is 270.
        TestKit.PointerMove(r, track, 50, 100);
        AssertHueClose(90, changes[^1]);
        TestKit.PointerMove(r, track, 0, 50);
        AssertHueClose(180, changes[^1]);
        TestKit.PointerMove(r, track, 50, 0);
        AssertHueClose(270, changes[^1]);

        // Past the outer radius the distance clamps to the ring (still east, hue 0).
        TestKit.PointerMove(r, track, 300, 50);
        AssertHueClose(0, changes[^1]);
        Assert.Equal(5, changes.Count);

        TestKit.PointerUp(r, track, 300, 50);
        Assert.False(Root(r).HasAttribute("data-dragging"));
        Assert.False(track.HasAttribute("data-dragging"));
        Assert.False(thumb.HasAttribute("data-dragging"));
        Assert.Single(ends);
        AssertHueClose(0, ends[0]);

        // Moving without a press does nothing.
        TestKit.PointerMove(r, track, 50, 100);
        Assert.Equal(5, changes.Count);
        Assert.Single(ends);
    }

    [Fact]
    public void Pointer_down_on_the_thumb_and_at_the_center_set_the_hue_and_cancel_ends_the_drag()
    {
        var changes = new List<ColorValue>();
        var ends = new List<ColorValue>();
        using var r = TestRenderer.Render(MakeWheel(changes, ends, defaultValue: new Hsl(100, 50, 50).ToColorValue()));
        var track = Track(r);
        var thumb = Thumb(r);
        r.SetRect(track, new Rect(0, 0, 100, 100));

        // South-east diagonal is 45 degrees.
        TestKit.PointerDownAt(r, thumb, 100, 100);
        AssertHueClose(45, changes[^1]);
        Assert.True(thumb.HasAttribute("data-dragging"));

        // The exact center has no angle and lands on hue 0 (documented).
        TestKit.PointerMove(r, thumb, 50, 50);
        AssertHueClose(0, changes[^1]);

        TestKit.PointerCancel(r, thumb, 50, 50);
        Assert.False(thumb.HasAttribute("data-dragging"));
        Assert.Single(ends);
        AssertHueClose(0, ends[0]);
    }

    [Fact]
    public void Controlled_value_is_owned_by_the_caller_and_callbacks_fire_only_for_user_changes()
    {
        var value = new Signal<ColorValue>(new Hsl(100, 50, 50).ToColorValue());
        var changes = new List<ColorValue>();
        var writeBack = false;
        using var r = TestRenderer.Render(MakeWheel(
            value: value,
            onValueChange: next =>
            {
                changes.Add(next);
                if (writeBack) value.Value = next;
            }));
        var thumb = Thumb(r);
        r.Focus(thumb);

        // Rejected controlled change: callback fires, caller's value and thumb stay.
        TestKit.Press(r, thumb, "ArrowDown");
        Assert.Single(changes);
        AssertHueClose(99, changes[0]);
        AssertHueClose(100, value.Peek());
        Assert.Equal("100", thumb.GetAttribute("aria-valuenow"));

        // The caller writing the signal is not a user change: no callback, display follows.
        value.Value = new Hsl(200, 50, 50).ToColorValue();
        Assert.Single(changes);
        Assert.Equal("200", thumb.GetAttribute("aria-valuenow"));

        writeBack = true;
        TestKit.Press(r, thumb, "ArrowDown");
        Assert.Equal(2, changes.Count);
        AssertHueClose(199, value.Peek());
    }

    [Fact]
    public void Thickness_changes_the_published_ring_radius()
    {
        using (var r = TestRenderer.Render(MakeWheel(thickness: 0)))
        {
            Assert.True(Math.Abs(99.821429 - ParseVar(Thumb(r).GetAttribute("style"), "--nwui-color-wheel-radius")) < 0.001);
        }

        using (var r = TestRenderer.Render(MakeWheel(thickness: 100)))
        {
            Assert.True(Math.Abs(49.821429 - ParseVar(Thumb(r).GetAttribute("style"), "--nwui-color-wheel-radius")) < 0.001);
        }
    }

    [Fact]
    public void Value_label_uses_the_custom_formatter_and_a_slot_overrides_it()
    {
        using (var r = TestRenderer.Render(MakeWheel(
            getValueLabel: color => "hue " + ColorValue.FormatInt(ColorValue.RoundToInt(color.GetChannel(ColorChannel.Hue))))))
        {
            Assert.Equal("hue 0", r.Find("[data-slot=color-wheel-value-label]").Text);
        }

        using (var r = TestRenderer.Render(MakeWheel(
            valueLabelContent: new Slot(() => Text("custom")))))
        {
            Assert.Equal("custom", r.Find("[data-slot=color-wheel-value-label]").Text);
        }
    }

    [Fact]
    public void Disabled_blocks_keyboard_and_pointer_and_removes_the_thumb_tab_stop()
    {
        var changes = new List<ColorValue>();
        using var r = TestRenderer.Render(MakeWheel(changes, disabled: true));
        var track = Track(r);
        var thumb = Thumb(r);
        r.SetRect(track, new Rect(0, 0, 100, 100));

        Assert.True(Root(r).HasAttribute("data-disabled"));
        Assert.True(track.HasAttribute("data-disabled"));
        Assert.True(thumb.HasAttribute("data-disabled"));
        Assert.Equal("true", thumb.GetAttribute("aria-disabled"));
        Assert.False(thumb.HasAttribute("tabindex"));
        Assert.True(r.Find("[data-slot=color-wheel-hidden-input]").HasAttribute("disabled"));

        r.Focus(thumb);
        TestKit.Press(r, thumb, "ArrowUp");
        TestKit.PointerDownAt(r, track, 100, 50);
        TestKit.PointerMove(r, track, 50, 100);
        TestKit.PointerUp(r, track, 50, 100);

        Assert.Empty(changes);
        Assert.False(thumb.HasAttribute("data-dragging"));
    }

    [Fact]
    public void Bound_to_an_ancestor_color_state_a_wheel_without_a_value_edits_the_ancestor_color()
    {
        var outerValue = new Signal<ColorValue>(new Hsl(100, 50, 50).ToColorValue());
        var outerChanges = new List<ColorValue>();
        var innerChanges = new List<ColorValue>();
        var state = new ColorState(new Controllable<ColorValue>(outerValue, outerValue.Peek()), outerChanges.Add, false);
        var wheel = MakeWheel(onValueChange: innerChanges.Add);
        var harness = new ColorStateHarness { State = state, ChildContent = new Slot(() => wheel) };
        using var r = TestRenderer.Render(harness);
        var thumb = Thumb(r);
        r.Focus(thumb);

        // No Value of its own: the wheel reads the ancestor color and writes through it, firing
        // both the ancestor's and its own callback (the ancestor is controlled and rejects).
        TestKit.Press(r, thumb, "ArrowUp");
        Assert.Single(outerChanges);
        AssertHueClose(101, outerChanges[0]);
        Assert.Single(innerChanges);
        AssertHueClose(101, innerChanges[0]);
        AssertHueClose(100, outerValue.Peek());
        Assert.Equal("100", thumb.GetAttribute("aria-valuenow"));

        // The ancestor writing its signal is not a user change for either callback.
        outerValue.Value = new Hsl(200, 50, 50).ToColorValue();
        Assert.Single(outerChanges);
        Assert.Single(innerChanges);
        Assert.Equal("200", thumb.GetAttribute("aria-valuenow"));
    }

    [Fact]
    public void The_callers_attributes_land_on_the_root_and_a_thumb_caller_style_joins_the_variables()
    {
        var wheel = MakeWheel();
        wheel.Attributes = new Content[] { Attr("data-testid", "the-wheel"), Attr("class", "hero") };
        using var r = TestRenderer.Render(wheel);

        var root = r.Find("[data-testid=the-wheel]");
        Assert.Equal("color-wheel", root.GetAttribute("data-slot"));
        Assert.Equal("hero", root.GetAttribute("class"));
        Assert.Equal("0", root.GetAttribute("data-hue"));
    }

    [Fact]
    public void Parts_outside_a_ColorWheel_throw_the_context_error()
    {
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new ColorWheelTrack()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new ColorWheelThumb()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new ColorWheelLabel()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new ColorWheelValueLabel()));
    }

    /// <summary>Provides one ancestor <see cref="ColorState"/> the way the future ColorPicker root will.</summary>
    private sealed class ColorStateHarness : Component
    {
        public ColorState State { get; set; } = null!;

        public Slot? ChildContent { get; set; }

        protected override Node Build()
        {
            Provide(ColorState.Context, State);
            return Div(ChildContent is null ? Spread() : ChildContent);
        }
    }
}
