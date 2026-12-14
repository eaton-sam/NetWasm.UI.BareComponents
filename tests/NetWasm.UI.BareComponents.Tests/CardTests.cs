using NetWasm.UI;
using NetWasm.UI.Reactive;
using NetWasm.UI.Testing;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents.Tests;

/// <summary>
/// Covers the <see cref="Card"/> family: the root <c>&lt;div&gt;</c> with its explicit or
/// generated id, <c>aria-labelledby</c>/<c>aria-describedby</c> wired only while a
/// <see cref="CardTitle"/>/<see cref="CardDescription"/> is rendered (and following
/// them as they leave and return), the structural parts' elements and slots, caller
/// attributes on the root and every part, and every part throwing outside a card.
/// </summary>
public class CardTests
{
    private static CardTitle MakeTitle(string text = "Security") => new()
    {
        ChildContent = new Slot(() => Text(text)),
    };

    private static CardDescription MakeDescription(string text = "Security insights") => new()
    {
        ChildContent = new Slot(() => Text(text)),
    };

    private static Card Root(string? id, Content[] parts) => new()
    {
        Id = id,
        ChildContent = new Slot(() => parts),
    };

    [Fact]
    public void Renders_a_div_root_with_no_role_by_default()
    {
        using var r = TestRenderer.Render(Root("security", [new CardContent { ChildContent = new Slot(() => Text("content")) }]));

        var root = r.Find("div[data-slot=card]");
        Assert.Equal("security", root.GetAttribute("id"));
        Assert.False(root.HasAttribute("role"));
    }

    [Fact]
    public void The_caller_can_opt_into_a_region_role()
    {
        var card = Root("security", [new CardContent()]);
        card.Attributes = [Attr("role", "region")];
        using var r = TestRenderer.Render(card);

        Assert.Equal("region", r.Find("[data-slot=card]").GetAttribute("role"));
    }

    [Fact]
    public void No_aria_labelledby_or_describedby_without_title_or_description()
    {
        using var r = TestRenderer.Render(Root("security", [new CardContent { ChildContent = new Slot(() => Text("content")) }]));

        var root = r.Find("[data-slot=card]");
        Assert.False(root.HasAttribute("aria-labelledby"));
        Assert.False(root.HasAttribute("aria-describedby"));
    }

    [Fact]
    public void Title_is_an_h3_wired_to_the_root_via_aria_labelledby()
    {
        using var r = TestRenderer.Render(Root("security", [MakeTitle()]));

        var title = r.Find("h3[data-slot=card-title]");
        Assert.Equal("security-title", title.GetAttribute("id"));
        Assert.Equal("Security", title.Text);
        Assert.Equal("security-title", r.Find("[data-slot=card]").GetAttribute("aria-labelledby"));
        Assert.False(r.Find("[data-slot=card]").HasAttribute("aria-describedby"));
    }

    [Fact]
    public void Description_is_a_p_wired_to_the_root_via_aria_describedby()
    {
        using var r = TestRenderer.Render(Root("security", [MakeDescription()]));

        var description = r.Find("p[data-slot=card-description]");
        Assert.Equal("security-description", description.GetAttribute("id"));
        Assert.Equal("Security insights", description.Text);
        Assert.Equal("security-description", r.Find("[data-slot=card]").GetAttribute("aria-describedby"));
        Assert.False(r.Find("[data-slot=card]").HasAttribute("aria-labelledby"));
    }

    [Fact]
    public void Generates_the_card_id_and_derives_the_part_ids_from_it()
    {
        using var r = TestRenderer.Render(Root(null, [MakeTitle(), MakeDescription()]));

        var root = r.Find("[data-slot=card]");
        var cardId = root.GetAttribute("id");
        Assert.False(string.IsNullOrEmpty(cardId));

        Assert.Equal(cardId + "-title", r.Find("[data-slot=card-title]").GetAttribute("id"));
        Assert.Equal(cardId + "-description", r.Find("[data-slot=card-description]").GetAttribute("id"));
        Assert.Equal(cardId + "-title", root.GetAttribute("aria-labelledby"));
        Assert.Equal(cardId + "-description", root.GetAttribute("aria-describedby"));
    }

    [Fact]
    public void Aria_references_follow_title_and_description_as_they_leave_and_return()
    {
        var card = new DynamicCard();
        using var r = TestRenderer.Render(card);

        var root = r.Find("[data-slot=card]");
        Assert.Equal("security-title", root.GetAttribute("aria-labelledby"));
        Assert.Equal("security-description", root.GetAttribute("aria-describedby"));

        card.ShowTitle.Value = false;
        Assert.False(root.HasAttribute("aria-labelledby"));
        Assert.Empty(r.FindAll("[data-slot=card-title]"));
        Assert.Equal("security-description", root.GetAttribute("aria-describedby"));

        card.ShowDescription.Value = false;
        Assert.False(root.HasAttribute("aria-describedby"));
        Assert.Empty(r.FindAll("[data-slot=card-description]"));

        card.ShowTitle.Value = true;
        card.ShowDescription.Value = true;
        Assert.Equal("security-title", root.GetAttribute("aria-labelledby"));
        Assert.Equal("security-description", root.GetAttribute("aria-describedby"));
    }

    [Fact]
    public void Structural_parts_are_divs_with_their_slots()
    {
        var card = Root("security", [
            new CardHeader { ChildContent = new Slot(() => new Content[] { new CardHeaderAction() }) },
            new CardContent(),
            new CardFooter(),
        ]);
        using var r = TestRenderer.Render(card);

        Assert.Equal("div", r.Find("[data-slot=card-header]").Tag);
        Assert.Equal("div", r.Find("[data-slot=card-header-action]").Tag);
        Assert.Equal("div", r.Find("[data-slot=card-content]").Tag);
        Assert.Equal("div", r.Find("[data-slot=card-footer]").Tag);
    }

    [Fact]
    public void The_callers_attributes_land_on_the_root_and_each_part()
    {
        var title = MakeTitle();
        title.Attributes = [Attr("data-testid", "the-title")];
        var description = MakeDescription();
        description.Attributes = [Attr("data-testid", "the-description")];
        var header = new CardHeader { ChildContent = new Slot(() => new Content[] { title, description }) };
        header.Attributes = [Attr("data-testid", "the-header")];
        var action = new CardHeaderAction();
        action.Attributes = [Attr("data-testid", "the-action")];
        var content = new CardContent();
        content.Attributes = [Attr("data-testid", "the-content")];
        var footer = new CardFooter();
        footer.Attributes = [Attr("data-testid", "the-footer")];
        var card = Root("security", [header, action, content, footer]);
        card.Attributes = [Attr("data-testid", "the-card")];

        using var r = TestRenderer.Render(card);

        Assert.Equal("card", r.Find("[data-testid=the-card]").GetAttribute("data-slot"));
        Assert.Equal("card-header", r.Find("[data-testid=the-header]").GetAttribute("data-slot"));
        Assert.Equal("card-title", r.Find("[data-testid=the-title]").GetAttribute("data-slot"));
        Assert.Equal("card-description", r.Find("[data-testid=the-description]").GetAttribute("data-slot"));
        Assert.Equal("card-header-action", r.Find("[data-testid=the-action]").GetAttribute("data-slot"));
        Assert.Equal("card-content", r.Find("[data-testid=the-content]").GetAttribute("data-slot"));
        Assert.Equal("card-footer", r.Find("[data-testid=the-footer]").GetAttribute("data-slot"));
    }

    [Fact]
    public void A_part_outside_a_Card_throws_the_context_error()
    {
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(MakeTitle()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(MakeDescription()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new CardHeader()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new CardContent()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new CardFooter()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new CardHeaderAction()));
    }

    /// <summary>A card whose title and description presence is driven by signals.</summary>
    private sealed class DynamicCard : Component
    {
        public readonly Signal<bool> ShowTitle = new(true);
        public readonly Signal<bool> ShowDescription = new(true);

        protected override Node Build()
        {
            var card = new Card
            {
                Id = "security",
                ChildContent = new Slot(() => new Content[]
                {
                    When(() => ShowTitle.Value, () => Div(new CardTitle
                    {
                        ChildContent = new Slot(() => Text("Security")),
                    })),
                    When(() => ShowDescription.Value, () => Div(new CardDescription
                    {
                        ChildContent = new Slot(() => Text("Security insights")),
                    })),
                }),
            };
            return Div(card);
        }
    }
}
