using System.Collections.Generic;
using NetWasm.UI;
using NetWasm.UI.Dom;
using NetWasm.UI.Reactive;
using NetWasm.UI.Testing;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents.Tests;

/// <summary>
/// Covers the submenu parts (<c>*Sub</c>/<c>*SubTrigger</c>/<c>*SubContent</c>) of the
/// dropdown menu, context menu and menubar, which compose a nested menu primitive behind
/// a parent-menu item row: rendering and state/ARIA, opening by click, Enter/Space,
/// ArrowRight and mouse hover (with focus on the first enabled item), arrow navigation,
/// typeahead and Home/End inside the submenu, ArrowLeft returning focus to the trigger,
/// Escape closing the submenu before the parent, only one submenu open at a time,
/// selection closing the whole tree (and <c>KeepOpen</c> keeping it open), disabled rows
/// and items being skipped, controlled submenus, and parts outside their roots throwing.
/// Focus moves the primitive makes with <c>Element.Focus()</c> dispatch no <c>focusin</c>
/// in the fake DOM, so tests focus items with <c>r.Focus</c> where the browser's focusin
/// is what the primitive's active-item tracking needs (as in the existing menu tests).
/// </summary>
public class DropdownMenuSubmenuTests
{
    private sealed class Options
    {
        public List<bool> OpenChanges { get; } = new();
        public List<bool> SubAChanges { get; } = new();
        public List<bool> SubBChanges { get; } = new();
        public List<string> Selected { get; } = new();
        public bool KeepOpen { get; set; }
        public Signal<bool>? SubAOpen { get; set; }
    }

    private static DropdownMenuItem Item(string name, string text, Options o, bool disabled = false) => new()
    {
        TextValue = text,
        Disabled = disabled,
        OnSelect = e =>
        {
            o.Selected.Add(name);
            e.KeepOpen = o.KeepOpen;
        },
        Attributes = [Class(name)],
        ChildContent = new Slot(() => Text(text)),
    };

    private static DropdownMenuSub Sub(
        string rootClass,
        string triggerClass,
        string triggerText,
        string contentClass,
        List<bool> changes,
        Signal<bool>? open,
        Content[] items,
        bool triggerDisabled = false) => new()
    {
        Open = open,
        OnOpenChange = changes.Add,
        Attributes = [Class(rootClass)],
        ChildContent = new Slot(() => new Content[]
        {
            new DropdownMenuSubTrigger
            {
                TextValue = triggerText,
                Disabled = triggerDisabled,
                Attributes = [Class(triggerClass)],
                ChildContent = new Slot(() => Text(triggerText)),
            },
            new DropdownMenuSubContent
            {
                Attributes = [Class(contentClass)],
                ChildContent = new Slot(() => items),
            },
        }),
    };

    private static DropdownMenu NewMenu(Options o, bool subDisabled = false) => new()
    {
        OnOpenChange = o.OpenChanges.Add,
        ChildContent = new Slot(() => new Content[]
        {
            new DropdownMenuTrigger { Attributes = [Class("trigger")], ChildContent = new Slot(() => Text("Actions")) },
            new DropdownMenuContent
            {
                Attributes = [Class("content")],
                ChildContent = new Slot(() => new Content[]
                {
                    Item("new", "New", o),
                    Item("open-item", "Open", o, disabled: true),
                    Sub("sub-a", "sub-a-trigger", "More", "sub-a-content", o.SubAChanges, o.SubAOpen, new Content[]
                    {
                        Item("blocked", "Blocked", o, disabled: true),
                        Item("lumos", "Lumos", o),
                        Item("nox", "Nox", o),
                    }, triggerDisabled: subDisabled),
                    Sub("sub-b", "sub-b-trigger", "Share via", "sub-b-content", o.SubBChanges, null, new Content[]
                    {
                        Item("email", "Email", o),
                    }),
                    Item("save", "Save", o),
                }),
            },
        }),
    };

    private static string? FocusedClass(TestRenderer r) => r.Focused?.GetAttribute("class");

    private static void OpenSubA(TestRenderer r)
    {
        r.Click(r.Find(".trigger"));
        r.KeyDown(r.Find(".new"), "ArrowDown");
        r.KeyDown(r.Find(".sub-a-trigger"), "ArrowRight");
    }

    [Fact]
    public void Renders_the_sub_trigger_row_and_content_with_state_and_aria()
    {
        var o = new Options();
        using var r = TestRenderer.Render(NewMenu(o));
        var trigger = r.Find(".sub-a-trigger");
        var content = r.Find(".sub-a-content");

        Assert.Equal("dropdown-menu-sub", r.Find(".sub-a").GetAttribute("data-slot"));
        Assert.Equal("dropdown-menu-sub-trigger", trigger.GetAttribute("data-slot"));
        Assert.Equal("menuitem", trigger.GetAttribute("role"));
        Assert.Equal("menu", trigger.GetAttribute("aria-haspopup"));
        Assert.Equal("false", trigger.GetAttribute("aria-expanded"));
        Assert.Null(trigger.GetAttribute("aria-controls"));
        Assert.Equal("closed", trigger.GetAttribute("data-state"));
        Assert.Equal("", trigger.GetAttribute("data-closed"));
        Assert.Equal("-1", trigger.GetAttribute("tabindex"));

        Assert.Equal("dropdown-menu-sub-content", content.GetAttribute("data-slot"));
        Assert.Equal("menu", content.GetAttribute("role"));
        Assert.Equal("closed", content.GetAttribute("data-state"));
        Assert.Equal("right", content.GetAttribute("data-side"));
        Assert.Equal("start", content.GetAttribute("data-align"));
        // The submenu labels itself with its trigger row.
        Assert.Equal(trigger.GetAttribute("id"), content.GetAttribute("aria-labelledby"));
    }

    [Fact]
    public void ArrowRight_opens_on_the_first_enabled_item_and_the_row_participates_in_parent_navigation()
    {
        var o = new Options();
        using var r = TestRenderer.Render(NewMenu(o));
        r.Click(r.Find(".trigger"));
        Assert.Equal("new", FocusedClass(r));

        // The sub trigger is a row of the parent menu: arrows land on it and highlight it.
        r.KeyDown(r.Find(".new"), "ArrowDown");
        Assert.Equal("sub-a-trigger", FocusedClass(r));
        Assert.Equal("0", r.Find(".sub-a-trigger").GetAttribute("tabindex"));
        Assert.Equal("", r.Find(".sub-a-trigger").GetAttribute("data-highlighted"));

        // Typeahead in the parent reaches it through its TextValue.
        r.KeyDown(r.Find(".content"), "s");
        Assert.Equal("sub-b-trigger", FocusedClass(r));
        r.KeyDown(r.Find(".content"), "s");
        Assert.Equal("save", FocusedClass(r));

        // Reopen so the typeahead buffer starts over, then "m" reaches the sub trigger.
        r.KeyDown(r.Find(".content"), "Escape");
        r.Click(r.Find(".trigger"));
        r.KeyDown(r.Find(".content"), "m");
        Assert.Equal("sub-a-trigger", FocusedClass(r));

        r.KeyDown(r.Find(".sub-a-trigger"), "ArrowRight");

        var trigger = r.Find(".sub-a-trigger");
        Assert.Equal("true", trigger.GetAttribute("aria-expanded"));
        Assert.Equal("open", trigger.GetAttribute("data-state"));
        Assert.Equal("open", r.Find(".sub-a-content").GetAttribute("data-state"));
        Assert.Equal([true], o.SubAChanges);
        // No aria-controls while open either: the primitive regenerates the content
        // panel's id, so any published reference would not resolve (aria-expanded and
        // the content's aria-labelledby at this row carry the relationship).
        Assert.Null(trigger.GetAttribute("aria-controls"));

        // Focus lands on the first enabled item (the disabled "Blocked" is skipped).
        r.AdvanceTime(1);
        Assert.Equal("lumos", FocusedClass(r));
    }

    [Fact]
    public void Enter_Space_and_click_open_the_submenu_on_its_first_item()
    {
        var o = new Options();
        using var r = TestRenderer.Render(NewMenu(o));
        r.Click(r.Find(".trigger"));
        r.KeyDown(r.Find(".new"), "ArrowDown");

        r.KeyDown(r.Find(".sub-a-trigger"), "Enter");
        Assert.Equal("open", r.Find(".sub-a-content").GetAttribute("data-state"));
        r.AdvanceTime(1);
        Assert.Equal("lumos", FocusedClass(r));

        r.KeyDown(r.Find(".lumos"), "ArrowLeft");
        Assert.Equal("closed", r.Find(".sub-a-content").GetAttribute("data-state"));

        TestKit.Space(r, r.Find(".sub-a-trigger"));
        Assert.Equal("open", r.Find(".sub-a-content").GetAttribute("data-state"));
        r.AdvanceTime(1);
        Assert.Equal("lumos", FocusedClass(r));

        r.KeyDown(r.Find(".lumos"), "ArrowLeft");
        r.Click(r.Find(".sub-a-trigger"));
        Assert.Equal("open", r.Find(".sub-a-content").GetAttribute("data-state"));
        Assert.Equal("open", r.Find(".content").GetAttribute("data-state"));
        r.AdvanceTime(1);
        Assert.Equal("lumos", FocusedClass(r));
    }

    [Fact]
    public void Arrows_Home_End_and_typeahead_work_inside_the_submenu()
    {
        var o = new Options();
        using var r = TestRenderer.Render(NewMenu(o));
        OpenSubA(r);
        r.AdvanceTime(1);
        r.Focus(r.Find(".lumos"));

        r.KeyDown(r.Find(".lumos"), "ArrowDown");
        Assert.Equal("nox", FocusedClass(r));

        r.KeyDown(r.Find(".nox"), "ArrowDown");
        Assert.Equal("lumos", FocusedClass(r)); // wraps, skipping the disabled first item

        r.KeyDown(r.Find(".lumos"), "End");
        Assert.Equal("nox", FocusedClass(r));

        r.KeyDown(r.Find(".nox"), "Home");
        Assert.Equal("lumos", FocusedClass(r));

        r.KeyDown(r.Find(".lumos"), "n");
        Assert.Equal("nox", FocusedClass(r));
        Assert.Equal("open", r.Find(".sub-a-content").GetAttribute("data-state"));
        Assert.Equal("open", r.Find(".content").GetAttribute("data-state"));
    }

    [Fact]
    public void ArrowLeft_closes_the_submenu_and_returns_focus_to_the_trigger()
    {
        var o = new Options();
        using var r = TestRenderer.Render(NewMenu(o));
        OpenSubA(r);
        r.AdvanceTime(1);
        Assert.Equal("lumos", FocusedClass(r));

        r.KeyDown(r.Find(".lumos"), "ArrowLeft");

        Assert.Equal("closed", r.Find(".sub-a-content").GetAttribute("data-state"));
        Assert.Equal("false", r.Find(".sub-a-trigger").GetAttribute("aria-expanded"));
        Assert.Equal("sub-a-trigger", FocusedClass(r));
        Assert.Equal("open", r.Find(".content").GetAttribute("data-state"));
        Assert.Equal([true, false], o.SubAChanges);
        Assert.Equal([true], o.OpenChanges);
    }

    [Fact]
    public void Escape_closes_the_submenu_first_then_the_parent_on_the_next_Escape()
    {
        var o = new Options();
        using var r = TestRenderer.Render(NewMenu(o));
        OpenSubA(r);
        r.AdvanceTime(1);
        r.Focus(r.Find(".lumos"));

        r.KeyDown(r.Find(".lumos"), "Escape");

        Assert.Equal("closed", r.Find(".sub-a-content").GetAttribute("data-state"));
        Assert.Equal("open", r.Find(".content").GetAttribute("data-state"));
        Assert.Equal("sub-a-trigger", FocusedClass(r));

        r.KeyDown(r.Find(".sub-a-trigger"), "Escape");

        Assert.Equal("closed", r.Find(".content").GetAttribute("data-state"));
        Assert.Equal([true, false], o.SubAChanges);
        Assert.Equal([true, false], o.OpenChanges);

        // What the browser fires after hidePopover().
        r.Dispatch(r.Find(".content"), new DomEvent("beforetoggle") { NewState = "closed" });
        Assert.Equal("trigger", FocusedClass(r));
    }

    [Fact]
    public void Tab_closes_the_submenu_and_returns_focus_to_the_trigger()
    {
        var o = new Options();
        using var r = TestRenderer.Render(NewMenu(o));
        OpenSubA(r);
        r.AdvanceTime(1);
        r.Focus(r.Find(".lumos"));

        r.KeyDown(r.Find(".lumos"), "Tab");

        Assert.Equal("closed", r.Find(".sub-a-content").GetAttribute("data-state"));
        Assert.Equal("open", r.Find(".content").GetAttribute("data-state"));
        Assert.Equal("sub-a-trigger", FocusedClass(r));
    }

    [Fact]
    public void Only_one_submenu_is_open_at_a_time_when_switching_parent_items()
    {
        var o = new Options();
        using var r = TestRenderer.Render(NewMenu(o));
        r.Click(r.Find(".trigger"));

        // Hover opens the first submenu (focus stays on its trigger row).
        r.Dispatch(r.Find(".sub-a-trigger"), new DomEvent("pointermove") { PointerType = "mouse" });
        r.AdvanceTime(MenuSubState.HoverOpenMs);
        Assert.Equal("open", r.Find(".sub-a-content").GetAttribute("data-state"));

        // ArrowDown to the next row closes it; ArrowRight opens the second submenu.
        r.KeyDown(r.Find(".sub-a-trigger"), "ArrowDown");
        Assert.Equal("closed", r.Find(".sub-a-content").GetAttribute("data-state"));
        Assert.Equal("sub-b-trigger", FocusedClass(r));

        r.KeyDown(r.Find(".sub-b-trigger"), "ArrowRight");
        Assert.Equal("open", r.Find(".sub-b-content").GetAttribute("data-state"));
        Assert.Equal("closed", r.Find(".sub-a-content").GetAttribute("data-state"));
        Assert.Equal([true, false], o.SubAChanges);
        Assert.Equal([true], o.SubBChanges);
    }

    [Fact]
    public void Moving_the_pointer_to_another_parent_item_closes_the_submenu()
    {
        var o = new Options();
        using var r = TestRenderer.Render(NewMenu(o));
        r.Click(r.Find(".trigger"));
        r.Dispatch(r.Find(".sub-a-trigger"), new DomEvent("pointermove") { PointerType = "mouse" });
        r.AdvanceTime(MenuSubState.HoverOpenMs);
        Assert.Equal("open", r.Find(".sub-a-content").GetAttribute("data-state"));

        r.Dispatch(r.Find(".new"), new DomEvent("pointermove") { PointerType = "mouse" });

        Assert.Equal("closed", r.Find(".sub-a-content").GetAttribute("data-state"));
        Assert.Equal("new", FocusedClass(r));
    }

    [Fact]
    public void Hover_opens_after_the_delay_without_moving_focus_and_leaving_cancels_it()
    {
        var o = new Options();
        {
            using var r = TestRenderer.Render(NewMenu(o));
            r.Click(r.Find(".trigger"));

            r.Dispatch(r.Find(".sub-a-trigger"), new DomEvent("pointermove") { PointerType = "mouse" });
            r.AdvanceTime(MenuSubState.HoverOpenMs - 1);
            Assert.Equal("closed", r.Find(".sub-a-content").GetAttribute("data-state"));

            r.AdvanceTime(1);
            Assert.Equal("open", r.Find(".sub-a-content").GetAttribute("data-state"));

            // The nested panel's opening focus is put back on the trigger row on the next tick.
            r.AdvanceTime(1);
            Assert.Equal("sub-a-trigger", FocusedClass(r));
        }

        // Leaving before the delay cancels a pending opening.
        var o2 = new Options();
        using var r2 = TestRenderer.Render(NewMenu(o2));
        r2.Click(r2.Find(".trigger"));
        r2.Dispatch(r2.Find(".sub-a-trigger"), new DomEvent("pointermove") { PointerType = "mouse" });
        r2.Dispatch(r2.Find(".sub-a-trigger"), new DomEvent("pointerleave") { PointerType = "mouse" });
        r2.AdvanceTime(MenuSubState.HoverOpenMs + 50);
        Assert.Equal("closed", r2.Find(".sub-a-content").GetAttribute("data-state"));
        Assert.Empty(o2.SubAChanges);
    }

    [Fact]
    public void Selecting_inside_the_submenu_closes_the_whole_tree_unless_KeepOpen()
    {
        var o = new Options();
        {
            using var r = TestRenderer.Render(NewMenu(o));
            OpenSubA(r);
            r.AdvanceTime(1);
            r.Focus(r.Find(".lumos"));

            r.KeyDown(r.Find(".lumos"), "Enter");

            Assert.Equal(["lumos"], o.Selected);
            Assert.Equal("closed", r.Find(".sub-a-content").GetAttribute("data-state"));
            Assert.Equal("closed", r.Find(".content").GetAttribute("data-state"));
            Assert.Equal([true, false], o.SubAChanges);
            Assert.Equal([true, false], o.OpenChanges);
        }

        var o2 = new Options { KeepOpen = true };
        using var r2 = TestRenderer.Render(NewMenu(o2));
        OpenSubA(r2);
        r2.AdvanceTime(1);
        r2.Focus(r2.Find(".lumos"));

        r2.KeyDown(r2.Find(".lumos"), "Enter");

        Assert.Equal(["lumos"], o2.Selected);
        Assert.Equal("open", r2.Find(".sub-a-content").GetAttribute("data-state"));
        Assert.Equal("open", r2.Find(".content").GetAttribute("data-state"));
        Assert.Equal([true], o2.SubAChanges);
        Assert.Equal([true], o2.OpenChanges);
    }

    [Fact]
    public void A_click_selection_inside_the_submenu_closes_the_whole_tree()
    {
        var o = new Options();
        using var r = TestRenderer.Render(NewMenu(o));
        OpenSubA(r);
        r.AdvanceTime(1);

        r.Click(r.Find(".nox"));

        Assert.Equal(["nox"], o.Selected);
        Assert.Equal("closed", r.Find(".sub-a-content").GetAttribute("data-state"));
        Assert.Equal("closed", r.Find(".content").GetAttribute("data-state"));
    }

    [Fact]
    public void A_disabled_sub_trigger_is_skipped_and_cannot_open_its_submenu()
    {
        var o = new Options();
        using var r = TestRenderer.Render(NewMenu(o, subDisabled: true));
        var trigger = r.Find(".sub-a-trigger");

        Assert.Equal("true", trigger.GetAttribute("aria-disabled"));
        Assert.Equal("", trigger.GetAttribute("data-disabled"));

        r.Click(r.Find(".trigger"));
        r.KeyDown(r.Find(".new"), "ArrowDown");
        Assert.Equal("sub-b-trigger", FocusedClass(r)); // skipped by the arrows

        r.Click(trigger);
        Assert.Equal("closed", r.Find(".sub-a-content").GetAttribute("data-state"));
        Assert.Empty(o.SubAChanges);
    }

    [Fact]
    public void A_controlled_submenu_follows_the_callers_signal_without_reporting_caller_writes()
    {
        var subOpen = new Signal<bool>(false);
        var o = new Options { SubAOpen = subOpen };
        using var r = TestRenderer.Render(NewMenu(o));
        OpenSubA(r);

        Assert.True(subOpen.Value);
        Assert.Equal([true], o.SubAChanges);
        Assert.Equal("open", r.Find(".sub-a-content").GetAttribute("data-state"));

        subOpen.Value = false;
        Assert.Equal("closed", r.Find(".sub-a-content").GetAttribute("data-state"));
        Assert.Equal([true], o.SubAChanges); // a caller write is not reported
    }

    [Fact]
    public void Closing_the_parent_closes_its_submenus()
    {
        var o = new Options();
        using var r = TestRenderer.Render(NewMenu(o));
        OpenSubA(r);
        r.AdvanceTime(1);

        r.KeyDown(r.Find(".lumos"), "ArrowLeft");
        Assert.Equal("closed", r.Find(".sub-a-content").GetAttribute("data-state"));

        r.KeyDown(r.Find(".sub-a-trigger"), "ArrowRight");
        r.AdvanceTime(1);
        Assert.Equal("open", r.Find(".sub-a-content").GetAttribute("data-state"));

        r.Click(r.Find(".trigger"));

        Assert.Equal("closed", r.Find(".content").GetAttribute("data-state"));
        Assert.Equal("closed", r.Find(".sub-a-content").GetAttribute("data-state"));
    }

    [Fact]
    public void A_submenu_inside_a_submenu_nests_and_closes_the_whole_tree_on_selection()
    {
        var o = new Options();
        var deepChanges = new List<bool>();
        var menu = new DropdownMenu
        {
            OnOpenChange = o.OpenChanges.Add,
            ChildContent = new Slot(() => new Content[]
            {
                new DropdownMenuTrigger { Attributes = [Class("trigger")], ChildContent = new Slot(() => Text("Actions")) },
                new DropdownMenuContent
                {
                    Attributes = [Class("content")],
                    ChildContent = new Slot(() => new Content[]
                    {
                        new DropdownMenuSub
                        {
                            OnOpenChange = o.SubAChanges.Add,
                            ChildContent = new Slot(() => new Content[]
                            {
                                new DropdownMenuSubTrigger
                                {
                                    TextValue = "More",
                                    Attributes = [Class("sub-a-trigger")],
                                    ChildContent = new Slot(() => Text("More")),
                                },
                                new DropdownMenuSubContent
                                {
                                    Attributes = [Class("sub-a-content")],
                                    ChildContent = new Slot(() => new Content[]
                                    {
                                        new DropdownMenuSub
                                        {
                                            OnOpenChange = deepChanges.Add,
                                            ChildContent = new Slot(() => new Content[]
                                            {
                                                new DropdownMenuSubTrigger
                                                {
                                                    TextValue = "Deep",
                                                    Attributes = [Class("deep-trigger")],
                                                    ChildContent = new Slot(() => Text("Deep")),
                                                },
                                                new DropdownMenuSubContent
                                                {
                                                    Attributes = [Class("deep-content")],
                                                    ChildContent = new Slot(() => new Content[]
                                                    {
                                                        Item("deep-item", "Deep item", o),
                                                    }),
                                                },
                                            }),
                                        },
                                    }),
                                },
                            }),
                        },
                    }),
                },
            }),
        };
        using var r = TestRenderer.Render(menu);

        r.Click(r.Find(".trigger"));
        Assert.Equal("sub-a-trigger", FocusedClass(r)); // first (only) row, focused by the opening

        r.KeyDown(r.Find(".sub-a-trigger"), "ArrowRight");
        r.AdvanceTime(1);
        Assert.Equal("deep-trigger", FocusedClass(r)); // first item of the outer submenu

        r.KeyDown(r.Find(".deep-trigger"), "ArrowRight");
        r.AdvanceTime(1);
        Assert.Equal("deep-item", FocusedClass(r));
        Assert.Equal("open", r.Find(".deep-content").GetAttribute("data-state"));

        // ArrowLeft returns one level at a time.
        r.KeyDown(r.Find(".deep-item"), "ArrowLeft");
        Assert.Equal("closed", r.Find(".deep-content").GetAttribute("data-state"));
        Assert.Equal("deep-trigger", FocusedClass(r));
        Assert.Equal("open", r.Find(".sub-a-content").GetAttribute("data-state"));

        r.KeyDown(r.Find(".deep-trigger"), "ArrowRight");
        r.AdvanceTime(1);
        r.Focus(r.Find(".deep-item"));
        r.KeyDown(r.Find(".deep-item"), "Enter");

        Assert.Equal(["deep-item"], o.Selected);
        Assert.Equal("closed", r.Find(".deep-content").GetAttribute("data-state"));
        Assert.Equal("closed", r.Find(".sub-a-content").GetAttribute("data-state"));
        Assert.Equal("closed", r.Find(".content").GetAttribute("data-state"));
        Assert.Equal([true, false, true, false], deepChanges); // opened, ArrowLeft-closed, reopened, selection-closed
        Assert.Equal([true, false], o.SubAChanges);
        Assert.Equal([true, false], o.OpenChanges);
    }

    private static void OpenSubAForGrace(TestRenderer r)
    {
        r.Click(r.Find(".trigger"));
        r.Dispatch(r.Find(".sub-a-trigger"), new DomEvent("pointermove", clientX: 100, clientY: 130) { PointerType = "mouse" });
        r.AdvanceTime(MenuSubState.HoverOpenMs);
        Assert.Equal("open", r.Find(".sub-a-content").GetAttribute("data-state"));
        r.AdvanceTime(1);
        r.SetRect(r.Find(".sub-a-content"), new Rect(300, 100, 150, 150));

        // Track the pointer moving right across the parent content (the grace direction).
        r.Dispatch(r.Find(".content"), new DomEvent("pointermove", clientX: 50, clientY: 120) { PointerType = "mouse" });
        r.Dispatch(r.Find(".content"), new DomEvent("pointermove", clientX: 120, clientY: 120) { PointerType = "mouse" });
        r.Dispatch(r.Find(".sub-a-trigger"), new DomEvent("pointerleave", clientX: 280, clientY: 120) { PointerType = "mouse" });
    }

    [Fact]
    public void Pointer_grace_keeps_the_submenu_open_while_moving_towards_it()
    {
        var o = new Options();
        using var r = TestRenderer.Render(NewMenu(o));
        OpenSubAForGrace(r);

        // A pointer point inside the safe polygon (between the trigger and the panel) does not close it.
        r.Dispatch(r.Find(".new"), new DomEvent("pointermove", clientX: 330, clientY: 150) { PointerType = "mouse" });
        Assert.Equal("open", r.Find(".sub-a-content").GetAttribute("data-state"));
        Assert.Equal([true], o.SubAChanges);

        // Outside the polygon the next parent item closes it as before.
        r.Dispatch(r.Find(".new"), new DomEvent("pointermove", clientX: 500, clientY: 150) { PointerType = "mouse" });
        Assert.Equal("closed", r.Find(".sub-a-content").GetAttribute("data-state"));
        Assert.Equal([true, false], o.SubAChanges);
    }

    [Fact]
    public void Pointer_grace_expires_after_the_timer_and_ignores_the_opposite_direction()
    {
        var o = new Options();
        using (var r = TestRenderer.Render(NewMenu(o)))
        {
            OpenSubAForGrace(r);

            // Just before the 300ms timeout the safe polygon still holds.
            r.AdvanceTime(SubmenuCoordinator.GraceMs - 1);
            r.Dispatch(r.Find(".new"), new DomEvent("pointermove", clientX: 330, clientY: 150) { PointerType = "mouse" });
            Assert.Equal("open", r.Find(".sub-a-content").GetAttribute("data-state"));

            // After the timeout the same point closes the submenu again.
            r.AdvanceTime(1);
            r.Dispatch(r.Find(".new"), new DomEvent("pointermove", clientX: 340, clientY: 150) { PointerType = "mouse" });
            Assert.Equal("closed", r.Find(".sub-a-content").GetAttribute("data-state"));
            Assert.Equal([true, false], o.SubAChanges);
        }

        // Moving left (away from the right-side submenu) does not use the grace area even inside it.
        var o2 = new Options();
        using var r2 = TestRenderer.Render(NewMenu(o2));
        OpenSubAForGrace(r2);
        r2.Dispatch(r2.Find(".content"), new DomEvent("pointermove", clientX: 100, clientY: 120) { PointerType = "mouse" });
        r2.Dispatch(r2.Find(".new"), new DomEvent("pointermove", clientX: 330, clientY: 150) { PointerType = "mouse" });
        Assert.Equal("closed", r2.Find(".sub-a-content").GetAttribute("data-state"));
    }

    [Fact]
    public void Sub_parts_outside_their_roots_throw()
    {
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new DropdownMenuSub()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new DropdownMenuSubTrigger()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new DropdownMenuSubContent()));

        // A sub trigger in the content but outside any Sub throws too.
        var o = new Options();
        var bare = new DropdownMenu
        {
            ChildContent = new Slot(() => new Content[]
            {
                new DropdownMenuTrigger { ChildContent = new Slot(() => Text("Actions")) },
                new DropdownMenuContent
                {
                    ChildContent = new Slot(() => new Content[]
                    {
                        new DropdownMenuSubTrigger { ChildContent = new Slot(() => Text("More")) },
                    }),
                },
            }),
        };
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(bare));
        _ = o;
    }
}

/// <summary>Covers the context menu submenu parts (see <see cref="DropdownMenuSubmenuTests"/> for the shared behavior).</summary>
public class ContextMenuSubmenuTests
{
    private sealed class Options
    {
        public List<bool> OpenChanges { get; } = new();
        public List<bool> SubChanges { get; } = new();
        public List<string> Selected { get; } = new();
    }

    private static ContextMenu NewMenu(Options o) => new()
    {
        OnOpenChange = o.OpenChanges.Add,
        ChildContent = new Slot(() => new Content[]
        {
            new ContextMenuTrigger { Attributes = [Class("area")], ChildContent = new Slot(() => Text("Target")) },
            new ContextMenuContent
            {
                Attributes = [Class("content")],
                ChildContent = new Slot(() => new Content[]
                {
                    new ContextMenuItem
                    {
                        TextValue = "New",
                        OnSelect = _ => o.Selected.Add("new"),
                        Attributes = [Class("new")],
                        ChildContent = new Slot(() => Text("New")),
                    },
                    new ContextMenuSub
                    {
                        OnOpenChange = o.SubChanges.Add,
                        Attributes = [Class("sub")],
                        ChildContent = new Slot(() => new Content[]
                        {
                            new ContextMenuSubTrigger
                            {
                                TextValue = "More",
                                Attributes = [Class("sub-trigger")],
                                ChildContent = new Slot(() => Text("More")),
                            },
                            new ContextMenuSubContent
                            {
                                Attributes = [Class("sub-content")],
                                ChildContent = new Slot(() => new Content[]
                                {
                                    new ContextMenuItem
                                    {
                                        TextValue = "Lumos",
                                        OnSelect = _ => o.Selected.Add("lumos"),
                                        Attributes = [Class("lumos")],
                                        ChildContent = new Slot(() => Text("Lumos")),
                                    },
                                    new ContextMenuItem
                                    {
                                        TextValue = "Nox",
                                        OnSelect = _ => o.Selected.Add("nox"),
                                        Attributes = [Class("nox")],
                                        ChildContent = new Slot(() => Text("Nox")),
                                    },
                                }),
                            },
                        }),
                    },
                    new ContextMenuItem
                    {
                        TextValue = "Save",
                        OnSelect = _ => o.Selected.Add("save"),
                        Attributes = [Class("save")],
                        ChildContent = new Slot(() => Text("Save")),
                    },
                }),
            },
        }),
    };

    private static string? FocusedClass(TestRenderer r) => r.Focused?.GetAttribute("class");

    [Fact]
    public void Renders_and_opens_by_keyboard_with_ArrowLeft_returning_focus()
    {
        var o = new Options();
        using var r = TestRenderer.Render(NewMenu(o));
        var trigger = r.Find(".sub-trigger");

        Assert.Equal("context-menu-sub", r.Find(".sub").GetAttribute("data-slot"));
        Assert.Equal("context-menu-sub-trigger", trigger.GetAttribute("data-slot"));
        Assert.Equal("menu", trigger.GetAttribute("aria-haspopup"));
        Assert.Equal("false", trigger.GetAttribute("aria-expanded"));
        Assert.Equal("context-menu-sub-content", r.Find(".sub-content").GetAttribute("data-slot"));
        Assert.Equal("closed", r.Find(".sub-content").GetAttribute("data-state"));

        r.Dispatch(r.Find(".area"), new DomEvent("contextmenu"));
        r.KeyDown(r.Find(".content"), "ArrowDown");
        Assert.Equal("new", FocusedClass(r));

        r.KeyDown(r.Find(".new"), "ArrowDown");
        Assert.Equal("sub-trigger", FocusedClass(r));

        r.KeyDown(trigger, "ArrowRight");
        Assert.Equal("open", r.Find(".sub-content").GetAttribute("data-state"));
        Assert.Equal("true", trigger.GetAttribute("aria-expanded"));
        Assert.Equal([true], o.SubChanges);

        r.AdvanceTime(1);
        Assert.Equal("lumos", FocusedClass(r));

        r.KeyDown(r.Find(".lumos"), "ArrowDown");
        // The nested menu's active item is set by the browser's focusin; simulate it.
        r.Focus(r.Find(".lumos"));
        r.KeyDown(r.Find(".lumos"), "ArrowDown");
        Assert.Equal("nox", FocusedClass(r));

        r.KeyDown(r.Find(".nox"), "ArrowLeft");
        Assert.Equal("closed", r.Find(".sub-content").GetAttribute("data-state"));
        Assert.Equal("sub-trigger", FocusedClass(r));
        Assert.Equal("open", r.Find(".content").GetAttribute("data-state"));
    }

    [Fact]
    public void Escape_closes_the_submenu_before_the_context_menu()
    {
        var o = new Options();
        using var r = TestRenderer.Render(NewMenu(o));
        r.Dispatch(r.Find(".area"), new DomEvent("contextmenu"));
        r.KeyDown(r.Find(".content"), "ArrowDown");
        r.KeyDown(r.Find(".new"), "ArrowDown");
        r.KeyDown(r.Find(".sub-trigger"), "ArrowRight");
        r.AdvanceTime(1);

        r.KeyDown(r.Find(".lumos"), "Escape");
        Assert.Equal("closed", r.Find(".sub-content").GetAttribute("data-state"));
        Assert.Equal("open", r.Find(".content").GetAttribute("data-state"));
        Assert.Equal("sub-trigger", FocusedClass(r));

        r.KeyDown(r.Find(".sub-trigger"), "Escape");
        Assert.Equal("closed", r.Find(".content").GetAttribute("data-state"));
        Assert.Equal([true, false], o.SubChanges);
        Assert.Equal([true, false], o.OpenChanges);
    }

    [Fact]
    public void Selecting_inside_the_submenu_closes_the_whole_tree()
    {
        var o = new Options();
        using var r = TestRenderer.Render(NewMenu(o));
        r.Dispatch(r.Find(".area"), new DomEvent("contextmenu"));
        r.KeyDown(r.Find(".content"), "ArrowDown");
        r.KeyDown(r.Find(".new"), "ArrowDown");
        r.KeyDown(r.Find(".sub-trigger"), "ArrowRight");
        r.AdvanceTime(1);
        r.Focus(r.Find(".lumos"));

        r.KeyDown(r.Find(".lumos"), "Enter");

        Assert.Equal(["lumos"], o.Selected);
        Assert.Equal("closed", r.Find(".sub-content").GetAttribute("data-state"));
        Assert.Equal("closed", r.Find(".content").GetAttribute("data-state"));
        Assert.Equal([true, false], o.OpenChanges);
    }

    [Fact]
    public void Sub_parts_outside_their_roots_throw()
    {
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new ContextMenuSub()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new ContextMenuSubTrigger()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new ContextMenuSubContent()));
    }
}

/// <summary>Covers the menubar submenu parts (see <see cref="DropdownMenuSubmenuTests"/> for the shared behavior).</summary>
public class MenubarSubmenuTests
{
    private sealed class Options
    {
        public List<bool> FileChanges { get; } = new();
        public List<bool> EditChanges { get; } = new();
        public List<bool> SubChanges { get; } = new();
        public List<string> Selected { get; } = new();
    }

    private static MenubarItem Item(string cls, string text, Options o) => new()
    {
        TextValue = text,
        OnSelect = _ => o.Selected.Add(text),
        Attributes = [Class(cls)],
        ChildContent = new Slot(() => Text(text)),
    };

    private static Menubar NewMenubar(Options o) => new()
    {
        ChildContent = new Slot(() => new Content[]
        {
            new MenubarMenu
            {
                OnOpenChange = o.FileChanges.Add,
                Attributes = [Class("file-menu")],
                ChildContent = new Slot(() => new Content[]
                {
                    new MenubarTrigger { Attributes = [Class("t-file")], ChildContent = new Slot(() => Text("File")) },
                    new MenubarContent
                    {
                        Attributes = [Class("c-file")],
                        ChildContent = new Slot(() => new Content[]
                        {
                            Item("i-new", "New", o),
                            new MenubarSub
                            {
                                OnOpenChange = o.SubChanges.Add,
                                Attributes = [Class("sub")],
                                ChildContent = new Slot(() => new Content[]
                                {
                                    new MenubarSubTrigger
                                    {
                                        TextValue = "More",
                                        Attributes = [Class("sub-trigger")],
                                        ChildContent = new Slot(() => Text("More")),
                                    },
                                    new MenubarSubContent
                                    {
                                        Attributes = [Class("sub-content")],
                                        ChildContent = new Slot(() => new Content[]
                                        {
                                            Item("i-lumos", "Lumos", o),
                                            Item("i-nox", "Nox", o),
                                        }),
                                    },
                                }),
                            },
                            Item("i-save", "Save", o),
                        }),
                    },
                }),
            },
            new MenubarMenu
            {
                OnOpenChange = o.EditChanges.Add,
                Attributes = [Class("edit-menu")],
                ChildContent = new Slot(() => new Content[]
                {
                    new MenubarTrigger { Attributes = [Class("t-edit")], ChildContent = new Slot(() => Text("Edit")) },
                    new MenubarContent
                    {
                        Attributes = [Class("c-edit")],
                        ChildContent = new Slot(() => new Content[]
                        {
                            Item("i-undo", "Undo", o),
                        }),
                    },
                }),
            },
        }),
    };

    private static string? FocusedClass(TestRenderer r) => r.Focused?.GetAttribute("class");

    private static void OpenFileSub(TestRenderer r)
    {
        r.Focus(r.Find(".t-file"));
        TestKit.ArrowDown(r, r.Find(".t-file"));
        r.KeyDown(r.Find(".i-new"), "ArrowDown");
        r.KeyDown(r.Find(".sub-trigger"), "ArrowRight");
    }

    [Fact]
    public void Renders_the_submenu_parts_with_state_and_aria()
    {
        var o = new Options();
        using var r = TestRenderer.Render(NewMenubar(o));
        var trigger = r.Find(".sub-trigger");

        Assert.Equal("menubar-sub", r.Find(".sub").GetAttribute("data-slot"));
        Assert.Equal("menubar-sub-trigger", trigger.GetAttribute("data-slot"));
        Assert.Equal("menuitem", trigger.GetAttribute("role"));
        Assert.Equal("menu", trigger.GetAttribute("aria-haspopup"));
        Assert.Equal("false", trigger.GetAttribute("aria-expanded"));
        Assert.Equal("closed", trigger.GetAttribute("data-state"));
        Assert.Equal("menubar-sub-content", r.Find(".sub-content").GetAttribute("data-slot"));
        Assert.Equal("menu", r.Find(".sub-content").GetAttribute("role"));
        Assert.Equal("closed", r.Find(".sub-content").GetAttribute("data-state"));
        Assert.Equal(trigger.GetAttribute("id"), r.Find(".sub-content").GetAttribute("aria-labelledby"));
    }

    [Fact]
    public void ArrowRight_on_the_sub_trigger_opens_its_submenu_rather_than_switching_menus()
    {
        var o = new Options();
        using var r = TestRenderer.Render(NewMenubar(o));
        OpenFileSub(r);

        Assert.Equal("open", r.Find(".c-file").GetAttribute("data-state"));
        Assert.Equal("closed", r.Find(".c-edit").GetAttribute("data-state"));
        Assert.Equal("open", r.Find(".sub-content").GetAttribute("data-state"));
        Assert.Equal("true", r.Find(".sub-trigger").GetAttribute("aria-expanded"));
        Assert.Equal([true], o.SubChanges);
        Assert.Empty(o.EditChanges);

        r.AdvanceTime(1);
        Assert.Equal("i-lumos", FocusedClass(r));
    }

    [Fact]
    public void ArrowLeft_returns_to_the_trigger_and_the_content_keys_stay_inside_the_submenu()
    {
        var o = new Options();
        using var r = TestRenderer.Render(NewMenubar(o));
        OpenFileSub(r);
        r.AdvanceTime(1);
        r.Focus(r.Find(".i-lumos"));

        r.KeyDown(r.Find(".i-lumos"), "ArrowDown");
        Assert.Equal("i-nox", FocusedClass(r));

        r.KeyDown(r.Find(".i-nox"), "ArrowLeft");
        Assert.Equal("closed", r.Find(".sub-content").GetAttribute("data-state"));
        Assert.Equal("sub-trigger", FocusedClass(r));
        // The menubar did not switch menus on ArrowLeft from inside the submenu.
        Assert.Equal("open", r.Find(".c-file").GetAttribute("data-state"));
        Assert.Equal("closed", r.Find(".c-edit").GetAttribute("data-state"));
        Assert.Equal([true, false], o.SubChanges);
    }

    [Fact]
    public void ArrowRight_inside_a_submenu_switches_to_the_next_menubar_menu()
    {
        var o = new Options();
        using var r = TestRenderer.Render(NewMenubar(o));
        OpenFileSub(r);
        r.AdvanceTime(1);
        r.Focus(r.Find(".i-lumos"));

        r.KeyDown(r.Find(".i-lumos"), "ArrowRight");

        Assert.Equal("closed", r.Find(".c-file").GetAttribute("data-state"));
        Assert.Equal("closed", r.Find(".sub-content").GetAttribute("data-state"));
        Assert.Equal("open", r.Find(".c-edit").GetAttribute("data-state"));
        Assert.Equal([true, false], o.FileChanges);
        Assert.Equal([true], o.EditChanges);

        r.AdvanceTime(1);
        Assert.Equal("i-undo", FocusedClass(r));
    }

    [Fact]
    public void Escape_closes_the_submenu_before_the_parent_menu()
    {
        var o = new Options();
        using var r = TestRenderer.Render(NewMenubar(o));
        OpenFileSub(r);
        r.AdvanceTime(1);

        r.KeyDown(r.Find(".i-lumos"), "Escape");
        Assert.Equal("closed", r.Find(".sub-content").GetAttribute("data-state"));
        Assert.Equal("open", r.Find(".c-file").GetAttribute("data-state"));
        Assert.Equal("sub-trigger", FocusedClass(r));

        r.KeyDown(r.Find(".sub-trigger"), "Escape");
        Assert.Equal("closed", r.Find(".c-file").GetAttribute("data-state"));
        Assert.Equal([true, false], o.FileChanges);
    }

    [Fact]
    public void Selecting_inside_the_submenu_closes_the_whole_tree()
    {
        var o = new Options();
        using var r = TestRenderer.Render(NewMenubar(o));
        OpenFileSub(r);
        r.AdvanceTime(1);
        r.Focus(r.Find(".i-lumos"));

        r.KeyDown(r.Find(".i-lumos"), "Enter");

        Assert.Equal(["Lumos"], o.Selected);
        Assert.Equal("closed", r.Find(".sub-content").GetAttribute("data-state"));
        Assert.Equal("closed", r.Find(".c-file").GetAttribute("data-state"));
        Assert.Equal([true, false], o.FileChanges);
    }

    [Fact]
    public void Sub_parts_outside_their_roots_throw()
    {
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new MenubarSub()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new MenubarSubTrigger()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new MenubarSubContent()));
    }
}
