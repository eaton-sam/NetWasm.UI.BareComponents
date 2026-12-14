using NetWasm.UI;
using NetWasm.UI.Testing;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents.Tests;

/// <summary>
/// Covers <see cref="Badge"/>: a <c>&lt;span role="status"&gt;</c> with
/// <c>data-slot="badge"</c>, <c>aria-label</c> from <see cref="Badge.TextValue"/>
/// (a caller's own <c>aria-label</c> wins through the splat), and caller attributes
/// on the root.
/// </summary>
public class BadgeTests
{
    private static Badge MakeBadge(string? textValue = null, string text = "Online") => new()
    {
        TextValue = textValue,
        ChildContent = new Slot(() => Text(text)),
    };

    [Fact]
    public void Renders_a_status_span_with_the_badge_slot()
    {
        using var r = TestRenderer.Render(MakeBadge());

        var badge = r.Find("span[data-slot=badge]");
        Assert.Equal("status", badge.GetAttribute("role"));
        Assert.Equal("Online", badge.Text);
    }

    [Fact]
    public void TextValue_becomes_the_aria_label()
    {
        using var r = TestRenderer.Render(MakeBadge(textValue: "Online"));

        Assert.Equal("Online", r.Find("[data-slot=badge]").GetAttribute("aria-label"));
    }

    [Fact]
    public void A_callers_aria_label_wins_over_TextValue()
    {
        var badge = MakeBadge(textValue: "Online");
        badge.Attributes = [Attr("aria-label", "User is online")];
        using var r = TestRenderer.Render(badge);

        Assert.Equal("User is online", r.Find("[data-slot=badge]").GetAttribute("aria-label"));
    }

    [Fact]
    public void Without_TextValue_there_is_no_aria_label()
    {
        using var r = TestRenderer.Render(MakeBadge());

        Assert.False(r.Find("[data-slot=badge]").HasAttribute("aria-label"));
    }

    [Fact]
    public void Renders_without_content()
    {
        using var r = TestRenderer.Render(new Badge());

        var badge = r.Find("[data-slot=badge]");
        Assert.Equal("status", badge.GetAttribute("role"));
        Assert.Equal("", badge.Text);
    }

    [Fact]
    public void The_callers_attributes_land_on_the_badge()
    {
        var badge = MakeBadge(textValue: "Online");
        badge.Attributes = [Attr("data-testid", "the-badge")];
        using var r = TestRenderer.Render(badge);

        var root = r.Find("[data-testid=the-badge]");
        Assert.Equal("badge", root.GetAttribute("data-slot"));
        Assert.Equal("status", root.GetAttribute("role"));
        Assert.Equal("Online", root.GetAttribute("aria-label"));
    }
}
