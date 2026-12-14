using NetWasm.UI;
using NetWasm.UI.Reactive;
using NetWasm.UI.Testing;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents.Tests;

public class ButtonTests
{
    [Fact]
    public void Renders_a_native_button()
    {
        using var r = TestRenderer.Render(new Button { ChildContent = new Slot(() => Text("Save")) });

        var button = r.Find("button[data-slot=button]");
        Assert.Equal("button", button.GetAttribute("type"));
        Assert.Equal("Save", button.Text);
        Assert.False(button.HasAttribute("disabled"));
    }

    [Fact]
    public void Disabled_renders_disabled_and_data_disabled()
    {
        using var r = TestRenderer.Render(new Button { Disabled = true, ChildContent = new Slot(() => Text("Save")) });

        Assert.True(r.Find("button").HasAttribute("disabled"));
        Assert.True(r.Find("button").HasAttribute("data-disabled"));
    }

    [Fact]
    public void Disabled_follows_its_signal_reactively()
    {
        var disabled = new Signal<bool>(false);
        var button = new Button { Disabled = disabled, ChildContent = new Slot(() => Text("Save")) };
        using var r = TestRenderer.Render(button);

        var el = r.Find("button");
        Assert.False(el.HasAttribute("disabled"));
        Assert.False(el.HasAttribute("data-disabled"));

        disabled.Value = true;
        Assert.True(el.HasAttribute("disabled"));
        Assert.True(el.HasAttribute("data-disabled"));

        disabled.Value = false;
        Assert.False(el.HasAttribute("disabled"));
        Assert.False(el.HasAttribute("data-disabled"));
    }

    [Fact]
    public void Clicking_calls_OnClick()
    {
        var clicks = 0;
        using var r = TestRenderer.Render(new Button { OnClick = () => clicks++, ChildContent = new Slot(() => Text("Go")) });

        r.Click(r.Find("button"));

        Assert.Equal(1, clicks);
    }

    [Fact]
    public void The_callers_attributes_land_on_the_button()
    {
        var button = new Button { ChildContent = new Slot(() => Text("Go")) };
        button.Attributes = [Attr("data-testid", "go"), Attr("aria-label", "Go")];
        using var r = TestRenderer.Render(button);

        var root = r.Find("[data-testid=go]");
        Assert.Equal("Go", root.GetAttribute("aria-label"));
    }
}
