using NetWasm.UI;
using NetWasm.UI.Testing;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents.Tests;

public class SeparatorTests
{
    [Fact]
    public void Renders_a_separator_with_its_orientation()
    {
        using var r = TestRenderer.Render(new Separator { Orientation = "vertical" });

        var separator = r.Find("[data-slot=separator]");
        Assert.Equal("separator", separator.GetAttribute("role"));
        Assert.Equal("vertical", separator.GetAttribute("aria-orientation"));
        Assert.Equal("vertical", separator.GetAttribute("data-orientation"));
    }

    [Fact]
    public void A_decorative_separator_is_hidden_from_assistive_technology()
    {
        using var r = TestRenderer.Render(new Separator { Decorative = true });

        var separator = r.Find("[data-slot=separator]");
        Assert.Equal("none", separator.GetAttribute("role"));
        Assert.Equal("true", separator.GetAttribute("aria-hidden"));
        Assert.False(separator.HasAttribute("aria-orientation"));
    }

    [Fact]
    public void The_callers_attributes_land_on_the_separator()
    {
        var separator = new Separator();
        separator.Attributes = [Attr("data-testid", "sep")];
        using var r = TestRenderer.Render(separator);

        Assert.NotNull(r.Find("[data-testid=sep]"));
    }
}
