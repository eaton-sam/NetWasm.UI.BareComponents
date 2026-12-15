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
/// Covers <see cref="ColorArea"/>: markup/ARIA (slider thumb, generated label vs label
/// part, hidden range inputs), CSS variable publication (thumb x/y percents, hue), pointer
/// drags on the background and thumb with the background rect (clamping, data-dragging,
/// change-end), keyboard steps (arrows, Shift, Page, Home/End), the controlled/uncontrolled
/// triple with callback-only-on-user-change, custom axis channels, disabled, caller
/// attributes, and outside-root throwing.
/// </summary>
public class ColorAreaTests
{
    private static ColorArea MakeArea(
        List<ColorValue>? changes = null,
        List<ColorValue>? ends = null,
        Signal<ColorValue>? value = null,
        ColorValue? defaultValue = null,
        bool disabled = false,
        bool includeLabel = true,
        ColorChannel xChannel = ColorChannel.Saturation,
        ColorChannel yChannel = ColorChannel.Lightness,
        string? name = null,
        string? xName = "sat",
        string? yName = "light",
        Action<ColorValue>? onValueChange = null)
    {
        var thumb = new ColorAreaThumb();
        var background = new ColorAreaBackground { ChildContent = new Slot(() => thumb) };
        var parts = new List<Content>();
        if (includeLabel)
        {
            parts.Add(new ColorAreaLabel { ChildContent = new Slot(() => Text("Color")) });
        }

        parts.Add(background);
        return new ColorArea
        {
            Value = value,
            DefaultValue = defaultValue,
            OnValueChange = onValueChange ?? (changes is null ? null : new Action<ColorValue>(changes.Add)),
            OnChangeEnd = ends is null ? null : new Action<ColorValue>(ends.Add),
            Disabled = disabled,
            XChannel = xChannel,
            YChannel = yChannel,
            Name = name,
            XName = xName,
            YName = yName,
            ChildContent = new Slot(() => parts.ToArray()),
        };
    }

    // HSL channel reads drift by under a unit through the RGB byte round-trip.
    private static void AssertChannelClose(double expected, ColorValue color, ColorChannel channel) =>
        Assert.True(Math.Abs(expected - color.GetChannel(channel)) <= 1,
            $"Expected {channel} ~{expected}, got {color.GetChannel(channel)} ({color}).");

    private static double ParseVar(string? style, string name)
    {
        Assert.NotNull(style);
        var at = style!.IndexOf(name + ":", StringComparison.Ordinal);
        Assert.True(at >= 0, $"Missing {name} in '{style}'.");
        var start = at + name.Length + 1;
        var end = style.IndexOf(';', start);
        if (end < 0) end = style.Length;
        var text = style.Substring(start, end - start).TrimEnd('%').TrimEnd("deg".ToCharArray());
        // TrimEnd with a char array would also eat a trailing 'e'/'g' from a plain number only
        // when present; percents/deg suffixes are the only suffixes published.
        if (text.EndsWith("deg", StringComparison.Ordinal)) text = text.Substring(0, text.Length - 3);
        return double.Parse(text, CultureInfo.InvariantCulture);
    }

    private static TestElement Root(TestRenderer r) => r.Find("[data-slot=color-area]");

    private static TestElement Background(TestRenderer r) => r.Find("[data-slot=color-area-background]");

    private static TestElement Thumb(TestRenderer r) => r.Find("[data-slot=color-area-thumb]");

    [Fact]
    public void Renders_parts_aria_hidden_inputs_and_css_variables()
    {
        var changes = new List<ColorValue>();
        using var r = TestRenderer.Render(MakeArea(changes, defaultValue: new ColorValue(255, 0, 0)));

        var root = Root(r);
        Assert.Equal("div", root.Tag);
        Assert.Equal("group", root.GetAttribute("role"));
        Assert.Equal("saturation", root.GetAttribute("data-x-channel"));
        Assert.Equal("lightness", root.GetAttribute("data-y-channel"));
        Assert.Equal("#FF0000", root.GetAttribute("data-color"));
        Assert.False(root.HasAttribute("data-disabled"));
        Assert.False(root.HasAttribute("data-dragging"));
        Assert.Equal(0, ParseVar(root.GetAttribute("style"), "--nwui-color-area-hue"));

        var background = Background(r);
        Assert.Equal("div", background.Tag);
        Assert.False(background.HasAttribute("data-dragging"));
        Assert.Equal(0, ParseVar(background.GetAttribute("style"), "--nwui-color-area-hue"));

        var label = r.Find("[data-slot=color-area-label]");
        Assert.Equal("Color", label.Text);

        var thumb = Thumb(r);
        Assert.Equal("span", thumb.Tag);
        // The focusable thumb is the slider (x axis value, both axes in the value text);
        // the hidden range inputs stay as form carriers.
        Assert.Equal("slider", thumb.GetAttribute("role"));
        Assert.Equal("horizontal", thumb.GetAttribute("aria-orientation"));
        Assert.Equal("0", thumb.GetAttribute("aria-valuemin"));
        Assert.Equal("100", thumb.GetAttribute("aria-valuemax"));
        Assert.Equal("100", thumb.GetAttribute("aria-valuenow"));
        Assert.Equal("Saturation 100%, Lightness 50%", thumb.GetAttribute("aria-valuetext"));
        Assert.Equal("0", thumb.GetAttribute("tabindex"));
        Assert.Equal(label.GetAttribute("id"), thumb.GetAttribute("aria-labelledby"));
        Assert.False(thumb.HasAttribute("aria-label"));
        Assert.Equal("100", thumb.GetAttribute("data-x-value"));
        Assert.Equal("50", thumb.GetAttribute("data-y-value"));
        Assert.Equal(100, ParseVar(thumb.GetAttribute("style"), "--nwui-color-area-x"));
        Assert.Equal(50, ParseVar(thumb.GetAttribute("style"), "--nwui-color-area-y"));
        Assert.Equal(0, ParseVar(thumb.GetAttribute("style"), "--nwui-color-area-hue"));

        var xInput = r.Find("[data-slot=color-area-hidden-input-x]");
        Assert.Equal("range", xInput.GetAttribute("type"));
        Assert.Equal("sat", xInput.GetAttribute("name"));
        Assert.Equal("-1", xInput.GetAttribute("tabindex"));
        Assert.Equal("2D slider", xInput.GetAttribute("aria-roledescription"));
        Assert.Equal("horizontal", xInput.GetAttribute("aria-orientation"));
        Assert.Equal("0", xInput.GetAttribute("min"));
        Assert.Equal("100", xInput.GetAttribute("max"));
        Assert.Equal("1", xInput.GetAttribute("step"));
        Assert.Equal("100", xInput.GetProperty("value"));
        Assert.Contains("Saturation 100%", xInput.GetAttribute("aria-valuetext"));

        var yInput = r.Find("[data-slot=color-area-hidden-input-y]");
        Assert.Equal("light", yInput.GetAttribute("name"));
        Assert.Equal("vertical", yInput.GetAttribute("aria-orientation"));
        Assert.Equal("50", yInput.GetProperty("value"));
        Assert.Contains("Lightness 50%", yInput.GetAttribute("aria-valuetext"));

        Assert.Empty(changes);
    }

    [Fact]
    public void Without_a_label_part_the_thumb_publishes_its_generated_aria_label()
    {
        using var r = TestRenderer.Render(MakeArea(defaultValue: new ColorValue(255, 0, 0), includeLabel: false));

        var thumb = Thumb(r);
        Assert.False(thumb.HasAttribute("aria-labelledby"));
        var label = thumb.GetAttribute("aria-label");
        Assert.Contains("Saturation 100%", label);
        Assert.Contains("Lightness 50%", label);
        Assert.Contains("rgb(255, 0, 0)", label);
    }

    [Fact]
    public void Keyboard_arrows_shift_page_home_and_end_step_both_axes()
    {
        var changes = new List<ColorValue>();
        var start = new Hsl(120, 40, 30).ToColorValue();
        using var r = TestRenderer.Render(MakeArea(changes, defaultValue: start));
        var thumb = Thumb(r);
        r.Focus(thumb);

        TestKit.Press(r, thumb, "ArrowRight");
        AssertChannelClose(41, changes[^1], ColorChannel.Saturation);
        AssertChannelClose(120, changes[^1], ColorChannel.Hue);

        TestKit.Press(r, thumb, "ArrowUp");
        AssertChannelClose(31, changes[^1], ColorChannel.Lightness);

        TestKit.Press(r, thumb, "ArrowLeft");
        AssertChannelClose(40, changes[^1], ColorChannel.Saturation);

        TestKit.Press(r, thumb, "ArrowDown");
        AssertChannelClose(30, changes[^1], ColorChannel.Lightness);

        // Shift steps by ten units on the percent axes.
        TestKit.Press(r, thumb, "ArrowRight", EventModifiers.Shift);
        AssertChannelClose(50, changes[^1], ColorChannel.Saturation);

        TestKit.Press(r, thumb, "ArrowUp", EventModifiers.Shift);
        AssertChannelClose(40, changes[^1], ColorChannel.Lightness);

        TestKit.Press(r, thumb, "PageDown");
        AssertChannelClose(30, changes[^1], ColorChannel.Lightness);

        TestKit.Press(r, thumb, "PageUp");
        AssertChannelClose(40, changes[^1], ColorChannel.Lightness);

        // The hidden inputs follow the committed axes.
        Assert.Contains("Saturation 50%", r.Find("[data-slot=color-area-hidden-input-x]").GetAttribute("aria-valuetext"));

        // Home/End go to both axes' bounds in one commit.
        var beforeHome = changes.Count;
        TestKit.Home(r, thumb);
        Assert.Equal(beforeHome + 1, changes.Count);
        AssertChannelClose(0, changes[^1], ColorChannel.Saturation);
        AssertChannelClose(0, changes[^1], ColorChannel.Lightness);

        TestKit.End(r, thumb);
        // Both axes at their maxima is the top-right corner: lightness 100 is white, where HSL
        // saturation is undefined and reads 0 (100% saturation at 100% lightness is not a color).
        AssertChannelClose(100, changes[^1], ColorChannel.Lightness);
        Assert.Equal(ColorValue.White, changes[^1]);

        // Clamped at the maximum: stepping saturation on white changes nothing, so no callback.
        var count = changes.Count;
        TestKit.Press(r, thumb, "ArrowRight");
        Assert.Equal(count, changes.Count);
    }

    [Fact]
    public void Custom_axis_channels_move_and_publish_their_ranges()
    {
        var changes = new List<ColorValue>();
        // Kobalte's own default axes in HSL space: hue (x) by saturation (y).
        using var r = TestRenderer.Render(MakeArea(
            changes,
            defaultValue: new Hsl(30, 50, 50).ToColorValue(),
            xChannel: ColorChannel.Hue,
            yChannel: ColorChannel.Saturation));
        var thumb = Thumb(r);
        Assert.Equal("hue", Root(r).GetAttribute("data-x-channel"));
        Assert.Equal("saturation", Root(r).GetAttribute("data-y-channel"));
        Assert.Equal("360", r.Find("[data-slot=color-area-hidden-input-x]").GetAttribute("max"));

        r.Focus(thumb);
        TestKit.Press(r, thumb, "ArrowRight");
        AssertChannelClose(31, changes[^1], ColorChannel.Hue);
        AssertChannelClose(50, changes[^1], ColorChannel.Saturation);

        TestKit.Press(r, thumb, "ArrowUp");
        AssertChannelClose(51, changes[^1], ColorChannel.Saturation);
        AssertChannelClose(50, changes[^1], ColorChannel.Lightness);
    }

    [Fact]
    public void Pointer_down_on_the_background_drags_with_window_moves_and_clamps()
    {
        var changes = new List<ColorValue>();
        var ends = new List<ColorValue>();
        using var r = TestRenderer.Render(MakeArea(changes, ends, defaultValue: new ColorValue(255, 0, 0)));
        var background = Background(r);
        var thumb = Thumb(r);
        r.SetRect(background, new Rect(0, 0, 200, 100));

        TestKit.PointerDownAt(r, background, 100, 25);
        AssertChannelClose(50, changes[^1], ColorChannel.Saturation);
        AssertChannelClose(75, changes[^1], ColorChannel.Lightness);
        Assert.True(Root(r).HasAttribute("data-dragging"));
        Assert.True(background.HasAttribute("data-dragging"));
        Assert.True(thumb.HasAttribute("data-dragging"));

        TestKit.PointerMove(r, background, 200, 0);
        // Top-right is white: lightness is 100 (saturation is undefined at white and reads 0).
        AssertChannelClose(100, changes[^1], ColorChannel.Lightness);
        Assert.Equal(ColorValue.White, changes[^1]);

        // Past the edges clamps (still white, so no new change), then to the opposite corner.
        TestKit.PointerMove(r, background, 400, -50);
        Assert.Equal(2, changes.Count);
        TestKit.PointerMove(r, background, -50, 200);
        AssertChannelClose(0, changes[^1], ColorChannel.Saturation);
        AssertChannelClose(0, changes[^1], ColorChannel.Lightness);

        TestKit.PointerUp(r, background, -50, 200);
        Assert.False(Root(r).HasAttribute("data-dragging"));
        Assert.False(background.HasAttribute("data-dragging"));
        Assert.False(thumb.HasAttribute("data-dragging"));
        Assert.Single(ends);
        Assert.Equal(changes[^1], ends[0]);

        // Moving without a press does nothing.
        TestKit.PointerMove(r, background, 100, 50);
        Assert.Equal(3, changes.Count);
        Assert.Single(ends);
    }

    [Fact]
    public void Pointer_down_on_the_thumb_jumps_to_the_pointer_and_pointercancel_ends_the_drag()
    {
        var changes = new List<ColorValue>();
        var ends = new List<ColorValue>();
        using var r = TestRenderer.Render(MakeArea(changes, ends, defaultValue: new ColorValue(255, 0, 0)));
        var background = Background(r);
        var thumb = Thumb(r);
        r.SetRect(background, new Rect(0, 0, 200, 100));

        TestKit.PointerDownAt(r, thumb, 50, 75);
        AssertChannelClose(25, changes[^1], ColorChannel.Saturation);
        AssertChannelClose(25, changes[^1], ColorChannel.Lightness);
        Assert.True(thumb.HasAttribute("data-dragging"));

        TestKit.PointerCancel(r, thumb, 50, 75);
        Assert.False(thumb.HasAttribute("data-dragging"));
        Assert.False(Root(r).HasAttribute("data-dragging"));
        Assert.Single(ends);
        Assert.Equal(changes[^1], ends[0]);
    }

    [Fact]
    public void Controlled_value_is_owned_by_the_caller_and_callbacks_fire_only_for_user_changes()
    {
        var value = new Signal<ColorValue>(ColorValue.Parse("hsl(210, 50%, 40%)"));
        var changes = new List<ColorValue>();
        var writeBack = false;
        using var r = TestRenderer.Render(MakeArea(
            value: value,
            onValueChange: next =>
            {
                changes.Add(next);
                if (writeBack) value.Value = next;
            }));
        var thumb = Thumb(r);
        r.Focus(thumb);

        // Rejected controlled change: the callback fires, the caller's value and rendering stay.
        TestKit.Press(r, thumb, "ArrowRight");
        Assert.Single(changes);
        AssertChannelClose(51, changes[0], ColorChannel.Saturation);
        AssertChannelClose(50, value.Peek(), ColorChannel.Saturation);
        Assert.Equal("50", r.Find("[data-slot=color-area-hidden-input-x]").GetProperty("value"));

        // The caller writing the signal is not a user change: no callback, display follows.
        value.Value = new Hsl(210, 90, 40).ToColorValue();
        Assert.Single(changes);
        Assert.True(Math.Abs(90 - ParseVar(thumb.GetAttribute("style"), "--nwui-color-area-x")) <= 1);

        writeBack = true;
        TestKit.Press(r, thumb, "ArrowRight");
        Assert.Equal(2, changes.Count);
        AssertChannelClose(91, value.Peek(), ColorChannel.Saturation);
    }

    [Fact]
    public void Disabled_blocks_keyboard_and_pointer_and_removes_the_thumb_tab_stop()
    {
        var changes = new List<ColorValue>();
        using var r = TestRenderer.Render(MakeArea(changes, defaultValue: new ColorValue(255, 0, 0), disabled: true));
        var background = Background(r);
        var thumb = Thumb(r);
        r.SetRect(background, new Rect(0, 0, 200, 100));

        Assert.True(Root(r).HasAttribute("data-disabled"));
        Assert.True(background.HasAttribute("data-disabled"));
        Assert.True(thumb.HasAttribute("data-disabled"));
        Assert.False(thumb.HasAttribute("tabindex"));
        Assert.True(r.Find("[data-slot=color-area-hidden-input-x]").HasAttribute("disabled"));
        Assert.True(r.Find("[data-slot=color-area-hidden-input-y]").HasAttribute("disabled"));

        r.Focus(thumb);
        TestKit.Press(r, thumb, "ArrowRight");
        TestKit.PointerDownAt(r, background, 10, 10);
        TestKit.PointerMove(r, background, 100, 50);
        TestKit.PointerUp(r, background, 100, 50);

        Assert.Empty(changes);
        Assert.False(thumb.HasAttribute("data-dragging"));
    }

    [Fact]
    public void The_callers_attributes_land_on_the_root_and_a_caller_style_joins_the_hue_variable()
    {
        var area = MakeArea(defaultValue: new ColorValue(255, 0, 0));
        area.Attributes = new Content[] { Attr("data-testid", "the-area"), Attr("class", "hero"), Attr("style", "width:10px") };
        using var r = TestRenderer.Render(area);

        var root = r.Find("[data-testid=the-area]");
        Assert.Equal("color-area", root.GetAttribute("data-slot"));
        Assert.Equal("hero", root.GetAttribute("class"));
        var style = root.GetAttribute("style");
        Assert.Contains("--nwui-color-area-hue:0deg", style);
        Assert.Contains("width:10px", style);
    }

    [Fact]
    public void Hidden_inputs_fall_back_to_the_root_name()
    {
        using var r = TestRenderer.Render(MakeArea(name: "color", xName: null, yName: null));

        Assert.Equal("color", r.Find("[data-slot=color-area-hidden-input-x]").GetAttribute("name"));
        Assert.Equal("color", r.Find("[data-slot=color-area-hidden-input-y]").GetAttribute("name"));
    }

    [Fact]
    public void Bound_to_an_ancestor_color_state_an_area_without_a_value_edits_the_ancestor_color()
    {
        var outerChanges = new List<ColorValue>();
        var innerChanges = new List<ColorValue>();
        var start = new Hsl(120, 40, 30).ToColorValue();
        var state = new ColorState(new Controllable<ColorValue>(null, start), outerChanges.Add, false);
        var area = MakeArea(onValueChange: innerChanges.Add);
        var harness = new ColorStateHarness { State = state, ChildContent = new Slot(() => area) };
        using var r = TestRenderer.Render(harness);
        var thumb = Thumb(r);
        r.Focus(thumb);

        // No Value of its own: the area reads the ancestor color and writes through it
        // (uncontrolled ancestor, so its signal moves), firing both callbacks.
        TestKit.Press(r, thumb, "ArrowRight");
        Assert.Single(outerChanges);
        Assert.Single(innerChanges);
        AssertChannelClose(41, outerChanges[0], ColorChannel.Saturation);
        AssertChannelClose(41, state.Peek(), ColorChannel.Saturation);

        // The ancestor writing its signal is not a user change for either callback.
        state.ValueState.Signal.Value = new Hsl(120, 90, 30).ToColorValue();
        Assert.Single(outerChanges);
        Assert.Single(innerChanges);
        Assert.True(Math.Abs(90 - ParseVar(thumb.GetAttribute("style"), "--nwui-color-area-x")) <= 1);
    }

    [Fact]
    public void Parts_outside_a_ColorArea_throw_the_context_error()
    {
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new ColorAreaBackground()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new ColorAreaThumb()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new ColorAreaLabel()));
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
