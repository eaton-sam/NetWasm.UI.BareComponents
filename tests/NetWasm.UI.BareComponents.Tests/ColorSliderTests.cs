using System;
using System.Collections.Generic;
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
/// Covers <see cref="ColorSlider"/> composed on <see cref="Slider"/>: markup/ARIA per channel
/// (bounds, formatted values), the channel gradient variable, pointer drags on track and thumb
/// with change-end, keyboard steps (arrows, Shift/Page page size, Home/End incl. the hue 360
/// wrap), every channel's mapping, vertical orientation, the controlled/uncontrolled triple
/// with callback-only-on-user-change, disabled, caller attributes, and outside-root throwing.
/// </summary>
public class ColorSliderTests
{
    private static ColorSlider MakeSlider(
        ColorChannel channel = ColorChannel.Hue,
        List<ColorValue>? changes = null,
        List<ColorValue>? ends = null,
        Signal<ColorValue>? value = null,
        ColorValue? defaultValue = null,
        string orientation = "horizontal",
        bool disabled = false,
        string? name = "channel",
        Action<ColorValue>? onValueChange = null,
        Func<ColorValue, string>? getValueLabel = null)
    {
        var label = new ColorSliderLabel { ChildContent = new Slot(() => Text("Channel")) };
        var range = new ColorSliderRange();
        var thumb = new ColorSliderThumb { Attributes = new Content[] { Attr("aria-label", "Channel") } };
        var trackChildren = new Content[] { range, thumb };
        var track = new ColorSliderTrack { ChildContent = new Slot(() => trackChildren) };
        var valueLabel = new ColorSliderValueLabel();
        var parts = new Content[] { label, track, valueLabel };
        return new ColorSlider
        {
            Channel = channel,
            Value = value,
            DefaultValue = defaultValue,
            OnValueChange = onValueChange ?? (changes is null ? null : new Action<ColorValue>(changes.Add)),
            OnChangeEnd = ends is null ? null : new Action<ColorValue>(ends.Add),
            Orientation = orientation,
            Disabled = disabled,
            Name = name,
            GetValueLabel = getValueLabel,
            ChildContent = new Slot(() => parts),
        };
    }

    // HSL channel reads drift by under a unit through the RGB byte round-trip.
    private static void AssertChannelClose(double expected, ColorValue color, ColorChannel channel) =>
        Assert.True(Math.Abs(expected - color.GetChannel(channel)) <= 1,
            $"Expected {channel} ~{expected}, got {color.GetChannel(channel)} ({color}).");

    private static TestElement Root(TestRenderer r) => r.Find("[data-slot=color-slider]");

    private static TestElement Track(TestRenderer r) => r.Find("[data-slot=color-slider-track]");

    private static TestElement Thumb(TestRenderer r) => r.Find("[data-slot=color-slider-thumb]");

    // 51/102/153 is hsl(210, 50%, 40%) at alpha 0.75: one color exercises every channel exactly.
    private static readonly ColorValue Steel = new(51, 102, 153, 0.75);

    [Fact]
    public void Renders_hue_parts_aria_gradient_and_value_label()
    {
        var changes = new List<ColorValue>();
        using var r = TestRenderer.Render(MakeSlider(defaultValue: new ColorValue(255, 0, 0), changes: changes));

        var root = Root(r);
        Assert.Equal("group", root.GetAttribute("role"));
        Assert.Equal("horizontal", root.GetAttribute("data-orientation"));
        Assert.Equal("hue", root.GetAttribute("data-channel"));
        Assert.Equal("0\u00B0", root.GetAttribute("data-channel-value"));
        Assert.Equal("#FF0000", root.GetAttribute("data-color"));
        Assert.False(root.HasAttribute("data-disabled"));
        Assert.False(root.HasAttribute("data-dragging"));

        Assert.Equal("Channel", r.Find("[data-slot=color-slider-label]").Text);
        Assert.Equal("color-slider-range", r.Find("[data-slot=color-slider-range]").GetAttribute("data-slot"));

        var trackStyle = Track(r).GetAttribute("style");
        Assert.Contains("--nwui-color-slider-gradient:linear-gradient(to right,rgb(255, 0, 0)", trackStyle);
        Assert.Contains("rgb(0, 255, 255)", trackStyle);
        Assert.False(Track(r).HasAttribute("data-dragging"));

        var thumb = Thumb(r);
        Assert.Equal("span", thumb.Tag);
        Assert.Equal("slider", thumb.GetAttribute("role"));
        Assert.Equal("0", thumb.GetAttribute("tabindex"));
        Assert.Equal("0", thumb.GetAttribute("aria-valuemin"));
        Assert.Equal("360", thumb.GetAttribute("aria-valuemax"));
        Assert.Equal("0", thumb.GetAttribute("aria-valuenow"));
        Assert.Equal("0\u00B0", thumb.GetAttribute("aria-valuetext"));
        Assert.Equal("hue", thumb.GetAttribute("data-channel"));
        Assert.Equal("0\u00B0", thumb.GetAttribute("data-channel-value"));
        Assert.Contains("--nwui-slider-thumb-position:0%", thumb.GetAttribute("style"));
        Assert.Equal(
            r.Find("[data-slot=color-slider-label]").GetAttribute("id"),
            thumb.GetAttribute("aria-labelledby"));

        Assert.Equal("0\u00B0", r.Find("[data-slot=color-slider-value-label]").Text);

        var rangeStyle = r.Find("[data-slot=color-slider-range]").GetAttribute("style");
        Assert.Contains("--nwui-slider-range-start:0%", rangeStyle);
        Assert.Contains("--nwui-slider-range-end:0%", rangeStyle);

        // The hidden form input is the composed slider's, folded into the root (see ColorSlider).
        var hidden = r.Find("[data-slot=slider-hidden-input]");
        Assert.Equal("hidden", hidden.GetAttribute("type"));
        Assert.Equal("channel", hidden.GetAttribute("name"));
        Assert.Equal("0", hidden.GetProperty("value"));

        Assert.Empty(changes);
    }

    [Theory]
    [InlineData(ColorChannel.Red, "0", "255", "51", "51")]
    [InlineData(ColorChannel.Green, "0", "255", "102", "102")]
    [InlineData(ColorChannel.Blue, "0", "255", "153", "153")]
    [InlineData(ColorChannel.Hue, "0", "360", "210", "210\u00B0")]
    [InlineData(ColorChannel.Saturation, "0", "100", "50", "50%")]
    [InlineData(ColorChannel.Lightness, "0", "100", "40", "40%")]
    [InlineData(ColorChannel.Alpha, "0", "100", "75", "75%")]
    public void Every_channel_publishes_its_bounds_now_and_text(ColorChannel channel, string min, string max, string now, string text)
    {
        using var r = TestRenderer.Render(MakeSlider(channel, defaultValue: Steel));

        var thumb = Thumb(r);
        Assert.Equal(min, thumb.GetAttribute("aria-valuemin"));
        Assert.Equal(max, thumb.GetAttribute("aria-valuemax"));
        Assert.Equal(now, thumb.GetAttribute("aria-valuenow"));
        Assert.Equal(text, thumb.GetAttribute("aria-valuetext"));
        Assert.Equal(text, r.Find("[data-slot=color-slider-value-label]").Text);
        Assert.Equal(channel == ColorChannel.Red ? "red" : channel == ColorChannel.Green ? "green" : channel == ColorChannel.Blue ? "blue" : channel == ColorChannel.Hue ? "hue" : channel == ColorChannel.Saturation ? "saturation" : channel == ColorChannel.Lightness ? "lightness" : "alpha",
            Root(r).GetAttribute("data-channel"));
    }

    [Theory]
    [InlineData(ColorChannel.Red, 52)]
    [InlineData(ColorChannel.Green, 103)]
    [InlineData(ColorChannel.Blue, 154)]
    [InlineData(ColorChannel.Hue, 211)]
    [InlineData(ColorChannel.Saturation, 51)]
    [InlineData(ColorChannel.Lightness, 41)]
    [InlineData(ColorChannel.Alpha, 76)]
    public void ArrowRight_steps_every_channel_by_one_displayed_unit(ColorChannel channel, double expected)
    {
        var changes = new List<ColorValue>();
        using var r = TestRenderer.Render(MakeSlider(channel, changes, defaultValue: Steel));
        var thumb = Thumb(r);
        r.Focus(thumb);

        TestKit.Press(r, thumb, "ArrowRight");

        Assert.Single(changes);
        AssertChannelClose(expected, changes[0], channel);
        // The other channels of the steel color survive HSL-channel edits.
        if (channel == ColorChannel.Saturation || channel == ColorChannel.Lightness || channel == ColorChannel.Hue)
        {
            Assert.True(Math.Abs(0.75 - changes[0].Alpha) < 0.001);
        }
    }

    [Fact]
    public void Keyboard_arrows_page_home_and_end_step_the_hue_channel()
    {
        var changes = new List<ColorValue>();
        using var r = TestRenderer.Render(MakeSlider(defaultValue: new Hsl(30, 50, 50).ToColorValue(), changes: changes));
        var thumb = Thumb(r);
        r.Focus(thumb);

        TestKit.Press(r, thumb, "ArrowRight");
        AssertChannelClose(31, changes[^1], ColorChannel.Hue);

        TestKit.Press(r, thumb, "ArrowUp");
        AssertChannelClose(32, changes[^1], ColorChannel.Hue);

        TestKit.Press(r, thumb, "ArrowDown");
        AssertChannelClose(31, changes[^1], ColorChannel.Hue);

        // Shift/Page are a tenth of the 0..360 range (36 degrees) on the composed slider.
        TestKit.Press(r, thumb, "ArrowRight", EventModifiers.Shift);
        AssertChannelClose(67, changes[^1], ColorChannel.Hue);

        TestKit.Press(r, thumb, "PageDown");
        AssertChannelClose(31, changes[^1], ColorChannel.Hue);

        TestKit.Home(r, thumb);
        AssertChannelClose(0, changes[^1], ColorChannel.Hue);

        TestKit.Press(r, thumb, "ArrowRight");
        AssertChannelClose(1, changes[^1], ColorChannel.Hue);

        // End goes to the hue maximum 360, which wraps to 0 when stored on a color (see ColorSlider).
        TestKit.End(r, thumb);
        AssertChannelClose(0, changes[^1], ColorChannel.Hue);
        Assert.Equal("0", r.Find("[data-slot=slider-hidden-input]").GetProperty("value"));
    }

    [Fact]
    public void Pointer_drag_on_the_track_moves_the_thumb_and_fires_change_end()
    {
        var changes = new List<ColorValue>();
        var ends = new List<ColorValue>();
        using var r = TestRenderer.Render(MakeSlider(
            changes: changes, ends: ends, defaultValue: new Hsl(0, 100, 50).ToColorValue()));
        var track = Track(r);
        var thumb = Thumb(r);
        r.SetRect(track, new Rect(0, 0, 360, 10));

        TestKit.PointerDownAt(r, track, 60, 5);
        AssertChannelClose(60, changes[^1], ColorChannel.Hue);
        Assert.True(Root(r).HasAttribute("data-dragging"));
        Assert.True(track.HasAttribute("data-dragging"));
        Assert.True(thumb.HasAttribute("data-dragging"));

        TestKit.PointerMove(r, track, 90, 5);
        AssertChannelClose(90, changes[^1], ColorChannel.Hue);
        Assert.Equal(2, changes.Count);

        TestKit.PointerUp(r, track, 90, 5);
        Assert.False(Root(r).HasAttribute("data-dragging"));
        Assert.False(track.HasAttribute("data-dragging"));
        Assert.False(thumb.HasAttribute("data-dragging"));
        Assert.Single(ends);
        AssertChannelClose(90, ends[0], ColorChannel.Hue);

        // Moving without a press does nothing.
        TestKit.PointerMove(r, track, 10, 5);
        Assert.Equal(2, changes.Count);
    }

    [Fact]
    public void Pointer_drag_on_the_thumb_clamps_at_the_channel_edge()
    {
        var changes = new List<ColorValue>();
        using var r = TestRenderer.Render(MakeSlider(
            ColorChannel.Saturation, changes, defaultValue: Steel));
        var track = Track(r);
        var thumb = Thumb(r);
        r.SetRect(track, new Rect(0, 0, 100, 10));

        TestKit.PointerDownAt(r, thumb, 80, 5);
        AssertChannelClose(80, changes[^1], ColorChannel.Saturation);

        TestKit.PointerMove(r, thumb, 250, 5);
        AssertChannelClose(100, changes[^1], ColorChannel.Saturation);

        TestKit.PointerUp(r, thumb, 250, 5);
        Assert.False(thumb.HasAttribute("data-dragging"));
    }

    [Fact]
    public void Vertical_slider_drags_on_y_and_paints_upward()
    {
        var changes = new List<ColorValue>();
        using var r = TestRenderer.Render(MakeSlider(
            ColorChannel.Saturation, changes, defaultValue: Steel, orientation: "vertical"));
        var track = Track(r);
        Assert.Equal("vertical", Root(r).GetAttribute("data-orientation"));
        Assert.Equal("vertical", Thumb(r).GetAttribute("aria-orientation"));
        Assert.Contains("linear-gradient(to top,", Track(r).GetAttribute("style"));
        r.SetRect(track, new Rect(0, 0, 10, 100));

        // From the bottom: y=50 of 100 is 50% (unchanged), y=20 is 80%.
        TestKit.PointerDownAt(r, track, 5, 50);
        Assert.Empty(changes);
        TestKit.PointerMove(r, track, 5, 20);
        AssertChannelClose(80, changes[^1], ColorChannel.Saturation);
        TestKit.PointerUp(r, track, 5, 20);
    }

    [Fact]
    public void Controlled_value_is_owned_by_the_caller_and_callbacks_fire_only_for_user_changes()
    {
        var value = new Signal<ColorValue>(Steel);
        var changes = new List<ColorValue>();
        var writeBack = false;
        using var r = TestRenderer.Render(MakeSlider(
            ColorChannel.Saturation,
            value: value,
            onValueChange: next =>
            {
                changes.Add(next);
                if (writeBack) value.Value = next;
            }));
        var thumb = Thumb(r);
        r.Focus(thumb);

        // Rejected controlled change: callback fires, caller's value and thumb stay.
        TestKit.Press(r, thumb, "ArrowRight");
        Assert.Single(changes);
        AssertChannelClose(51, changes[0], ColorChannel.Saturation);
        Assert.Equal(Steel, value.Peek());
        Assert.Equal("50", thumb.GetAttribute("aria-valuenow"));

        // The caller writing the signal is not a user change: no callback, thumb follows.
        value.Value = new ColorValue(20, 80, 140, 0.75);
        Assert.Single(changes);
        Assert.Equal("75", thumb.GetAttribute("aria-valuenow"));

        writeBack = true;
        TestKit.Press(r, thumb, "ArrowRight");
        Assert.Equal(2, changes.Count);
        AssertChannelClose(76, value.Peek(), ColorChannel.Saturation);
    }

    [Fact]
    public void Lightness_and_alpha_tracks_publish_their_gradients()
    {
        using (var r = TestRenderer.Render(MakeSlider(ColorChannel.Lightness, defaultValue: Steel)))
        {
            var style = Track(r).GetAttribute("style");
            Assert.Contains("--nwui-color-slider-gradient:linear-gradient(to right,rgb(0, 0, 0)", style);
            Assert.Contains("rgb(255, 255, 255)", style);
        }

        using (var r = TestRenderer.Render(MakeSlider(ColorChannel.Alpha, defaultValue: Steel)))
        {
            var style = Track(r).GetAttribute("style");
            Assert.Contains("rgba(51, 102, 153, 0)", style);
            Assert.Contains("rgb(51, 102, 153)", style);
        }
    }

    [Fact]
    public void Change_end_fires_on_blur_after_keyboard_changes_once()
    {
        var ends = new List<ColorValue>();
        using var r = TestRenderer.Render(MakeSlider(ends: ends, defaultValue: new Hsl(30, 50, 50).ToColorValue()));
        var thumb = Thumb(r);
        r.Focus(thumb);

        TestKit.Press(r, thumb, "ArrowRight");
        Assert.Empty(ends);

        r.Dispatch(thumb, new DomEvent("focusout"));
        Assert.Single(ends);
        AssertChannelClose(31, ends[0], ColorChannel.Hue);

        r.Dispatch(thumb, new DomEvent("focusout"));
        Assert.Single(ends);
    }

    [Fact]
    public void Disabled_blocks_keyboard_and_pointer_and_leaves_the_tab_order()
    {
        var changes = new List<ColorValue>();
        using var r = TestRenderer.Render(MakeSlider(changes: changes, disabled: true));
        var track = Track(r);
        var thumb = Thumb(r);
        r.SetRect(track, new Rect(0, 0, 360, 10));

        Assert.True(Root(r).HasAttribute("data-disabled"));
        Assert.True(track.HasAttribute("data-disabled"));
        Assert.True(thumb.HasAttribute("data-disabled"));
        Assert.Equal("-1", thumb.GetAttribute("tabindex"));
        Assert.True(r.Find("[data-slot=slider-hidden-input]").HasAttribute("disabled"));

        r.Focus(thumb);
        TestKit.Press(r, thumb, "ArrowRight");
        TestKit.PointerDownAt(r, track, 60, 5);
        TestKit.PointerMove(r, track, 90, 5);
        TestKit.PointerUp(r, track, 90, 5);

        Assert.Empty(changes);
        Assert.False(thumb.HasAttribute("data-dragging"));
    }

    [Fact]
    public void The_callers_attributes_land_on_the_root()
    {
        var slider = MakeSlider();
        slider.Attributes = new Content[] { Attr("data-testid", "the-color-slider"), Attr("class", "custom") };
        using var r = TestRenderer.Render(slider);

        var root = r.Find("[data-testid=the-color-slider]");
        Assert.Equal("color-slider", root.GetAttribute("data-slot"));
        Assert.Equal("custom", root.GetAttribute("class"));
        Assert.Equal("hue", root.GetAttribute("data-channel"));
    }

    [Fact]
    public void Custom_value_label_formatter_drives_the_thumb_text_and_value_label()
    {
        var changes = new List<ColorValue>();
        using var r = TestRenderer.Render(MakeSlider(
            changes: changes,
            defaultValue: Steel,
            getValueLabel: color => "hue " + ColorValue.FormatInt(ColorValue.RoundToInt(color.GetChannel(ColorChannel.Hue)))));
        var thumb = Thumb(r);

        Assert.Equal("hue 210", thumb.GetAttribute("aria-valuetext"));
        Assert.Equal("hue 210", r.Find("[data-slot=color-slider-value-label]").Text);
        // data-channel-value stays the raw formatted channel value.
        Assert.Equal("210\u00B0", thumb.GetAttribute("data-channel-value"));

        r.Focus(thumb);
        TestKit.Press(r, thumb, "ArrowRight");
        AssertChannelClose(211, changes[^1], ColorChannel.Hue);
        Assert.Equal("hue 211", thumb.GetAttribute("aria-valuetext"));
        Assert.Equal("hue 211", r.Find("[data-slot=color-slider-value-label]").Text);
    }

    [Fact]
    public void Bound_to_an_ancestor_color_state_a_slider_without_a_value_edits_the_ancestor_color()
    {
        var outerChanges = new List<ColorValue>();
        var innerChanges = new List<ColorValue>();
        var state = new ColorState(new Controllable<ColorValue>(null, Steel), outerChanges.Add, false);
        var slider = MakeSlider(ColorChannel.Saturation, onValueChange: innerChanges.Add);
        var harness = new ColorStateHarness { State = state, ChildContent = new Slot(() => slider) };
        using var r = TestRenderer.Render(harness);
        var thumb = Thumb(r);
        r.Focus(thumb);

        // No Value of its own: the slider reads the ancestor color and writes through it
        // (uncontrolled ancestor, so its signal moves), firing both callbacks.
        TestKit.Press(r, thumb, "ArrowRight");
        Assert.Single(outerChanges);
        Assert.Single(innerChanges);
        AssertChannelClose(51, outerChanges[0], ColorChannel.Saturation);
        AssertChannelClose(51, state.Peek(), ColorChannel.Saturation);
        Assert.Equal("51", thumb.GetAttribute("aria-valuenow"));
    }

    [Fact]
    public void Parts_outside_a_ColorSlider_throw_the_context_error()
    {
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new ColorSliderLabel()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new ColorSliderTrack()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new ColorSliderRange()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new ColorSliderThumb()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new ColorSliderValueLabel()));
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
