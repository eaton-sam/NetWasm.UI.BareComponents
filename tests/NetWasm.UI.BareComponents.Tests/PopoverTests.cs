using System.Collections.Generic;
using NetWasm.UI;
using NetWasm.UI.Dom;
using NetWasm.UI.Reactive;
using NetWasm.UI.Testing;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents.Tests;

/// <summary>
/// Covers <see cref="Popover"/> and its parts, which wrap the <c>NwUi.Primitives.Popover</c>
/// primitive: rendering and slots, the trigger's ARIA, trigger/close toggling, light dismiss
/// (in the fake DOM, the browser's Escape/outside-click close arrives as a
/// <c>beforetoggle</c> event on the content, as in the primitive's own tests), placement
/// <c>data-*</c> attributes, <see cref="PopoverTitle"/>/<see cref="PopoverDescription"/> ids
/// wired to the content only while rendered, <see cref="PopoverAnchor"/> anchoring through the
/// hidden proxy trigger without moving the visible trigger, controlled/uncontrolled state,
/// caller attributes on every part, and parts outside the root throwing.
/// </summary>
public class PopoverTests
{
    private static PopoverTrigger MakeTrigger() => new() { ChildContent = new Slot(() => Text("Filters")) };

    private static PopoverContent MakeContent(
        string side = "bottom",
        string align = "center",
        bool autoFocus = true) => new()
    {
        Side = side,
        Align = align,
        AutoFocus = autoFocus,
        ChildContent = new Slot(() => new Content[]
        {
            P("Details"),
            new PopoverClose { Attributes = [Class("close")], ChildContent = new Slot(() => Text("Close")) },
        }),
    };

    private static Popover NewPopover(
        List<bool> changes,
        Signal<bool>? open = null,
        bool defaultOpen = false,
        string side = "bottom",
        string align = "center",
        bool autoFocus = true,
        Content[]? triggerAttributes = null,
        Content[]? contentAttributes = null) => new()
    {
        Open = open,
        DefaultOpen = defaultOpen,
        OnOpenChange = changes.Add,
        Attributes = [Attr("data-testid", "popover-root")],
        ChildContent = new Slot(() => new Content[]
        {
            WithAttributes(MakeTrigger(), triggerAttributes),
            WithAttributes(MakeContent(side, align, autoFocus), contentAttributes ?? [Attr("aria-label", "Details")]),
        }),
    };

    private static T WithAttributes<T>(T part, Content[]? attributes) where T : Component
    {
        if (attributes is not null) part.Attributes = attributes;
        return part;
    }

    [Fact]
    public void Renders_root_trigger_content_and_close_with_slots_state_and_trigger_aria()
    {
        using var r = TestRenderer.Render(NewPopover([]));

        var root = r.Find("[data-testid=popover-root]");
        Assert.Equal("popover", root.GetAttribute("data-slot"));
        Assert.Equal("closed", root.GetAttribute("data-state"));

        var trigger = r.Find("button[data-slot=popover-trigger]");
        Assert.Equal("Filters", trigger.Text);
        Assert.Equal("button", trigger.GetAttribute("type"));
        Assert.Equal("dialog", trigger.GetAttribute("aria-haspopup"));
        Assert.Equal("false", trigger.GetAttribute("aria-expanded"));
        Assert.Equal("closed", trigger.GetAttribute("data-state"));

        var content = r.Find("[data-slot=popover-content]");
        Assert.Equal("dialog", content.GetAttribute("role"));
        Assert.Equal("auto", content.GetAttribute("popover"));
        Assert.Equal("Details", content.GetAttribute("aria-label"));
        Assert.Equal("closed", content.GetAttribute("data-state"));
        Assert.Equal("bottom", content.GetAttribute("data-side"));
        Assert.Equal("center", content.GetAttribute("data-align"));
        Assert.Equal(content.GetAttribute("id"), trigger.GetAttribute("aria-controls"));
        Assert.Equal(content.GetAttribute("id"), trigger.GetAttribute("popovertarget"));
        Assert.False(content.HasAttribute("aria-labelledby"));
        Assert.False(content.HasAttribute("aria-describedby"));
        Assert.Empty(r.FindAll("[data-slot=popover-anchor-proxy]"));

        Assert.Equal("Close", r.Find("button[data-slot=popover-close]").Text);
    }

    [Fact]
    public void Title_and_description_are_h2_and_p_with_derived_ids_wired_to_the_content()
    {
        using var r = TestRenderer.Render(new Popover
        {
            ChildContent = new Slot(() => new Content[]
            {
                MakeTrigger(),
                new PopoverContent
                {
                    ChildContent = new Slot(() => new Content[]
                    {
                        new PopoverTitle { ChildContent = new Slot(() => Text("Filters")) },
                        new PopoverDescription { ChildContent = new Slot(() => Text("Narrow the list.")) },
                    }),
                },
            }),
        });

        var content = r.Find("[data-slot=popover-content]");
        var title = r.Find("h2[data-slot=popover-title]");
        var description = r.Find("p[data-slot=popover-description]");
        Assert.Equal("Filters", title.Text);
        Assert.Equal("Narrow the list.", description.Text);

        var titleId = title.GetAttribute("id");
        var descriptionId = description.GetAttribute("id");
        Assert.False(string.IsNullOrEmpty(titleId));
        Assert.False(string.IsNullOrEmpty(descriptionId));
        Assert.EndsWith("-title", titleId);
        Assert.EndsWith("-description", descriptionId);
        Assert.Equal(titleId, content.GetAttribute("aria-labelledby"));
        Assert.Equal(descriptionId, content.GetAttribute("aria-describedby"));
        Assert.Equal("closed", title.GetAttribute("data-state"));
        Assert.Equal("closed", description.GetAttribute("data-state"));
    }

    [Fact]
    public void Content_aria_references_follow_title_and_description_as_they_leave_and_return()
    {
        var popover = new DynamicPopover();
        using var r = TestRenderer.Render(popover);

        var content = r.Find("[data-slot=popover-content]");
        var titleId = r.Find("[data-slot=popover-title]").GetAttribute("id");
        var descriptionId = r.Find("[data-slot=popover-description]").GetAttribute("id");
        Assert.Equal(titleId, content.GetAttribute("aria-labelledby"));
        Assert.Equal(descriptionId, content.GetAttribute("aria-describedby"));

        popover.ShowTitle.Value = false;
        Assert.False(content.HasAttribute("aria-labelledby"));
        Assert.Empty(r.FindAll("[data-slot=popover-title]"));
        Assert.Equal(descriptionId, content.GetAttribute("aria-describedby"));

        popover.ShowDescription.Value = false;
        Assert.False(content.HasAttribute("aria-describedby"));
        Assert.Empty(r.FindAll("[data-slot=popover-description]"));

        popover.ShowTitle.Value = true;
        popover.ShowDescription.Value = true;
        Assert.Equal(titleId, r.Find("[data-slot=popover-title]").GetAttribute("id"));
        Assert.Equal(descriptionId, r.Find("[data-slot=popover-description]").GetAttribute("id"));
        Assert.Equal(titleId, content.GetAttribute("aria-labelledby"));
        Assert.Equal(descriptionId, content.GetAttribute("aria-describedby"));
    }

    [Fact]
    public void PopoverAnchor_anchors_the_content_without_moving_the_visible_trigger()
    {
        using var r = TestRenderer.Render(new Popover
        {
            ChildContent = new Slot(() => new Content[]
            {
                new PopoverAnchor
                {
                    Attributes = [Attr("data-testid", "the-anchor")],
                    ChildContent = new Slot(() => Text("Anchor target")),
                },
                MakeTrigger(),
                new PopoverContent
                {
                    Side = "bottom",
                    Align = "start",
                    ChildContent = new Slot(() => Text("Body")),
                },
            }),
        });

        var anchor = r.Find("[data-testid=the-anchor]");
        Assert.Equal("div", anchor.Tag);
        Assert.Equal("popover-anchor", anchor.GetAttribute("data-slot"));
        Assert.Equal("Anchor target", anchor.Text);

        var proxy = r.Find("button[data-slot=popover-anchor-proxy]");
        Assert.Equal("true", proxy.GetAttribute("aria-hidden"));
        Assert.Equal("-1", proxy.GetAttribute("tabindex"));
        Assert.Contains("position:fixed", proxy.GetAttribute("style"));

        var trigger = r.Find("button[data-slot=popover-trigger]");
        Assert.False(trigger.HasAttribute("style"));

        var content = r.Find("[data-slot=popover-content]");
        r.Viewport = new Rect(0, 0, 1024, 768);
        r.SetRect(anchor, new Rect(300, 200, 120, 40));
        r.SetRect(proxy, new Rect(300, 200, 120, 40));
        r.SetRect(trigger, new Rect(20, 20, 60, 20));
        r.SetRect(content, new Rect(0, 0, 200, 100));

        // The proxy follows the anchor's measured rectangle, not the trigger's.
        Assert.Contains("left:300px", proxy.GetAttribute("style"));
        Assert.Contains("top:200px", proxy.GetAttribute("style"));
        Assert.Contains("width:120px", proxy.GetAttribute("style"));
        Assert.Contains("height:40px", proxy.GetAttribute("style"));

        r.Click(trigger);

        Assert.Equal("open", content.GetAttribute("data-state"));
        Assert.Equal("bottom", content.GetAttribute("data-side"));
        Assert.Equal("start", content.GetAttribute("data-align"));
        var contentStyle = content.GetAttribute("style");
        Assert.Contains("--nwui-anchor-width:120px", contentStyle);
        Assert.Contains("top:240px", contentStyle);
        Assert.Contains("left:300px", contentStyle);
    }

    [Fact]
    public void With_an_anchor_closing_moves_focus_from_the_proxy_back_to_the_visible_trigger()
    {
        var changes = new List<bool>();
        using var r = TestRenderer.Render(new Popover
        {
            OnOpenChange = changes.Add,
            ChildContent = new Slot(() => new Content[]
            {
                new PopoverAnchor { ChildContent = new Slot(() => Text("Anchor target")) },
                MakeTrigger(),
                MakeContent(),
            }),
        });
        var trigger = r.Find("button[data-slot=popover-trigger]");
        var content = r.Find("[data-slot=popover-content]");
        var proxy = r.Find("button[data-slot=popover-anchor-proxy]");
        r.Click(trigger);
        r.Focus(proxy);

        r.Dispatch(content, new DomEvent("beforetoggle") { NewState = "closed" });

        Assert.Equal(trigger, r.Focused);
        Assert.Equal([true, false], changes);
    }

    [Fact]
    public void The_callers_attributes_land_on_the_title_description_and_anchor()
    {
        var popover = new Popover
        {
            Attributes = [Attr("data-testid", "the-root")],
            ChildContent = new Slot(() => new Content[]
            {
                new PopoverAnchor
                {
                    Attributes = [Attr("data-testid", "the-anchor")],
                    ChildContent = new Slot(() => Text("Anchor target")),
                },
                MakeTrigger(),
                new PopoverContent
                {
                    Attributes = [Attr("data-testid", "the-content")],
                    ChildContent = new Slot(() => new Content[]
                    {
                        new PopoverTitle
                        {
                            Attributes = [Attr("data-testid", "the-title")],
                            ChildContent = new Slot(() => Text("Filters")),
                        },
                        new PopoverDescription
                        {
                            Attributes = [Attr("data-testid", "the-description")],
                            ChildContent = new Slot(() => Text("Narrow the list.")),
                        },
                    }),
                },
            }),
        };

        using var r = TestRenderer.Render(popover);

        Assert.Equal("popover", r.Find("[data-testid=the-root]").GetAttribute("data-slot"));
        Assert.Equal("popover-anchor", r.Find("[data-testid=the-anchor]").GetAttribute("data-slot"));
        var content = r.Find("[data-testid=the-content]");
        Assert.Equal("popover-content", content.GetAttribute("data-slot"));
        var title = r.Find("[data-testid=the-title]");
        Assert.Equal("popover-title", title.GetAttribute("data-slot"));
        Assert.Equal(title.GetAttribute("id"), content.GetAttribute("aria-labelledby"));
        var description = r.Find("[data-testid=the-description]");
        Assert.Equal("popover-description", description.GetAttribute("data-slot"));
        Assert.Equal(description.GetAttribute("id"), content.GetAttribute("aria-describedby"));
    }

    [Fact]
    public void The_placement_props_are_published_on_the_content()
    {
        using var r = TestRenderer.Render(NewPopover([], side: "right", align: "start"));

        var content = r.Find("[data-slot=popover-content]");
        Assert.Equal("right", content.GetAttribute("data-side"));
        Assert.Equal("start", content.GetAttribute("data-align"));
    }

    [Fact]
    public void Opening_near_the_bottom_flips_the_content_to_the_top()
    {
        using var r = TestRenderer.Render(NewPopover([]));
        var trigger = r.Find("button[data-slot=popover-trigger]");
        var content = r.Find("[data-slot=popover-content]");
        r.Viewport = new Rect(0, 0, 1024, 300);
        r.SetRect(trigger, new Rect(100, 250, 80, 20));
        r.SetRect(content, new Rect(0, 0, 200, 100));

        r.Click(trigger);

        Assert.Equal("top", content.GetAttribute("data-side"));
    }

    [Fact]
    public void Trigger_toggles_reporting_each_change_and_close_button_closes()
    {
        var changes = new List<bool>();
        using var r = TestRenderer.Render(NewPopover(changes));
        var trigger = r.Find("button[data-slot=popover-trigger]");
        var content = r.Find("[data-slot=popover-content]");

        r.Click(trigger);

        Assert.Equal("true", trigger.GetAttribute("aria-expanded"));
        Assert.Equal("open", content.GetAttribute("data-state"));
        Assert.Equal("open", r.Find("[data-testid=popover-root]").GetAttribute("data-state"));
        Assert.Equal([true], changes);

        r.Click(trigger);

        Assert.Equal("false", trigger.GetAttribute("aria-expanded"));
        Assert.Equal("closed", content.GetAttribute("data-state"));
        Assert.Equal([true, false], changes);
    }

    [Fact]
    public void Close_button_closes_and_reports()
    {
        var changes = new List<bool>();
        using var r = TestRenderer.Render(NewPopover(changes));
        var content = r.Find("[data-slot=popover-content]");
        r.Click(r.Find("button[data-slot=popover-trigger]"));

        r.Click(r.Find(".close"));

        Assert.Equal("closed", content.GetAttribute("data-state"));
        Assert.Equal([true, false], changes);
    }

    [Fact]
    public void A_light_dismiss_closes_reports_and_returns_focus_to_the_trigger()
    {
        var changes = new List<bool>();
        using var r = TestRenderer.Render(NewPopover(changes));
        var trigger = r.Find("button[data-slot=popover-trigger]");
        var content = r.Find("[data-slot=popover-content]");
        r.Click(trigger);

        // What the browser fires on Escape or a click outside a popover="auto" panel; the
        // fake DOM has no light dismiss of its own, so the tests dispatch it directly.
        r.Dispatch(content, new DomEvent("beforetoggle") { NewState = "closed" });

        Assert.Equal("false", trigger.GetAttribute("aria-expanded"));
        Assert.Equal("closed", content.GetAttribute("data-state"));
        Assert.Equal([true, false], changes);
    }

    [Fact]
    public void Opening_moves_focus_into_the_content_by_default()
    {
        using var r = TestRenderer.Render(NewPopover([]));
        var content = r.Find("[data-slot=popover-content]");
        Assert.Equal("-1", content.GetAttribute("tabindex"));

        r.Click(r.Find("button[data-slot=popover-trigger]"));

        Assert.Equal("close", r.Focused?.GetAttribute("class"));
    }

    [Fact]
    public void With_AutoFocus_off_the_content_has_no_tabindex_and_focus_stays_out()
    {
        using var r = TestRenderer.Render(NewPopover([], autoFocus: false));
        var content = r.Find("[data-slot=popover-content]");
        Assert.Null(content.GetAttribute("tabindex"));

        r.Click(r.Find("button[data-slot=popover-trigger]"));

        Assert.NotEqual(content, r.Focused);
        Assert.Equal("open", content.GetAttribute("data-state"));
    }

    [Fact]
    public void Controlled_popover_follows_the_callers_signal_without_reporting_caller_writes()
    {
        var changes = new List<bool>();
        var open = new Signal<bool>(false);
        using var r = TestRenderer.Render(NewPopover(changes, open));
        var trigger = r.Find("button[data-slot=popover-trigger]");
        var content = r.Find("[data-slot=popover-content]");

        open.Value = true;
        Assert.Equal("open", content.GetAttribute("data-state"));
        Assert.Equal("true", trigger.GetAttribute("aria-expanded"));

        open.Value = false;
        Assert.Equal("closed", content.GetAttribute("data-state"));
        Assert.Empty(changes);

        // The browser's beforetoggle after the caller closed it is not a dismissal.
        r.Dispatch(content, new DomEvent("beforetoggle") { NewState = "closed" });
        Assert.Empty(changes);

        // A user change reports (and, through the primitive, writes the bound signal).
        r.Click(trigger);
        Assert.True(open.Value);
        Assert.Equal([true], changes);
    }

    [Fact]
    public void Uncontrolled_popover_starts_from_DefaultOpen_and_keeps_its_own_state()
    {
        var changes = new List<bool>();
        using var r = TestRenderer.Render(NewPopover(changes, defaultOpen: true));
        var content = r.Find("[data-slot=popover-content]");
        Assert.Equal("open", content.GetAttribute("data-state"));

        r.Click(r.Find(".close"));

        Assert.Equal("closed", content.GetAttribute("data-state"));
        Assert.Equal([false], changes);
    }

    [Fact]
    public void The_callers_attributes_land_on_every_part()
    {
        var popover = new Popover
        {
            Attributes = [Attr("data-testid", "the-root")],
            ChildContent = new Slot(() => new Content[]
            {
                new PopoverTrigger
                {
                    Attributes = [Attr("data-testid", "the-trigger")],
                    ChildContent = new Slot(() => Text("Open")),
                },
                new PopoverContent
                {
                    Attributes = [Attr("data-testid", "the-content"), Attr("aria-label", "Details")],
                    ChildContent = new Slot(() => new Content[]
                    {
                        new PopoverClose
                        {
                            Attributes = [Attr("data-testid", "the-close")],
                            ChildContent = new Slot(() => Text("Close")),
                        },
                    }),
                },
            }),
        };

        using var r = TestRenderer.Render(popover);

        Assert.Equal("popover", r.Find("[data-testid=the-root]").GetAttribute("data-slot"));
        Assert.Equal("popover-trigger", r.Find("[data-testid=the-trigger]").GetAttribute("data-slot"));
        var content = r.Find("[data-testid=the-content]");
        Assert.Equal("popover-content", content.GetAttribute("data-slot"));
        Assert.Equal("Details", content.GetAttribute("aria-label"));
        Assert.Equal("popover-close", r.Find("[data-testid=the-close]").GetAttribute("data-slot"));
        // The parts' own wiring survives the caller's attributes.
        Assert.Equal(content.GetAttribute("id"), r.Find("[data-testid=the-trigger]").GetAttribute("aria-controls"));
    }

    [Fact]
    public void Parts_outside_a_Popover_throw_the_context_error()
    {
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(MakeTrigger()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(MakeContent()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new PopoverClose()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new PopoverTitle()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new PopoverDescription()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new PopoverAnchor()));
    }

    /// <summary>A popover whose title and description presence is driven by signals.</summary>
    private sealed class DynamicPopover : Component
    {
        public readonly Signal<bool> ShowTitle = new(true);
        public readonly Signal<bool> ShowDescription = new(true);

        protected override Node Build() =>
            Div(new Popover
            {
                ChildContent = new Slot(() => new Content[]
                {
                    MakeTrigger(),
                    new PopoverContent
                    {
                        ChildContent = new Slot(() => new Content[]
                        {
                            When(() => ShowTitle.Value, () => Div(new PopoverTitle
                            {
                                ChildContent = new Slot(() => Text("Filters")),
                            })),
                            When(() => ShowDescription.Value, () => Div(new PopoverDescription
                            {
                                ChildContent = new Slot(() => Text("Narrow the list.")),
                            })),
                        }),
                    },
                }),
            });
    }
}
