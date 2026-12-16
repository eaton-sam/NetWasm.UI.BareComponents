using System.Collections.Generic;
using NetWasm.UI;
using NetWasm.UI.Dom;
using NetWasm.UI.Reactive;
using NetWasm.UI.Testing;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents.Tests;

/// <summary>
/// Covers point anchoring in <see cref="ContextMenuTests"/>'s companion: the menu opens at the
/// pointer of a right click (<c>contextmenu</c> <c>clientX</c>/<c>clientY</c>) and of a touch
/// long press, and at the trigger's top-left corner for a keyboard opening (Shift+F10 or the
/// ContextMenu key), with the primitive's collision avoidance flipping the panel at the
/// viewport edge. A plain click and ArrowDown/ArrowUp do not open the menu or set an anchor.
/// The mechanism is the invisible zero-size anchor trigger
/// (<c>data-slot="context-menu-anchor"</c>) the primitive places from, so the tests assert its
/// functional style and the content's <c>data-anchor-x</c>/<c>data-anchor-y</c> rather than
/// pixels. Also: a controlled opening sets no anchor until a gesture does, a second right-click
/// while open moves the anchor without re-reporting, focus restored to the anchor lands on the
/// visible trigger instead, and the caller's attributes still land.
/// </summary>
public class ContextMenuAnchorTests
{
    private sealed class Options
    {
        public Signal<bool>? Open { get; set; }
        public List<bool> OpenChanges { get; } = new();
    }

    private static ContextMenu NewMenu(Options o, Content[]? contentAttributes = null) => new()
    {
        Open = o.Open,
        OnOpenChange = o.OpenChanges.Add,
        Attributes = [Attr("data-testid", "menu-root")],
        ChildContent = new Slot(() => new Content[]
        {
            new ContextMenuTrigger
            {
                Attributes = [Class("area")],
                ChildContent = new Slot(() => Text("Target")),
            },
            new ContextMenuContent
            {
                Attributes = contentAttributes ?? [Class("content")],
                ChildContent = new Slot(() => new Content[]
                {
                    new ContextMenuItem
                    {
                        TextValue = "New",
                        Attributes = [Class("new")],
                        ChildContent = new Slot(() => Text("New")),
                    },
                }),
            },
        }),
    };

    private static void RightClickAt(TestRenderer r, TestElement el, int x, int y) =>
        r.Dispatch(el, new DomEvent("contextmenu", clientX: x, clientY: y));

    private static TestElement Anchor(TestRenderer r) => r.Find("[data-slot=context-menu-anchor]");

    [Fact]
    public void A_right_click_anchors_the_menu_at_the_pointer()
    {
        var o = new Options();
        using var r = TestRenderer.Render(NewMenu(o, [Class("content"), Attr("data-testid", "the-content")]));
        r.Viewport = new Rect(0, 0, 1024, 768);
        var trigger = r.Find(".area");
        var content = r.Find("[data-testid=the-content]");

        // Before any gesture the anchor sits at the top-left and publishes nothing.
        Assert.Contains("left:0px", Anchor(r).GetAttribute("style"));
        Assert.Null(content.GetAttribute("data-anchor-x"));
        Assert.Null(content.GetAttribute("data-anchor-y"));

        RightClickAt(r, trigger, 120, 80);

        Assert.Equal("open", content.GetAttribute("data-state"));
        Assert.Equal([true], o.OpenChanges);
        Assert.Equal("120", content.GetAttribute("data-anchor-x"));
        Assert.Equal("80", content.GetAttribute("data-anchor-y"));

        // The invisible anchor the primitive places from sits at the pointer, functionally.
        var style = Anchor(r).GetAttribute("style");
        Assert.Contains("position:fixed", style);
        Assert.Contains("left:120px", style);
        Assert.Contains("top:80px", style);
        Assert.Contains("width:0;height:0", style);

        // The placements defaults are Kobalte's (right-start), and the caller's attributes land.
        Assert.Equal("right", content.GetAttribute("data-side"));
        Assert.Equal("start", content.GetAttribute("data-align"));
        Assert.Equal("content", content.GetAttribute("class"));
        Assert.Equal("context-menu-content", content.GetAttribute("data-slot"));
    }

    [Fact]
    public void A_keyboard_opening_anchors_at_the_triggers_top_left()
    {
        var o = new Options();
        using var r = TestRenderer.Render(NewMenu(o));
        r.Viewport = new Rect(0, 0, 1024, 768);
        var trigger = r.Find(".area");
        var content = r.Find(".content");
        r.SetRect(trigger, new Rect(100, 250, 80, 20));

        TestKit.Press(r, trigger, "F10", EventModifiers.Shift);

        Assert.Equal("open", content.GetAttribute("data-state"));
        Assert.Equal([true], o.OpenChanges);
        Assert.Equal("100", content.GetAttribute("data-anchor-x"));
        Assert.Equal("250", content.GetAttribute("data-anchor-y"));
        Assert.Contains("left:100px", Anchor(r).GetAttribute("style"));
        Assert.Contains("top:250px", Anchor(r).GetAttribute("style"));
    }

    [Fact]
    public void The_ContextMenu_key_anchors_at_the_triggers_top_left_too()
    {
        var o = new Options();
        using var r = TestRenderer.Render(NewMenu(o));
        var trigger = r.Find(".area");
        var content = r.Find(".content");
        r.SetRect(trigger, new Rect(40, 60, 80, 20));

        TestKit.Press(r, trigger, "ContextMenu");

        Assert.Equal("open", content.GetAttribute("data-state"));
        Assert.Equal("40", content.GetAttribute("data-anchor-x"));
        Assert.Equal("60", content.GetAttribute("data-anchor-y"));
    }

    [Fact]
    public void A_touch_long_press_anchors_at_the_press_point()
    {
        var o = new Options();
        using var r = TestRenderer.Render(NewMenu(o));
        var trigger = r.Find(".area");
        var content = r.Find(".content");

        r.Dispatch(trigger, new DomEvent("pointerdown", clientX: 33, clientY: 44) { PointerType = "touch" });
        r.AdvanceTime(ContextMenuState.LongPressMs);

        Assert.Equal("open", content.GetAttribute("data-state"));
        Assert.Equal([true], o.OpenChanges);
        Assert.Equal("33", content.GetAttribute("data-anchor-x"));
        Assert.Equal("44", content.GetAttribute("data-anchor-y"));
        Assert.Contains("left:33px", Anchor(r).GetAttribute("style"));
        Assert.Contains("top:44px", Anchor(r).GetAttribute("style"));
    }

    [Fact]
    public void A_plain_click_and_ArrowDown_do_not_open_or_anchor_the_menu()
    {
        var o = new Options();
        using (var r = TestRenderer.Render(NewMenu(o)))
        {
            var trigger = r.Find(".area");
            r.SetRect(trigger, new Rect(10, 20, 80, 20));

            r.Click(trigger);

            Assert.Equal("closed", r.Find(".content").GetAttribute("data-state"));
            Assert.Null(r.Find(".content").GetAttribute("data-anchor-x"));
            Assert.Null(r.Find(".content").GetAttribute("data-anchor-y"));
            Assert.Empty(o.OpenChanges);
        }

        var o2 = new Options();
        using var r2 = TestRenderer.Render(NewMenu(o2));
        var trigger2 = r2.Find(".area");
        r2.SetRect(trigger2, new Rect(15, 25, 80, 20));

        TestKit.ArrowDown(r2, trigger2);
        TestKit.ArrowUp(r2, trigger2);

        Assert.Equal("closed", r2.Find(".content").GetAttribute("data-state"));
        Assert.Null(r2.Find(".content").GetAttribute("data-anchor-x"));
        Assert.Empty(o2.OpenChanges);
    }

    [Fact]
    public void The_primitive_flips_the_panel_when_the_pointer_is_near_the_right_edge()
    {
        var o = new Options();
        using var r = TestRenderer.Render(NewMenu(o));
        r.Viewport = new Rect(0, 0, 1024, 768);
        var trigger = r.Find(".area");
        var content = r.Find(".content");
        // The fake DOM has no layout: the anchor's rect (what the primitive places from) is the
        // pointer point, and the panel's is its natural size.
        r.SetRect(Anchor(r), new Rect(950, 100, 0, 0));
        r.SetRect(content, new Rect(0, 0, 200, 100));

        RightClickAt(r, trigger, 950, 100);

        Assert.Equal("open", content.GetAttribute("data-state"));
        Assert.Equal("950", content.GetAttribute("data-anchor-x"));
        Assert.Equal("left", content.GetAttribute("data-side"));
    }

    [Fact]
    public void A_controlled_opening_sets_no_anchor_until_a_gesture_does()
    {
        var open = new Signal<bool>(false);
        var o = new Options { Open = open };
        using var r = TestRenderer.Render(NewMenu(o));
        var trigger = r.Find(".area");
        var content = r.Find(".content");

        open.Value = true;

        Assert.Equal("open", content.GetAttribute("data-state"));
        Assert.Empty(o.OpenChanges);
        Assert.Null(content.GetAttribute("data-anchor-x"));
        Assert.Contains("left:0px", Anchor(r).GetAttribute("style"));

        open.Value = false;
        Assert.Equal("closed", content.GetAttribute("data-state"));
        Assert.Empty(o.OpenChanges);

        RightClickAt(r, trigger, 120, 80);

        Assert.True(open.Value);
        Assert.Equal([true], o.OpenChanges);
        Assert.Equal("120", content.GetAttribute("data-anchor-x"));
        Assert.Equal("80", content.GetAttribute("data-anchor-y"));
    }

    [Fact]
    public void A_second_right_click_while_open_moves_the_anchor_without_re_reporting()
    {
        var o = new Options();
        using var r = TestRenderer.Render(NewMenu(o));
        var trigger = r.Find(".area");
        var content = r.Find(".content");

        RightClickAt(r, trigger, 120, 80);
        RightClickAt(r, trigger, 200, 90);

        Assert.Equal("open", content.GetAttribute("data-state"));
        Assert.Equal([true], o.OpenChanges);
        Assert.Equal("200", content.GetAttribute("data-anchor-x"));
        Assert.Equal("90", content.GetAttribute("data-anchor-y"));
        Assert.Contains("left:200px", Anchor(r).GetAttribute("style"));
    }

    [Fact]
    public void Focus_restored_on_close_lands_on_the_visible_trigger_not_the_anchor()
    {
        var o = new Options();
        using var r = TestRenderer.Render(NewMenu(o));
        var trigger = r.Find(".area");
        var content = r.Find(".content");
        RightClickAt(r, trigger, 120, 80);
        r.Focus(r.Find(".new"));

        r.KeyDown(r.Find(".new"), "Escape");
        Assert.Equal("closed", content.GetAttribute("data-state"));

        // What the browser fires after hidePopover().
        r.Dispatch(content, new DomEvent("beforetoggle") { NewState = "closed" });

        TestKit.AssertFocused(r, trigger);
        Assert.NotEqual(Anchor(r), r.Focused);
    }

    [Fact]
    public void The_anchor_is_hidden_from_tab_order_and_assistive_technology()
    {
        var o = new Options();
        using var r = TestRenderer.Render(NewMenu(o));
        var anchor = Anchor(r);
        var trigger = r.Find("[data-slot=context-menu-trigger]");

        Assert.Equal("true", anchor.GetAttribute("aria-hidden"));
        Assert.Equal("-1", anchor.GetAttribute("tabindex"));
        Assert.Null(anchor.GetAttribute("class"));

        // The visible trigger keeps the primitive trigger's wiring.
        Assert.Equal("menu", trigger.GetAttribute("aria-haspopup"));
        Assert.Equal("false", trigger.GetAttribute("aria-expanded"));
        Assert.Equal(r.Find(".content").GetAttribute("id"), trigger.GetAttribute("aria-controls"));
    }
}
