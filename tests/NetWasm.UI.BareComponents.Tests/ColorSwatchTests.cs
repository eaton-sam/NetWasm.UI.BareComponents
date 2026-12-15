using NetWasm.UI;
using NetWasm.UI.BareComponents;
using NetWasm.UI.BareComponents.Color;
using NetWasm.UI.Reactive;
using NetWasm.UI.Testing;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents.Tests;

/// <summary>
/// Covers <see cref="ColorSwatch"/>: the span markup, <c>data-color</c>/<c>data-alpha</c>
/// publication (opaque, translucent, missing), the <c>--nwui-color</c>/
/// <c>--nwui-color-alpha</c> custom properties, the checkerboard hint, child content,
/// reactive color following, and caller attributes.
/// </summary>
public class ColorSwatchTests
{
    private static ColorSwatch Make(ColorValue? color, bool checkerboard = false, Slot? content = null) => new()
    {
        Color = color,
        Checkerboard = checkerboard,
        ChildContent = content,
    };

    [Fact]
    public void An_opaque_color_publishes_hex_and_custom_properties_without_alpha()
    {
        using var r = TestRenderer.Render(Make(new ColorValue(255, 0, 0)));

        var swatch = r.Find("[data-slot=color-swatch]");
        Assert.Equal("span", swatch.Tag);
        Assert.Equal("img", swatch.GetAttribute("role"));
        Assert.Equal("rgb(255, 0, 0)", swatch.GetAttribute("aria-label"));
        Assert.Equal("#FF0000", swatch.GetAttribute("data-color"));
        Assert.False(swatch.HasAttribute("data-alpha"));
        Assert.False(swatch.HasAttribute("data-checkerboard"));

        var style = swatch.GetAttribute("style");
        Assert.NotNull(style);
        Assert.Contains("--nwui-color:rgb(255, 0, 0)", style);
        Assert.Contains("--nwui-color-alpha:1", style);
        Assert.DoesNotContain("background", style);
    }

    [Fact]
    public void A_translucent_color_publishes_alpha_everywhere_and_the_checkerboard_hint()
    {
        using var r = TestRenderer.Render(Make(new ColorValue(255, 0, 0, 0.5), checkerboard: true));

        var swatch = r.Find("[data-slot=color-swatch]");
        Assert.Equal("#FF000080", swatch.GetAttribute("data-color"));
        Assert.Equal("0.5", swatch.GetAttribute("data-alpha"));
        Assert.True(swatch.HasAttribute("data-checkerboard"));

        var style = swatch.GetAttribute("style");
        Assert.Contains("--nwui-color:rgba(255, 0, 0, 0.5)", style);
        Assert.Contains("--nwui-color-alpha:0.5", style);
    }

    [Fact]
    public void A_transparent_or_missing_color_is_named_Transparent()
    {
        using (var r = TestRenderer.Render(Make(new ColorValue(10, 20, 30, 0))))
        {
            var swatch = r.Find("[data-slot=color-swatch]");
            Assert.Equal("img", swatch.GetAttribute("role"));
            Assert.Equal("Transparent", swatch.GetAttribute("aria-label"));
        }

        using (var r = TestRenderer.Render(Make(null)))
        {
            var swatch = r.Find("[data-slot=color-swatch]");
            Assert.Equal("img", swatch.GetAttribute("role"));
            Assert.Equal("Transparent", swatch.GetAttribute("aria-label"));
        }
    }

    [Fact]
    public void No_color_publishes_no_data_but_transparent_custom_properties()
    {
        using var r = TestRenderer.Render(Make(null));

        var swatch = r.Find("[data-slot=color-swatch]");
        Assert.False(swatch.HasAttribute("data-color"));
        Assert.False(swatch.HasAttribute("data-alpha"));

        var style = swatch.GetAttribute("style");
        Assert.Contains("--nwui-color:transparent", style);
        Assert.Contains("--nwui-color-alpha:0", style);
    }

    [Fact]
    public void Child_content_renders_inside_the_swatch()
    {
        using var r = TestRenderer.Render(Make(ColorValue.Black, content: new Slot(() => Text("Black"))));

        Assert.Equal("Black", r.Find("[data-slot=color-swatch]").Text);
    }

    [Fact]
    public void The_color_and_checkerboard_follow_their_signals()
    {
        var color = new Signal<ColorValue?>(new ColorValue(255, 0, 0, 1));
        var checkerboard = new Signal<bool>(false);
        var swatch = Make(null);
        swatch.Color = color;
        swatch.Checkerboard = checkerboard;
        using var r = TestRenderer.Render(swatch);

        var el = r.Find("[data-slot=color-swatch]");
        Assert.Equal("#FF0000", el.GetAttribute("data-color"));
        Assert.False(el.HasAttribute("data-checkerboard"));

        color.Value = new ColorValue(0, 255, 0, 0.25);
        Assert.Equal("rgba(0, 255, 0, 0.25)", el.GetAttribute("aria-label"));
        Assert.Equal("#00FF0040", el.GetAttribute("data-color"));
        Assert.Equal("0.25", el.GetAttribute("data-alpha"));
        Assert.Contains("--nwui-color:rgba(0, 255, 0, 0.25)", el.GetAttribute("style"));

        checkerboard.Value = true;
        Assert.True(el.HasAttribute("data-checkerboard"));

        color.Value = null;
        Assert.False(el.HasAttribute("data-color"));
        Assert.False(el.HasAttribute("data-alpha"));
    }

    [Fact]
    public void Caller_attributes_splat_and_a_caller_style_joins_the_custom_properties()
    {
        var swatch = Make(new ColorValue(0, 0, 255));
        swatch.Attributes = new Content[]
        {
            Attr("data-testid", "the-swatch"),
            Attr("class", "hero"),
            Attr("style", "width:10px"),
            Attr("aria-label", "Brand blue"),
        };
        using var r = TestRenderer.Render(swatch);

        var el = r.Find("[data-testid=the-swatch]");
        Assert.Equal("img", el.GetAttribute("role"));
        Assert.Equal("color-swatch", el.GetAttribute("data-slot"));
        Assert.Equal("#0000FF", el.GetAttribute("data-color"));
        Assert.Equal("hero", el.GetAttribute("class"));
        Assert.Equal("Brand blue", el.GetAttribute("aria-label"));
        var style = el.GetAttribute("style");
        Assert.Contains("--nwui-color:rgb(0, 0, 255)", style);
        Assert.Contains("width:10px", style);
    }
}
