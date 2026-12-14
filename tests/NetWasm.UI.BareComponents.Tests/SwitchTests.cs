using NetWasm.UI;
using NetWasm.UI.BareComponents.Forms;
using NetWasm.UI.Reactive;
using NetWasm.UI.Testing;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents.Tests;

/// <summary>
/// Covers <see cref="Switch"/> and its parts: markup and ids wired from the input id, the
/// button control as the <c>role="switch"</c> widget (<c>aria-checked</c>, native Space/Enter
/// activation), the hidden form input, the controlled/uncontrolled checked triple (callback
/// only for user changes), disabled/required/invalid state, label/description/error wiring
/// (the control's <c>aria-labelledby</c>/<c>aria-describedby</c>) and caller attributes.
/// </summary>
public class SwitchTests
{
    private static SwitchLabel MakeLabel(string text = "Email notifications") => new()
    {
        ChildContent = new Slot(() => Text(text)),
    };

    private static SwitchControl MakeControl() => new()
    {
        ChildContent = new Slot(() => new Content[] { new SwitchThumb() }),
    };

    private static SwitchDescription MakeDescription(string text = "A weekly digest, no spam.") => new()
    {
        ChildContent = new Slot(() => Text(text)),
    };

    private static SwitchError MakeError(string text = "Turn notifications on to continue.") => new()
    {
        ChildContent = new Slot(() => Text(text)),
    };

    private static Switch Root(string? id, Content[] parts, Signal<bool>? checkedSignal = null,
        bool defaultChecked = false, Action<bool>? onCheckedChange = null,
        bool disabled = false, bool required = false, bool invalid = false,
        string? name = null, string? value = null) => new()
    {
        Id = id,
        Checked = checkedSignal,
        DefaultChecked = defaultChecked,
        OnCheckedChange = onCheckedChange,
        Disabled = disabled,
        Required = required,
        Invalid = invalid,
        Name = name,
        Value = value,
        ChildContent = new Slot(() => parts),
    };

    private static Content[] StandardParts() => new Content[]
    {
        new SwitchInput(), MakeControl(), MakeLabel(), MakeDescription(), MakeError(),
    };

    // A label click activates the hidden input in a browser; the fake DOM has no default
    // actions, so the input's change is dispatched directly.
    private static void ChangeChecked(TestRenderer r, TestElement input, bool value) =>
        r.Dispatch(input, new DomEvent("change", isChecked: value));

    [Fact]
    public void Renders_root_hidden_input_control_thumb_label_description_and_error_with_wired_ids()
    {
        using var r = TestRenderer.Render(Root("notify", StandardParts(), name: "notify", value: "yes"));

        var root = r.Find("[data-slot=switch]");
        Assert.Equal("div", root.Tag);
        Assert.Equal("group", root.GetAttribute("role"));
        Assert.True(root.HasAttribute("data-unchecked"));
        Assert.False(root.HasAttribute("data-checked"));

        var input = r.Find("input[data-slot=switch-input]");
        Assert.Equal("notify", input.GetAttribute("id"));
        Assert.Equal("checkbox", input.GetAttribute("type"));
        Assert.Equal("notify", input.GetAttribute("name"));
        Assert.Equal("yes", input.GetAttribute("value"));
        Assert.Equal<object>(false, input.GetProperty("checked"));
        Assert.Equal("-1", input.GetAttribute("tabindex"));
        Assert.Equal("true", input.GetAttribute("aria-hidden"));
        Assert.NotNull(input.GetAttribute("style"));
        Assert.True(input.HasAttribute("data-unchecked"));

        var control = r.Find("button[data-slot=switch-control]");
        Assert.Equal("button", control.GetAttribute("type"));
        Assert.Equal("notify-control", control.GetAttribute("id"));
        Assert.Equal("switch", control.GetAttribute("role"));
        Assert.Equal("false", control.GetAttribute("aria-checked"));
        Assert.True(control.HasAttribute("data-unchecked"));
        Assert.False(control.HasAttribute("disabled"));

        var thumb = r.Find("[data-slot=switch-thumb]");
        Assert.Equal("span", thumb.Tag);
        Assert.Equal("notify-thumb", thumb.GetAttribute("id"));
        Assert.True(thumb.HasAttribute("data-unchecked"));

        var label = r.Find("label[data-slot=switch-label]");
        Assert.Equal("notify-label", label.GetAttribute("id"));
        Assert.Equal("notify", label.GetAttribute("for"));

        Assert.Equal("notify-description", r.Find("[data-slot=switch-description]").GetAttribute("id"));
        var error = r.Find("[data-slot=switch-error]");
        Assert.Equal("notify-error", error.GetAttribute("id"));
        Assert.Equal("alert", error.GetAttribute("role"));

        // The button is the widget a screen reader sees: it is named by the label part
        // (whose for points at the hidden input) and described by description + error.
        Assert.Equal("notify-label", control.GetAttribute("aria-labelledby"));
        Assert.Equal("notify-description notify-error", control.GetAttribute("aria-describedby"));
        Assert.Equal("notify-description notify-error", input.GetAttribute("aria-describedby"));
    }

    [Fact]
    public void Generates_the_input_id_and_derives_the_part_ids_from_it()
    {
        using var r = TestRenderer.Render(Root(null, new Content[] { new SwitchInput(), MakeControl(), MakeLabel() }));

        var input = r.Find("input");
        var inputId = input.GetAttribute("id");
        Assert.NotNull(inputId);
        Assert.StartsWith("switch", inputId);
        Assert.Equal(inputId, r.Find("label").GetAttribute("for"));
        Assert.Equal(inputId + "-control", r.Find("button").GetAttribute("id"));
        Assert.Equal(inputId + "-thumb", r.Find("[data-slot=switch-thumb]").GetAttribute("id"));
        Assert.Equal(inputId + "-label", r.Find("button").GetAttribute("aria-labelledby"));
    }

    [Fact]
    public void Default_checked_publishes_checked_state_on_every_part()
    {
        using var r = TestRenderer.Render(Root("notify", StandardParts(), defaultChecked: true));

        foreach (var selector in new[]
        {
            "[data-slot=switch]", "input[data-slot=switch-input]",
            "[data-slot=switch-control]", "[data-slot=switch-thumb]", "[data-slot=switch-label]",
        })
        {
            var el = r.Find(selector);
            Assert.True(el.HasAttribute("data-checked"), selector);
            Assert.False(el.HasAttribute("data-unchecked"), selector);
            Assert.False(el.HasAttribute("data-indeterminate"), selector);
        }

        Assert.Equal("true", r.Find("button").GetAttribute("aria-checked"));
        Assert.Equal<object>(true, r.Find("input").GetProperty("checked"));
    }

    [Fact]
    public void Clicking_the_control_toggles_uncontrolled_and_fires_only_for_user_changes()
    {
        var changes = new List<bool>();
        using var r = TestRenderer.Render(Root("notify", StandardParts(), onCheckedChange: changes.Add));
        var control = r.Find("button");
        var input = r.Find("input");
        Assert.Empty(changes);

        r.Click(control);
        Assert.Equal(new[] { true }, changes);
        Assert.Equal("true", control.GetAttribute("aria-checked"));
        Assert.Equal<object>(true, input.GetProperty("checked"));
        Assert.True(control.HasAttribute("data-checked"));
        Assert.True(r.Find("[data-slot=switch-thumb]").HasAttribute("data-checked"));

        r.Click(control);
        Assert.Equal(new[] { true, false }, changes);
        Assert.Equal("false", control.GetAttribute("aria-checked"));
        Assert.Equal<object>(false, input.GetProperty("checked"));
    }

    [Fact]
    public void The_hidden_input_change_also_toggles_through_the_user_path()
    {
        var changes = new List<bool>();
        using var r = TestRenderer.Render(Root("notify", StandardParts(), onCheckedChange: changes.Add));

        ChangeChecked(r, r.Find("input"), true);
        Assert.Equal(new[] { true }, changes);
        Assert.Equal("true", r.Find("button").GetAttribute("aria-checked"));

        // Same state again is not a change.
        ChangeChecked(r, r.Find("input"), true);
        Assert.Single(changes);
    }

    [Fact]
    public void Controlled_checked_is_owned_by_the_caller()
    {
        var checkedSignal = new Signal<bool>(false);
        var changes = new List<bool>();
        var writeBack = false;
        using var r = TestRenderer.Render(Root("notify", StandardParts(),
            checkedSignal: checkedSignal,
            onCheckedChange: v =>
            {
                changes.Add(v);
                if (writeBack) checkedSignal.Value = v;
            }));

        var control = r.Find("button");

        // Rejected toggle: callback fires, signal and rendering stay off.
        r.Click(control);
        Assert.Equal(new[] { true }, changes);
        Assert.False(checkedSignal.Peek());
        Assert.Equal("false", control.GetAttribute("aria-checked"));
        Assert.Equal<object>(false, r.Find("input").GetProperty("checked"));

        // The caller writing the signal is not a user change: no callback.
        checkedSignal.Value = true;
        Assert.Single(changes);
        Assert.Equal("true", control.GetAttribute("aria-checked"));
        Assert.Equal<object>(true, r.Find("input").GetProperty("checked"));

        writeBack = true;
        r.Click(control);
        Assert.Equal(new[] { true, false }, changes);
        Assert.False(checkedSignal.Peek());
    }

    [Fact]
    public void Disabled_disables_control_and_input_and_blocks_user_changes()
    {
        var changes = new List<bool>();
        using var r = TestRenderer.Render(Root("notify", StandardParts(),
            onCheckedChange: changes.Add, disabled: true));

        foreach (var selector in new[]
        {
            "[data-slot=switch]", "input[data-slot=switch-input]",
            "[data-slot=switch-control]", "[data-slot=switch-thumb]",
        })
        {
            Assert.True(r.Find(selector).HasAttribute("data-disabled"), selector);
        }

        var control = r.Find("button");
        Assert.True(control.HasAttribute("disabled"));
        Assert.True(r.Find("input").HasAttribute("disabled"));

        r.Click(control);
        ChangeChecked(r, r.Find("input"), true);
        Assert.Empty(changes);
        Assert.Equal("false", control.GetAttribute("aria-checked"));
    }

    [Fact]
    public void Required_and_invalid_publish_state_and_aria()
    {
        using var r = TestRenderer.Render(Root("notify", StandardParts(), required: true, invalid: true));

        Assert.True(r.Find("[data-slot=switch]").HasAttribute("data-required"));
        Assert.True(r.Find("[data-slot=switch]").HasAttribute("data-invalid"));

        var control = r.Find("button");
        Assert.Equal("true", control.GetAttribute("aria-required"));
        Assert.Equal("true", control.GetAttribute("aria-invalid"));

        var input = r.Find("input");
        // The aria-hidden tabindex="-1" carrier carries no native required: the
        // control's aria-required (and Field<T> validation) owns the message.
        Assert.False(input.HasAttribute("required"));
        Assert.Equal("true", input.GetAttribute("aria-required"));
        Assert.Equal("true", input.GetAttribute("aria-invalid"));
    }

    [Fact]
    public void Disabled_follows_its_signal()
    {
        var disabled = new Signal<bool>(false);
        var root = Root("notify", StandardParts());
        root.Disabled = disabled;
        var changes = new List<bool>();
        root.OnCheckedChange = changes.Add;
        using var r = TestRenderer.Render(root);
        var control = r.Find("button");

        r.Click(control);
        Assert.Single(changes);

        disabled.Value = true;
        Assert.True(control.HasAttribute("disabled"));
        Assert.True(control.HasAttribute("data-disabled"));
        r.Click(control);
        Assert.Single(changes);

        disabled.Value = false;
        Assert.False(control.HasAttribute("disabled"));
        r.Click(control);
        Assert.Equal(2, changes.Count);
    }

    [Fact]
    public void The_form_value_defaults_to_on_and_no_name_is_published_when_unset()
    {
        using var r = TestRenderer.Render(Root("notify", new Content[] { new SwitchInput(), MakeControl() }));

        var input = r.Find("input");
        Assert.Equal("on", input.GetAttribute("value"));
        Assert.False(input.HasAttribute("name"));
    }

    [Fact]
    public void Aria_references_follow_the_parts_rendered()
    {
        using (var r = TestRenderer.Render(Root("notify", new Content[] { new SwitchInput(), MakeControl() })))
        {
            var control = r.Find("button");
            Assert.False(control.HasAttribute("aria-labelledby"));
            Assert.False(control.HasAttribute("aria-describedby"));
        }

        using (var r = TestRenderer.Render(Root("notify", new Content[] { new SwitchInput(), MakeControl(), MakeDescription() })))
        {
            Assert.Equal("notify-description", r.Find("button").GetAttribute("aria-describedby"));
        }

        using (var r = TestRenderer.Render(Root("notify", new Content[] { new SwitchInput(), MakeControl(), MakeError() })))
        {
            Assert.Equal("notify-error", r.Find("button").GetAttribute("aria-describedby"));
        }
    }

    [Fact]
    public void The_callers_attributes_land_on_root_input_control_thumb_and_label()
    {
        var input = new SwitchInput { Attributes = [Attr("data-testid", "the-input")] };
        var control = MakeControl();
        control.Attributes = [Attr("data-testid", "the-control")];
        var label = MakeLabel();
        label.Attributes = [Attr("data-testid", "the-label")];
        var root = Root("notify", new Content[] { input, control, label });
        root.Attributes = [Attr("data-testid", "the-root")];

        using var r = TestRenderer.Render(root);

        Assert.Equal("switch", r.Find("[data-testid=the-root]").GetAttribute("data-slot"));
        Assert.Equal("switch-input", r.Find("[data-testid=the-input]").GetAttribute("data-slot"));
        Assert.Equal("switch-control", r.Find("[data-testid=the-control]").GetAttribute("data-slot"));
        Assert.Equal("switch-label", r.Find("[data-testid=the-label]").GetAttribute("data-slot"));
        Assert.Equal("switch", r.Find("[data-testid=the-control]").GetAttribute("role"));
    }

    [Fact]
    public void A_part_outside_a_Switch_throws_the_context_error()
    {
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new SwitchInput()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(MakeControl()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new SwitchThumb()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(MakeLabel()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(MakeDescription()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(MakeError()));
    }
}
