using System.Collections.Generic;
using NetWasm.UI;
using NetWasm.UI.Dom;
using NetWasm.UI.Reactive;
using NetWasm.UI.Testing;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents.Tests;

/// <summary>
/// Covers <see cref="ContextMenu"/> and its parts, which wrap the <c>NwUi.Primitives.Menu</c>
/// primitive with a trigger that opens on right click (<c>contextmenu</c>), on the ContextMenu
/// key and Shift+F10, and on a touch/pen long press: rendering and slots, each opening gesture
/// (including the long-press cancel paths and the swallowed click that follows an opening),
/// Escape/light-dismiss closing with focus restore, item selection, a disabled trigger,
/// controlled/uncontrolled state (the callback fires only for user changes), caller attributes
/// on the parts, and parts outside the root throwing.
/// </summary>
public class ContextMenuTests
{
    private sealed class Options
    {
        public Signal<bool>? Open { get; set; }
        public List<bool> OpenChanges { get; } = new();
        public List<string> Selected { get; } = new();
    }

    private static ContextMenuTrigger MakeTrigger(bool disabled = false) => new()
    {
        Disabled = disabled,
        Attributes = [Class("area")],
        ChildContent = new Slot(() => Text("Target")),
    };

    private static ContextMenu NewMenu(
        Options o,
        bool defaultOpen = false,
        bool triggerDisabled = false,
        Content[]? rootAttributes = null,
        Content[]? triggerAttributes = null,
        Content[]? contentAttributes = null) => new()
    {
        Open = o.Open,
        DefaultOpen = defaultOpen,
        OnOpenChange = o.OpenChanges.Add,
        Attributes = rootAttributes ?? [Attr("data-testid", "menu-root")],
        ChildContent = new Slot(() => new Content[]
        {
            triggerAttributes is null ? (Component)MakeTrigger(triggerDisabled) : WithAttributes(MakeTrigger(triggerDisabled), triggerAttributes),
            new ContextMenuContent
            {
                Attributes = contentAttributes ?? [Class("content")],
                ChildContent = new Slot(() => new Content[]
                {
                    new ContextMenuItem
                    {
                        TextValue = "New",
                        OnSelect = _ => o.Selected.Add("new"),
                        Attributes = [Class("new")],
                        ChildContent = new Slot(() => Text("New")),
                    },
                    new ContextMenuItem
                    {
                        TextValue = "Save",
                        OnSelect = _ => o.Selected.Add("save"),
                        Attributes = [Class("save")],
                        ChildContent = new Slot(() => new Content[]
                        {
                            Text("Save"),
                            new ContextMenuShortcut
                            {
                                Attributes = [Class("shortcut")],
                                ChildContent = new Slot(() => Text("Ctrl+S")),
                            },
                        }),
                    },
                    new ContextMenuSeparator { Attributes = [Class("sep")] },
                    new ContextMenuCheckboxItem
                    {
                        TextValue = "Wrap",
                        Attributes = [Class("wrap")],
                        ChildContent = new Slot(() => new Content[]
                        {
                            new ContextMenuItemIndicator { Attributes = [Class("check")], ChildContent = new Slot(() => Text("✓")) },
                            Text("Wrap lines"),
                        }),
                    },
                }),
            },
        }),
    };

    private static T WithAttributes<T>(T part, Content[] attributes) where T : Component
    {
        part.Attributes = attributes;
        return part;
    }

    private static void RightClick(TestRenderer r, TestElement el) =>
        r.Dispatch(el, new DomEvent("contextmenu"));

    private static string? FocusedClass(TestRenderer r) => r.Focused?.GetAttribute("class");

    [Fact]
    public void Renders_the_trigger_area_content_and_items_with_slots()
    {
        var o = new Options();
        using var r = TestRenderer.Render(NewMenu(o));
        var trigger = r.Find("[data-slot=context-menu-trigger]");
        var content = r.Find("[data-slot=context-menu-content]");
        var root = r.Find("[data-testid=menu-root]");

        Assert.Equal("context-menu", root.GetAttribute("data-slot"));
        Assert.Equal("closed", root.GetAttribute("data-state"));
        Assert.Equal("Target", trigger.Text);
        Assert.Equal("menu", trigger.GetAttribute("aria-haspopup"));
        Assert.Equal("false", trigger.GetAttribute("aria-expanded"));
        Assert.Equal(content.GetAttribute("id"), trigger.GetAttribute("aria-controls"));

        Assert.Equal("menu", content.GetAttribute("role"));
        Assert.Equal(trigger.GetAttribute("id"), content.GetAttribute("aria-labelledby"));
        Assert.Equal("closed", content.GetAttribute("data-state"));
        Assert.Equal("right", content.GetAttribute("data-side"));

        Assert.Equal("menuitem", r.Find(".new").GetAttribute("role"));
        Assert.Equal("menuitemcheckbox", r.Find(".wrap").GetAttribute("role"));
        Assert.Equal("separator", r.Find(".sep").GetAttribute("role"));
        Assert.Equal("context-menu-shortcut", r.Find(".shortcut").GetAttribute("data-slot"));
        Assert.Equal("true", r.Find(".shortcut").GetAttribute("aria-hidden"));
    }

    [Fact]
    public void Right_click_opens_the_menu_and_reports_once()
    {
        var o = new Options();
        using var r = TestRenderer.Render(NewMenu(o));
        var trigger = r.Find(".area");
        var content = r.Find(".content");

        RightClick(r, trigger);

        Assert.Equal("open", content.GetAttribute("data-state"));
        Assert.Equal("true", trigger.GetAttribute("aria-expanded"));
        Assert.Equal([true], o.OpenChanges);

        // A second right click while open leaves it open, with no further report.
        RightClick(r, trigger);

        Assert.Equal("open", content.GetAttribute("data-state"));
        Assert.Equal([true], o.OpenChanges);
    }

    [Fact]
    public void A_plain_left_click_and_dropdown_keys_do_not_open_the_menu()
    {
        var o = new Options();
        using var r = TestRenderer.Render(NewMenu(o));
        var trigger = r.Find(".area");
        var content = r.Find(".content");

        // The click is swallowed before the primitive trigger's click toggle sees it.
        r.Click(trigger);
        Assert.Equal("closed", content.GetAttribute("data-state"));
        Assert.Equal("false", trigger.GetAttribute("aria-expanded"));
        Assert.Empty(o.OpenChanges);

        // Enter/Space synthesize a click; ArrowDown/ArrowUp are the primitive trigger's
        // dropdown opening keys. None of them open a context menu.
        r.Click(trigger);
        TestKit.Press(r, trigger, "Enter");
        TestKit.Press(r, trigger, " ");
        TestKit.ArrowDown(r, trigger);
        TestKit.ArrowUp(r, trigger);
        Assert.Equal("closed", content.GetAttribute("data-state"));
        Assert.Null(content.GetAttribute("data-anchor-x"));
        Assert.Empty(o.OpenChanges);
    }

    [Fact]
    public void The_click_following_a_right_click_does_not_toggle_the_menu_shut()
    {
        var o = new Options();
        using var r = TestRenderer.Render(NewMenu(o));
        var trigger = r.Find(".area");

        r.Dispatch(trigger, new DomEvent("pointerdown", button: 2) { PointerType = "mouse" });
        RightClick(r, trigger);
        // The click some browsers fire for the right button after pointerup.
        r.Click(trigger);

        Assert.Equal("open", r.Find(".content").GetAttribute("data-state"));
        Assert.Equal([true], o.OpenChanges);
    }

    [Fact]
    public void Shift_F10_and_the_ContextMenu_key_open_the_menu()
    {
        var o = new Options();
        {
            using var r = TestRenderer.Render(NewMenu(o));
            var trigger = r.Find(".area");

            // F10 without Shift does nothing.
            TestKit.Press(r, trigger, "F10");
            Assert.Equal("closed", r.Find(".content").GetAttribute("data-state"));
            Assert.Empty(o.OpenChanges);

            TestKit.Press(r, trigger, "F10", EventModifiers.Shift);
            Assert.Equal("open", r.Find(".content").GetAttribute("data-state"));
            Assert.Equal([true], o.OpenChanges);
        }

        var o2 = new Options();
        using var r2 = TestRenderer.Render(NewMenu(o2));
        TestKit.Press(r2, r2.Find(".area"), "ContextMenu");
        Assert.Equal("open", r2.Find(".content").GetAttribute("data-state"));
        Assert.Equal([true], o2.OpenChanges);
    }

    [Fact]
    public void A_touch_long_press_opens_after_the_delay()
    {
        var o = new Options();
        using var r = TestRenderer.Render(NewMenu(o));
        var trigger = r.Find(".area");

        TestKit.PointerDown(r, trigger, "touch");

        r.AdvanceTime(ContextMenuState.LongPressMs - 1);
        Assert.Equal("closed", r.Find(".content").GetAttribute("data-state"));
        Assert.Empty(o.OpenChanges);

        r.AdvanceTime(1);
        Assert.Equal("open", r.Find(".content").GetAttribute("data-state"));
        Assert.Equal([true], o.OpenChanges);
    }

    [Fact]
    public void A_pen_long_press_opens_too_but_a_mouse_press_does_not_start_the_timer()
    {
        var o = new Options();
        {
            using var r = TestRenderer.Render(NewMenu(o));
            var trigger = r.Find(".area");

            TestKit.PointerDown(r, trigger, "pen");
            r.AdvanceTime(ContextMenuState.LongPressMs);
            Assert.Equal("open", r.Find(".content").GetAttribute("data-state"));
        }

        var o2 = new Options();
        using var r2 = TestRenderer.Render(NewMenu(o2));
        TestKit.PointerDown(r2, r2.Find(".area"), "mouse");
        r2.AdvanceTime(ContextMenuState.LongPressMs + 100);
        Assert.Equal("closed", r2.Find(".content").GetAttribute("data-state"));
        Assert.Empty(o2.OpenChanges);
    }

    [Fact]
    public void Releasing_or_leaving_before_the_delay_cancels_the_long_press()
    {
        var o = new Options();
        using var r = TestRenderer.Render(NewMenu(o));
        var trigger = r.Find(".area");

        TestKit.PointerDown(r, trigger, "touch");
        r.Dispatch(trigger, new DomEvent("pointerup") { PointerType = "touch" });
        r.AdvanceTime(ContextMenuState.LongPressMs + 100);
        Assert.Equal("closed", r.Find(".content").GetAttribute("data-state"));
        Assert.Empty(o.OpenChanges);

        TestKit.PointerDown(r, trigger, "touch");
        TestKit.PointerLeave(r, trigger, "touch");
        r.AdvanceTime(ContextMenuState.LongPressMs + 100);
        Assert.Equal("closed", r.Find(".content").GetAttribute("data-state"));
        Assert.Empty(o.OpenChanges);
    }

    [Fact]
    public void The_click_following_a_long_press_does_not_toggle_the_menu_shut()
    {
        var o = new Options();
        using var r = TestRenderer.Render(NewMenu(o));
        var trigger = r.Find(".area");

        TestKit.PointerDown(r, trigger, "touch");
        r.AdvanceTime(ContextMenuState.LongPressMs);
        Assert.Equal("open", r.Find(".content").GetAttribute("data-state"));

        r.Dispatch(trigger, new DomEvent("pointerup") { PointerType = "touch" });
        r.Click(trigger);

        Assert.Equal("open", r.Find(".content").GetAttribute("data-state"));
        Assert.Equal([true], o.OpenChanges);
    }

    [Fact]
    public void Escape_closes_and_returns_focus_to_the_trigger()
    {
        var o = new Options();
        using var r = TestRenderer.Render(NewMenu(o));
        var content = r.Find(".content");
        RightClick(r, r.Find(".area"));
        r.Focus(r.Find(".new"));

        r.KeyDown(r.Find(".new"), "Escape");

        Assert.Equal("closed", content.GetAttribute("data-state"));
        Assert.Equal([true, false], o.OpenChanges);

        // What the browser fires after hidePopover().
        r.Dispatch(content, new DomEvent("beforetoggle") { NewState = "closed" });
        Assert.Equal("area", FocusedClass(r));
    }

    [Fact]
    public void A_light_dismiss_outside_click_closes_and_reports()
    {
        var o = new Options();
        using var r = TestRenderer.Render(NewMenu(o));
        var content = r.Find(".content");
        RightClick(r, r.Find(".area"));

        // The fake DOM has no light dismiss of its own: the browser's close on an outside
        // click arrives as beforetoggle on the content.
        r.Dispatch(content, new DomEvent("beforetoggle") { NewState = "closed" });

        Assert.Equal("closed", content.GetAttribute("data-state"));
        Assert.Equal([true, false], o.OpenChanges);
    }

    [Fact]
    public void Selecting_an_item_works_as_in_a_dropdown_menu()
    {
        var o = new Options();
        using var r = TestRenderer.Render(NewMenu(o));
        RightClick(r, r.Find(".area"));

        r.Click(r.Find(".save"));

        Assert.Equal(["save"], o.Selected);
        Assert.Equal("closed", r.Find(".content").GetAttribute("data-state"));
        Assert.Equal([true, false], o.OpenChanges);
    }

    [Fact]
    public void A_disabled_trigger_does_not_open_by_any_gesture()
    {
        var o = new Options();
        using var r = TestRenderer.Render(NewMenu(o, triggerDisabled: true));
        var trigger = r.Find(".area");

        Assert.Equal("", trigger.GetAttribute("data-disabled"));
        Assert.Equal("", trigger.GetAttribute("disabled"));

        RightClick(r, trigger);
        TestKit.Press(r, trigger, "F10", EventModifiers.Shift);
        TestKit.PointerDown(r, trigger, "touch");
        r.AdvanceTime(ContextMenuState.LongPressMs + 100);

        Assert.Equal("closed", r.Find(".content").GetAttribute("data-state"));
        Assert.Empty(o.OpenChanges);
    }

    [Fact]
    public void A_controlled_menu_follows_the_callers_signal_without_reporting_caller_writes()
    {
        var open = new Signal<bool>(false);
        var o = new Options { Open = open };
        using var r = TestRenderer.Render(NewMenu(o));
        var content = r.Find(".content");

        open.Value = true;
        Assert.Equal("open", content.GetAttribute("data-state"));
        Assert.Empty(o.OpenChanges);

        open.Value = false;
        Assert.Equal("closed", content.GetAttribute("data-state"));
        Assert.Empty(o.OpenChanges);

        // A user opening reports (and writes the bound signal through the shared state).
        RightClick(r, r.Find(".area"));
        Assert.True(open.Value);
        Assert.Equal([true], o.OpenChanges);

        // A user close through Escape reports too.
        r.KeyDown(content, "Escape");
        Assert.False(open.Value);
        Assert.Equal([true, false], o.OpenChanges);
    }

    [Fact]
    public void An_uncontrolled_menu_starts_from_DefaultOpen()
    {
        var o = new Options();
        using var r = TestRenderer.Render(NewMenu(o, defaultOpen: true));

        Assert.Equal("open", r.Find(".content").GetAttribute("data-state"));
        Assert.Empty(o.OpenChanges);
    }

    [Fact]
    public void The_callers_attributes_land_on_the_root_trigger_and_content()
    {
        var o = new Options();
        using var r = TestRenderer.Render(NewMenu(
            o,
            rootAttributes: [Attr("data-testid", "the-root")],
            triggerAttributes: [Attr("data-testid", "the-area"), Attr("aria-label", "Target area")],
            contentAttributes: [Attr("data-testid", "the-content")]));

        Assert.Equal("context-menu", r.Find("[data-testid=the-root]").GetAttribute("data-slot"));
        var trigger = r.Find("[data-testid=the-area]");
        Assert.Equal("context-menu-trigger", trigger.GetAttribute("data-slot"));
        Assert.Equal("Target area", trigger.GetAttribute("aria-label"));
        var content = r.Find("[data-testid=the-content]");
        Assert.Equal("context-menu-content", content.GetAttribute("data-slot"));
        // The parts' own wiring survives the caller's attributes.
        Assert.Equal(content.GetAttribute("id"), trigger.GetAttribute("aria-controls"));
        Assert.Equal("menu", trigger.GetAttribute("aria-haspopup"));
    }

    [Fact]
    public void Parts_outside_a_ContextMenu_throw_the_context_error()
    {
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new ContextMenuTrigger()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new ContextMenuContent()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new ContextMenuItem()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new ContextMenuCheckboxItem()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new ContextMenuRadioGroup()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new ContextMenuRadioItem()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new ContextMenuItemIndicator()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new ContextMenuLabel()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new ContextMenuGroup()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new ContextMenuSeparator()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new ContextMenuShortcut()));
    }
}
