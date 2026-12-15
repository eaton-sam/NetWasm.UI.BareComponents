using NetWasm.UI;
using NetWasm.UI.BareComponents;
using NetWasm.UI.BareComponents.Color;
using NetWasm.UI.Reactive;
using NetWasm.UI.Testing;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents.Tests;

/// <summary>
/// Covers <see cref="ColorField"/> and its parts: labelled/described markup with wired
/// ids, raw-text typing and commit normalization in each display format, invalid text
/// staying raw with <c>data-invalid</c>, Escape revert, the controlled/uncontrolled
/// value triple (callback only for user commits), disabled/read-only/required state,
/// the hidden form input, and caller attributes.
/// </summary>
public class ColorFieldTests
{
    private static ColorFieldLabel MakeLabel(string text = "Color") => new()
    {
        ChildContent = new Slot(() => Text(text)),
    };

    private static ColorFieldDescription MakeDescription(string text = "Hex, rgb(...) or hsl(...).") => new()
    {
        ChildContent = new Slot(() => Text(text)),
    };

    private static ColorFieldError MakeError(string text = "That is not a color.") => new()
    {
        ChildContent = new Slot(() => Text(text)),
    };

    private static ColorFieldInput MakeInput() => new();

    private static ColorField Root(string? id, Content[] parts, Signal<ColorValue?>? value = null,
        ColorValue? defaultValue = null, Action<ColorValue?>? onValueChange = null,
        ColorFormat format = ColorFormat.Hex,
        bool required = false, bool disabled = false, bool readOnly = false, bool invalid = false,
        string? name = null) => new()
    {
        Id = id,
        Value = value,
        DefaultValue = defaultValue,
        OnValueChange = onValueChange,
        Format = format,
        Required = required,
        Disabled = disabled,
        ReadOnly = readOnly,
        Invalid = invalid,
        Name = name,
        ChildContent = new Slot(() => parts),
    };

    private static void Focus(TestRenderer r, TestElement el) => r.Dispatch(el, new DomEvent("focus"));

    private static void Blur(TestRenderer r, TestElement el) => r.Dispatch(el, new DomEvent("blur"));

    private static readonly ColorValue Red = new(255, 0, 0, 1);
    private static readonly ColorValue Lime = new(0, 255, 0, 1);
    private static readonly ColorValue Blue = new(0, 0, 255, 1);

    [Fact]
    public void Renders_root_label_input_description_and_error_with_wired_ids_and_hidden_input()
    {
        using var r = TestRenderer.Render(Root("brand", new Content[]
        {
            MakeLabel(), MakeInput(), MakeDescription(), MakeError(),
        }, defaultValue: Red, name: "brand-color"));

        var root = r.Find("[data-slot=color-field]");
        Assert.Equal("div", root.Tag);
        Assert.Equal("group", root.GetAttribute("role"));
        Assert.Equal("hex", root.GetAttribute("data-format"));

        var label = r.Find("label[data-slot=color-field-label]");
        Assert.Equal("brand-label", label.GetAttribute("id"));
        Assert.Equal("brand", label.GetAttribute("for"));
        Assert.Equal("Color", label.Text);

        var input = r.Find("input[data-slot=color-field-input]");
        Assert.Equal("brand", input.GetAttribute("id"));
        Assert.Equal("text", input.GetAttribute("type"));
        Assert.Equal("off", input.GetAttribute("autocomplete"));
        Assert.Equal("false", input.GetAttribute("spellcheck"));
        Assert.Equal("#FF0000", input.GetProperty("value"));
        Assert.Equal("hex", input.GetAttribute("data-format"));
        Assert.False(input.HasAttribute("name"));
        Assert.Equal("brand-description brand-error", input.GetAttribute("aria-describedby"));

        var hidden = r.Find("input[data-slot=color-field-hidden-input]");
        Assert.Equal("hidden", hidden.GetAttribute("type"));
        Assert.Equal("brand-color", hidden.GetAttribute("name"));
        Assert.Equal("rgb(255, 0, 0)", hidden.GetProperty("value"));
    }

    [Fact]
    public void An_empty_field_shows_no_text_and_no_hidden_input_without_a_name()
    {
        using var r = TestRenderer.Render(Root("brand", new Content[] { MakeLabel(), MakeInput() }));

        Assert.Equal("", r.Find("input[data-slot=color-field-input]").GetProperty("value"));
        Assert.Empty(r.FindAll("[data-slot=color-field-hidden-input]"));
    }

    [Fact]
    public void Generates_the_input_id_and_derives_the_part_ids_from_it()
    {
        using var r = TestRenderer.Render(Root(null, new Content[] { MakeLabel(), MakeInput(), MakeDescription() }));

        var input = r.Find("input");
        var inputId = input.GetAttribute("id");
        Assert.NotNull(inputId);
        Assert.StartsWith("color-field", inputId);
        Assert.Equal(inputId, r.Find("label").GetAttribute("for"));
        Assert.Equal(inputId + "-label", r.Find("label").GetAttribute("id"));
        Assert.Equal(inputId + "-description", input.GetAttribute("aria-describedby"));
    }

    [Fact]
    public void Typing_keeps_raw_text_and_blur_commits_and_normalizes_to_hex()
    {
        var changes = new List<ColorValue?>();
        using var r = TestRenderer.Render(Root("brand", new Content[] { MakeLabel(), MakeInput() },
            defaultValue: Red, name: "brand-color", onValueChange: changes.Add));

        var input = r.Find("input");
        Focus(r, input);
        r.Input(input, "rgb(0, 128, 255)");
        Assert.Equal("rgb(0, 128, 255)", input.GetProperty("value"));
        Assert.Empty(changes);
        Assert.Equal("rgb(255, 0, 0)", r.Find("[data-slot=color-field-hidden-input]").GetProperty("value"));

        Blur(r, input);
        Assert.Equal(new ColorValue?(new ColorValue(0, 128, 255, 1)), Assert.Single(changes));
        Assert.Equal("#0080FF", input.GetProperty("value"));
        Assert.Equal("rgb(0, 128, 255)", r.Find("[data-slot=color-field-hidden-input]").GetProperty("value"));
    }

    [Fact]
    public void Enter_commits_and_Escape_reverts_the_raw_text()
    {
        var changes = new List<ColorValue?>();
        using var r = TestRenderer.Render(Root("brand", new Content[] { MakeInput() },
            defaultValue: Red, onValueChange: changes.Add));

        var input = r.Find("input");
        Focus(r, input);
        r.Input(input, "#00ff00");
        TestKit.Enter(r, input);
        Assert.Equal(new ColorValue?(Lime), Assert.Single(changes));
        Assert.Equal("#00FF00", input.GetProperty("value"));

        r.Input(input, "not-a-color");
        Assert.Equal("not-a-color", input.GetProperty("value"));
        TestKit.Escape(r, input);
        Assert.Single(changes);
        Assert.Equal("#00FF00", input.GetProperty("value"));
        Assert.False(r.Find("[data-slot=color-field]").HasAttribute("data-invalid"));
    }

    [Fact]
    public void Invalid_text_stays_raw_publishes_invalid_and_changes_nothing_until_fixed()
    {
        var changes = new List<ColorValue?>();
        using var r = TestRenderer.Render(Root("brand", new Content[] { MakeLabel(), MakeInput() },
            defaultValue: Red, name: "brand-color", onValueChange: changes.Add));

        var input = r.Find("input");
        Focus(r, input);
        r.Input(input, "#12zz");
        Blur(r, input);

        // The raw text stays, the value and the hidden input are untouched, and the
        // field publishes its invalid state on the root and the input.
        Assert.Equal("#12zz", input.GetProperty("value"));
        Assert.Empty(changes);
        Assert.Equal("rgb(255, 0, 0)", r.Find("[data-slot=color-field-hidden-input]").GetProperty("value"));
        Assert.True(r.Find("[data-slot=color-field]").HasAttribute("data-invalid"));
        Assert.True(input.HasAttribute("data-invalid"));
        Assert.Equal("true", input.GetAttribute("aria-invalid"));

        // Coming back: typing parseable text clears the invalid flag immediately, but
        // the value still only changes on commit.
        Focus(r, input);
        Assert.Equal("#12zz", input.GetProperty("value"));
        r.Input(input, "#0000FF");
        Assert.False(r.Find("[data-slot=color-field]").HasAttribute("data-invalid"));
        Assert.Empty(changes);

        Blur(r, input);
        Assert.Equal(new ColorValue?(Blue), Assert.Single(changes));
        Assert.Equal("#0000FF", input.GetProperty("value"));
        Assert.False(input.HasAttribute("aria-invalid"));
    }

    [Fact]
    public void Committing_the_current_color_fires_nothing()
    {
        var changes = new List<ColorValue?>();
        using var r = TestRenderer.Render(Root("brand", new Content[] { MakeInput() },
            defaultValue: Red, onValueChange: changes.Add));

        var input = r.Find("input");
        Focus(r, input);
        r.Input(input, "hsl(0, 100%, 50%)");
        Blur(r, input);

        Assert.Empty(changes);
        Assert.Equal("#FF0000", input.GetProperty("value"));
    }

    [Fact]
    public void The_display_format_normalizes_commits_but_parsing_accepts_every_form()
    {
        var changes = new List<ColorValue?>();
        using (var r = TestRenderer.Render(Root("brand", new Content[] { MakeInput() },
            defaultValue: Red, format: ColorFormat.Rgb, onValueChange: changes.Add)))
        {
            var input = r.Find("input");
            Assert.Equal("rgb(255, 0, 0)", input.GetProperty("value"));
            Assert.Equal("rgb", r.Find("[data-slot=color-field]").GetAttribute("data-format"));

            Focus(r, input);
            r.Input(input, "#00FF00");
            Blur(r, input);
            Assert.Equal("rgb(0, 255, 0)", input.GetProperty("value"));
        }

        Assert.Equal(new ColorValue?(Lime), Assert.Single(changes));

        using var r2 = TestRenderer.Render(Root("brand", new Content[] { MakeInput() },
            defaultValue: Red, format: ColorFormat.Hsl));
        var input2 = r2.Find("input");
        Assert.Equal("hsl(0, 100%, 50%)", input2.GetProperty("value"));
        Assert.Equal("hsl", r2.Find("[data-slot=color-field]").GetAttribute("data-format"));

        Focus(r2, input2);
        r2.Input(input2, "rgb(0, 0, 255)");
        Blur(r2, input2);
        Assert.Equal("hsl(240, 100%, 50%)", input2.GetProperty("value"));
    }

    [Fact]
    public void Alpha_commits_and_normalizes_to_eight_digit_hex()
    {
        var changes = new List<ColorValue?>();
        using var r = TestRenderer.Render(Root("brand", new Content[] { MakeInput() },
            defaultValue: Red, name: "brand-color", onValueChange: changes.Add));

        var input = r.Find("input");
        Focus(r, input);
        r.Input(input, "rgba(255, 0, 0, 0.5)");
        Blur(r, input);

        Assert.Equal(new ColorValue?(new ColorValue(255, 0, 0, 0.5)), Assert.Single(changes));
        Assert.Equal("#FF000080", input.GetProperty("value"));
        Assert.Equal("rgba(255, 0, 0, 0.5)", r.Find("[data-slot=color-field-hidden-input]").GetProperty("value"));
    }

    [Fact]
    public void Controlled_value_is_owned_by_the_caller_and_rejected_commits_revert_the_display()
    {
        var value = new Signal<ColorValue?>(Red);
        var changes = new List<ColorValue?>();
        var writeBack = false;
        using var r = TestRenderer.Render(Root("brand", new Content[] { MakeInput() },
            value: value,
            onValueChange: v =>
            {
                changes.Add(v);
                if (writeBack) value.Value = v;
            }));

        var input = r.Find("input");
        Assert.Equal("#FF0000", input.GetProperty("value"));
        Assert.Empty(changes);

        // Rejected: the callback fires, the signal is untouched, the display reverts.
        Focus(r, input);
        r.Input(input, "#00FF00");
        Blur(r, input);
        Assert.Equal(new ColorValue?(Lime), Assert.Single(changes));
        Assert.Equal(new ColorValue?(Red), value.Peek());
        Assert.Equal("#FF0000", input.GetProperty("value"));

        // The caller writing the signal is not a user change: no callback, display follows.
        value.Value = Blue;
        Assert.Single(changes);
        Assert.Equal("#0000FF", input.GetProperty("value"));

        // Now the callback writes back, so commits land.
        writeBack = true;
        Focus(r, input);
        r.Input(input, "#FFFFFF");
        Blur(r, input);
        Assert.Equal(new ColorValue?(ColorValue.White), value.Peek());
        Assert.Equal("#FFFFFF", input.GetProperty("value"));
    }

    [Fact]
    public void Clearing_a_valued_field_is_invalid_but_blurring_an_untouched_empty_one_is_a_no_op()
    {
        var changes = new List<ColorValue?>();
        using (var r = TestRenderer.Render(Root("brand", new Content[] { MakeInput() },
            defaultValue: Red, onValueChange: changes.Add)))
        {
            var input = r.Find("input");
            Focus(r, input);
            r.Input(input, "");
            Blur(r, input);
            Assert.Equal("", input.GetProperty("value"));
            Assert.True(r.Find("[data-slot=color-field]").HasAttribute("data-invalid"));
            Assert.Empty(changes);

            TestKit.Escape(r, input);
            Assert.Equal("#FF0000", input.GetProperty("value"));
            Assert.False(r.Find("[data-slot=color-field]").HasAttribute("data-invalid"));
        }

        using var r2 = TestRenderer.Render(Root("brand", new Content[] { MakeInput() }, onValueChange: changes.Add));
        var input2 = r2.Find("input");
        Focus(r2, input2);
        Blur(r2, input2);
        Assert.False(r2.Find("[data-slot=color-field]").HasAttribute("data-invalid"));
        Assert.Empty(changes);
    }

    [Fact]
    public void Disabled_and_readonly_block_commits_and_publish_state()
    {
        var changes = new List<ColorValue?>();
        using (var r = TestRenderer.Render(Root("brand", new Content[] { MakeLabel(), MakeInput() },
            defaultValue: Red, disabled: true, onValueChange: changes.Add)))
        {
            var input = r.Find("input");
            Assert.True(r.Find("[data-slot=color-field]").HasAttribute("data-disabled"));
            Assert.True(r.Find("[data-slot=color-field-label]").HasAttribute("data-disabled"));
            Assert.True(input.HasAttribute("data-disabled"));
            Assert.True(input.HasAttribute("disabled"));
            Assert.Equal("true", input.GetAttribute("aria-disabled"));

            Focus(r, input);
            r.Input(input, "#00FF00");
            Blur(r, input);
            TestKit.Enter(r, input);
            Assert.Empty(changes);
            Assert.Equal("#FF0000", input.GetProperty("value"));
        }

        using var r2 = TestRenderer.Render(Root("brand", new Content[] { MakeLabel(), MakeInput() },
            defaultValue: Red, readOnly: true, onValueChange: changes.Add));
        var input2 = r2.Find("input");
        Assert.True(r2.Find("[data-slot=color-field]").HasAttribute("data-readonly"));
        Assert.True(input2.HasAttribute("data-readonly"));
        Assert.True(input2.HasAttribute("readonly"));
        Assert.Equal("true", input2.GetAttribute("aria-readonly"));

        Focus(r2, input2);
        r2.Input(input2, "#00FF00");
        Blur(r2, input2);
        Assert.Empty(changes);
        Assert.Equal("#FF0000", input2.GetProperty("value"));
    }

    [Fact]
    public void Required_and_invalid_props_publish_aria_and_data_state()
    {
        using var r = TestRenderer.Render(Root("brand", new Content[] { MakeLabel(), MakeInput() },
            defaultValue: Red, required: true, invalid: true));

        var root = r.Find("[data-slot=color-field]");
        var input = r.Find("input[data-slot=color-field-input]");
        var label = r.Find("[data-slot=color-field-label]");
        foreach (var el in new[] { root, input, label })
        {
            Assert.True(el.HasAttribute("data-required"));
            Assert.True(el.HasAttribute("data-invalid"));
            Assert.False(el.HasAttribute("data-disabled"));
            Assert.False(el.HasAttribute("data-readonly"));
        }

        Assert.True(input.HasAttribute("required"));
        Assert.Equal("true", input.GetAttribute("aria-required"));
        Assert.Equal("true", input.GetAttribute("aria-invalid"));
    }

    [Fact]
    public void Flags_follow_their_signals()
    {
        var disabled = new Signal<bool>(false);
        var invalid = new Signal<bool>(false);
        var root = Root("brand", new Content[] { MakeInput() }, defaultValue: Red);
        root.Disabled = disabled;
        root.Invalid = invalid;
        using var r = TestRenderer.Render(root);

        var input = r.Find("input");
        Assert.False(input.HasAttribute("disabled"));

        disabled.Value = true;
        Assert.True(input.HasAttribute("disabled"));
        Assert.Equal("true", input.GetAttribute("aria-disabled"));

        invalid.Value = true;
        Assert.True(r.Find("[data-slot=color-field]").HasAttribute("data-invalid"));
        Assert.Equal("true", input.GetAttribute("aria-invalid"));

        invalid.Value = false;
        Assert.False(r.Find("[data-slot=color-field]").HasAttribute("data-invalid"));
    }

    [Fact]
    public void The_callers_attributes_land_on_root_label_and_input()
    {
        var label = MakeLabel();
        label.Attributes = new Content[] { Attr("data-testid", "the-label") };
        var inputPart = MakeInput();
        inputPart.Attributes = new Content[] { Attr("data-testid", "the-input"), Attr("placeholder", "#FF0000") };
        var root = Root("brand", new Content[] { label, inputPart }, defaultValue: Red);
        root.Attributes = new Content[] { Attr("data-testid", "the-root") };

        using var r = TestRenderer.Render(root);

        Assert.Equal("color-field", r.Find("[data-testid=the-root]").GetAttribute("data-slot"));
        Assert.Equal("color-field-label", r.Find("[data-testid=the-label]").GetAttribute("data-slot"));
        var inputEl = r.Find("[data-testid=the-input]");
        Assert.Equal("color-field-input", inputEl.GetAttribute("data-slot"));
        Assert.Equal("#FF0000", inputEl.GetAttribute("placeholder"));
        Assert.Equal("brand", inputEl.GetAttribute("id"));
    }

    [Fact]
    public void A_part_outside_a_ColorField_throws_the_context_error()
    {
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(MakeLabel()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(MakeInput()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(MakeDescription()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(MakeError()));
    }
}
