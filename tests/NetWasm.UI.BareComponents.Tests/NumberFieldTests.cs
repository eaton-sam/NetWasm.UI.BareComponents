using NetWasm.UI;
using NetWasm.UI.BareComponents.Forms;
using NetWasm.UI.Reactive;
using NetWasm.UI.Testing;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents.Tests;

/// <summary>
/// Covers <see cref="NumberField"/> and its parts: spinbutton markup and ARIA wiring, the
/// raw-text edit/commit/revert cycle (parse, clamp, snap, invalid and empty commits),
/// keyboard stepping (arrows, PageUp/PageDown, Home/End) and the spin buttons, the
/// controlled/uncontrolled value triple (callback only for user commits, rejected commits
/// re-displayed), custom parse/format, the hidden form input, and disabled/read-only state.
/// </summary>
public class NumberFieldTests
{
    private static NumberFieldLabel MakeLabel(string text = "Count") => new()
    {
        ChildContent = new Slot(() => Text(text)),
    };

    private static NumberFieldDescription MakeDescription(string text = "Whole numbers.") => new()
    {
        ChildContent = new Slot(() => Text(text)),
    };

    private static NumberFieldError MakeError(string text = "Enter a number.") => new()
    {
        ChildContent = new Slot(() => Text(text)),
    };

    private static NumberFieldInput MakeInput() => new();

    private static NumberFieldIncrement MakeIncrement() => new()
    {
        ChildContent = new Slot(() => Text("+")),
    };

    private static NumberFieldDecrement MakeDecrement() => new()
    {
        ChildContent = new Slot(() => Text("-")),
    };

    private static NumberField Root(string? id, Content[] parts, Signal<double?>? value = null,
        double? defaultValue = null, Action<double?>? onValueChange = null,
        double? min = null, double? max = null, double step = 1, double largeStep = 10,
        bool required = false, bool disabled = false, bool readOnly = false, bool invalid = false,
        string? name = null, Func<string, double?>? parse = null, Func<double, string>? format = null) => new()
    {
        Id = id,
        Value = value,
        DefaultValue = defaultValue,
        OnValueChange = onValueChange,
        Min = min,
        Max = max,
        Step = step,
        LargeStep = largeStep,
        Required = required,
        Disabled = disabled,
        ReadOnly = readOnly,
        Invalid = invalid,
        Name = name,
        Parse = parse,
        Format = format,
        ChildContent = new Slot(() => parts),
    };

    private static void Focus(TestRenderer r, TestElement el) => r.Dispatch(el, new DomEvent("focus"));

    private static void Blur(TestRenderer r, TestElement el) => r.Dispatch(el, new DomEvent("blur"));

    [Fact]
    public void Renders_root_label_input_buttons_description_and_error_with_wired_ids()
    {
        using var r = TestRenderer.Render(Root("count", new Content[]
        {
            MakeLabel(), MakeIncrement(), MakeInput(), MakeDecrement(), MakeDescription(), MakeError(),
        }, defaultValue: 4, min: 0, max: 100, name: "count"));

        var root = r.Find("[data-slot=number-field]");
        Assert.Equal("div", root.Tag);
        Assert.Equal("group", root.GetAttribute("role"));

        var label = r.Find("label[data-slot=number-field-label]");
        Assert.Equal("count-label", label.GetAttribute("id"));
        Assert.Equal("count", label.GetAttribute("for"));
        Assert.Equal("Count", label.Text);

        var input = r.Find("input[data-slot=number-field-input]");
        Assert.Equal("count", input.GetAttribute("id"));
        Assert.Equal("text", input.GetAttribute("type"));
        Assert.Equal("decimal", input.GetAttribute("inputmode"));
        Assert.Equal("spinbutton", input.GetAttribute("role"));
        Assert.Equal("4", input.GetProperty("value"));
        Assert.Equal("4", input.GetAttribute("aria-valuenow"));
        Assert.Equal("4", input.GetAttribute("aria-valuetext"));
        Assert.Equal("0", input.GetAttribute("aria-valuemin"));
        Assert.Equal("100", input.GetAttribute("aria-valuemax"));
        Assert.Equal("count-description count-error", input.GetAttribute("aria-describedby"));

        var increment = r.Find("button[data-slot=number-field-increment]");
        Assert.Equal("button", increment.Tag);
        Assert.Equal("Increase", increment.GetAttribute("aria-label"));
        Assert.Equal("count", increment.GetAttribute("aria-controls"));
        Assert.Equal("-1", increment.GetAttribute("tabindex"));
        Assert.False(increment.HasAttribute("disabled"));

        var decrement = r.Find("button[data-slot=number-field-decrement]");
        Assert.Equal("Decrease", decrement.GetAttribute("aria-label"));
        Assert.Equal("count", decrement.GetAttribute("aria-controls"));

        var description = r.Find("[data-slot=number-field-description]");
        Assert.Equal("count-description", description.GetAttribute("id"));

        var error = r.Find("[data-slot=number-field-error]");
        Assert.Equal("count-error", error.GetAttribute("id"));
        Assert.Equal("alert", error.GetAttribute("role"));

        var hidden = r.Find("input[data-slot=number-field-hidden-input]");
        Assert.Equal("count", hidden.GetAttribute("name"));
        Assert.Equal("4", hidden.GetProperty("value"));
    }

    [Fact]
    public void Empty_field_publishes_no_value_aria_and_no_hidden_input_without_a_name()
    {
        using var r = TestRenderer.Render(Root("count", new Content[] { MakeInput() }, min: 0, max: 100));

        var input = r.Find("input[data-slot=number-field-input]");
        Assert.Equal("", input.GetProperty("value"));
        Assert.False(input.HasAttribute("aria-valuenow"));
        Assert.False(input.HasAttribute("aria-valuetext"));
        Assert.Equal("0", input.GetAttribute("aria-valuemin"));
        Assert.Equal("100", input.GetAttribute("aria-valuemax"));
        Assert.Empty(r.FindAll("[data-slot=number-field-hidden-input]"));
    }

    [Fact]
    public void Unbounded_field_publishes_no_min_or_max_aria()
    {
        using var r = TestRenderer.Render(Root("count", new Content[] { MakeInput() }, defaultValue: 2));

        var input = r.Find("input");
        Assert.False(input.HasAttribute("aria-valuemin"));
        Assert.False(input.HasAttribute("aria-valuemax"));
        Assert.Equal("2", input.GetAttribute("aria-valuenow"));
    }

    [Fact]
    public void Typing_keeps_raw_text_until_blur_commits_parse_clamp_and_format()
    {
        var changes = new List<double?>();
        using var r = TestRenderer.Render(Root("count", new Content[] { MakeLabel(), MakeInput() },
            defaultValue: 4, max: 100, step: 0.5, onValueChange: changes.Add));

        var input = r.Find("input");
        Focus(r, input);
        r.Input(input, "12.50");
        // Raw text while editing; nothing reported yet.
        Assert.Equal("12.50", input.GetProperty("value"));
        Assert.Empty(changes);

        Blur(r, input);
        Assert.Equal(new double?[] { 12.5 }, changes);
        Assert.Equal("12.5", input.GetProperty("value"));
    }

    [Fact]
    public void Commit_clamps_to_min_and_max_and_snaps_to_the_step_grid()
    {
        var changes = new List<double?>();
        using var r = TestRenderer.Render(Root("count", new Content[] { MakeInput() },
            defaultValue: 1, min: 1, max: 10, step: 2, onValueChange: changes.Add));

        var input = r.Find("input");

        // 150 clamps to the maximum, 10 (the grid snap of the clamped value,
        // halves away from zero, then clamps back to the maximum).
        Focus(r, input);
        r.Input(input, "150");
        Blur(r, input);
        Assert.Equal(new double?[] { 10 }, changes);
        Assert.Equal("10", input.GetProperty("value"));

        // 4 snaps to the same grid (1, 3, 5, 7, 9): -> 5 (the half between 3 and 5
        // rounds away from zero, not to the even multiple).
        Focus(r, input);
        r.Input(input, "4");
        Blur(r, input);
        Assert.Equal(new double?[] { 10, 5 }, changes);

        // -40 clamps to the minimum.
        Focus(r, input);
        r.Input(input, "-40");
        Blur(r, input);
        Assert.Equal(new double?[] { 10, 5, 1 }, changes);
        Assert.Equal("1", input.GetProperty("value"));
    }

    [Fact]
    public void Enter_commits_and_Escape_reverts_the_raw_text()
    {
        var changes = new List<double?>();
        using var r = TestRenderer.Render(Root("count", new Content[] { MakeInput() },
            defaultValue: 4, onValueChange: changes.Add));

        var input = r.Find("input");
        Focus(r, input);
        r.Input(input, "9");
        TestKit.Enter(r, input);
        Assert.Equal(new double?[] { 9 }, changes);
        Assert.Equal("9", input.GetProperty("value"));

        r.Input(input, "42");
        Assert.Equal("42", input.GetProperty("value"));
        TestKit.Escape(r, input);
        Assert.Equal(new double?[] { 9 }, changes);
        Assert.Equal("9", input.GetProperty("value"));
    }

    [Fact]
    public void Invalid_text_on_commit_reverts_and_reports_nothing()
    {
        var changes = new List<double?>();
        using var r = TestRenderer.Render(Root("count", new Content[] { MakeInput() },
            defaultValue: 4, onValueChange: changes.Add));

        var input = r.Find("input");
        Focus(r, input);
        r.Input(input, "abc");
        Blur(r, input);

        Assert.Empty(changes);
        Assert.Equal("4", input.GetProperty("value"));
    }

    [Fact]
    public void Empty_text_on_commit_commits_the_empty_value()
    {
        var changes = new List<double?>();
        using var r = TestRenderer.Render(Root("count", new Content[] { MakeInput() },
            defaultValue: 4, onValueChange: changes.Add));

        var input = r.Find("input");
        Focus(r, input);
        r.Input(input, "");
        Blur(r, input);

        Assert.Equal(new double?[] { null }, changes);
        Assert.Equal("", input.GetProperty("value"));
        Assert.False(input.HasAttribute("aria-valuenow"));
    }

    [Fact]
    public void Arrow_up_and_down_step_by_step_and_commit()
    {
        var changes = new List<double?>();
        using var r = TestRenderer.Render(Root("count", new Content[] { MakeInput() },
            defaultValue: 0, step: 4, onValueChange: changes.Add));

        var input = r.Find("input");
        Focus(r, input);

        TestKit.ArrowUp(r, input);
        Assert.Equal(new double?[] { 4 }, changes);
        Assert.Equal("4", input.GetProperty("value"));

        TestKit.ArrowUp(r, input);
        Assert.Equal(new double?[] { 4, 8 }, changes);

        TestKit.ArrowDown(r, input);
        Assert.Equal(new double?[] { 4, 8, 4 }, changes);
        Assert.Equal("4", input.GetProperty("value"));
    }

    [Fact]
    public void Page_keys_step_by_large_step_and_home_end_jump_to_the_bounds()
    {
        var changes = new List<double?>();
        using var r = TestRenderer.Render(Root("count", new Content[] { MakeInput() },
            defaultValue: 20, min: 5, max: 50, step: 1, largeStep: 10, onValueChange: changes.Add));

        var input = r.Find("input");
        Focus(r, input);

        TestKit.Press(r, input, "PageUp");
        Assert.Equal(new double?[] { 30 }, changes);

        TestKit.Press(r, input, "PageDown");
        Assert.Equal(new double?[] { 30, 20 }, changes);

        TestKit.Home(r, input);
        Assert.Equal(new double?[] { 30, 20, 5 }, changes);

        TestKit.End(r, input);
        Assert.Equal(new double?[] { 30, 20, 5, 50 }, changes);
        Assert.Equal("50", input.GetProperty("value"));
    }

    [Fact]
    public void Stepping_past_a_bound_clamps_and_reports_nothing_further()
    {
        var changes = new List<double?>();
        using var r = TestRenderer.Render(Root("count", new Content[] { MakeInput() },
            defaultValue: 10, max: 10, onValueChange: changes.Add));

        var input = r.Find("input");
        Focus(r, input);
        TestKit.ArrowUp(r, input);
        Assert.Empty(changes);
        Assert.Equal("10", input.GetProperty("value"));
    }

    [Fact]
    public void Spin_buttons_step_by_step_focus_the_input_and_disable_at_the_bounds()
    {
        var changes = new List<double?>();
        using var r = TestRenderer.Render(Root("count", new Content[]
        {
            MakeDecrement(), MakeInput(), MakeIncrement(),
        }, defaultValue: 0, min: 0, max: 10, step: 5, onValueChange: changes.Add));

        var input = r.Find("input[data-slot=number-field-input]");
        var increment = r.Find("[data-slot=number-field-increment]");
        var decrement = r.Find("[data-slot=number-field-decrement]");

        // At the minimum the decrement button is disabled, the increment is not.
        Assert.True(decrement.HasAttribute("disabled"));
        Assert.False(increment.HasAttribute("disabled"));

        r.Click(increment);
        Assert.Equal(new double?[] { 5 }, changes);
        TestKit.AssertFocused(r, input);
        Assert.False(decrement.HasAttribute("disabled"));

        r.Click(increment);
        Assert.Equal(new double?[] { 5, 10 }, changes);
        Assert.True(increment.HasAttribute("disabled"));

        r.Click(decrement);
        Assert.Equal(new double?[] { 5, 10, 5 }, changes);
        Assert.Equal("5", input.GetProperty("value"));
    }

    [Fact]
    public void Stepping_snaps_the_base_to_the_grid_first_and_moves_exactly_one_step()
    {
        var changes = new List<double?>();
        // The current value (20) sits off the step grid and beyond the maximum:
        // snapping it (to the top grid point, 9) before stepping down lands on 6 —
        // exactly one grid step below the snapped base, never skipping a point.
        using var r = TestRenderer.Render(Root("count", new Content[] { MakeInput() },
            defaultValue: 20, min: 0, max: 10, step: 3, onValueChange: changes.Add));

        var input = r.Find("input");
        Focus(r, input);
        TestKit.ArrowDown(r, input);
        Assert.Equal(new double?[] { 6 }, changes);
        Assert.Equal("6", input.GetProperty("value"));

        TestKit.ArrowUp(r, input);
        Assert.Equal(new double?[] { 6, 9 }, changes);

        // Stepping up from the top grid point below the off-grid maximum (10)
        // normalizes straight back to 9: no change, no callback.
        TestKit.ArrowUp(r, input);
        Assert.Equal(new double?[] { 6, 9 }, changes);
        Assert.Equal("9", input.GetProperty("value"));
    }

    [Fact]
    public void Spin_buttons_disable_when_the_normalized_next_value_equals_the_snapped_current()
    {
        // Off-grid current value near the bound: 9.5 snaps to 9, and stepping up
        // from 9 normalizes back to 9 (the maximum, 10, is off the step-3 grid),
        // so the increment button is disabled even though 9.5 is not the maximum.
        using (var r = TestRenderer.Render(Root("count", new Content[]
        {
            MakeDecrement(), MakeInput(), MakeIncrement(),
        }, defaultValue: 9.5, min: 0, max: 10, step: 3)))
        {
            Assert.True(r.Find("[data-slot=number-field-increment]").HasAttribute("disabled"));
            Assert.False(r.Find("[data-slot=number-field-decrement]").HasAttribute("disabled"));
        }

        // The top grid point below an off-grid maximum disables increment too.
        using (var r = TestRenderer.Render(Root("count", new Content[]
        {
            MakeDecrement(), MakeInput(), MakeIncrement(),
        }, defaultValue: 9, min: 0, max: 10, step: 3)))
        {
            Assert.True(r.Find("[data-slot=number-field-increment]").HasAttribute("disabled"));
            Assert.False(r.Find("[data-slot=number-field-decrement]").HasAttribute("disabled"));
        }

        // Off-grid current value near the minimum: 0.4 snaps to 0, and stepping
        // down normalizes back to the minimum, so decrement is disabled.
        using (var r = TestRenderer.Render(Root("count", new Content[]
        {
            MakeDecrement(), MakeInput(), MakeIncrement(),
        }, defaultValue: 0.4, min: 0, max: 10, step: 3)))
        {
            Assert.True(r.Find("[data-slot=number-field-decrement]").HasAttribute("disabled"));
            Assert.False(r.Find("[data-slot=number-field-increment]").HasAttribute("disabled"));
        }
    }

    [Fact]
    public void Spin_button_labels_come_from_the_Label_props()
    {
        var increment = new NumberFieldIncrement { Label = "Plus" };
        var decrement = new NumberFieldDecrement { Label = "Minus" };
        using var r = TestRenderer.Render(Root("count", new Content[] { decrement, MakeInput(), increment }));

        Assert.Equal("Plus", r.Find("[data-slot=number-field-increment]").GetAttribute("aria-label"));
        Assert.Equal("Minus", r.Find("[data-slot=number-field-decrement]").GetAttribute("aria-label"));
    }

    [Fact]
    public void Controlled_value_is_owned_by_the_caller_and_rejected_commits_revert_the_display()
    {
        var value = new Signal<double?>(4);
        var changes = new List<double?>();
        var writeBack = false;
        using var r = TestRenderer.Render(Root("count", new Content[] { MakeInput() },
            value: value,
            onValueChange: v =>
            {
                changes.Add(v);
                if (writeBack) value.Value = v;
            }));

        var input = r.Find("input");
        Assert.Equal("4", input.GetProperty("value"));
        Assert.Empty(changes);

        // Stepping fires the callback but, rejected, the signal and display stay at 4.
        Focus(r, input);
        TestKit.ArrowUp(r, input);
        Assert.Equal(new double?[] { 5 }, changes);
        Assert.Equal(4, value.Peek());
        Blur(r, input);
        Assert.Equal("4", input.GetProperty("value"));

        // The caller writing the signal is not a user change: no callback, display follows.
        value.Value = 9;
        Assert.Single(changes);
        Assert.Equal("9", input.GetProperty("value"));

        // Now the callback writes back, so commits land.
        writeBack = true;
        Focus(r, input);
        r.Input(input, "12");
        Blur(r, input);
        Assert.Equal(12, value.Peek());
        Assert.Equal("12", input.GetProperty("value"));
    }

    [Fact]
    public void Custom_parse_and_format_are_used_for_display_while_aria_and_hidden_stay_plain()
    {
        var changes = new List<double?>();
        Func<string, double?> percentParse = text =>
        {
            var trimmed = NumberFieldState.TrimAscii(text);
            if (!trimmed.EndsWith("%")) return null;
            var parsed = NumberFieldState.DefaultParse(trimmed.Substring(0, trimmed.Length - 1));
            return parsed.HasValue ? parsed.Value / 100 : null;
        };
        using var r = TestRenderer.Render(Root("ratio", new Content[] { MakeInput() },
            defaultValue: 0.5, step: 0.25, name: "ratio", parse: percentParse,
            format: v => NumberFieldState.DefaultFormat(v) + "%",
            onValueChange: changes.Add));

        var input = r.Find("input[data-slot=number-field-input]");
        Assert.Equal("0.5%", input.GetProperty("value"));
        Assert.Equal("0.5%", input.GetAttribute("aria-valuetext"));
        Assert.Equal("0.5", input.GetAttribute("aria-valuenow"));
        Assert.Equal("0.5", r.Find("[data-slot=number-field-hidden-input]").GetProperty("value"));

        Focus(r, input);
        r.Input(input, "25%");
        Blur(r, input);
        Assert.Equal(new double?[] { 0.25 }, changes);
        Assert.Equal("0.25%", input.GetProperty("value"));
        Assert.Equal("0.25", r.Find("[data-slot=number-field-hidden-input]").GetProperty("value"));

        // Without the percent sign the custom parser rejects the text: revert, no report.
        Focus(r, input);
        r.Input(input, "75");
        Blur(r, input);
        Assert.Single(changes);
        Assert.Equal("0.25%", input.GetProperty("value"));
    }

    [Fact]
    public void Disabled_blocks_edits_steps_and_buttons_and_publishes_state()
    {
        var changes = new List<double?>();
        using var r = TestRenderer.Render(Root("count", new Content[]
        {
            MakeLabel(), MakeDecrement(), MakeInput(), MakeIncrement(),
        }, defaultValue: 4, disabled: true, onValueChange: changes.Add));

        var root = r.Find("[data-slot=number-field]");
        var input = r.Find("input[data-slot=number-field-input]");
        Assert.True(root.HasAttribute("data-disabled"));
        Assert.True(input.HasAttribute("disabled"));
        Assert.Equal("true", input.GetAttribute("aria-disabled"));
        Assert.True(r.Find("[data-slot=number-field-increment]").HasAttribute("disabled"));
        Assert.True(r.Find("[data-slot=number-field-decrement]").HasAttribute("disabled"));

        Focus(r, input);
        r.Input(input, "9");
        Blur(r, input);
        TestKit.ArrowUp(r, input);
        r.Click(r.Find("[data-slot=number-field-increment]"));

        Assert.Empty(changes);
        Assert.Equal("4", input.GetProperty("value"));
    }

    [Fact]
    public void Readonly_blocks_edits_and_steps_and_publishes_state()
    {
        var changes = new List<double?>();
        using var r = TestRenderer.Render(Root("count", new Content[] { MakeInput() },
            defaultValue: 4, readOnly: true, onValueChange: changes.Add));

        var input = r.Find("input");
        Assert.True(r.Find("[data-slot=number-field]").HasAttribute("data-readonly"));
        Assert.True(input.HasAttribute("readonly"));
        Assert.Equal("true", input.GetAttribute("aria-readonly"));

        Focus(r, input);
        r.Input(input, "9");
        Blur(r, input);
        TestKit.ArrowUp(r, input);

        Assert.Empty(changes);
        Assert.Equal("4", input.GetProperty("value"));
    }

    [Fact]
    public void Required_and_invalid_publish_aria_and_data_state()
    {
        using var r = TestRenderer.Render(Root("count", new Content[] { MakeLabel(), MakeInput() },
            required: true, invalid: true, name: "count"));

        var root = r.Find("[data-slot=number-field]");
        var input = r.Find("input[data-slot=number-field-input]");
        var label = r.Find("[data-slot=number-field-label]");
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
        // The aria-hidden tabindex="-1" hidden input carries no native required:
        // the focusable spinbutton's required/aria-required owns the message.
        Assert.False(r.Find("[data-slot=number-field-hidden-input]").HasAttribute("required"));
    }

    [Fact]
    public void Bounds_follow_their_signals()
    {
        var min = new Signal<double?>(0);
        var max = new Signal<double?>(10);
        var root = Root("count", new Content[] { MakeInput() }, defaultValue: 20);
        root.Min = min;
        root.Max = max;
        using var r = TestRenderer.Render(root);

        var input = r.Find("input");
        Assert.Equal("0", input.GetAttribute("aria-valuemin"));
        Assert.Equal("10", input.GetAttribute("aria-valuemax"));

        max.Value = 99;
        Assert.Equal("99", input.GetAttribute("aria-valuemax"));

        min.Value = null;
        Assert.False(input.HasAttribute("aria-valuemin"));
    }

    [Fact]
    public void The_callers_attributes_land_on_root_input_and_buttons()
    {
        var inputPart = MakeInput();
        inputPart.Attributes = new Content[] { Attr("data-testid", "the-input"), Attr("placeholder", "0") };
        var increment = MakeIncrement();
        increment.Attributes = new Content[] { Attr("data-testid", "the-inc") };
        var root = Root("count", new Content[] { inputPart, increment });
        root.Attributes = new Content[] { Attr("data-testid", "the-root") };

        using var r = TestRenderer.Render(root);

        Assert.Equal("number-field", r.Find("[data-testid=the-root]").GetAttribute("data-slot"));
        var inputEl = r.Find("[data-testid=the-input]");
        Assert.Equal("number-field-input", inputEl.GetAttribute("data-slot"));
        Assert.Equal("0", inputEl.GetAttribute("placeholder"));
        Assert.Equal("number-field-increment", r.Find("[data-testid=the-inc]").GetAttribute("data-slot"));
    }

    [Fact]
    public void A_part_outside_a_NumberField_throws_the_context_error()
    {
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(MakeLabel()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(MakeInput()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(MakeIncrement()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(MakeDecrement()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(MakeDescription()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(MakeError()));
    }

    [Fact]
    public void Default_parse_and_format_are_culture_free()
    {
        Assert.Equal(12.5, NumberFieldState.DefaultParse(" 12.50 "));
        Assert.Equal(-3, NumberFieldState.DefaultParse("-3"));
        Assert.Equal(0.5, NumberFieldState.DefaultParse(".5"));
        Assert.Equal(5, NumberFieldState.DefaultParse("5."));
        Assert.Null(NumberFieldState.DefaultParse(""));
        Assert.Null(NumberFieldState.DefaultParse("1,234"));
        Assert.Null(NumberFieldState.DefaultParse("1e3"));
        Assert.Null(NumberFieldState.DefaultParse("12x"));
        Assert.Null(NumberFieldState.DefaultParse("-"));
        Assert.Null(NumberFieldState.DefaultParse("1.2.3"));

        Assert.Equal("12.5", NumberFieldState.DefaultFormat(12.50));
        Assert.Equal("-3", NumberFieldState.DefaultFormat(-3));
        Assert.Equal("0.25", NumberFieldState.DefaultFormat(0.25));
        Assert.Equal("0", NumberFieldState.DefaultFormat(0));
        Assert.Equal("100", NumberFieldState.DefaultFormat(100));
        Assert.Equal("1234567.5", NumberFieldState.DefaultFormat(1234567.5));

        // The documented ten-fraction-digit cap: magnitudes below 1e-10 format as
        // "0" (so aria-valuenow and the hidden input can read 0 for a tiny signal
        // value — see NumberFieldState.DefaultFormat); 1e-10 itself keeps its digit.
        Assert.Equal("0", NumberFieldState.DefaultFormat(0.00000000001));
        Assert.Equal("0.0000000001", NumberFieldState.DefaultFormat(0.0000000001));
    }
}
