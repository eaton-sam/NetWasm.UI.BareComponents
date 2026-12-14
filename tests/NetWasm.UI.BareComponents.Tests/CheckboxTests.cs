using NetWasm.UI;
using NetWasm.UI.BareComponents.Forms;
using NetWasm.UI.Reactive;
using NetWasm.UI.Testing;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents.Tests;

/// <summary>
/// Covers <see cref="Checkbox"/> and its parts: markup and ids wired from the input id,
/// checked/unchecked/indeterminate data attributes, the controlled/uncontrolled checked
/// triple (callback only for user changes through the native input, the control and Space),
/// disabled/required/invalid state, the native input's <c>checked</c>/<c>indeterminate</c>
/// DOM properties and form attributes, indicator presence, label/description/error wiring
/// and caller attributes.
/// </summary>
public class CheckboxTests
{
    private static CheckboxLabel MakeLabel(string text = "Accept the terms") => new()
    {
        ChildContent = new Slot(() => Text(text)),
    };

    private static CheckboxControl MakeControl(bool withIndicator = true) => new()
    {
        ChildContent = new Slot(() => new Content[]
        {
            withIndicator ? new CheckboxIndicator { ChildContent = new Slot(() => Text("✓")) } : Span(),
        }),
    };

    private static CheckboxDescription MakeDescription(string text = "We will email you the receipt.") => new()
    {
        ChildContent = new Slot(() => Text(text)),
    };

    private static CheckboxError MakeError(string text = "You must accept the terms.") => new()
    {
        ChildContent = new Slot(() => Text(text)),
    };

    private static Checkbox Root(string? id, Content[] parts, Signal<bool>? checkedSignal = null,
        bool defaultChecked = false, Action<bool>? onCheckedChange = null,
        bool indeterminate = false, bool disabled = false, bool required = false, bool invalid = false,
        string? name = null, string? value = null) => new()
    {
        Id = id,
        Checked = checkedSignal,
        DefaultChecked = defaultChecked,
        OnCheckedChange = onCheckedChange,
        Indeterminate = indeterminate,
        Disabled = disabled,
        Required = required,
        Invalid = invalid,
        Name = name,
        Value = value,
        ChildContent = new Slot(() => parts),
    };

    private static Content[] StandardParts() => new Content[]
    {
        new CheckboxInput(), MakeControl(), MakeLabel(), MakeDescription(), MakeError(),
    };

    // TestRenderer.Change cannot carry a checked state (it sets a value), so a native
    // checkbox toggle is dispatched as the change event the browser fires.
    private static void ChangeChecked(TestRenderer r, TestElement input, bool value) =>
        r.Dispatch(input, new DomEvent("change", isChecked: value));

    [Fact]
    public void Renders_root_input_control_label_description_and_error_with_wired_ids()
    {
        using var r = TestRenderer.Render(Root("agree", StandardParts(), name: "agree", value: "yes"));

        var root = r.Find("[data-slot=checkbox]");
        Assert.Equal("div", root.Tag);
        Assert.Equal("group", root.GetAttribute("role"));
        Assert.True(root.HasAttribute("data-unchecked"));
        Assert.False(root.HasAttribute("data-checked"));
        Assert.False(root.HasAttribute("data-indeterminate"));

        var input = r.Find("input[data-slot=checkbox-input]");
        Assert.Equal("agree", input.GetAttribute("id"));
        Assert.Equal("checkbox", input.GetAttribute("type"));
        Assert.Equal("agree", input.GetAttribute("name"));
        Assert.Equal("yes", input.GetAttribute("value"));
        Assert.Equal<object>(false, input.GetProperty("checked"));
        Assert.Equal<object>(false, input.GetProperty("indeterminate"));
        Assert.True(input.HasAttribute("data-unchecked"));
        // Visibility policy: the input IS the widget and stays visible by default
        // (no hiding style from the library; consumers hide it with their own CSS).
        Assert.False(input.HasAttribute("style"));

        var control = r.Find("[data-slot=checkbox-control]");
        Assert.Equal("div", control.Tag);
        Assert.Equal("agree-control", control.GetAttribute("id"));
        Assert.True(control.HasAttribute("data-unchecked"));

        Assert.Empty(r.FindAll("[data-slot=checkbox-indicator]"));

        var label = r.Find("label[data-slot=checkbox-label]");
        Assert.Equal("agree-label", label.GetAttribute("id"));
        Assert.Equal("agree", label.GetAttribute("for"));
        Assert.Equal("Accept the terms", label.Text);
        Assert.True(label.HasAttribute("data-unchecked"));

        var description = r.Find("[data-slot=checkbox-description]");
        Assert.Equal("agree-description", description.GetAttribute("id"));

        var error = r.Find("[data-slot=checkbox-error]");
        Assert.Equal("agree-error", error.GetAttribute("id"));
        Assert.Equal("alert", error.GetAttribute("role"));

        Assert.Equal("agree-description agree-error", input.GetAttribute("aria-describedby"));
        Assert.False(input.HasAttribute("aria-invalid"));
        Assert.False(input.HasAttribute("aria-required"));
        Assert.False(input.HasAttribute("disabled"));
        Assert.False(input.HasAttribute("required"));
    }

    [Fact]
    public void Generates_the_input_id_and_derives_the_part_ids_from_it()
    {
        using var r = TestRenderer.Render(Root(null, new Content[] { new CheckboxInput(), MakeControl(false), MakeLabel() }));

        var input = r.Find("input");
        var inputId = input.GetAttribute("id");
        Assert.NotNull(inputId);
        Assert.StartsWith("checkbox", inputId);
        Assert.Equal(inputId, r.Find("label").GetAttribute("for"));
        Assert.Equal(inputId + "-label", r.Find("label").GetAttribute("id"));
        Assert.Equal(inputId + "-control", r.Find("[data-slot=checkbox-control]").GetAttribute("id"));
    }

    [Fact]
    public void Check_state_publishes_exactly_one_data_attribute_everywhere()
    {
        using var r = TestRenderer.Render(Root("agree", StandardParts(), defaultChecked: true));

        foreach (var selector in new[]
        {
            "[data-slot=checkbox]", "input[data-slot=checkbox-input]",
            "[data-slot=checkbox-control]", "[data-slot=checkbox-label]",
            "[data-slot=checkbox-indicator]",
        })
        {
            var el = r.Find(selector);
            Assert.True(el.HasAttribute("data-checked"), selector);
            Assert.False(el.HasAttribute("data-unchecked"), selector);
            Assert.False(el.HasAttribute("data-indeterminate"), selector);
        }

        var input = r.Find("input");
        Assert.Equal<object>(true, input.GetProperty("checked"));
        Assert.Equal("✓", r.Find("[data-slot=checkbox-indicator]").Text);
        Assert.Equal("agree-indicator", r.Find("[data-slot=checkbox-indicator]").GetAttribute("id"));
    }

    [Fact]
    public void Indeterminate_wins_over_checked_in_the_data_attributes_and_the_indicator_shows()
    {
        using var r = TestRenderer.Render(Root("agree", StandardParts(), defaultChecked: true, indeterminate: true));

        foreach (var selector in new[] { "[data-slot=checkbox]", "input", "[data-slot=checkbox-control]" })
        {
            var el = r.Find(selector);
            Assert.True(el.HasAttribute("data-indeterminate"), selector);
            Assert.False(el.HasAttribute("data-checked"), selector);
            Assert.False(el.HasAttribute("data-unchecked"), selector);
        }

        var input = r.Find("input");
        Assert.Equal<object>(true, input.GetProperty("checked"));
        Assert.Equal<object>(true, input.GetProperty("indeterminate"));
        Assert.Single(r.FindAll("[data-slot=checkbox-indicator]"));
    }

    [Fact]
    public void Uncontrolled_native_changes_fire_the_callback_and_update_everything()
    {
        var changes = new List<bool>();
        using var r = TestRenderer.Render(Root("agree", StandardParts(), onCheckedChange: changes.Add));
        var input = r.Find("input");
        Assert.Empty(changes);
        Assert.Empty(r.FindAll("[data-slot=checkbox-indicator]"));

        ChangeChecked(r, input, true);
        Assert.Equal(new[] { true }, changes);
        Assert.Equal<object>(true, input.GetProperty("checked"));
        Assert.True(r.Find("[data-slot=checkbox]").HasAttribute("data-checked"));
        Assert.Single(r.FindAll("[data-slot=checkbox-indicator]"));

        ChangeChecked(r, input, false);
        Assert.Equal(new[] { true, false }, changes);
        Assert.Equal<object>(false, input.GetProperty("checked"));
        Assert.True(r.Find("[data-slot=checkbox]").HasAttribute("data-unchecked"));
        Assert.Empty(r.FindAll("[data-slot=checkbox-indicator]"));

        // The same state again is not a change: Controllable.Set suppresses it.
        ChangeChecked(r, input, false);
        Assert.Equal(2, changes.Count);
    }

    [Fact]
    public void Controlled_checked_is_owned_by_the_caller_and_rejected_changes_resync_the_input()
    {
        var checkedSignal = new Signal<bool>(false);
        var changes = new List<bool>();
        var writeBack = false;
        using var r = TestRenderer.Render(Root("agree", new Content[] { new CheckboxInput(), MakeControl(), MakeLabel() },
            checkedSignal: checkedSignal,
            onCheckedChange: v =>
            {
                changes.Add(v);
                if (writeBack) checkedSignal.Value = v;
            }));

        var input = r.Find("input");
        Assert.Equal<object>(false, input.GetProperty("checked"));

        // The caller rejects the change: the callback fires, the signal and the displayed
        // state stay unchecked (the browser's flip is re-synced away).
        ChangeChecked(r, input, true);
        Assert.Equal(new[] { true }, changes);
        Assert.False(checkedSignal.Peek());
        Assert.Equal<object>(false, input.GetProperty("checked"));
        Assert.True(r.Find("[data-slot=checkbox]").HasAttribute("data-unchecked"));
        Assert.Empty(r.FindAll("[data-slot=checkbox-indicator]"));

        // The caller writing the signal is not a user change: no callback, display follows.
        checkedSignal.Value = true;
        Assert.Single(changes);
        Assert.Equal<object>(true, input.GetProperty("checked"));
        Assert.Single(r.FindAll("[data-slot=checkbox-indicator]"));

        // With write-back the next user change lands, also through the control.
        writeBack = true;
        r.Click(r.Find("[data-slot=checkbox-control]"));
        Assert.Equal(new[] { true, false }, changes);
        Assert.False(checkedSignal.Peek());
        Assert.Equal<object>(false, input.GetProperty("checked"));
    }

    [Fact]
    public void The_control_toggles_on_click_and_space_and_focuses_the_input()
    {
        var changes = new List<bool>();
        using var r = TestRenderer.Render(Root("agree", StandardParts(), onCheckedChange: changes.Add));
        var input = r.Find("input");
        var control = r.Find("[data-slot=checkbox-control]");

        r.Click(control);
        Assert.Equal(new[] { true }, changes);
        TestKit.AssertFocused(r, input);

        // Space on the control toggles back and refocuses the input (Kobalte parity).
        TestKit.Space(r, control);
        Assert.Equal(new[] { true, false }, changes);
        TestKit.AssertFocused(r, input);
    }

    [Fact]
    public void Disabled_publishes_state_disables_the_input_and_blocks_user_changes()
    {
        var changes = new List<bool>();
        using var r = TestRenderer.Render(Root("agree", StandardParts(),
            onCheckedChange: changes.Add, disabled: true));

        foreach (var selector in new[]
        {
            "[data-slot=checkbox]", "input[data-slot=checkbox-input]",
            "[data-slot=checkbox-control]", "[data-slot=checkbox-label]",
        })
        {
            Assert.True(r.Find(selector).HasAttribute("data-disabled"), selector);
        }

        var input = r.Find("input");
        Assert.True(input.HasAttribute("disabled"));
        Assert.Equal("true", input.GetAttribute("aria-disabled"));

        r.Click(r.Find("[data-slot=checkbox-control]"));
        ChangeChecked(r, input, true);
        Assert.Empty(changes);
        Assert.Equal<object>(false, input.GetProperty("checked"));
    }

    [Fact]
    public void Required_and_invalid_publish_state_and_aria_on_root_and_input()
    {
        using var r = TestRenderer.Render(Root("agree", StandardParts(), required: true, invalid: true));

        Assert.True(r.Find("[data-slot=checkbox]").HasAttribute("data-required"));
        Assert.True(r.Find("[data-slot=checkbox]").HasAttribute("data-invalid"));
        Assert.True(r.Find("[data-slot=checkbox-control]").HasAttribute("data-required"));

        var input = r.Find("input");
        Assert.True(input.HasAttribute("required"));
        Assert.True(input.HasAttribute("data-required"));
        Assert.True(input.HasAttribute("data-invalid"));
        Assert.Equal("true", input.GetAttribute("aria-required"));
        Assert.Equal("true", input.GetAttribute("aria-invalid"));
    }

    [Fact]
    public void Indeterminate_and_disabled_follow_their_signals()
    {
        var indeterminate = new Signal<bool>(false);
        var disabled = new Signal<bool>(false);
        var root = Root("agree", new Content[] { new CheckboxInput(), MakeControl(), MakeLabel() });
        root.Indeterminate = indeterminate;
        root.Disabled = disabled;
        using var r = TestRenderer.Render(root);
        var input = r.Find("input");

        indeterminate.Value = true;
        Assert.True(r.Find("[data-slot=checkbox]").HasAttribute("data-indeterminate"));
        Assert.Equal<object>(true, input.GetProperty("indeterminate"));
        Assert.Single(r.FindAll("[data-slot=checkbox-indicator]"));

        indeterminate.Value = false;
        Assert.True(r.Find("[data-slot=checkbox]").HasAttribute("data-unchecked"));
        Assert.Equal<object>(false, input.GetProperty("indeterminate"));

        disabled.Value = true;
        Assert.True(input.HasAttribute("disabled"));
        Assert.True(r.Find("[data-slot=checkbox]").HasAttribute("data-disabled"));

        disabled.Value = false;
        Assert.False(input.HasAttribute("disabled"));
    }

    [Fact]
    public void The_form_value_defaults_to_on_and_no_name_is_published_when_unset()
    {
        using var r = TestRenderer.Render(Root("agree", new Content[] { new CheckboxInput() }));

        var input = r.Find("input");
        Assert.Equal("on", input.GetAttribute("value"));
        Assert.False(input.HasAttribute("name"));
    }

    [Fact]
    public void Aria_describedby_references_only_the_parts_rendered()
    {
        using (var r = TestRenderer.Render(Root("agree", new Content[] { new CheckboxInput(), MakeLabel() })))
        {
            Assert.False(r.Find("input").HasAttribute("aria-describedby"));
        }

        using (var r = TestRenderer.Render(Root("agree", new Content[] { new CheckboxInput(), MakeDescription() })))
        {
            Assert.Equal("agree-description", r.Find("input").GetAttribute("aria-describedby"));
        }

        using (var r = TestRenderer.Render(Root("agree", new Content[] { new CheckboxInput(), MakeError() })))
        {
            Assert.Equal("agree-error", r.Find("input").GetAttribute("aria-describedby"));
        }
    }

    [Fact]
    public void ForceMount_shows_the_indicator_while_unchecked()
    {
        var indicator = new CheckboxIndicator
        {
            ForceMount = true,
            ChildContent = new Slot(() => Text("✓")),
        };
        using var r = TestRenderer.Render(Root("agree", new Content[]
        {
            new CheckboxInput(),
            new CheckboxControl { ChildContent = new Slot(() => new Content[] { indicator }) },
        }));

        Assert.Single(r.FindAll("[data-slot=checkbox-indicator]"));
        Assert.True(r.Find("[data-slot=checkbox-indicator]").HasAttribute("data-unchecked"));
    }

    [Fact]
    public void The_callers_attributes_land_on_root_input_control_and_label()
    {
        var input = new CheckboxInput { Attributes = [Attr("data-testid", "the-input")] };
        var control = MakeControl();
        control.Attributes = [Attr("data-testid", "the-control")];
        var label = MakeLabel();
        label.Attributes = [Attr("data-testid", "the-label")];
        var root = Root("agree", new Content[] { input, control, label });
        root.Attributes = [Attr("data-testid", "the-root")];

        using var r = TestRenderer.Render(root);

        Assert.Equal("checkbox", r.Find("[data-testid=the-root]").GetAttribute("data-slot"));
        Assert.Equal("checkbox-input", r.Find("[data-testid=the-input]").GetAttribute("data-slot"));
        Assert.Equal("checkbox-control", r.Find("[data-testid=the-control]").GetAttribute("data-slot"));
        Assert.Equal("checkbox-label", r.Find("[data-testid=the-label]").GetAttribute("data-slot"));
        Assert.Equal("agree", r.Find("[data-testid=the-input]").GetAttribute("id"));
    }

    [Fact]
    public void A_part_outside_a_Checkbox_throws_the_context_error()
    {
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new CheckboxInput()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(MakeControl(false)));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new CheckboxIndicator()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(MakeLabel()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(MakeDescription()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(MakeError()));
    }
}
