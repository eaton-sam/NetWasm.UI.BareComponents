using System;
using System.Collections.Generic;
using NetWasm.UI;
using NetWasm.UI.BareComponents;
using NetWasm.UI.BareComponents.Color;
using NetWasm.UI.Dom;
using NetWasm.UI.Reactive;
using NetWasm.UI.Testing;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents.Tests;

/// <summary>
/// Covers <see cref="ColorPicker"/> and its parts: root/trigger/content markup and
/// popover ARIA, open/close through the trigger, Escape and light dismiss (in the fake
/// DOM both arrive as a <c>beforetoggle</c> on the content, as in the popover tests),
/// controlled open and value (callbacks only for user changes), the value display parts,
/// the hidden form input, every bound color widget inside the picker sharing one value,
/// <c>closeOnSelect</c> for a bound swatch picker, disabled state, caller attributes,
/// and parts outside the root throwing.
/// </summary>
public class ColorPickerTests
{
    // hsl(210, 50%, 40%) at alpha 0.75: one color exercises every channel exactly.
    private static readonly ColorValue Steel = new(51, 102, 153, 0.75);
    private static readonly ColorValue Red = new(255, 0, 0, 1);
    private static readonly ColorValue Lime = new(0, 255, 0, 1);
    private static readonly ColorValue Blue = new(0, 0, 255, 1);

    private static void AssertChannelClose(double expected, ColorValue color, ColorChannel channel) =>
        Assert.True(Math.Abs(expected - color.GetChannel(channel)) <= 1,
            $"Expected {channel} ~{expected}, got {color.GetChannel(channel)} ({color}).");

    private static ColorPickerTrigger MakeTrigger(Content[]? attributes = null, Slot? content = null) => new()
    {
        Attributes = attributes ?? Array.Empty<Content>(),
        ChildContent = content,
    };

    private static ColorPickerContent MakeContent(Content[] parts, bool autoFocus = true) => new()
    {
        AutoFocus = autoFocus,
        ChildContent = new Slot(() => parts),
    };

    private static ColorPicker Picker(
        Content[] parts,
        List<ColorValue>? changes = null,
        List<bool>? openChanges = null,
        Signal<ColorValue>? value = null,
        ColorValue? defaultValue = null,
        Signal<bool>? open = null,
        bool defaultOpen = false,
        Action<ColorValue>? onValueChange = null,
        Action<bool>? onOpenChange = null,
        bool closeOnSelect = false,
        bool disabled = false,
        string? name = null) => new()
    {
        Value = value,
        DefaultValue = defaultValue,
        OnValueChange = onValueChange ?? (changes is null ? null : new Action<ColorValue>(changes.Add)),
        Open = open,
        DefaultOpen = defaultOpen,
        OnOpenChange = onOpenChange ?? (openChanges is null ? null : new Action<bool>(openChanges.Add)),
        CloseOnSelect = closeOnSelect,
        Disabled = disabled,
        Name = name,
        ChildContent = new Slot(() => parts),
    };

    private static ColorPicker StandardPicker(
        List<ColorValue>? changes = null,
        List<bool>? openChanges = null,
        ColorValue? defaultValue = null,
        bool closeOnSelect = false,
        bool disabled = false,
        string? name = null,
        Signal<ColorValue>? value = null,
        Signal<bool>? open = null,
        bool defaultOpen = false,
        Content[]? triggerAttributes = null,
        Content[] insideContent = null!) => Picker(new Content[]
        {
            MakeTrigger(triggerAttributes),
            MakeContent(insideContent ?? new Content[] { Text("Body") }),
        }, changes, openChanges, value, defaultValue, open, defaultOpen, closeOnSelect: closeOnSelect, disabled: disabled, name: name);

    private static TestElement Root(TestRenderer r) => r.Find("[data-slot=color-picker]");

    private static TestElement Trigger(TestRenderer r) => r.Find("button[data-slot=color-picker-trigger]");

    private static TestElement Content(TestRenderer r) => r.Find("[data-slot=color-picker-content]");

    private static ColorArea MakeArea() => new()
    {
        ChildContent = new Slot(() => new Content[]
        {
            new ColorAreaBackground
            {
                ChildContent = new Slot(() => new Content[] { new ColorAreaThumb() }),
            },
        }),
    };

    private static ColorSlider MakeSlider(ColorChannel channel) => new()
    {
        Channel = channel,
        ChildContent = new Slot(() => new Content[]
        {
            new ColorSliderTrack
            {
                ChildContent = new Slot(() => new Content[] { new ColorSliderThumb() }),
            },
        }),
    };

    private static ColorField MakeField() => new()
    {
        ChildContent = new Slot(() => new Content[] { new ColorFieldInput() }),
    };

    private static ColorChannelField MakeChannelField(ColorChannel channel) => new()
    {
        Channel = channel,
        ChildContent = new Slot(() => new Content[] { new ColorChannelFieldInput() }),
    };

    private static ColorWheel MakeWheel() => new()
    {
        ChildContent = new Slot(() => new Content[]
        {
            new ColorWheelTrack
            {
                ChildContent = new Slot(() => new Content[] { new ColorWheelThumb() }),
            },
        }),
    };

    private static ColorSwatchPicker MakeSwatches(List<ColorValue>? ownChanges = null) => new()
    {
        OnValueChange = ownChanges is null ? null : new Action<ColorValue>(ownChanges.Add),
        Attributes = new Content[] { Attr("aria-label", "Presets") },
        ChildContent = new Slot(() => new Content[]
        {
            new ColorSwatchPickerItem { Color = Red },
            new ColorSwatchPickerItem { Color = Lime },
            new ColorSwatchPickerItem { Color = Blue },
        }),
    };

    private static void Focus(TestRenderer r, TestElement el) => r.Dispatch(el, new DomEvent("focus"));

    private static void Blur(TestRenderer r, TestElement el) => r.Dispatch(el, new DomEvent("blur"));

    [Fact]
    public void Renders_root_trigger_and_content_with_popover_aria_a_default_swatch_and_the_hidden_input()
    {
        var openChanges = new List<bool>();
        using var r = TestRenderer.Render(StandardPicker(openChanges: openChanges, defaultValue: Steel, name: "fill"));

        var root = Root(r);
        Assert.Equal("div", root.Tag);
        Assert.Equal("group", root.GetAttribute("role"));
        Assert.Equal("closed", root.GetAttribute("data-state"));
        Assert.Equal("#336699BF", root.GetAttribute("data-color"));
        Assert.Contains("--nwui-color-picker-value:rgba(51, 102, 153, 0.75)", root.GetAttribute("style"));
        Assert.False(root.HasAttribute("data-disabled"));

        var trigger = Trigger(r);
        Assert.Equal("button", trigger.GetAttribute("type"));
        Assert.Equal("dialog", trigger.GetAttribute("aria-haspopup"));
        Assert.Equal("false", trigger.GetAttribute("aria-expanded"));
        Assert.Equal("closed", trigger.GetAttribute("data-state"));
        Assert.Equal("Choose color", trigger.GetAttribute("aria-label"));
        Assert.False(trigger.HasAttribute("data-disabled"));

        // The default trigger content is a swatch of the current color.
        var swatch = r.Find("button[data-slot=color-picker-trigger] [data-slot=color-swatch]");
        Assert.Equal("#336699BF", swatch.GetAttribute("data-color"));
        Assert.Equal("0.75", swatch.GetAttribute("data-alpha"));

        var content = Content(r);
        Assert.Equal("dialog", content.GetAttribute("role"));
        Assert.Equal("auto", content.GetAttribute("popover"));
        Assert.Equal("closed", content.GetAttribute("data-state"));
        Assert.Equal("bottom", content.GetAttribute("data-side"));
        Assert.Equal("center", content.GetAttribute("data-align"));
        Assert.Equal(content.GetAttribute("id"), trigger.GetAttribute("aria-controls"));
        Assert.Equal(content.GetAttribute("id"), trigger.GetAttribute("popovertarget"));

        var hidden = r.Find("[data-slot=color-picker-hidden-input]");
        Assert.Equal("hidden", hidden.GetAttribute("type"));
        Assert.Equal("fill", hidden.GetAttribute("name"));
        Assert.Equal("rgba(51, 102, 153, 0.75)", hidden.GetProperty("value"));
        Assert.Empty(openChanges);
    }

    [Fact]
    public void Without_a_name_no_hidden_input_renders_and_the_default_color_is_red()
    {
        using var r = TestRenderer.Render(StandardPicker());
        Assert.Empty(r.FindAll("[data-slot=color-picker-hidden-input]"));
        Assert.Equal("#FF0000", Root(r).GetAttribute("data-color"));
    }

    [Fact]
    public void The_trigger_toggles_the_popover_reporting_each_change()
    {
        var openChanges = new List<bool>();
        using var r = TestRenderer.Render(StandardPicker(openChanges: openChanges));

        r.Click(Trigger(r));
        Assert.Equal("open", Content(r).GetAttribute("data-state"));
        Assert.Equal("true", Trigger(r).GetAttribute("aria-expanded"));
        Assert.Equal("open", Trigger(r).GetAttribute("data-state"));
        Assert.Equal("open", Root(r).GetAttribute("data-state"));
        Assert.Equal(new[] { true }, openChanges);

        r.Click(Trigger(r));
        Assert.Equal("closed", Content(r).GetAttribute("data-state"));
        Assert.Equal(new[] { true, false }, openChanges);
    }

    [Fact]
    public void Escape_and_an_outside_click_close_and_report_via_beforetoggle()
    {
        var openChanges = new List<bool>();
        using var r = TestRenderer.Render(StandardPicker(openChanges: openChanges));

        r.Click(Trigger(r));
        // In the fake DOM the browser's light dismiss (Escape / outside click on the
        // popover="auto" panel) arrives as beforetoggle, as in the popover tests.
        r.Dispatch(Content(r), new DomEvent("beforetoggle") { NewState = "closed" });
        Assert.Equal("closed", Content(r).GetAttribute("data-state"));
        Assert.Equal(new[] { true, false }, openChanges);

        r.Click(Trigger(r));
        TestKit.ClickOutside(r);
        r.Dispatch(Content(r), new DomEvent("beforetoggle") { NewState = "closed" });
        Assert.Equal("closed", Content(r).GetAttribute("data-state"));
        Assert.Equal(new[] { true, false, true, false }, openChanges);
    }

    [Fact]
    public void Controlled_open_follows_the_callers_signal_and_reports_only_user_changes()
    {
        var openChanges = new List<bool>();
        var open = new Signal<bool>(false);
        using var r = TestRenderer.Render(StandardPicker(openChanges: openChanges, open: open));

        open.Value = true;
        Assert.Equal("open", Content(r).GetAttribute("data-state"));
        Assert.Empty(openChanges);

        open.Value = false;
        Assert.Equal("closed", Content(r).GetAttribute("data-state"));
        Assert.Empty(openChanges);

        // A user toggle reports (and, through the primitive, writes the bound signal).
        r.Click(Trigger(r));
        Assert.True(open.Value);
        Assert.Equal(new[] { true }, openChanges);
    }

    [Fact]
    public void Uncontrolled_open_starts_from_DefaultOpen()
    {
        var openChanges = new List<bool>();
        using var r = TestRenderer.Render(StandardPicker(openChanges: openChanges, defaultOpen: true));
        Assert.Equal("open", Content(r).GetAttribute("data-state"));
        Assert.Empty(openChanges);
    }

    [Fact]
    public void The_trigger_label_and_content_are_overridable_through_caller_attributes()
    {
        using var r = TestRenderer.Render(StandardPicker(
            triggerAttributes: new Content[] { Attr("aria-label", "Fill color"), Attr("class", "trig-x") }));

        var trigger = Trigger(r);
        Assert.Equal("Fill color", trigger.GetAttribute("aria-label"));
        Assert.Equal("trig-x", trigger.GetAttribute("class"));
        Assert.Equal("color-picker-trigger", trigger.GetAttribute("data-slot"));
    }

    [Fact]
    public void Trigger_content_overrides_the_default_swatch()
    {
        var trigger = MakeTrigger(content: new Slot(() => Text("Pick a color")));
        var picker = Picker(new Content[] { trigger, MakeContent(new Content[] { Text("Body") }) }, defaultValue: Steel);
        using var r = TestRenderer.Render(picker);

        Assert.Equal("Pick a color", Trigger(r).Text);
        Assert.Empty(r.FindAll("button[data-slot=color-picker-trigger] [data-slot=color-swatch]"));
    }

    [Fact]
    public void Value_text_and_value_swatch_show_the_current_color()
    {
        var trigger = MakeTrigger(content: new Slot(() => new Content[]
        {
            new ColorPickerValueSwatch(),
            new ColorPickerValueText(),
        }));
        var opaqueTrigger = MakeTrigger(content: new Slot(() => new Content[]
        {
            new ColorPickerValueSwatch { RespectAlpha = false },
            new ColorPickerValueText { Format = ColorFormat.Rgb },
        }));
        var picker = Picker(new Content[]
        {
            trigger, opaqueTrigger, MakeContent(new Content[] { Text("Body") }),
        }, defaultValue: Steel);
        using var r = TestRenderer.Render(picker);

        var texts = r.FindAll("[data-slot=color-picker-value-text]");
        Assert.Equal("#336699BF", texts[0].Text);
        Assert.Equal("hex", texts[0].GetAttribute("data-format"));
        Assert.Equal("rgba(51, 102, 153, 0.75)", texts[1].Text);
        Assert.Equal("rgb", texts[1].GetAttribute("data-format"));

        var swatches = r.FindAll("[data-slot=color-picker-value-swatch]");
        Assert.Equal(2, swatches.Count);
        Assert.Contains("--nwui-color:rgba(51, 102, 153, 0.75)", swatches[0].GetAttribute("style"));
        Assert.Equal("#336699BF", swatches[0].GetAttribute("data-color"));
        // Without respectAlpha the swatch shows the opaque color.
        Assert.Contains("--nwui-color:rgb(51, 102, 153)", swatches[1].GetAttribute("style"));
        Assert.Equal("#336699", swatches[1].GetAttribute("data-color"));
        Assert.False(swatches[1].HasAttribute("data-alpha"));
    }

    [Fact]
    public void Every_bound_widget_inside_the_picker_shares_one_value()
    {
        var changes = new List<ColorValue>();
        var ownSwatchChanges = new List<ColorValue>();
        var picker = Picker(new Content[]
        {
            MakeTrigger(),
            MakeContent(new Content[]
            {
                new ColorPickerValueText(),
                MakeArea(),
                MakeSlider(ColorChannel.Hue),
                MakeSlider(ColorChannel.Saturation),
                MakeField(),
                MakeChannelField(ColorChannel.Hue),
                MakeSwatches(ownSwatchChanges),
            }),
        }, changes, defaultValue: Steel);
        using var r = TestRenderer.Render(picker);

        var areaThumb = r.Find("[data-slot=color-area-thumb]");
        var hueThumb = r.FindAll("[data-slot=color-slider-thumb]")[0];
        var fieldInput = r.Find("input[data-slot=color-field-input]");
        var channelInput = r.Find("input[data-slot=color-channel-field-input]");

        Assert.Equal("210", hueThumb.GetAttribute("aria-valuenow"));
        Assert.Equal("#336699BF", fieldInput.GetProperty("value"));
        Assert.Equal("210\u00B0", channelInput.GetProperty("value"));
        Assert.Equal("#336699BF", r.Find("[data-slot=color-picker-value-text]").Text);
        Assert.Empty(changes);

        // Stepping the hue slider writes the picker color; area, field and channel follow.
        r.Focus(hueThumb);
        TestKit.Press(r, hueThumb, "ArrowRight");
        Assert.Single(changes);
        AssertChannelClose(211, changes[0], ColorChannel.Hue);
        Assert.Equal("211", hueThumb.GetAttribute("aria-valuenow"));
        Assert.Equal("211\u00B0", channelInput.GetProperty("value"));
        Assert.Equal(changes[0].ToHex(includeAlpha: true), fieldInput.GetProperty("value"));
        Assert.Equal(changes[0].ToHex(includeAlpha: true), r.Find("[data-slot=color-picker-value-text]").Text);

        // Stepping the area's saturation writes the same color; the saturation slider and the field follow.
        r.Focus(areaThumb);
        TestKit.Press(r, areaThumb, "ArrowRight");
        Assert.Equal(2, changes.Count);
        AssertChannelClose(51, changes[1], ColorChannel.Saturation);
        var saturationThumb = r.FindAll("[data-slot=color-slider-thumb]")[1];
        Assert.Equal("51", saturationThumb.GetAttribute("aria-valuenow"));
        Assert.Equal(changes[1].ToHex(includeAlpha: true), fieldInput.GetProperty("value"));

        // Committing in the hex field writes the same color; the sliders follow.
        Focus(r, fieldInput);
        r.Input(fieldInput, "#00FF00");
        Blur(r, fieldInput);
        Assert.Equal(3, changes.Count);
        Assert.Equal(Lime, changes[2]);
        Assert.Equal("120", hueThumb.GetAttribute("aria-valuenow"));
        Assert.Equal("120\u00B0", channelInput.GetProperty("value"));
        Assert.Equal("#00FF00", fieldInput.GetProperty("value"));

        // Picking a swatch writes the same color and fires the swatch picker's own callback.
        var items = r.FindAll("[data-slot=color-swatch-picker-item]");
        r.Click(items[2]);
        Assert.Equal(4, changes.Count);
        Assert.Equal(Blue, changes[3]);
        Assert.Equal(new[] { Blue }, ownSwatchChanges);
        Assert.Equal("#0000FF", fieldInput.GetProperty("value"));
        Assert.Equal("240", hueThumb.GetAttribute("aria-valuenow"));
        Assert.True(items[2].HasAttribute("data-selected"));
    }

    [Fact]
    public void A_bound_channel_field_step_commits_the_picker_color()
    {
        var changes = new List<ColorValue>();
        var picker = Picker(new Content[]
        {
            MakeTrigger(),
            MakeContent(new Content[] { MakeChannelField(ColorChannel.Red) }),
        }, changes, defaultValue: Steel);
        using var r = TestRenderer.Render(picker);

        var input = r.Find("input[data-slot=color-channel-field-input]");
        Assert.Equal("51", input.GetProperty("value"));
        Focus(r, input);
        TestKit.ArrowUp(r, input);
        Assert.Equal(new[] { new ColorValue(52, 102, 153, 0.75) }, changes);
        Assert.Equal("52", input.GetProperty("value"));
        Assert.Equal("#346699BF", Root(r).GetAttribute("data-color"));
    }

    [Fact]
    public void A_bound_wheel_inside_the_picker_shares_the_picker_color()
    {
        var changes = new List<ColorValue>();
        var picker = Picker(new Content[]
        {
            MakeTrigger(),
            MakeContent(new Content[] { MakeWheel(), MakeSlider(ColorChannel.Hue), MakeField() }),
        }, changes, defaultValue: Steel);
        using var r = TestRenderer.Render(picker);

        var wheelThumb = r.Find("[data-slot=color-wheel-thumb]");
        var sliderThumb = r.Find("[data-slot=color-slider-thumb]");
        var fieldInput = r.Find("input[data-slot=color-field-input]");
        Assert.Equal("210", wheelThumb.GetAttribute("aria-valuenow"));
        Assert.Equal("210", sliderThumb.GetAttribute("aria-valuenow"));

        r.Focus(wheelThumb);
        TestKit.Press(r, wheelThumb, "ArrowRight");
        Assert.Single(changes);
        AssertChannelClose(211, changes[0], ColorChannel.Hue);
        Assert.Equal("211", wheelThumb.GetAttribute("aria-valuenow"));
        Assert.Equal("211", sliderThumb.GetAttribute("aria-valuenow"));
        Assert.Equal(changes[0].ToHex(includeAlpha: true), fieldInput.GetProperty("value"));
    }

    [Fact]
    public void A_widget_with_its_own_value_inside_the_picker_stays_independent()
    {
        var pickerChanges = new List<ColorValue>();
        var ownChanges = new List<ColorValue>();
        var slider = MakeSlider(ColorChannel.Hue);
        slider.Value = new Signal<ColorValue>(Steel);
        slider.OnValueChange = ownChanges.Add;
        var picker = Picker(new Content[]
        {
            MakeTrigger(),
            MakeContent(new Content[] { slider }),
        }, pickerChanges, defaultValue: Steel);
        using var r = TestRenderer.Render(picker);

        var thumb = r.Find("[data-slot=color-slider-thumb]");
        r.Focus(thumb);
        TestKit.Press(r, thumb, "ArrowRight");
        Assert.Single(ownChanges);
        AssertChannelClose(211, ownChanges[0], ColorChannel.Hue);
        Assert.Empty(pickerChanges);
    }

    [Fact]
    public void Picking_a_swatch_stays_open_by_default_and_closes_with_close_on_select()
    {
        var changes = new List<ColorValue>();
        var openChanges = new List<bool>();
        using (var r = TestRenderer.Render(Picker(new Content[]
        {
            MakeTrigger(),
            MakeContent(new Content[] { MakeSwatches() }),
        }, changes, openChanges, defaultValue: Steel)))
        {
            r.Click(Trigger(r));
            r.Click(r.FindAll("[data-slot=color-swatch-picker-item]")[0]);
            Assert.Equal(new[] { Red }, changes);
            Assert.Equal("open", Content(r).GetAttribute("data-state"));
            Assert.Equal(new[] { true }, openChanges);
        }

        var changes2 = new List<ColorValue>();
        var openChanges2 = new List<bool>();
        using (var r = TestRenderer.Render(Picker(new Content[]
        {
            MakeTrigger(),
            MakeContent(new Content[] { MakeSwatches() }),
        }, changes2, openChanges2, defaultValue: Steel, closeOnSelect: true)))
        {
            r.Click(Trigger(r));
            r.Click(r.FindAll("[data-slot=color-swatch-picker-item]")[0]);
            Assert.Equal(new[] { Red }, changes2);
            Assert.Equal("closed", Content(r).GetAttribute("data-state"));
            Assert.Equal(new[] { true, false }, openChanges2);

            // Focus returns to the trigger on the next tick.
            r.AdvanceTime(1);
            TestKit.AssertFocused(r, Trigger(r));
        }
    }

    [Fact]
    public void Controlled_value_is_owned_by_the_caller_and_callbacks_fire_only_for_user_changes()
    {
        var value = new Signal<ColorValue>(Steel);
        var changes = new List<ColorValue>();
        var writeBack = false;
        var picker = Picker(new Content[]
        {
            MakeTrigger(),
            MakeContent(new Content[] { new ColorPickerValueText(), MakeSlider(ColorChannel.Hue) }),
        }, value: value, onValueChange: next =>
        {
            changes.Add(next);
            if (writeBack) value.Value = next;
        });
        using var r = TestRenderer.Render(picker);
        var thumb = r.Find("[data-slot=color-slider-thumb]");
        r.Focus(thumb);

        TestKit.Press(r, thumb, "ArrowRight");
        Assert.Single(changes);
        AssertChannelClose(211, changes[0], ColorChannel.Hue);
        Assert.Equal(Steel, value.Peek());
        Assert.Equal("#336699BF", r.Find("[data-slot=color-picker-value-text]").Text);

        value.Value = Lime;
        Assert.Single(changes);
        Assert.Equal("#00FF00", r.Find("[data-slot=color-picker-value-text]").Text);
        Assert.Equal("120", thumb.GetAttribute("aria-valuenow"));

        writeBack = true;
        TestKit.Press(r, thumb, "ArrowRight");
        Assert.Equal(2, changes.Count);
        AssertChannelClose(121, value.Peek(), ColorChannel.Hue);
    }

    [Fact]
    public void Disabled_disables_the_trigger_widgets_and_the_hidden_input_and_never_opens()
    {
        var changes = new List<ColorValue>();
        var openChanges = new List<bool>();
        var picker = Picker(new Content[]
        {
            MakeTrigger(),
            MakeContent(new Content[] { MakeSlider(ColorChannel.Hue), MakeSwatches() }),
        }, changes, openChanges, defaultValue: Steel, disabled: true, name: "fill");
        using var r = TestRenderer.Render(picker);

        var trigger = Trigger(r);
        Assert.True(trigger.HasAttribute("disabled"));
        Assert.True(trigger.HasAttribute("data-disabled"));
        Assert.True(Root(r).HasAttribute("data-disabled"));
        Assert.True(r.Find("[data-slot=color-picker-hidden-input]").HasAttribute("disabled"));
        Assert.True(r.Find("[data-slot=color-slider]").HasAttribute("data-disabled"));
        Assert.Equal("-1", r.Find("[data-slot=color-slider-thumb]").GetAttribute("tabindex"));
        Assert.True(r.Find("[data-slot=color-swatch-picker]").HasAttribute("data-disabled"));

        r.Click(trigger);
        Assert.Equal("closed", Content(r).GetAttribute("data-state"));
        Assert.Empty(openChanges);

        var thumb = r.Find("[data-slot=color-slider-thumb]");
        r.Focus(thumb);
        TestKit.Press(r, thumb, "ArrowRight");
        r.Click(r.FindAll("[data-slot=color-swatch-picker-item]")[0]);
        Assert.Empty(changes);
    }

    [Fact]
    public void The_callers_attributes_land_on_the_root_trigger_and_content()
    {
        var trigger = MakeTrigger(new Content[] { Attr("data-testid", "the-trigger") });
        var content = MakeContent(new Content[] { Text("Body") });
        content.Attributes = new Content[] { Attr("data-testid", "the-content"), Attr("aria-label", "Colors") };
        var picker = Picker(new Content[] { trigger, content });
        picker.Attributes = new Content[] { Attr("data-testid", "the-root"), Attr("class", "picker-x") };
        using var r = TestRenderer.Render(picker);

        var rootEl = r.Find("[data-testid=the-root]");
        Assert.Equal("color-picker", rootEl.GetAttribute("data-slot"));
        Assert.Equal("picker-x", rootEl.GetAttribute("class"));
        Assert.Equal("group", rootEl.GetAttribute("role"));
        Assert.Equal("color-picker-trigger", r.Find("[data-testid=the-trigger]").GetAttribute("data-slot"));
        var contentEl = r.Find("[data-testid=the-content]");
        Assert.Equal("color-picker-content", contentEl.GetAttribute("data-slot"));
        Assert.Equal("Colors", contentEl.GetAttribute("aria-label"));
        Assert.Equal(contentEl.GetAttribute("id"), r.Find("[data-testid=the-trigger]").GetAttribute("aria-controls"));
    }

    [Fact]
    public void Parts_outside_a_ColorPicker_throw_the_context_error()
    {
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new ColorPickerTrigger()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new ColorPickerContent()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new ColorPickerValueText()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new ColorPickerValueSwatch()));
    }
}
