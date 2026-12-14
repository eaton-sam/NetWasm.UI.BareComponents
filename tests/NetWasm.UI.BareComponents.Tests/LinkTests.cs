using NetWasm.UI;
using NetWasm.UI.Reactive;
using NetWasm.UI.Testing;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents.Tests;

/// <summary>
/// Covers <see cref="Link"/>: a native anchor with <c>href</c> while enabled, the
/// disabled contract (no <c>href</c>, <c>role="link"</c>, <c>aria-disabled</c>,
/// <c>data-disabled</c>, guarded click) following its signal, and caller attributes
/// splatted onto the anchor.
/// </summary>
public class LinkTests
{
    private static Link Make(string? href = "https://kobalte.dev", Prop<bool>? disabled = null, Action? onClick = null) => new()
    {
        Href = href,
        Disabled = disabled ?? false,
        OnClick = onClick,
        ChildContent = new Slot(() => Text("Kobalte")),
    };

    [Fact]
    public void Renders_a_native_anchor_with_href_and_no_disabled_state()
    {
        using var r = TestRenderer.Render(Make());

        var link = r.Find("a[data-slot=link]");
        Assert.Equal("https://kobalte.dev", link.GetAttribute("href"));
        Assert.Equal("Kobalte", link.Text);
        Assert.False(link.HasAttribute("aria-disabled"));
        Assert.False(link.HasAttribute("data-disabled"));
        // Ours is always a native anchor (no polymorphism): while enabled its implicit
        // link role needs no explicit role, and no tabindex is ever added.
        Assert.False(link.HasAttribute("role"));
        Assert.False(link.HasAttribute("tabindex"));
    }

    [Fact]
    public void No_href_while_href_is_null()
    {
        using var r = TestRenderer.Render(Make(href: null));

        Assert.False(r.Find("a").HasAttribute("href"));
    }

    [Fact]
    public void Disabled_drops_href_and_publishes_aria_and_data_disabled()
    {
        using var r = TestRenderer.Render(Make(disabled: true));

        var link = r.Find("a");
        Assert.False(link.HasAttribute("href"));
        // No href means no implicit link role on an anchor, so role="link" is explicit.
        Assert.Equal("link", link.GetAttribute("role"));
        Assert.False(link.HasAttribute("tabindex"));
        Assert.Equal("true", link.GetAttribute("aria-disabled"));
        Assert.True(link.HasAttribute("data-disabled"));
        Assert.Equal("", link.GetAttribute("data-disabled"));
    }

    [Fact]
    public void Clicking_calls_OnClick_while_enabled_but_not_while_disabled()
    {
        var clicks = 0;

        using (var r = TestRenderer.Render(Make(onClick: () => clicks++)))
        {
            r.Click(r.Find("a"));
            Assert.Equal(1, clicks);
        }

        using (var r = TestRenderer.Render(Make(disabled: true, onClick: () => clicks++)))
        {
            r.Click(r.Find("a"));
            Assert.Equal(1, clicks);
        }
    }

    [Fact]
    public void Disabled_state_follows_its_signal_and_guards_the_click()
    {
        var disabled = new Signal<bool>(false);
        var clicks = 0;
        using var r = TestRenderer.Render(Make(disabled: disabled, onClick: () => clicks++));

        var link = r.Find("a");
        Assert.Equal("https://kobalte.dev", link.GetAttribute("href"));
        Assert.False(link.HasAttribute("role"));
        r.Click(link);
        Assert.Equal(1, clicks);

        disabled.Value = true;
        Assert.False(link.HasAttribute("href"));
        Assert.Equal("link", link.GetAttribute("role"));
        Assert.Equal("true", link.GetAttribute("aria-disabled"));
        Assert.True(link.HasAttribute("data-disabled"));
        r.Click(link);
        Assert.Equal(1, clicks);

        disabled.Value = false;
        Assert.Equal("https://kobalte.dev", link.GetAttribute("href"));
        Assert.False(link.HasAttribute("role"));
        Assert.False(link.HasAttribute("aria-disabled"));
        Assert.False(link.HasAttribute("data-disabled"));
        r.Click(link);
        Assert.Equal(2, clicks);
    }

    [Fact]
    public void The_callers_attributes_land_on_the_anchor()
    {
        var link = Make();
        link.Attributes = [Attr("data-testid", "the-link"), Attr("target", "_blank"), Attr("rel", "noreferrer")];
        using var r = TestRenderer.Render(link);

        var el = r.Find("[data-testid=the-link]");
        Assert.Equal("link", el.GetAttribute("data-slot"));
        Assert.Equal("_blank", el.GetAttribute("target"));
        Assert.Equal("noreferrer", el.GetAttribute("rel"));
        Assert.Equal("https://kobalte.dev", el.GetAttribute("href"));
    }
}
