using NetWasm.UI;
using NetWasm.UI.Testing;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents.Tests;

/// <summary>
/// Covers <see cref="Alert"/> and its standalone parts: a <c>&lt;div role="alert"&gt;</c>
/// root, <see cref="AlertTitle"/>/<see cref="AlertDescription"/> as context-free markup
/// (usable inside the alert or anywhere else), and caller attributes on each part.
/// </summary>
public class AlertTests
{
    [Fact]
    public void Renders_an_alert_role_div_with_the_alert_slot()
    {
        var alert = new Alert { ChildContent = new Slot(() => Text("Something went wrong")) };
        using var r = TestRenderer.Render(alert);

        var el = r.Find("div[data-slot=alert]");
        Assert.Equal("alert", el.GetAttribute("role"));
        Assert.Equal("Something went wrong", el.Text);
    }

    [Fact]
    public void Title_and_description_compose_inside_the_alert()
    {
        var alert = new Alert
        {
            ChildContent = new Slot(() => new Content[]
            {
                new AlertTitle { ChildContent = new Slot(() => Text("Heads up")) },
                new AlertDescription { ChildContent = new Slot(() => Text("Your session expires soon.")) },
            }),
        };
        using var r = TestRenderer.Render(alert);

        var title = r.Find("[data-slot=alert-title]");
        Assert.Equal("div", title.Tag);
        Assert.Equal("Heads up", title.Text);

        var description = r.Find("[data-slot=alert-description]");
        Assert.Equal("div", description.Tag);
        Assert.Equal("Your session expires soon.", description.Text);
    }

    [Fact]
    public void Title_and_description_render_standalone_without_an_alert()
    {
        // No context is involved: unlike Card parts, these never throw outside a root.
        using var r = TestRenderer.Render(new AlertTitle { ChildContent = new Slot(() => Text("Solo")) });

        Assert.Equal("Solo", r.Find("[data-slot=alert-title]").Text);
    }

    [Fact]
    public void The_callers_attributes_land_on_the_root_and_each_part()
    {
        var title = new AlertTitle { ChildContent = new Slot(() => Text("Heads up")) };
        title.Attributes = [Attr("data-testid", "the-title")];
        var description = new AlertDescription { ChildContent = new Slot(() => Text("Details")) };
        description.Attributes = [Attr("data-testid", "the-description")];
        var alert = new Alert
        {
            ChildContent = new Slot(() => new Content[] { title, description }),
        };
        alert.Attributes = [Attr("data-testid", "the-alert")];

        using var r = TestRenderer.Render(alert);

        var root = r.Find("[data-testid=the-alert]");
        Assert.Equal("alert", root.GetAttribute("data-slot"));
        Assert.Equal("alert", root.GetAttribute("role"));
        Assert.Equal("alert-title", r.Find("[data-testid=the-title]").GetAttribute("data-slot"));
        Assert.Equal("alert-description", r.Find("[data-testid=the-description]").GetAttribute("data-slot"));
    }

    [Fact]
    public void Renders_without_content()
    {
        using var r = TestRenderer.Render(new Alert());

        var el = r.Find("[data-slot=alert]");
        Assert.Equal("alert", el.GetAttribute("role"));
        Assert.Equal("", el.Text);
    }
}
