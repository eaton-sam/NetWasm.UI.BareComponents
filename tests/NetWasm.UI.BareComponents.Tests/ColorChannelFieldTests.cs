using NetWasm.UI;
using NetWasm.UI.BareComponents;
using NetWasm.UI.BareComponents.Color;
using NetWasm.UI.Reactive;
using NetWasm.UI.Testing;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents.Tests;

/// <summary>
/// Covers <see cref="ColorChannelField"/> and its parts: spinbutton markup and ARIA
/// wiring per channel (bounds, formatted values incl. alpha percent), the raw-text
/// edit/commit/revert cycle, keyboard stepping (arrows, PageUp/PageDown, Home/End,
/// hue wrap), the controlled/uncontrolled color triple (callback only for user
/// commits), and disabled/read-only state.
/// </summary>
public class ColorChannelFieldTests
{
    private static ColorChannelFieldLabel MakeLabel(string text = "Channel") => new()
    {
        ChildContent = new Slot(() => Text(text)),
    };

    private static ColorChannelFieldDescription MakeDescription(string text = "Whole units.") => new()
    {
        ChildContent = new Slot(() => Text(text)),
    };

    private static ColorChannelFieldError MakeError(string text = "Enter a number in range.") => new()
    {
        ChildContent = new Slot(() => Text(text)),
    };

    private static ColorChannelFieldInput MakeInput() => new();

    private static ColorChannelField Root(string? id, Content[] parts, ColorChannel channel,
        Signal<ColorValue>? value = null, ColorValue? defaultValue = null,
        Action<ColorValue>? onValueChange = null, bool disabled = false, bool readOnly = false) => new()
    {
        Id = id,
        Channel = channel,
        Value = value,
        DefaultValue = defaultValue,
        OnValueChange = onValueChange,
        Disabled = disabled,
        ReadOnly = readOnly,
        ChildContent = new Slot(() => parts),
    };

    // HSL channel reads drift by under a unit through the RGB byte round-trip.
    private static void AssertChannelClose(double expected, ColorValue color, ColorChannel channel) =>
        Assert.True(System.Math.Abs(expected - color.GetChannel(channel)) <= 1,
            $"Expected {channel} ~{expected}, got {color.GetChannel(channel)} ({color}).");

    private static void Focus(TestRenderer r, TestElement el) => r.Dispatch(el, new DomEvent("focus"));

    private static void Blur(TestRenderer r, TestElement el) => r.Dispatch(el, new DomEvent("blur"));

    // 51/102/153 is hsl(210, 50%, 40%) at alpha 0.75: one color exercises every channel.
    private static readonly ColorValue Steel = new(51, 102, 153, 0.75);

    [Fact]
    public void Renders_root_label_input_description_and_error_with_wired_ids()
    {
        using var r = TestRenderer.Render(Root("hue", new Content[]
        {
            MakeLabel("Hue"), MakeInput(), MakeDescription(), MakeError(),
        }, ColorChannel.Hue, defaultValue: ColorValue.Parse("hsl(120, 50%, 50%)")));

        var root = r.Find("[data-slot=color-channel-field]");
        Assert.Equal("div", root.Tag);
        Assert.Equal("group", root.GetAttribute("role"));
        Assert.Equal("hue", root.GetAttribute("data-channel"));
        Assert.Equal("120\u00B0", root.GetAttribute("data-channel-value"));

        var label = r.Find("label[data-slot=color-channel-field-label]");
        Assert.Equal("hue-label", label.GetAttribute("id"));
        Assert.Equal("hue", label.GetAttribute("for"));
        Assert.Equal("Hue", label.Text);
        Assert.Equal("hue", label.GetAttribute("data-channel"));

        var input = r.Find("input[data-slot=color-channel-field-input]");
        Assert.Equal("hue", input.GetAttribute("id"));
        Assert.Equal("spinbutton", input.GetAttribute("role"));
        Assert.Equal("decimal", input.GetAttribute("inputmode"));
        Assert.Equal("hue", input.GetAttribute("data-channel"));
        Assert.Equal("120\u00B0", input.GetAttribute("data-channel-value"));
        Assert.Equal("120\u00B0", input.GetProperty("value"));
        Assert.Equal("0", input.GetAttribute("aria-valuemin"));
        Assert.Equal("360", input.GetAttribute("aria-valuemax"));
        Assert.Equal("120", input.GetAttribute("aria-valuenow"));
        Assert.Equal("120\u00B0", input.GetAttribute("aria-valuetext"));
        Assert.Equal("hue-description hue-error", input.GetAttribute("aria-describedby"));

        Assert.Equal("hue-description", r.Find("[data-slot=color-channel-field-description]").GetAttribute("id"));
        var error = r.Find("[data-slot=color-channel-field-error]");
        Assert.Equal("hue-error", error.GetAttribute("id"));
        Assert.Equal("alert", error.GetAttribute("role"));
    }

    [Theory]
    [InlineData(ColorChannel.Red, "0", "255", "51", "51")]
    [InlineData(ColorChannel.Green, "0", "255", "102", "102")]
    [InlineData(ColorChannel.Blue, "0", "255", "153", "153")]
    [InlineData(ColorChannel.Hue, "0", "360", "210", "210\u00B0")]
    [InlineData(ColorChannel.Saturation, "0", "100", "50", "50%")]
    [InlineData(ColorChannel.Lightness, "0", "100", "40", "40%")]
    [InlineData(ColorChannel.Alpha, "0", "100", "75", "75%")]
    public void Every_channel_publishes_its_bounds_and_formatted_value(ColorChannel channel, string min, string max, string now, string text)
    {
        using var r = TestRenderer.Render(Root("ch", new Content[] { MakeInput() }, channel, defaultValue: Steel));

        var input = r.Find("input[data-slot=color-channel-field-input]");
        Assert.Equal(min, input.GetAttribute("aria-valuemin"));
        Assert.Equal(max, input.GetAttribute("aria-valuemax"));
        Assert.Equal(now, input.GetAttribute("aria-valuenow"));
        Assert.Equal(text, input.GetAttribute("aria-valuetext"));
        Assert.Equal(text, input.GetProperty("value"));
        Assert.Equal(text, input.GetAttribute("data-channel-value"));
        var channelName = channel switch
        {
            ColorChannel.Red => "red",
            ColorChannel.Green => "green",
            ColorChannel.Blue => "blue",
            ColorChannel.Hue => "hue",
            ColorChannel.Saturation => "saturation",
            ColorChannel.Lightness => "lightness",
            _ => "alpha",
        };
        Assert.Equal(channelName, input.GetAttribute("data-channel"));
        Assert.Equal(channelName, r.Find("[data-slot=color-channel-field]").GetAttribute("data-channel"));
    }

    [Fact]
    public void Without_a_value_it_defaults_to_red()
    {
        using var r = TestRenderer.Render(Root("sat", new Content[] { MakeInput() }, ColorChannel.Saturation));

        Assert.Equal("100%", r.Find("input").GetProperty("value"));
    }

    [Fact]
    public void Arrow_up_and_down_step_by_one_and_commit_the_color()
    {
        var changes = new List<ColorValue>();
        using var r = TestRenderer.Render(Root("red", new Content[] { MakeInput() },
            ColorChannel.Red, defaultValue: Steel, onValueChange: changes.Add));

        var input = r.Find("input");
        Focus(r, input);

        TestKit.ArrowUp(r, input);
        Assert.Equal(new ColorValue(52, 102, 153, 0.75), Assert.Single(changes));
        Assert.Equal("52", input.GetProperty("value"));

        TestKit.ArrowDown(r, input);
        Assert.Equal(2, changes.Count);
        Assert.Equal(new ColorValue(51, 102, 153, 0.75), changes[1]);

        TestKit.Press(r, input, "PageUp");
        Assert.Equal(new ColorValue(61, 102, 153, 0.75), changes[2]);

        TestKit.Press(r, input, "PageDown");
        Assert.Equal(new ColorValue(51, 102, 153, 0.75), changes[3]);
        Assert.Equal("51", input.GetProperty("value"));
    }

    [Fact]
    public void Home_and_End_jump_to_the_channel_bounds_and_stepping_past_them_reports_nothing()
    {
        var changes = new List<ColorValue>();
        using var r = TestRenderer.Render(Root("red", new Content[] { MakeInput() },
            ColorChannel.Red, defaultValue: Steel, onValueChange: changes.Add));

        var input = r.Find("input");
        Focus(r, input);

        TestKit.Home(r, input);
        Assert.Equal(new ColorValue(0, 102, 153, 0.75), Assert.Single(changes));

        TestKit.End(r, input);
        Assert.Equal(new ColorValue(255, 102, 153, 0.75), changes[1]);
        Assert.Equal("255", input.GetProperty("value"));

        TestKit.ArrowUp(r, input);
        Assert.Equal(2, changes.Count);
    }

    [Fact]
    public void Hue_End_wraps_360_to_0()
    {
        var changes = new List<ColorValue>();
        using var r = TestRenderer.Render(Root("hue", new Content[] { MakeInput() },
            ColorChannel.Hue, defaultValue: ColorValue.Parse("hsl(120, 50%, 50%)"), onValueChange: changes.Add));

        var input = r.Find("input");
        Focus(r, input);
        TestKit.End(r, input);

        var color = Assert.Single(changes);
        Assert.Equal(0, color.GetChannel(ColorChannel.Hue));
        AssertChannelClose(50, color, ColorChannel.Saturation);
        AssertChannelClose(50, color, ColorChannel.Lightness);
        Assert.Equal("0\u00B0", input.GetProperty("value"));
    }

    [Fact]
    public void Typing_keeps_raw_text_until_blur_commits_parse_and_clamp()
    {
        var changes = new List<ColorValue>();
        using var r = TestRenderer.Render(Root("sat", new Content[] { MakeInput() },
            ColorChannel.Saturation, defaultValue: ColorValue.Parse("hsl(120, 50%, 50%)"), onValueChange: changes.Add));

        var input = r.Find("input");
        Focus(r, input);
        r.Input(input, "150%");
        Assert.Equal("150%", input.GetProperty("value"));
        Assert.Empty(changes);

        Blur(r, input);
        var color = Assert.Single(changes);
        AssertChannelClose(100, color, ColorChannel.Saturation);
        Assert.Equal("100%", input.GetProperty("value"));

        // A bare number without the suffix parses the same way.
        Focus(r, input);
        r.Input(input, "25");
        Blur(r, input);
        Assert.Equal(2, changes.Count);
        AssertChannelClose(25, changes[1], ColorChannel.Saturation);
        Assert.Equal("25%", input.GetProperty("value"));
    }

    [Fact]
    public void Invalid_and_empty_text_revert_and_report_nothing_and_Escape_reverts()
    {
        var changes = new List<ColorValue>();
        using var r = TestRenderer.Render(Root("red", new Content[] { MakeInput() },
            ColorChannel.Red, defaultValue: Steel, onValueChange: changes.Add));

        var input = r.Find("input");
        Focus(r, input);
        r.Input(input, "abc");
        Blur(r, input);
        Assert.Empty(changes);
        Assert.Equal("51", input.GetProperty("value"));

        Focus(r, input);
        r.Input(input, "");
        Blur(r, input);
        Assert.Empty(changes);
        Assert.Equal("51", input.GetProperty("value"));

        Focus(r, input);
        r.Input(input, "200");
        TestKit.Escape(r, input);
        Assert.Empty(changes);
        Assert.Equal("51", input.GetProperty("value"));

        // Enter commits.
        r.Input(input, "200");
        TestKit.Enter(r, input);
        Assert.Equal(new ColorValue(200, 102, 153, 0.75), Assert.Single(changes));
        Assert.Equal("200", input.GetProperty("value"));
    }

    [Fact]
    public void Committing_the_current_channel_value_fires_nothing()
    {
        var changes = new List<ColorValue>();
        using var r = TestRenderer.Render(Root("red", new Content[] { MakeInput() },
            ColorChannel.Red, defaultValue: Steel, onValueChange: changes.Add));

        var input = r.Find("input");
        Focus(r, input);
        r.Input(input, "51");
        Blur(r, input);
        Assert.Empty(changes);
    }

    [Fact]
    public void Alpha_steps_in_percents()
    {
        var changes = new List<ColorValue>();
        using var r = TestRenderer.Render(Root("alpha", new Content[] { MakeInput() },
            ColorChannel.Alpha, defaultValue: Steel, onValueChange: changes.Add));

        var input = r.Find("input");
        Assert.Equal("75%", input.GetProperty("value"));
        Focus(r, input);
        TestKit.ArrowUp(r, input);
        Assert.Equal(0.76, Assert.Single(changes).Alpha);
        Assert.Equal("76%", input.GetProperty("value"));
    }

    [Fact]
    public void Saturation_and_lightness_edits_preserve_the_other_hsl_channels()
    {
        var changes = new List<ColorValue>();
        using var r = TestRenderer.Render(Root("light", new Content[] { MakeInput() },
            ColorChannel.Lightness, defaultValue: ColorValue.Parse("hsl(120, 50%, 50%)"), onValueChange: changes.Add));

        var input = r.Find("input");
        Focus(r, input);
        TestKit.ArrowDown(r, input);
        var stepped = Assert.Single(changes);
        AssertChannelClose(120, stepped, ColorChannel.Hue);
        AssertChannelClose(50, stepped, ColorChannel.Saturation);
        AssertChannelClose(49, stepped, ColorChannel.Lightness);

        r.Input(input, "25%");
        Blur(r, input);
        var committed = changes[1];
        AssertChannelClose(120, committed, ColorChannel.Hue);
        AssertChannelClose(50, committed, ColorChannel.Saturation);
        AssertChannelClose(25, committed, ColorChannel.Lightness);
    }

    [Fact]
    public void Controlled_value_is_owned_by_the_caller_and_rejected_steps_revert_the_display()
    {
        var value = new Signal<ColorValue>(Steel);
        var changes = new List<ColorValue>();
        var writeBack = false;
        using var r = TestRenderer.Render(Root("red", new Content[] { MakeInput() },
            ColorChannel.Red, value: value,
            onValueChange: v =>
            {
                changes.Add(v);
                if (writeBack) value.Value = v;
            }));

        var input = r.Find("input");
        Assert.Equal("51", input.GetProperty("value"));

        Focus(r, input);
        TestKit.ArrowUp(r, input);
        Assert.Equal(new ColorValue(52, 102, 153, 0.75), Assert.Single(changes));
        Assert.Equal(Steel, value.Peek());
        Assert.Equal("51", input.GetProperty("value"));

        Blur(r, input);
        value.Value = new ColorValue(10, 102, 153, 0.75);
        Assert.Single(changes);
        Assert.Equal("10", input.GetProperty("value"));

        writeBack = true;
        Focus(r, input);
        TestKit.ArrowUp(r, input);
        Assert.Equal(new ColorValue(11, 102, 153, 0.75), value.Peek());
        Assert.Equal("11", input.GetProperty("value"));
    }

    [Fact]
    public void Disabled_and_readonly_block_edits_and_steps_and_publish_state()
    {
        var changes = new List<ColorValue>();
        using (var r = TestRenderer.Render(Root("red", new Content[] { MakeLabel(), MakeInput() },
            ColorChannel.Red, defaultValue: Steel, disabled: true, onValueChange: changes.Add)))
        {
            var input = r.Find("input");
            Assert.True(r.Find("[data-slot=color-channel-field]").HasAttribute("data-disabled"));
            Assert.True(input.HasAttribute("disabled"));
            Assert.Equal("true", input.GetAttribute("aria-disabled"));

            Focus(r, input);
            r.Input(input, "9");
            Blur(r, input);
            TestKit.ArrowUp(r, input);
            TestKit.End(r, input);
            Assert.Empty(changes);
            Assert.Equal("51", input.GetProperty("value"));
        }

        using var r2 = TestRenderer.Render(Root("red", new Content[] { MakeInput() },
            ColorChannel.Red, defaultValue: Steel, readOnly: true, onValueChange: changes.Add));
        var input2 = r2.Find("input");
        Assert.True(r2.Find("[data-slot=color-channel-field]").HasAttribute("data-readonly"));
        Assert.True(input2.HasAttribute("readonly"));
        Assert.Equal("true", input2.GetAttribute("aria-readonly"));

        Focus(r2, input2);
        r2.Input(input2, "9");
        Blur(r2, input2);
        TestKit.ArrowUp(r2, input2);
        Assert.Empty(changes);
        Assert.Equal("51", input2.GetProperty("value"));
    }

    [Fact]
    public void The_callers_attributes_land_on_root_label_and_input()
    {
        var label = MakeLabel();
        label.Attributes = new Content[] { Attr("data-testid", "the-label") };
        var inputPart = MakeInput();
        inputPart.Attributes = new Content[] { Attr("data-testid", "the-input"), Attr("aria-label", "Red") };
        var root = Root("red", new Content[] { label, inputPart }, ColorChannel.Red, defaultValue: Steel);
        root.Attributes = new Content[] { Attr("data-testid", "the-root") };

        using var r = TestRenderer.Render(root);

        Assert.Equal("color-channel-field", r.Find("[data-testid=the-root]").GetAttribute("data-slot"));
        Assert.Equal("red", r.Find("[data-testid=the-root]").GetAttribute("data-channel"));
        Assert.Equal("color-channel-field-label", r.Find("[data-testid=the-label]").GetAttribute("data-slot"));
        var inputEl = r.Find("[data-testid=the-input]");
        Assert.Equal("color-channel-field-input", inputEl.GetAttribute("data-slot"));
        Assert.Equal("Red", inputEl.GetAttribute("aria-label"));
        Assert.Equal("red", inputEl.GetAttribute("id"));
    }

    [Fact]
    public void A_part_outside_a_ColorChannelField_throws_the_context_error()
    {
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(MakeLabel()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(MakeInput()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(MakeDescription()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(MakeError()));
    }
}
