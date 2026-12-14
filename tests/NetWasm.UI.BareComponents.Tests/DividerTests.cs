using NetWasm.UI;
using NetWasm.UI.Testing;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents.Tests;

/// <summary>
/// Covers <see cref="Divider"/>: a <c>div</c> with <c>role="separator"</c>,
/// <c>data-orientation</c>, <c>aria-orientation</c> only while vertical (unlike
/// <see cref="Separator"/>, which publishes it always), <c>data-inset</c> only while set,
/// children, and caller attributes (including a role override).
/// </summary>
public class DividerTests
{
    [Fact]
    public void Renders_a_div_separator_horizontal_by_default()
    {
        using var r = TestRenderer.Render(new Divider());

        var divider = r.Find("div[data-slot=divider]");
        Assert.Equal("separator", divider.GetAttribute("role"));
        Assert.Equal("horizontal", divider.GetAttribute("data-orientation"));
        // Kobalte (and Divider) omit aria-orientation while horizontal.
        Assert.False(divider.HasAttribute("aria-orientation"));
        Assert.False(divider.HasAttribute("data-inset"));
    }

    [Fact]
    public void Vertical_publishes_aria_orientation()
    {
        using var r = TestRenderer.Render(new Divider { Orientation = "vertical" });

        var divider = r.Find("[data-slot=divider]");
        Assert.Equal("vertical", divider.GetAttribute("aria-orientation"));
        Assert.Equal("vertical", divider.GetAttribute("data-orientation"));
    }

    [Fact]
    public void Inset_is_published_while_set()
    {
        using (var r = TestRenderer.Render(new Divider { Inset = "context" }))
        {
            Assert.Equal("context", r.Find("[data-slot=divider]").GetAttribute("data-inset"));
        }

        using (var r = TestRenderer.Render(new Divider { Inset = "none" }))
        {
            Assert.Equal("none", r.Find("[data-slot=divider]").GetAttribute("data-inset"));
        }

        using (var r = TestRenderer.Render(new Divider { Inset = "2rem" }))
        {
            Assert.Equal("2rem", r.Find("[data-slot=divider]").GetAttribute("data-inset"));
        }
    }

    [Fact]
    public void Children_render_on_the_line()
    {
        var divider = new Divider { ChildContent = new Slot(() => Text("OR")) };
        using var r = TestRenderer.Render(divider);

        Assert.Equal("OR", r.Find("[data-slot=divider]").Text);
    }

    [Fact]
    public void The_callers_attributes_land_on_the_divider_and_role_can_be_overridden()
    {
        var divider = new Divider();
        divider.Attributes = [Attr("data-testid", "div"), Attr("role", "presentation")];
        using var r = TestRenderer.Render(divider);

        var el = r.Find("[data-testid=div]");
        Assert.Equal("divider", el.GetAttribute("data-slot"));
        Assert.Equal("presentation", el.GetAttribute("role"));
    }
}
