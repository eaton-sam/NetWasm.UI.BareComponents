using NetWasm.UI;
using NetWasm.UI.BareComponents.Forms;
using NetWasm.UI.Reactive;
using NetWasm.UI.Testing;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents.Tests;

/// <summary>
/// Covers the standalone <see cref="ToggleButton"/>: markup (<c>aria-pressed</c>,
/// <c>data-pressed</c>, <c>data-disabled</c>, value marker), the controlled/uncontrolled
/// pressed triple (callback only for user activation), disabled state, reactive props and
/// caller attributes. Group-owned behavior is covered in <see cref="ToggleGroupTests"/>.
/// </summary>
public class ToggleButtonTests
{
    private static ToggleButton Make(string text = "Bold", Signal<bool>? pressed = null,
        bool defaultPressed = false, Action<bool>? onPressedChange = null,
        bool disabled = false, string? value = null) => new()
    {
        Pressed = pressed,
        DefaultPressed = defaultPressed,
        OnPressedChange = onPressedChange,
        Disabled = disabled,
        Value = value,
        ChildContent = new Slot(() => Text(text)),
    };

    [Fact]
    public void Renders_an_unpressed_native_button_with_no_value_marker()
    {
        using var r = TestRenderer.Render(Make());

        var button = r.Find("button[data-slot=toggle-button]");
        Assert.Equal("button", button.GetAttribute("type"));
        Assert.Equal("false", button.GetAttribute("aria-pressed"));
        Assert.Equal("Bold", button.Text);
        Assert.False(button.HasAttribute("data-pressed"));
        Assert.False(button.HasAttribute("data-disabled"));
        Assert.False(button.HasAttribute("disabled"));
        Assert.False(button.HasAttribute("data-slot-value"));
        Assert.False(button.HasAttribute("tabindex"));
    }

    [Fact]
    public void DefaultPressed_starts_pressed_and_clicks_toggle_uncontrolled()
    {
        var changes = new List<bool>();
        using var r = TestRenderer.Render(Make(defaultPressed: true, onPressedChange: changes.Add));
        var button = r.Find("button");

        Assert.Equal("true", button.GetAttribute("aria-pressed"));
        Assert.True(button.HasAttribute("data-pressed"));
        Assert.Empty(changes);

        r.Click(button);
        Assert.Equal(new[] { false }, changes);
        Assert.Equal("false", button.GetAttribute("aria-pressed"));
        Assert.False(button.HasAttribute("data-pressed"));

        r.Click(button);
        Assert.Equal(new[] { false, true }, changes);
        Assert.Equal("true", button.GetAttribute("aria-pressed"));
        Assert.True(button.HasAttribute("data-pressed"));
    }

    [Fact]
    public void Controlled_pressed_is_owned_by_the_caller()
    {
        var pressed = new Signal<bool>(false);
        var changes = new List<bool>();
        var writeBack = false;
        using var r = TestRenderer.Render(Make(pressed: pressed,
            onPressedChange: v =>
            {
                changes.Add(v);
                if (writeBack) pressed.Value = v;
            }));
        var button = r.Find("button");
        Assert.Equal("false", button.GetAttribute("aria-pressed"));

        // Rejected activation: callback fires, pressed state stays off.
        r.Click(button);
        Assert.Equal(new[] { true }, changes);
        Assert.False(pressed.Peek());
        Assert.Equal("false", button.GetAttribute("aria-pressed"));
        Assert.False(button.HasAttribute("data-pressed"));

        // The caller writing the signal is not a user activation: no callback.
        pressed.Value = true;
        Assert.Single(changes);
        Assert.Equal("true", button.GetAttribute("aria-pressed"));
        Assert.True(button.HasAttribute("data-pressed"));

        writeBack = true;
        r.Click(button);
        Assert.Equal(new[] { true, false }, changes);
        Assert.False(pressed.Peek());
    }

    [Fact]
    public void Disabled_publishes_state_and_blocks_activation()
    {
        var changes = new List<bool>();
        using var r = TestRenderer.Render(Make(onPressedChange: changes.Add, disabled: true));
        var button = r.Find("button");

        Assert.True(button.HasAttribute("disabled"));
        Assert.True(button.HasAttribute("data-disabled"));

        r.Click(button);
        Assert.Empty(changes);
        Assert.Equal("false", button.GetAttribute("aria-pressed"));
    }

    [Fact]
    public void Disabled_follows_its_signal()
    {
        var disabled = new Signal<bool>(false);
        var changes = new List<bool>();
        var buttonComponent = Make(onPressedChange: changes.Add);
        buttonComponent.Disabled = disabled;
        using var r = TestRenderer.Render(buttonComponent);
        var button = r.Find("button");

        r.Click(button);
        Assert.Single(changes);

        disabled.Value = true;
        Assert.True(button.HasAttribute("disabled"));
        Assert.True(button.HasAttribute("data-disabled"));
        r.Click(button);
        Assert.Single(changes);

        disabled.Value = false;
        Assert.False(button.HasAttribute("disabled"));
        Assert.False(button.HasAttribute("data-disabled"));
        r.Click(button);
        Assert.Equal(2, changes.Count);
    }

    [Fact]
    public void A_value_is_published_as_the_slot_value_marker()
    {
        using var r = TestRenderer.Render(Make(value: "bold"));

        var button = r.Find("button[data-slot=toggle-button]");
        Assert.Equal("bold", button.GetAttribute("data-slot-value"));
    }

    [Fact]
    public void The_callers_attributes_land_on_the_button()
    {
        var component = Make();
        component.Attributes = [Attr("data-testid", "the-toggle"), Attr("aria-label", "Boldface")];
        using var r = TestRenderer.Render(component);

        var button = r.Find("[data-testid=the-toggle]");
        Assert.Equal("toggle-button", button.GetAttribute("data-slot"));
        Assert.Equal("Boldface", button.GetAttribute("aria-label"));
    }
}
