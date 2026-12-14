using NetWasm.UI;
using NetWasm.UI.Reactive;
using NetWasm.UI.Testing;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents.Tests;

/// <summary>
/// Covers <see cref="Skeleton"/>: a <c>&lt;div aria-hidden="true"&gt;</c> with
/// <c>data-slot="skeleton"</c>, <c>data-visible</c>/<c>data-animate</c> published from
/// <see cref="Skeleton.Visible"/>/<see cref="Skeleton.Animate"/> (present while true,
/// absent while false), reactive toggling from signals, and caller attributes.
/// </summary>
public class SkeletonTests
{
    [Fact]
    public void Renders_an_aria_hidden_div_with_the_skeleton_slot_and_its_content()
    {
        var skeleton = new Skeleton { ChildContent = new Slot(() => Text("loading")) };
        using var r = TestRenderer.Render(skeleton);

        var el = r.Find("div[data-slot=skeleton]");
        Assert.Equal("true", el.GetAttribute("aria-hidden"));
        Assert.Equal("loading", el.Text);
    }

    [Fact]
    public void Visible_and_Animate_publish_data_attributes_by_default()
    {
        using var r = TestRenderer.Render(new Skeleton());

        var el = r.Find("[data-slot=skeleton]");
        Assert.True(el.HasAttribute("data-visible"));
        Assert.True(el.HasAttribute("data-animate"));
    }

    [Fact]
    public void Visible_false_publishes_no_data_visible()
    {
        using var r = TestRenderer.Render(new Skeleton { Visible = false });

        var el = r.Find("[data-slot=skeleton]");
        Assert.False(el.HasAttribute("data-visible"));
        Assert.True(el.HasAttribute("data-animate"));
    }

    [Fact]
    public void Animate_false_publishes_no_data_animate()
    {
        using var r = TestRenderer.Render(new Skeleton { Animate = false });

        var el = r.Find("[data-slot=skeleton]");
        Assert.True(el.HasAttribute("data-visible"));
        Assert.False(el.HasAttribute("data-animate"));
    }

    [Fact]
    public void Visible_and_Animate_follow_their_signals_reactively()
    {
        var visible = new Signal<bool>(true);
        var animate = new Signal<bool>(true);
        var skeleton = new Skeleton { Visible = visible, Animate = animate };
        using var r = TestRenderer.Render(skeleton);

        var el = r.Find("[data-slot=skeleton]");
        Assert.True(el.HasAttribute("data-visible"));
        Assert.True(el.HasAttribute("data-animate"));

        visible.Value = false;
        animate.Value = false;
        Assert.False(el.HasAttribute("data-visible"));
        Assert.False(el.HasAttribute("data-animate"));

        visible.Value = true;
        animate.Value = true;
        Assert.True(el.HasAttribute("data-visible"));
        Assert.True(el.HasAttribute("data-animate"));
    }

    [Fact]
    public void Ships_no_inline_style_or_role()
    {
        // The library is unstyled: sizing/animation are the consumer's CSS, keyed on
        // data-visible/data-animate. No role either (unlike Kobalte's role="group").
        using var r = TestRenderer.Render(new Skeleton());

        var el = r.Find("[data-slot=skeleton]");
        Assert.False(el.HasAttribute("style"));
        Assert.False(el.HasAttribute("role"));
    }

    [Fact]
    public void The_callers_attributes_land_on_the_skeleton()
    {
        var skeleton = new Skeleton();
        skeleton.Attributes = [Attr("data-testid", "the-skeleton")];
        using var r = TestRenderer.Render(skeleton);

        var root = r.Find("[data-testid=the-skeleton]");
        Assert.Equal("skeleton", root.GetAttribute("data-slot"));
        Assert.Equal("true", root.GetAttribute("aria-hidden"));
    }
}
