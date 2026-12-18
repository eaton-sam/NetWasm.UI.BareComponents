using System.Collections.Generic;
using NetWasm.UI;
using NetWasm.UI.Dom;
using NetWasm.UI.Reactive;
using NetWasm.UI.Testing;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents.Tests;

/// <summary>
/// Covers <see cref="Menubar"/> and its parts, which compose one menu primitive root per
/// <see cref="MenubarMenu"/> under a registry that enforces one open menu at a time and roving
/// trigger focus: rendering and slots, roving ArrowLeft/ArrowRight/Home/End between triggers
/// (wrapping and skipping disabled triggers), opening with ArrowDown/click, switching the open
/// menu from a trigger and from inside an open menu, Escape closing with focus restore (in the
/// fake DOM the browser's close arrives as a <c>beforetoggle</c>, as in the primitive's tests),
/// item selection, a controlled menu, the root open value (controlled, uncontrolled and
/// defaulted; reported only for user changes), cross-menu hover switching after
/// <see cref="MenubarState.HoverSwitchMs"/> (cancelled on leave, inert while closed), caller
/// attributes, and parts outside their roots throwing.
/// </summary>
public class MenubarTests
{
    private sealed class Options
    {
        public Signal<bool>? FileOpen { get; set; }
        public bool FileDefaultOpen { get; set; }
        public Signal<string?>? RootValue { get; set; }
        public string? RootDefaultValue { get; set; }
        public List<bool> FileChanges { get; } = new();
        public List<bool> EditChanges { get; } = new();
        public List<bool> ViewChanges { get; } = new();
        public List<bool> HelpChanges { get; } = new();
        public List<string?> RootChanges { get; } = new();
        public List<string> Selected { get; } = new();
    }

    private static MenubarItem Item(string cls, string text, Options o, bool disabled = false) => new()
    {
        TextValue = text,
        Disabled = disabled,
        OnSelect = _ => o.Selected.Add(text),
        Attributes = [Class(cls)],
        ChildContent = new Slot(() => Text(text)),
    };

    private static MenubarMenu MakeMenu(
        List<bool> changes,
        string triggerClass,
        string triggerText,
        string contentClass,
        Content[] items,
        bool triggerDisabled = false,
        Signal<bool>? open = null,
        string? value = null,
        bool defaultOpen = false) => new()
    {
        Value = value,
        Open = open,
        DefaultOpen = defaultOpen,
        OnOpenChange = changes.Add,
        Attributes = [Class(triggerClass + "-menu")],
        ChildContent = new Slot(() => new Content[]
        {
            new MenubarTrigger
            {
                Disabled = triggerDisabled,
                Attributes = [Class(triggerClass)],
                ChildContent = new Slot(() => Text(triggerText)),
            },
            new MenubarContent
            {
                Attributes = [Class(contentClass)],
                ChildContent = new Slot(() => items),
            },
        }),
    };

    private static Menubar NewMenubar(Options o, bool loop = true, string orientation = "horizontal") => new()
    {
        Value = o.RootValue,
        DefaultValue = o.RootDefaultValue,
        OnValueChange = o.RootChanges.Add,
        Loop = loop,
        Orientation = orientation,
        Attributes = [Attr("data-testid", "menubar-root")],
        ChildContent = new Slot(() => new Content[]
        {
            MakeMenu(o.FileChanges, "t-file", "File", "c-file", new Content[]
            {
                Item("i-new", "New", o),
                Item("i-open", "Open", o, disabled: true),
                new MenubarItem
                {
                    TextValue = "Save",
                    OnSelect = _ => o.Selected.Add("Save"),
                    Attributes = [Class("i-save")],
                    ChildContent = new Slot(() => new Content[]
                    {
                        Text("Save"),
                        new MenubarShortcut
                        {
                            Attributes = [Class("i-shortcut")],
                            ChildContent = new Slot(() => Text("Ctrl+S")),
                        },
                    }),
                },
            }, open: o.FileOpen, value: "file", defaultOpen: o.FileDefaultOpen),
            MakeMenu(o.EditChanges, "t-edit", "Edit", "c-edit", new Content[]
            {
                Item("i-undo", "Undo", o),
                Item("i-redo", "Redo", o),
            }, value: "edit"),
            MakeMenu(o.ViewChanges, "t-view", "View", "c-view", new Content[]
            {
                Item("i-zoomin", "Zoom in", o),
            }, triggerDisabled: true, value: "view"),
            MakeMenu(o.HelpChanges, "t-help", "Help", "c-help", new Content[]
            {
                Item("i-about", "About", o),
            }, value: "help"),
        }),
    };

    private static string? FocusedClass(TestRenderer r) => r.Focused?.GetAttribute("class");

    [Fact]
    public void Renders_the_menubar_with_roving_tabindex_slots_and_roles()
    {
        var o = new Options();
        using var r = TestRenderer.Render(NewMenubar(o));
        var root = r.Find("[data-testid=menubar-root]");

        Assert.True(root.Tag == "div" || root.Tag == "DIV", root.Tag);
        Assert.Equal("menubar", root.GetAttribute("role"));
        Assert.Equal("menubar", root.GetAttribute("data-slot"));
        Assert.Equal("horizontal", root.GetAttribute("data-orientation"));
        Assert.Equal("horizontal", root.GetAttribute("aria-orientation"));
        Assert.Equal("", root.GetAttribute("data-closed"));
        Assert.Null(root.GetAttribute("data-expanded"));
        Assert.Equal("closed", root.GetAttribute("data-state"));

        Assert.Equal(4, r.FindAll("[data-slot=menubar-menu]").Count);
        Assert.Equal("0", r.Find(".t-file").GetAttribute("tabindex"));
        Assert.Equal("-1", r.Find(".t-edit").GetAttribute("tabindex"));
        Assert.Equal("-1", r.Find(".t-view").GetAttribute("tabindex"));
        Assert.Equal("-1", r.Find(".t-help").GetAttribute("tabindex"));
        Assert.Equal("menubar-trigger", r.Find(".t-file").GetAttribute("data-slot"));
        Assert.Equal("file", r.Find(".t-file").GetAttribute("data-slot-value"));
        Assert.Equal("closed", r.Find(".t-file").GetAttribute("data-state"));
        Assert.Equal("menuitem", r.Find(".t-file").GetAttribute("role"));
        Assert.Equal("menu", r.Find(".t-file").GetAttribute("aria-haspopup"));
        Assert.Equal(r.Find(".c-file").GetAttribute("id"), r.Find(".t-file").GetAttribute("aria-controls"));

        Assert.Equal("", r.Find(".t-view").GetAttribute("data-disabled"));
        Assert.Equal("", r.Find(".t-view").GetAttribute("disabled"));
        Assert.Null(r.Find(".t-file").GetAttribute("disabled"));

        Assert.Equal("menu", r.Find(".c-file").GetAttribute("role"));
        Assert.Equal("menubar-content", r.Find(".c-file").GetAttribute("data-slot"));
        Assert.Equal("closed", r.Find(".c-file").GetAttribute("data-state"));
        Assert.Equal("menubar-item", r.Find(".i-new").GetAttribute("data-slot"));
        Assert.Equal("menubar-shortcut", r.Find(".i-shortcut").GetAttribute("data-slot"));
        Assert.Equal("true", r.Find(".i-shortcut").GetAttribute("aria-hidden"));
    }

    [Fact]
    public void The_orientation_is_published_on_the_root()
    {
        var o = new Options();
        using var r = TestRenderer.Render(NewMenubar(o, orientation: "vertical"));
        var root = r.Find("[data-testid=menubar-root]");

        Assert.Equal("vertical", root.GetAttribute("data-orientation"));
        Assert.Equal("vertical", root.GetAttribute("aria-orientation"));
    }

    [Fact]
    public void Vertical_menubar_ArrowUp_and_ArrowDown_move_trigger_focus_skipping_disabled_and_wrapping()
    {
        var o = new Options();
        using var r = TestRenderer.Render(NewMenubar(o, orientation: "vertical"));
        var file = r.Find(".t-file");
        var edit = r.Find(".t-edit");
        var help = r.Find(".t-help");
        r.Focus(file);

        TestKit.ArrowDown(r, file);
        Assert.Equal("t-edit", FocusedClass(r));
        Assert.Equal("-1", file.GetAttribute("tabindex"));
        Assert.Equal("0", edit.GetAttribute("tabindex"));

        // Skips the disabled View trigger.
        TestKit.ArrowDown(r, edit);
        Assert.Equal("t-help", FocusedClass(r));

        // Wraps to the first trigger.
        TestKit.ArrowDown(r, help);
        Assert.Equal("t-file", FocusedClass(r));

        // And back the other way, again skipping View.
        TestKit.ArrowUp(r, file);
        Assert.Equal("t-help", FocusedClass(r));
        TestKit.ArrowUp(r, help);
        Assert.Equal("t-edit", FocusedClass(r));

        // Home and End work on the vertical axis too.
        TestKit.End(r, edit);
        Assert.Equal("t-help", FocusedClass(r));
        TestKit.Home(r, help);
        Assert.Equal("t-file", FocusedClass(r));

        // ArrowLeft/ArrowRight keep their horizontal meaning.
        TestKit.Press(r, file, "ArrowRight");
        Assert.Equal("t-edit", FocusedClass(r));
        TestKit.Press(r, edit, "ArrowLeft");
        Assert.Equal("t-file", FocusedClass(r));

        // The primitive trigger's ArrowUp/ArrowDown open keys were suppressed: nothing opened.
        Assert.Equal("closed", r.Find(".c-file").GetAttribute("data-state"));
        Assert.Equal("closed", r.Find(".c-edit").GetAttribute("data-state"));
        Assert.Empty(o.FileChanges);
        Assert.Empty(o.EditChanges);
    }

    [Fact]
    public void Vertical_menubar_ArrowUp_and_ArrowDown_switch_the_open_menu_from_the_trigger_row()
    {
        var o = new Options();
        using var r = TestRenderer.Render(NewMenubar(o, orientation: "vertical"));
        var file = r.Find(".t-file");
        var edit = r.Find(".t-edit");
        var help = r.Find(".t-help");

        r.Click(file);
        Assert.Equal("open", r.Find(".c-file").GetAttribute("data-state"));

        r.Focus(file);
        TestKit.ArrowDown(r, file);
        Assert.Equal("closed", r.Find(".c-file").GetAttribute("data-state"));
        Assert.Equal("open", r.Find(".c-edit").GetAttribute("data-state"));

        // The new panel takes focus on mount, then the trigger takes it back on the next tick.
        r.AdvanceTime(1);
        Assert.Equal("t-edit", FocusedClass(r));
        Assert.Equal([true, false], o.FileChanges);
        Assert.Equal([true], o.EditChanges);

        // ArrowDown again skips the disabled View trigger and switches to Help.
        TestKit.ArrowDown(r, edit);
        Assert.Equal("closed", r.Find(".c-edit").GetAttribute("data-state"));
        Assert.Equal("open", r.Find(".c-help").GetAttribute("data-state"));
        r.AdvanceTime(1);
        Assert.Equal("t-help", FocusedClass(r));
        Assert.Equal([true, false], o.EditChanges);
        Assert.Equal([true], o.HelpChanges);

        // ArrowUp switches back to Edit.
        TestKit.ArrowUp(r, help);
        Assert.Equal("open", r.Find(".c-edit").GetAttribute("data-state"));
        Assert.Equal("closed", r.Find(".c-help").GetAttribute("data-state"));
        r.AdvanceTime(1);
        Assert.Equal("t-edit", FocusedClass(r));
    }

    [Fact]
    public void Vertical_menubar_keeps_item_navigation_working_and_switches_with_Left_and_Right()
    {
        var o = new Options();
        using var r = TestRenderer.Render(NewMenubar(o, orientation: "vertical"));
        r.Click(r.Find(".t-file"));
        Assert.Equal("open", r.Find(".c-file").GetAttribute("data-state"));

        // Inside the open menu ArrowUp/ArrowDown still move between items (skipping disabled).
        r.Focus(r.Find(".i-new"));
        TestKit.ArrowDown(r, r.Find(".i-new"));
        Assert.Equal("i-save", FocusedClass(r));
        TestKit.ArrowUp(r, r.Find(".i-save"));
        Assert.Equal("i-new", FocusedClass(r));
        Assert.Equal("open", r.Find(".c-file").GetAttribute("data-state"));

        // ArrowLeft/ArrowRight keep switching menus inside the open menu.
        r.Focus(r.Find(".i-new"));
        TestKit.Press(r, r.Find(".i-new"), "ArrowRight");
        Assert.Equal("closed", r.Find(".c-file").GetAttribute("data-state"));
        Assert.Equal("open", r.Find(".c-edit").GetAttribute("data-state"));
        r.AdvanceTime(1);
        Assert.Equal("i-undo", FocusedClass(r));
    }

    [Fact]
    public void ArrowLeft_and_ArrowRight_move_trigger_focus_skipping_disabled_and_wrapping()
    {
        var o = new Options();
        using var r = TestRenderer.Render(NewMenubar(o));
        var file = r.Find(".t-file");
        r.Focus(file);

        TestKit.Press(r, file, "ArrowRight");
        Assert.Equal("t-edit", FocusedClass(r));
        Assert.Equal("-1", file.GetAttribute("tabindex"));
        Assert.Equal("0", r.Find(".t-edit").GetAttribute("tabindex"));

        // Skips the disabled View trigger.
        TestKit.Press(r, r.Find(".t-edit"), "ArrowRight");
        Assert.Equal("t-help", FocusedClass(r));

        // Wraps to the first trigger.
        TestKit.Press(r, r.Find(".t-help"), "ArrowRight");
        Assert.Equal("t-file", FocusedClass(r));

        // And back the other way, again skipping View.
        TestKit.Press(r, file, "ArrowLeft");
        Assert.Equal("t-help", FocusedClass(r));

        TestKit.Press(r, r.Find(".t-help"), "ArrowLeft");
        Assert.Equal("t-edit", FocusedClass(r));

        Assert.Empty(o.FileChanges);
        Assert.Equal("closed", r.Find(".c-file").GetAttribute("data-state"));
    }

    [Fact]
    public void Home_and_End_move_to_the_first_and_last_enabled_triggers()
    {
        var o = new Options();
        using var r = TestRenderer.Render(NewMenubar(o));
        r.Focus(r.Find(".t-edit"));

        TestKit.End(r, r.Find(".t-edit"));
        Assert.Equal("t-help", FocusedClass(r));

        TestKit.Home(r, r.Find(".t-help"));
        Assert.Equal("t-file", FocusedClass(r));
        Assert.Equal("0", r.Find(".t-file").GetAttribute("tabindex"));
    }

    [Fact]
    public void Without_loop_the_arrow_keys_stop_at_the_ends()
    {
        var o = new Options();
        using var r = TestRenderer.Render(NewMenubar(o, loop: false));
        r.Focus(r.Find(".t-file"));

        TestKit.Press(r, r.Find(".t-file"), "ArrowLeft");
        Assert.Equal("t-file", FocusedClass(r));

        r.Focus(r.Find(".t-help"));
        TestKit.Press(r, r.Find(".t-help"), "ArrowRight");
        Assert.Equal("t-help", FocusedClass(r));
    }

    [Fact]
    public void ArrowDown_opens_on_the_first_item_and_Escape_returns_focus_to_the_trigger()
    {
        var o = new Options();
        using var r = TestRenderer.Render(NewMenubar(o));
        var file = r.Find(".t-file");
        var content = r.Find(".c-file");
        r.Focus(file);

        TestKit.ArrowDown(r, file);

        Assert.Equal("open", content.GetAttribute("data-state"));
        Assert.Equal("", rootExpanded(r));
        Assert.Equal("i-new", FocusedClass(r));
        Assert.Equal([true], o.FileChanges);

        // Dispatching focusin on the item, as the browser would have on the opening focus.
        r.Focus(r.Find(".i-new"));
        r.KeyDown(r.Find(".i-new"), "Escape");

        Assert.Equal("closed", content.GetAttribute("data-state"));
        Assert.Equal([true, false], o.FileChanges);

        // What the browser fires after hidePopover(): focus returns to the trigger.
        r.Dispatch(content, new DomEvent("beforetoggle") { NewState = "closed" });
        Assert.Equal("t-file", FocusedClass(r));
    }

    private static string rootExpanded(TestRenderer r) => r.Find("[data-testid=menubar-root]").GetAttribute("data-expanded") ?? "missing";

    [Fact]
    public void Clicking_a_trigger_opens_when_no_menu_is_open_and_only_one_menu_is_open_at_a_time()
    {
        var o = new Options();
        using var r = TestRenderer.Render(NewMenubar(o));

        r.Click(r.Find(".t-file"));
        Assert.Equal("open", r.Find(".c-file").GetAttribute("data-state"));
        Assert.Equal("closed", r.Find(".c-edit").GetAttribute("data-state"));

        r.Click(r.Find(".t-edit"));
        Assert.Equal("closed", r.Find(".c-file").GetAttribute("data-state"));
        Assert.Equal("open", r.Find(".c-edit").GetAttribute("data-state"));
        Assert.Equal([true, false], o.FileChanges);
        Assert.Equal([true], o.EditChanges);
        Assert.Equal("", r.Find("[data-testid=menubar-root]").GetAttribute("data-expanded"));
        Assert.Null(r.Find("[data-testid=menubar-root]").GetAttribute("data-closed"));

        // Clicking the open trigger closes its menu; none is left open.
        r.Click(r.Find(".t-edit"));
        Assert.Equal("closed", r.Find(".c-edit").GetAttribute("data-state"));
        Assert.Equal([true, false], o.EditChanges);
        Assert.Equal("", r.Find("[data-testid=menubar-root]").GetAttribute("data-closed"));
    }

    [Fact]
    public void Arrowing_from_a_trigger_while_a_menu_is_open_switches_the_open_menu()
    {
        var o = new Options();
        using var r = TestRenderer.Render(NewMenubar(o));

        r.Click(r.Find(".t-file"));
        Assert.Equal("open", r.Find(".c-file").GetAttribute("data-state"));

        // Focus another trigger (in a browser the open menu would still be up) and move right.
        r.Focus(r.Find(".t-edit"));
        TestKit.Press(r, r.Find(".t-edit"), "ArrowRight");

        Assert.Equal("closed", r.Find(".c-file").GetAttribute("data-state"));
        Assert.Equal("open", r.Find(".c-help").GetAttribute("data-state"));

        // The new panel takes focus on mount, then the trigger takes it back on the next tick;
        // the move skipped the disabled View trigger.
        r.AdvanceTime(1);
        Assert.Equal("t-help", FocusedClass(r));
        Assert.Equal([true, false], o.FileChanges);
        Assert.Equal([true], o.HelpChanges);
    }

    [Fact]
    public void ArrowRight_inside_an_open_menu_opens_the_next_menu_on_its_first_item()
    {
        var o = new Options();
        using var r = TestRenderer.Render(NewMenubar(o));
        r.Focus(r.Find(".t-file"));
        TestKit.ArrowDown(r, r.Find(".t-file"));
        Assert.Equal("i-new", FocusedClass(r));

        TestKit.Press(r, r.Find(".i-new"), "ArrowRight");

        Assert.Equal("closed", r.Find(".c-file").GetAttribute("data-state"));
        Assert.Equal("open", r.Find(".c-edit").GetAttribute("data-state"));
        Assert.Equal([true, false], o.FileChanges);
        Assert.Equal([true], o.EditChanges);

        // The focus move to the next menu's first item lands on the next tick.
        r.AdvanceTime(1);
        Assert.Equal("i-undo", FocusedClass(r));

        // And back again with ArrowLeft.
        TestKit.Press(r, r.Find(".i-undo"), "ArrowLeft");
        Assert.Equal("open", r.Find(".c-file").GetAttribute("data-state"));
        Assert.Equal("closed", r.Find(".c-edit").GetAttribute("data-state"));

        r.AdvanceTime(1);
        Assert.Equal("i-new", FocusedClass(r));

        // Wrapping backwards from the first menu lands on the last enabled menu's first item.
        TestKit.Press(r, r.Find(".i-new"), "ArrowLeft");
        Assert.Equal("open", r.Find(".c-help").GetAttribute("data-state"));

        r.AdvanceTime(1);
        Assert.Equal("i-about", FocusedClass(r));
    }

    [Fact]
    public void Selecting_an_item_closes_its_menu()
    {
        var o = new Options();
        using var r = TestRenderer.Render(NewMenubar(o));
        r.Focus(r.Find(".t-file"));
        TestKit.ArrowDown(r, r.Find(".t-file"));

        r.Click(r.Find(".i-save"));

        Assert.Equal(["Save"], o.Selected);
        Assert.Equal("closed", r.Find(".c-file").GetAttribute("data-state"));
        Assert.Equal("closed", r.Find(".c-edit").GetAttribute("data-state"));
        Assert.Equal([true, false], o.FileChanges);
    }

    [Fact]
    public void A_controlled_menu_follows_the_callers_signal_without_reporting_caller_writes()
    {
        var open = new Signal<bool>(false);
        var o = new Options { FileOpen = open };
        using var r = TestRenderer.Render(NewMenubar(o));

        open.Value = true;
        Assert.Equal("open", r.Find(".c-file").GetAttribute("data-state"));
        Assert.Empty(o.FileChanges);

        open.Value = false;
        Assert.Equal("closed", r.Find(".c-file").GetAttribute("data-state"));
        Assert.Empty(o.FileChanges);

        // A user opening reports (and writes the bound signal through the primitive).
        r.Focus(r.Find(".t-file"));
        TestKit.ArrowDown(r, r.Find(".t-file"));
        Assert.True(open.Value);
        Assert.Equal([true], o.FileChanges);
    }

    [Fact]
    public void DefaultValue_opens_that_menu_at_render_without_reporting()
    {
        var o = new Options { RootDefaultValue = "edit" };
        using var r = TestRenderer.Render(NewMenubar(o));

        Assert.Equal("closed", r.Find(".c-file").GetAttribute("data-state"));
        Assert.Equal("open", r.Find(".c-edit").GetAttribute("data-state"));
        Assert.Equal("open", r.Find(".t-edit").GetAttribute("data-state"));
        Assert.Equal("closed", r.Find(".t-file").GetAttribute("data-state"));
        Assert.Equal("open", r.Find("[data-testid=menubar-root]").GetAttribute("data-state"));
        Assert.Equal("", r.Find("[data-testid=menubar-root]").GetAttribute("data-expanded"));
        Assert.Empty(o.RootChanges);
        Assert.Empty(o.FileChanges);
        Assert.Empty(o.EditChanges);
    }

    [Fact]
    public void A_controlled_root_value_initially_opens_the_named_menu()
    {
        var root = new Signal<string?>("help");
        var o = new Options { RootValue = root };
        using var r = TestRenderer.Render(NewMenubar(o));

        Assert.Equal("open", r.Find(".c-help").GetAttribute("data-state"));
        Assert.Equal("closed", r.Find(".c-file").GetAttribute("data-state"));
        Assert.Empty(o.RootChanges);
        Assert.Empty(o.HelpChanges);
    }

    [Fact]
    public void User_changes_report_the_root_value_and_keep_one_menu_open()
    {
        var o = new Options();
        using var r = TestRenderer.Render(NewMenubar(o));

        r.Click(r.Find(".t-file"));
        Assert.Equal(new string?[] { "file" }, o.RootChanges);
        Assert.Equal("open", r.Find(".t-file").GetAttribute("data-state"));
        Assert.Equal("closed", r.Find(".t-edit").GetAttribute("data-state"));
        Assert.Equal("open", r.Find("[data-testid=menubar-root]").GetAttribute("data-state"));

        r.Click(r.Find(".t-edit"));
        Assert.Equal(new string?[] { "file", "edit" }, o.RootChanges);
        Assert.Equal("closed", r.Find(".c-file").GetAttribute("data-state"));
        Assert.Equal("open", r.Find(".c-edit").GetAttribute("data-state"));
        Assert.Equal([true, false], o.FileChanges);
        Assert.Equal([true], o.EditChanges);

        // Closing the last open menu reports null at the root.
        r.Click(r.Find(".t-edit"));
        Assert.Equal(new string?[] { "file", "edit", null }, o.RootChanges);
        Assert.Equal("closed", r.Find(".c-edit").GetAttribute("data-state"));
        Assert.Equal("closed", r.Find("[data-testid=menubar-root]").GetAttribute("data-state"));
        Assert.Equal("", r.Find("[data-testid=menubar-root]").GetAttribute("data-closed"));
        Assert.Equal([true, false], o.EditChanges);
    }

    [Fact]
    public void A_controlled_root_value_is_written_on_user_changes_while_caller_writes_apply_silently()
    {
        var root = new Signal<string?>(null);
        var o = new Options { RootValue = root };
        using var r = TestRenderer.Render(NewMenubar(o));

        // A user opening writes the caller's signal (the primitive's write-through) and reports.
        r.Click(r.Find(".t-file"));
        Assert.Equal("file", root.Value);
        Assert.Equal(new string?[] { "file" }, o.RootChanges);
        Assert.Equal([true], o.FileChanges);

        // A caller write opens the named menu and closes the others without any callback.
        root.Value = "edit";
        Assert.Equal("open", r.Find(".c-edit").GetAttribute("data-state"));
        Assert.Equal("closed", r.Find(".c-file").GetAttribute("data-state"));
        Assert.Equal("open", r.Find(".t-edit").GetAttribute("data-state"));
        Assert.Equal("closed", r.Find(".t-file").GetAttribute("data-state"));
        Assert.Equal(new string?[] { "file" }, o.RootChanges);
        Assert.Equal([true], o.FileChanges);
        Assert.Empty(o.EditChanges);

        root.Value = null;
        Assert.Equal("closed", r.Find(".c-edit").GetAttribute("data-state"));
        Assert.Equal("closed", r.Find("[data-testid=menubar-root]").GetAttribute("data-state"));
        Assert.Equal(new string?[] { "file" }, o.RootChanges);
        Assert.Empty(o.EditChanges);

        // A value naming no menu opens nothing, still silently.
        root.Value = "nope";
        Assert.Equal("closed", r.Find(".c-file").GetAttribute("data-state"));
        Assert.Equal("closed", r.Find(".c-edit").GetAttribute("data-state"));
        Assert.Equal("closed", r.Find(".c-help").GetAttribute("data-state"));
        Assert.Equal(new string?[] { "file" }, o.RootChanges);
    }

    [Fact]
    public void Keyboard_switching_reports_one_root_change_per_switch_and_Escape_clears_it()
    {
        var o = new Options();
        using var r = TestRenderer.Render(NewMenubar(o));
        r.Focus(r.Find(".t-file"));
        TestKit.ArrowDown(r, r.Find(".t-file"));
        Assert.Equal(new string?[] { "file" }, o.RootChanges);
        Assert.Equal("i-new", FocusedClass(r));

        // Switching from inside the menu reports the new value directly (no null in between).
        TestKit.Press(r, r.Find(".i-new"), "ArrowRight");
        Assert.Equal(new string?[] { "file", "edit" }, o.RootChanges);
        r.AdvanceTime(1);
        Assert.Equal("i-undo", FocusedClass(r));

        r.KeyDown(r.Find(".i-undo"), "Escape");
        Assert.Equal(new string?[] { "file", "edit", null }, o.RootChanges);
        Assert.Equal("closed", r.Find(".c-edit").GetAttribute("data-state"));
    }

    [Fact]
    public void Hover_switches_the_open_menu_after_the_delay_and_moves_focus_into_it()
    {
        var o = new Options();
        using var r = TestRenderer.Render(NewMenubar(o));
        r.Click(r.Find(".t-file"));
        Assert.Equal(new string?[] { "file" }, o.RootChanges);

        TestKit.PointerEnter(r, r.Find(".t-edit"));
        r.AdvanceTime(MenubarState.HoverSwitchMs - 1);
        Assert.Equal("open", r.Find(".c-file").GetAttribute("data-state"));
        Assert.Equal("closed", r.Find(".c-edit").GetAttribute("data-state"));

        r.AdvanceTime(1);
        Assert.Equal("closed", r.Find(".c-file").GetAttribute("data-state"));
        Assert.Equal("open", r.Find(".c-edit").GetAttribute("data-state"));
        Assert.Equal("open", r.Find(".t-edit").GetAttribute("data-state"));
        Assert.Equal("closed", r.Find(".t-file").GetAttribute("data-state"));
        Assert.Equal(new string?[] { "file", "edit" }, o.RootChanges);
        Assert.Equal([true, false], o.FileChanges);
        Assert.Equal([true], o.EditChanges);

        // Focus follows into the switched menu's first item, as with the inside-menu arrows.
        r.AdvanceTime(1);
        Assert.Equal("i-undo", FocusedClass(r));

        // A disabled trigger never takes the hover switch, and neither does a touch pointer.
        TestKit.PointerEnter(r, r.Find(".t-view"));
        r.AdvanceTime(MenubarState.HoverSwitchMs + 50);
        Assert.Equal("open", r.Find(".c-edit").GetAttribute("data-state"));

        TestKit.PointerEnter(r, r.Find(".t-help"), "touch");
        r.AdvanceTime(MenubarState.HoverSwitchMs + 50);
        Assert.Equal("open", r.Find(".c-edit").GetAttribute("data-state"));
        Assert.Equal("closed", r.Find(".c-help").GetAttribute("data-state"));
    }

    [Fact]
    public void Hover_does_not_open_anything_while_no_menu_is_open()
    {
        var o = new Options();
        using var r = TestRenderer.Render(NewMenubar(o));

        TestKit.PointerEnter(r, r.Find(".t-edit"));
        r.AdvanceTime(MenubarState.HoverSwitchMs + 900);

        Assert.Equal("closed", r.Find(".c-edit").GetAttribute("data-state"));
        Assert.Equal("closed", r.Find("[data-testid=menubar-root]").GetAttribute("data-state"));
        Assert.Empty(o.RootChanges);
        Assert.Empty(o.EditChanges);
    }

    [Fact]
    public void Leaving_a_trigger_before_the_delay_cancels_the_hover_switch()
    {
        var o = new Options();
        using var r = TestRenderer.Render(NewMenubar(o));
        r.Click(r.Find(".t-file"));

        TestKit.PointerEnter(r, r.Find(".t-edit"));
        TestKit.PointerLeave(r, r.Find(".t-edit"));
        r.AdvanceTime(MenubarState.HoverSwitchMs + 900);

        Assert.Equal("open", r.Find(".c-file").GetAttribute("data-state"));
        Assert.Equal("closed", r.Find(".c-edit").GetAttribute("data-state"));
        Assert.Equal(new string?[] { "file" }, o.RootChanges);
        Assert.Empty(o.EditChanges);

        // Moving back onto the open menu's own trigger cancels a pending switch too.
        TestKit.PointerEnter(r, r.Find(".t-edit"));
        TestKit.PointerEnter(r, r.Find(".t-file"));
        r.AdvanceTime(MenubarState.HoverSwitchMs + 900);

        Assert.Equal("open", r.Find(".c-file").GetAttribute("data-state"));
        Assert.Equal("closed", r.Find(".c-edit").GetAttribute("data-state"));
        Assert.Equal(new string?[] { "file" }, o.RootChanges);
    }

    [Fact]
    public void A_menu_that_starts_open_is_adopted_silently_unless_the_root_value_says_otherwise()
    {
        // Uncontrolled, root naming nothing: the starting-open menu is adopted as the open menu.
        var o = new Options { FileDefaultOpen = true };
        using (var r = TestRenderer.Render(NewMenubar(o)))
        {
            Assert.Equal("open", r.Find(".c-file").GetAttribute("data-state"));
            Assert.Equal("open", r.Find("[data-testid=menubar-root]").GetAttribute("data-state"));
            Assert.Empty(o.RootChanges);
            Assert.Empty(o.FileChanges);

            r.Click(r.Find(".t-edit"));
            Assert.Equal(new string?[] { "edit" }, o.RootChanges);
        }

        // Controlled with null: the root value wins over the menu's own default at registration.
        var o2 = new Options { FileDefaultOpen = true, RootValue = new Signal<string?>(null) };
        using (var r2 = TestRenderer.Render(NewMenubar(o2)))
        {
            Assert.Equal("closed", r2.Find(".c-file").GetAttribute("data-state"));
            Assert.Equal("closed", r2.Find("[data-testid=menubar-root]").GetAttribute("data-state"));
            Assert.Empty(o2.RootChanges);
            Assert.Empty(o2.FileChanges);
        }
    }

    [Fact]
    public void A_menu_without_a_value_gets_a_generated_one()
    {
        var changes = new List<string?>();
        var menubar = new Menubar
        {
            OnValueChange = changes.Add,
            ChildContent = new Slot(() => new Content[]
            {
                new MenubarMenu
                {
                    ChildContent = new Slot(() => new Content[]
                    {
                        new MenubarTrigger
                        {
                            Attributes = [Class("t-one")],
                            ChildContent = new Slot(() => Text("One")),
                        },
                        new MenubarContent
                        {
                            Attributes = [Class("c-one")],
                            ChildContent = new Slot(() => new Content[]
                            {
                                new MenubarItem
                                {
                                    Attributes = [Class("i-one")],
                                    ChildContent = new Slot(() => Text("Only")),
                                },
                            }),
                        },
                    }),
                },
            }),
        };
        using var r = TestRenderer.Render(menubar);

        var generated = r.Find(".t-one").GetAttribute("data-slot-value");
        Assert.False(string.IsNullOrEmpty(generated));
        Assert.Equal(generated, r.Find("[data-slot=menubar-menu]").GetAttribute("data-slot-value"));

        r.Click(r.Find(".t-one"));
        Assert.Equal(new string?[] { generated }, changes);
        Assert.Equal("open", r.Find(".c-one").GetAttribute("data-state"));
    }

    [Fact]
    public void The_callers_attributes_land_on_every_part()
    {
        var menubar = new Menubar
        {
            Attributes = [Attr("data-testid", "the-root")],
            ChildContent = new Slot(() => new Content[]
            {
                new MenubarMenu
                {
                    Attributes = [Attr("data-testid", "the-menu")],
                    ChildContent = new Slot(() => new Content[]
                    {
                        new MenubarTrigger
                        {
                            Attributes = [Attr("data-testid", "the-trigger")],
                            ChildContent = new Slot(() => Text("File")),
                        },
                        new MenubarContent
                        {
                            Attributes = [Attr("data-testid", "the-content")],
                            ChildContent = new Slot(() => new Content[]
                            {
                                new MenubarLabel
                                {
                                    Attributes = [Attr("data-testid", "the-label")],
                                    ChildContent = new Slot(() => Text("File")),
                                },
                                new MenubarGroup
                                {
                                    Attributes = [Attr("data-testid", "the-group"), Attr("aria-label", "File actions")],
                                    ChildContent = new Slot(() => new Content[]
                                    {
                                        new MenubarItem
                                        {
                                            Attributes = [Attr("data-testid", "the-item")],
                                            ChildContent = new Slot(() => new Content[]
                                            {
                                                Text("New"),
                                                new MenubarShortcut
                                                {
                                                    Attributes = [Attr("data-testid", "the-shortcut")],
                                                    ChildContent = new Slot(() => Text("Ctrl+N")),
                                                },
                                            }),
                                        },
                                    }),
                                },
                                new MenubarSeparator { Attributes = [Attr("data-testid", "the-separator")] },
                                new MenubarCheckboxItem
                                {
                                    Attributes = [Attr("data-testid", "the-checkbox-item")],
                                    ChildContent = new Slot(() => new Content[]
                                    {
                                        new MenubarItemIndicator
                                        {
                                            Attributes = [Attr("data-testid", "the-indicator")],
                                            ChildContent = new Slot(() => Text("✓")),
                                        },
                                        Text("Wrap"),
                                    }),
                                },
                                new MenubarRadioGroup
                                {
                                    Value = new Signal<string>("a"),
                                    Attributes = [Attr("data-testid", "the-radio-group"), Attr("aria-label", "Size")],
                                    ChildContent = new Slot(() => new Content[]
                                    {
                                        new MenubarRadioItem
                                        {
                                            Value = "a",
                                            Attributes = [Attr("data-testid", "the-radio-item")],
                                            ChildContent = new Slot(() => Text("A")),
                                        },
                                    }),
                                },
                            }),
                        },
                    }),
                },
            }),
        };

        using var r = TestRenderer.Render(menubar);

        Assert.Equal("menubar", r.Find("[data-testid=the-root]").GetAttribute("data-slot"));
        Assert.Equal("menubar-menu", r.Find("[data-testid=the-menu]").GetAttribute("data-slot"));
        var trigger = r.Find("[data-testid=the-trigger]");
        Assert.Equal("menubar-trigger", trigger.GetAttribute("data-slot"));
        Assert.Equal("0", trigger.GetAttribute("tabindex"));
        var content = r.Find("[data-testid=the-content]");
        Assert.Equal("menubar-content", content.GetAttribute("data-slot"));
        Assert.Equal(content.GetAttribute("id"), trigger.GetAttribute("aria-controls"));
        Assert.Equal("menubar-label", r.Find("[data-testid=the-label]").GetAttribute("data-slot"));
        Assert.Equal("menubar-group", r.Find("[data-testid=the-group]").GetAttribute("data-slot"));
        Assert.Equal("menubar-item", r.Find("[data-testid=the-item]").GetAttribute("data-slot"));
        Assert.Equal("menubar-shortcut", r.Find("[data-testid=the-shortcut]").GetAttribute("data-slot"));
        Assert.Equal("menubar-separator", r.Find("[data-testid=the-separator]").GetAttribute("data-slot"));
        Assert.Equal("menubar-checkbox-item", r.Find("[data-testid=the-checkbox-item]").GetAttribute("data-slot"));
        Assert.Equal("menubar-item-indicator", r.Find("[data-testid=the-indicator]").GetAttribute("data-slot"));
        Assert.Equal("menubar-radio-group", r.Find("[data-testid=the-radio-group]").GetAttribute("data-slot"));
        Assert.Equal("menubar-radio-item", r.Find("[data-testid=the-radio-item]").GetAttribute("data-slot"));
        Assert.Equal("true", r.Find("[data-testid=the-radio-item]").GetAttribute("aria-checked"));
    }

    [Fact]
    public void Parts_outside_a_MenubarMenu_throw_the_context_error()
    {
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new MenubarMenu()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new MenubarTrigger()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new MenubarContent()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new MenubarItem()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new MenubarCheckboxItem()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new MenubarRadioGroup()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new MenubarRadioItem()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new MenubarItemIndicator()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new MenubarLabel()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new MenubarGroup()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new MenubarSeparator()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new MenubarShortcut()));

        // A trigger directly in the menubar (outside any menu) throws too.
        var bare = new Menubar
        {
            ChildContent = new Slot(() => new MenubarTrigger { ChildContent = new Slot(() => Text("File")) }),
        };
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(bare));
    }
}
