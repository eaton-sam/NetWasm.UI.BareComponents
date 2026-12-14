using NetWasm.UI;
using NetWasm.UI.BareComponents.Forms;
using NetWasm.UI.Reactive;
using NetWasm.UI.Testing;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents.Tests;

/// <summary>
/// Covers <see cref="PasswordInput"/>: markup (hidden by default, password type, toggle with
/// <c>aria-pressed</c>/label/<c>aria-controls</c>), the visibility triple (type switching,
/// callback only on user toggles, controlled ownership), disabled behavior, the value editing
/// path shared with <see cref="TextField"/>, and the caps-lock heuristic
/// (<c>data-caps-lock</c> on disagreement with Shift, cleared on blur).
/// </summary>
public class PasswordInputTests
{
    private static TextFieldLabel MakeLabel(string text = "Password") => new()
    {
        ChildContent = new Slot(() => Text(text)),
    };

    private static PasswordInputToggle MakeToggle(string? showLabel = null, string? hideLabel = null)
    {
        var toggle = new PasswordInputToggle { ChildContent = new Slot(() => Text("Toggle")) };
        if (showLabel is not null) toggle.ShowPasswordLabel = showLabel;
        if (hideLabel is not null) toggle.HidePasswordLabel = hideLabel;
        return toggle;
    }

    private static PasswordInput Root(Content[] parts, Signal<string>? value = null,
        string defaultValue = "", Action<string>? onValueChange = null,
        Signal<bool>? visible = null, bool defaultVisible = false, Action<bool>? onVisibleChange = null,
        bool disabled = false) => new()
    {
        Id = "secret",
        Value = value,
        DefaultValue = defaultValue,
        OnValueChange = onValueChange,
        Visible = visible,
        DefaultVisible = defaultVisible,
        OnVisibleChange = onVisibleChange,
        Disabled = disabled,
        ChildContent = new Slot(() => parts),
    };

    private static PasswordInput StandardRoot(Action<bool>? onVisibleChange = null, bool disabled = false) =>
        Root(new Content[] { MakeLabel(), new PasswordInputInput(), MakeToggle() },
            onVisibleChange: onVisibleChange, disabled: disabled);

    [Fact]
    public void Renders_hidden_by_default_with_a_pressable_toggle()
    {
        var changes = new List<string>();
        using var r = TestRenderer.Render(Root(new Content[] { MakeLabel(), new PasswordInputInput(), MakeToggle() },
            defaultValue: "hunter2", onValueChange: changes.Add));

        var root = r.Find("[data-slot=password-input]");
        Assert.Equal("div", root.Tag);
        Assert.Equal("group", root.GetAttribute("role"));
        Assert.False(root.HasAttribute("data-visible"));
        Assert.False(root.HasAttribute("data-caps-lock"));

        var label = r.Find("label[data-slot=text-field-label]");
        Assert.Equal("secret", label.GetAttribute("for"));
        Assert.Equal("secret-label", label.GetAttribute("id"));

        var input = r.Find("input[data-slot=password-input-input]");
        Assert.Equal("secret", input.GetAttribute("id"));
        Assert.Equal("password", input.GetAttribute("type"));
        Assert.Equal("hunter2", input.GetProperty("value"));
        Assert.Equal("current-password", input.GetAttribute("autocomplete"));
        Assert.False(input.HasAttribute("data-visible"));
        Assert.False(input.HasAttribute("data-caps-lock"));

        var toggle = r.Find("button[data-slot=password-input-toggle]");
        Assert.Equal("button", toggle.GetAttribute("type"));
        Assert.Equal("false", toggle.GetAttribute("aria-pressed"));
        Assert.Equal("Show password", toggle.GetAttribute("aria-label"));
        Assert.Equal("secret", toggle.GetAttribute("aria-controls"));
        Assert.False(toggle.HasAttribute("data-visible"));
        Assert.False(toggle.HasAttribute("disabled"));
        Assert.Empty(changes);
    }

    [Fact]
    public void Toggling_switches_the_type_pressed_state_label_and_data_attributes()
    {
        var visibilityChanges = new List<bool>();
        using var r = TestRenderer.Render(StandardRoot(onVisibleChange: visibilityChanges.Add));

        var input = r.Find("input");
        var toggle = r.Find("button");
        Assert.Equal("password", input.GetAttribute("type"));

        r.Click(toggle);
        Assert.Equal(new[] { true }, visibilityChanges);
        Assert.Equal("text", input.GetAttribute("type"));
        Assert.Equal("true", toggle.GetAttribute("aria-pressed"));
        Assert.Equal("Hide password", toggle.GetAttribute("aria-label"));
        Assert.True(toggle.HasAttribute("data-visible"));
        Assert.True(input.HasAttribute("data-visible"));
        Assert.True(r.Find("[data-slot=password-input]").HasAttribute("data-visible"));

        r.Click(toggle);
        Assert.Equal(new[] { true, false }, visibilityChanges);
        Assert.Equal("password", input.GetAttribute("type"));
        Assert.Equal("false", toggle.GetAttribute("aria-pressed"));
        Assert.Equal("Show password", toggle.GetAttribute("aria-label"));
        Assert.False(toggle.HasAttribute("data-visible"));
        Assert.False(r.Find("[data-slot=password-input]").HasAttribute("data-visible"));
    }

    [Fact]
    public void DefaultVisible_starts_shown()
    {
        using var r = TestRenderer.Render(Root(new Content[] { new PasswordInputInput(), MakeToggle() },
            defaultVisible: true));

        Assert.Equal("text", r.Find("input").GetAttribute("type"));
        Assert.Equal("Hide password", r.Find("button").GetAttribute("aria-label"));
        Assert.True(r.Find("[data-slot=password-input]").HasAttribute("data-visible"));
    }

    [Fact]
    public void Controlled_visibility_is_owned_by_the_caller()
    {
        var visible = new Signal<bool>(false);
        var changes = new List<bool>();
        var writeBack = false;
        using var r = TestRenderer.Render(Root(new Content[] { new PasswordInputInput(), MakeToggle() },
            visible: visible,
            onVisibleChange: v =>
            {
                changes.Add(v);
                if (writeBack) visible.Value = v;
            }));

        var input = r.Find("input");
        var toggle = r.Find("button");

        // Rejected toggle: callback fires, signal and rendering stay hidden.
        r.Click(toggle);
        Assert.Equal(new[] { true }, changes);
        Assert.False(visible.Peek());
        Assert.Equal("password", input.GetAttribute("type"));
        Assert.Equal("false", toggle.GetAttribute("aria-pressed"));

        // The caller writing the signal is not a user toggle: no callback.
        visible.Value = true;
        Assert.Single(changes);
        Assert.Equal("text", input.GetAttribute("type"));
        Assert.Equal("Hide password", toggle.GetAttribute("aria-label"));

        // With write-back the next toggle lands.
        writeBack = true;
        r.Click(toggle);
        Assert.Equal(new[] { true, false }, changes);
        Assert.False(visible.Peek());
        Assert.Equal("password", input.GetAttribute("type"));
    }

    [Fact]
    public void Custom_show_and_hide_labels_follow_the_visibility()
    {
        using var r = TestRenderer.Render(Root(new Content[]
        {
            new PasswordInputInput(), MakeToggle(showLabel: "Reveal", hideLabel: "Conceal"),
        }));

        var toggle = r.Find("button");
        Assert.Equal("Reveal", toggle.GetAttribute("aria-label"));
        r.Click(toggle);
        Assert.Equal("Conceal", toggle.GetAttribute("aria-label"));
    }

    [Fact]
    public void A_caller_aria_label_wins_over_the_label_props()
    {
        var toggle = MakeToggle();
        toggle.Attributes = [Attr("aria-label", "Custom name")];
        using var r = TestRenderer.Render(Root(new Content[] { new PasswordInputInput(), toggle }));

        var button = r.Find("button");
        Assert.Equal("Custom name", button.GetAttribute("aria-label"));
        // Note: after a toggle the dynamic label binding re-applies and the props' label
        // returns — the splat's static attribute only wins until the binding re-runs. Callers
        // who need a fixed name in both states should pass the label props instead.
    }

    [Fact]
    public void Disabled_disables_input_and_toggle_and_blocks_the_toggle()
    {
        var changes = new List<bool>();
        using var r = TestRenderer.Render(StandardRoot(onVisibleChange: changes.Add, disabled: true));

        var input = r.Find("input");
        var toggle = r.Find("button");
        Assert.True(input.HasAttribute("disabled"));
        Assert.True(toggle.HasAttribute("disabled"));
        Assert.True(toggle.HasAttribute("data-disabled"));
        Assert.True(r.Find("[data-slot=password-input]").HasAttribute("data-disabled"));

        r.Click(toggle);
        Assert.Empty(changes);
        Assert.Equal("password", input.GetAttribute("type"));
    }

    [Fact]
    public void Editing_fires_OnValueChange_like_a_text_field()
    {
        var changes = new List<string>();
        using var r = TestRenderer.Render(Root(new Content[] { new PasswordInputInput(), MakeToggle() },
            defaultValue: "a", onValueChange: changes.Add));

        r.Input(r.Find("input"), "ab");
        Assert.Equal(new[] { "ab" }, changes);
        Assert.Equal("ab", r.Find("input").GetProperty("value"));
    }

    [Fact]
    public void Caps_lock_heuristic_publishes_data_caps_lock_and_clears_on_blur()
    {
        using var r = TestRenderer.Render(StandardRoot());
        var input = r.Find("input");
        var root = r.Find("[data-slot=password-input]");

        // Uppercase without Shift: the case disagrees with Shift, caps lock is on.
        TestKit.Press(r, input, "A");
        Assert.True(root.HasAttribute("data-caps-lock"));
        Assert.True(input.HasAttribute("data-caps-lock"));

        // A consistent letter (lowercase, no Shift) clears the guess.
        TestKit.Press(r, input, "a");
        Assert.False(root.HasAttribute("data-caps-lock"));
        Assert.False(input.HasAttribute("data-caps-lock"));

        // Lowercase WITH Shift also disagrees (caps + Shift cancel out): on again.
        TestKit.Press(r, input, "a", EventModifiers.Shift);
        Assert.True(root.HasAttribute("data-caps-lock"));

        // Uppercase with Shift agrees (plain Shift typing): off.
        TestKit.Press(r, input, "A", EventModifiers.Shift);
        Assert.False(root.HasAttribute("data-caps-lock"));

        // Non-letters say nothing: the verdict survives digits and named keys.
        TestKit.Press(r, input, "A");
        TestKit.Press(r, input, "1");
        TestKit.Press(r, input, "Backspace");
        Assert.True(root.HasAttribute("data-caps-lock"));

        // Blur clears it on root and input.
        r.Dispatch(input, new DomEvent("blur"));
        Assert.False(root.HasAttribute("data-caps-lock"));
        Assert.False(input.HasAttribute("data-caps-lock"));
    }

    [Fact]
    public void A_part_outside_a_PasswordInput_throws()
    {
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new PasswordInputInput()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(MakeToggle()));

        // The wrong input part inside a password field throws too.
        var wrongInput = new PasswordInput
        {
            Id = "secret",
            ChildContent = new Slot(() => new Content[] { new TextFieldInput() }),
        };
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(wrongInput));

        // And the password parts inside a plain text field.
        var wrongToggle = new TextField
        {
            Id = "name",
            ChildContent = new Slot(() => new Content[] { MakeToggle() }),
        };
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(wrongToggle));
    }
}
