using System.Collections.Generic;
using NetWasm.UI;
using NetWasm.UI.Dom;
using NetWasm.UI.Reactive;
using NetWasm.UI.Testing;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents.Tests;

/// <summary>
/// Covers <see cref="DropdownMenu"/> and its parts, which wrap the <c>NwUi.Primitives.Menu</c>
/// primitive: rendering and slots, the trigger's ARIA, click and keyboard opening, arrow/Home/End
/// navigation skipping disabled items, typeahead, Escape and light-dismiss closing with focus
/// restore (in the fake DOM, the browser's Escape/outside-click close arrives as a
/// <c>beforetoggle</c> on the content, as in the primitive's own tests), item selection with and
/// without <c>KeepOpen</c>, checkbox/radio state and indicators, controlled/uncontrolled state,
/// caller attributes on every part, and parts outside the root throwing.
/// </summary>
public class DropdownMenuTests
{
    private sealed class Options
    {
        public Signal<bool>? Open { get; set; }
        public List<bool> OpenChanges { get; } = new();
        public List<string> Selected { get; } = new();
        public bool KeepOpen { get; set; }
        public Signal<bool>? Wrap { get; set; }
        public List<bool> WrapChanges { get; } = new();
        public Signal<string>? Size { get; set; }
        public List<string> SizeChanges { get; } = new();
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

    private static DropdownMenu NewMenu(Options o, bool defaultOpen = false) => new()
    {
        Open = o.Open,
        DefaultOpen = defaultOpen,
        OnOpenChange = o.OpenChanges.Add,
        Attributes = [Attr("data-testid", "menu-root")],
        ChildContent = new Slot(() => new Content[]
        {
            new DropdownMenuTrigger { Attributes = [Class("trigger")], ChildContent = new Slot(() => Text("Actions")) },
            new DropdownMenuContent
            {
                Attributes = [Class("content")],
                ChildContent = new Slot(() => new Content[]
                {
                    new DropdownMenuLabel { Attributes = [Class("label")], ChildContent = new Slot(() => Text("File")) },
                    Item("new", "New", o),
                    Item("open", "Open", o, disabled: true),
                    new DropdownMenuGroup
                    {
                        Attributes = [Class("group1")],
                        ChildContent = new Slot(() => new Content[]
                        {
                            new DropdownMenuItem
                            {
                                TextValue = "Save",
                                OnSelect = e =>
                                {
                                    o.Selected.Add("save");
                                    e.KeepOpen = o.KeepOpen;
                                },
                                Attributes = [Class("save")],
                                ChildContent = new Slot(() => new Content[]
                                {
                                    Text("Save"),
                                    new DropdownMenuShortcut
                                    {
                                        Attributes = [Class("shortcut")],
                                        ChildContent = new Slot(() => Text("Ctrl+S")),
                                    },
                                }),
                            },
                        }),
                    },
                    Item("share", "Share", o),
                    new DropdownMenuSeparator { Attributes = [Class("sep")] },
                    new DropdownMenuCheckboxItem
                    {
                        Checked = o.Wrap,
                        OnCheckedChange = o.WrapChanges.Add,
                        OnSelect = e => e.KeepOpen = o.KeepOpen,
                        TextValue = "Wrap",
                        Attributes = [Class("wrap")],
                        ChildContent = new Slot(() => new Content[]
                        {
                            new DropdownMenuItemIndicator { Attributes = [Class("check")], ChildContent = new Slot(() => Text("✓")) },
                            Text("Wrap lines"),
                        }),
                    },
                    new DropdownMenuRadioGroup
                    {
                        Value = o.Size,
                        DefaultValue = "small",
                        OnValueChange = o.SizeChanges.Add,
                        Attributes = [Class("sizegroup"), Attr("aria-label", "Size")],
                        ChildContent = new Slot(() => new Content[]
                        {
                            new DropdownMenuRadioItem { Value = "small", TextValue = "Small", Attributes = [Class("small")], ChildContent = new Slot(() => Text("Small")) },
                            new DropdownMenuRadioItem { Value = "large", TextValue = "Large", Attributes = [Class("large")], ChildContent = new Slot(() => Text("Large")) },
                        }),
                    },
                }),
            },
        }),
    };

    private static string? FocusedClass(TestRenderer r) => r.Focused?.GetAttribute("class");

    [Fact]
    public void Renders_the_menu_button_pattern_with_every_part()
    {
        var o = new Options();
        using var r = TestRenderer.Render(NewMenu(o));
        var trigger = r.Find("button[data-slot=dropdown-menu-trigger]");
        var content = r.Find("[data-slot=dropdown-menu-content]");
        var root = r.Find("[data-testid=menu-root]");

        Assert.Equal("dropdown-menu", root.GetAttribute("data-slot"));
        Assert.Equal("closed", root.GetAttribute("data-state"));
        Assert.Equal("Actions", trigger.Text);
        Assert.Equal("button", trigger.GetAttribute("type"));
        Assert.Equal("menu", trigger.GetAttribute("aria-haspopup"));
        Assert.Equal("false", trigger.GetAttribute("aria-expanded"));
        Assert.Equal("closed", trigger.GetAttribute("data-state"));
        Assert.Equal(content.GetAttribute("id"), trigger.GetAttribute("aria-controls"));
        Assert.Equal(content.GetAttribute("id"), trigger.GetAttribute("popovertarget"));

        Assert.Equal("menu", content.GetAttribute("role"));
        Assert.Equal("auto", content.GetAttribute("popover"));
        Assert.Equal(trigger.GetAttribute("id"), content.GetAttribute("aria-labelledby"));
        Assert.Equal("closed", content.GetAttribute("data-state"));
        Assert.Equal("bottom", content.GetAttribute("data-side"));
        Assert.Equal("start", content.GetAttribute("data-align"));

        Assert.Equal("menuitem", r.Find(".new").GetAttribute("role"));
        Assert.Equal("dropdown-menu-item", r.Find(".new").GetAttribute("data-slot"));
        Assert.Equal("true", r.Find(".open").GetAttribute("aria-disabled"));
        Assert.Equal("", r.Find(".open").GetAttribute("data-disabled"));
        Assert.Null(r.Find(".new").GetAttribute("aria-disabled"));

        Assert.Equal("File", r.Find(".label").Text);
        Assert.Equal("dropdown-menu-label", r.Find(".label").GetAttribute("data-slot"));
        Assert.Null(r.Find(".label").GetAttribute("role"));
        Assert.Equal("group", r.Find(".group1").GetAttribute("role"));
        Assert.Equal("dropdown-menu-group", r.Find(".group1").GetAttribute("data-slot"));
        Assert.Equal("separator", r.Find(".sep").GetAttribute("role"));
        Assert.Equal("dropdown-menu-separator", r.Find(".sep").GetAttribute("data-slot"));

        var shortcut = r.Find(".shortcut");
        Assert.True(shortcut.Tag == "span" || shortcut.Tag == "SPAN", shortcut.Tag);
        Assert.Equal("dropdown-menu-shortcut", shortcut.GetAttribute("data-slot"));
        Assert.Equal("true", shortcut.GetAttribute("aria-hidden"));
        Assert.Equal("Ctrl+S", shortcut.Text);

        var wrap = r.Find(".wrap");
        Assert.Equal("menuitemcheckbox", wrap.GetAttribute("role"));
        Assert.Equal("dropdown-menu-checkbox-item", wrap.GetAttribute("data-slot"));
        Assert.Equal("false", wrap.GetAttribute("aria-checked"));
        Assert.Equal("unchecked", wrap.GetAttribute("data-state"));
        Assert.Equal("dropdown-menu-item-indicator", r.Find(".check").GetAttribute("data-slot"));
        Assert.Equal("true", r.Find(".check").GetAttribute("aria-hidden"));
        Assert.NotNull(r.Find(".check").GetAttribute("hidden"));

        Assert.Equal("group", r.Find(".sizegroup").GetAttribute("role"));
        Assert.Equal("dropdown-menu-radio-group", r.Find(".sizegroup").GetAttribute("data-slot"));
        Assert.Equal("menuitemradio", r.Find(".small").GetAttribute("role"));
        Assert.Equal("dropdown-menu-radio-item", r.Find(".small").GetAttribute("data-slot"));
        Assert.Equal("true", r.Find(".small").GetAttribute("aria-checked"));
        Assert.Equal("checked", r.Find(".small").GetAttribute("data-state"));
        Assert.Equal("false", r.Find(".large").GetAttribute("aria-checked"));
    }

    [Fact]
    public void Clicking_the_trigger_opens_on_the_first_item_and_toggles_closed()
    {
        var o = new Options();
        using var r = TestRenderer.Render(NewMenu(o));
        var trigger = r.Find(".trigger");
        var content = r.Find(".content");

        // A click with no pointerdown before it (keyboard Enter/Space in a browser) opens on the first item.
        r.Click(trigger);

        Assert.Equal("true", trigger.GetAttribute("aria-expanded"));
        Assert.Equal("open", content.GetAttribute("data-state"));
        Assert.Equal("open", r.Find("[data-testid=menu-root]").GetAttribute("data-state"));
        Assert.Equal("new", FocusedClass(r));
        Assert.Equal("0", r.Find(".new").GetAttribute("tabindex"));
        Assert.Equal("", r.Find(".new").GetAttribute("data-highlighted"));
        Assert.Equal([true], o.OpenChanges);

        r.Click(trigger);

        Assert.Equal("false", trigger.GetAttribute("aria-expanded"));
        Assert.Equal("closed", content.GetAttribute("data-state"));
        Assert.Equal([true, false], o.OpenChanges);
    }

    [Fact]
    public void A_pointer_open_focuses_the_menu_itself()
    {
        var o = new Options();
        using var r = TestRenderer.Render(NewMenu(o));
        var trigger = r.Find(".trigger");

        r.Dispatch(trigger, new DomEvent("pointerdown") { PointerType = "mouse" });
        r.Click(trigger);

        Assert.Equal("open", r.Find(".content").GetAttribute("data-state"));
        Assert.Equal("content", FocusedClass(r));
        Assert.Empty(r.FindAll("[data-highlighted]"));

        // The first arrow key goes to the first item.
        r.KeyDown(r.Find(".content"), "ArrowDown");
        Assert.Equal("new", FocusedClass(r));
    }

    [Fact]
    public void ArrowDown_and_ArrowUp_on_the_trigger_open_on_the_first_and_last_item()
    {
        var o = new Options();
        using var r = TestRenderer.Render(NewMenu(o));
        var trigger = r.Find(".trigger");

        r.KeyDown(trigger, "ArrowUp");

        Assert.Equal("open", r.Find(".content").GetAttribute("data-state"));
        Assert.Equal("large", FocusedClass(r));

        r.KeyDown(trigger, "ArrowDown");

        Assert.Equal("open", r.Find(".content").GetAttribute("data-state"));
        Assert.Equal("new", FocusedClass(r));
    }

    [Fact]
    public void Arrow_keys_Home_and_End_move_between_items_wrapping_and_skipping_disabled_ones()
    {
        var o = new Options();
        using var r = TestRenderer.Render(NewMenu(o));
        r.Click(r.Find(".trigger"));

        r.KeyDown(r.Find(".new"), "ArrowDown");
        Assert.Equal("save", FocusedClass(r)); // skips the disabled "Open"
        Assert.Equal("0", r.Find(".save").GetAttribute("tabindex"));
        Assert.Equal("", r.Find(".save").GetAttribute("data-highlighted"));

        r.KeyDown(r.Find(".save"), "ArrowUp");
        Assert.Equal("new", FocusedClass(r));

        r.KeyDown(r.Find(".new"), "ArrowUp");
        Assert.Equal("large", FocusedClass(r)); // wraps to the last enabled item

        r.KeyDown(r.Find(".large"), "ArrowDown");
        Assert.Equal("new", FocusedClass(r)); // wraps to the first

        r.KeyDown(r.Find(".new"), "End");
        Assert.Equal("large", FocusedClass(r));

        r.KeyDown(r.Find(".large"), "Home");
        Assert.Equal("new", FocusedClass(r));
        Assert.Equal("open", r.Find(".content").GetAttribute("data-state"));
    }

    [Fact]
    public void Typing_moves_to_the_next_item_whose_text_value_matches()
    {
        var o = new Options();
        using var r = TestRenderer.Render(NewMenu(o));
        var content = r.Find(".content");
        r.Click(r.Find(".trigger"));

        // "Open" is disabled, so nothing matches and the focus stays.
        r.KeyDown(content, "o");
        Assert.Equal("new", FocusedClass(r));

        // Reopen so the typeahead buffer starts over (the primitive test does the same).
        r.KeyDown(content, "Escape");
        r.Click(r.Find(".trigger"));

        r.KeyDown(content, "s");
        Assert.Equal("save", FocusedClass(r));

        // The same letter again cycles through the "s" items.
        r.KeyDown(content, "s");
        Assert.Equal("share", FocusedClass(r));

        r.KeyDown(content, "s");
        Assert.Equal("small", FocusedClass(r));

        // Shortcuts are not typeahead.
        r.KeyDown(content, "w", EventModifiers.Ctrl);
        Assert.Equal("small", FocusedClass(r));
    }

    [Fact]
    public void Enter_and_click_select_an_item_and_close_the_menu()
    {
        var o = new Options();
        using var r = TestRenderer.Render(NewMenu(o));
        r.Click(r.Find(".trigger"));
        r.KeyDown(r.Find(".new"), "ArrowDown");

        r.KeyDown(r.Find(".save"), "Enter");

        Assert.Equal(["save"], o.Selected);
        Assert.Equal("closed", r.Find(".content").GetAttribute("data-state"));
        Assert.Equal([true, false], o.OpenChanges);

        r.Click(r.Find(".trigger"));
        r.Click(r.Find(".share"));

        Assert.Equal(["save", "share"], o.Selected);
        Assert.Equal("closed", r.Find(".content").GetAttribute("data-state"));
    }

    [Fact]
    public void OnSelect_can_keep_the_menu_open()
    {
        var o = new Options { KeepOpen = true };
        using var r = TestRenderer.Render(NewMenu(o));
        r.Click(r.Find(".trigger"));

        r.KeyDown(r.Find(".new"), "Enter");

        Assert.Equal(["new"], o.Selected);
        Assert.Equal("open", r.Find(".content").GetAttribute("data-state"));
        Assert.Equal([true], o.OpenChanges);
    }

    [Fact]
    public void A_disabled_item_cannot_be_selected()
    {
        var o = new Options();
        using var r = TestRenderer.Render(NewMenu(o));
        r.Click(r.Find(".trigger"));

        r.Click(r.Find(".open"));

        Assert.Empty(o.Selected);
        Assert.Equal("open", r.Find(".content").GetAttribute("data-state"));
    }

    [Fact]
    public void Escape_closes_and_returns_focus_to_the_trigger()
    {
        var o = new Options();
        using var r = TestRenderer.Render(NewMenu(o));
        var content = r.Find(".content");
        r.Click(r.Find(".trigger"));
        r.Focus(r.Find(".new"));

        r.KeyDown(r.Find(".new"), "Escape");

        Assert.Equal("closed", content.GetAttribute("data-state"));
        Assert.Equal("false", r.Find(".trigger").GetAttribute("aria-expanded"));
        Assert.Equal([true, false], o.OpenChanges);

        // What the browser fires after hidePopover().
        r.Dispatch(content, new DomEvent("beforetoggle") { NewState = "closed" });
        Assert.Equal("trigger", FocusedClass(r));
        Assert.Empty(r.FindAll("[data-highlighted]"));
    }

    [Fact]
    public void A_light_dismiss_outside_click_closes_and_reports()
    {
        var o = new Options();
        using var r = TestRenderer.Render(NewMenu(o));
        var content = r.Find(".content");
        r.Click(r.Find(".trigger"));

        // The fake DOM has no light dismiss of its own: the browser's close on an outside
        // click arrives as beforetoggle on the content (as in the primitive's tests).
        r.Dispatch(content, new DomEvent("beforetoggle") { NewState = "closed" });

        Assert.Equal("false", r.Find(".trigger").GetAttribute("aria-expanded"));
        Assert.Equal("closed", content.GetAttribute("data-state"));
        Assert.Equal([true, false], o.OpenChanges);
    }

    [Fact]
    public void A_checkbox_item_toggles_shows_its_indicator_and_closes()
    {
        var o = new Options();
        {
            using var r = TestRenderer.Render(NewMenu(o));
            r.Click(r.Find(".trigger"));

            r.Click(r.Find(".wrap"));

            Assert.Equal("true", r.Find(".wrap").GetAttribute("aria-checked"));
            Assert.Equal("checked", r.Find(".wrap").GetAttribute("data-state"));
            Assert.Null(r.Find(".check").GetAttribute("hidden"));
            Assert.Equal("checked", r.Find(".check").GetAttribute("data-state"));
            Assert.Equal([true], o.WrapChanges);
            Assert.Equal("closed", r.Find(".content").GetAttribute("data-state"));
        }

        // With KeepOpen the menu stays open for a second toggle.
        var o2 = new Options { KeepOpen = true };
        using var r2 = TestRenderer.Render(NewMenu(o2));
        r2.Click(r2.Find(".trigger"));
        r2.Click(r2.Find(".wrap"));

        Assert.Equal("true", r2.Find(".wrap").GetAttribute("aria-checked"));
        Assert.Equal("open", r2.Find(".content").GetAttribute("data-state"));
        Assert.Equal([true], o2.OpenChanges);
    }

    [Fact]
    public void A_controlled_checkbox_item_follows_the_callers_signal_without_reporting_it()
    {
        var wrapSignal = new Signal<bool>(true);
        var o = new Options { Wrap = wrapSignal };
        using var r = TestRenderer.Render(NewMenu(o));
        Assert.Equal("true", r.Find(".wrap").GetAttribute("aria-checked"));
        Assert.Null(r.Find(".check").GetAttribute("hidden"));

        wrapSignal.Value = false;

        Assert.Equal("false", r.Find(".wrap").GetAttribute("aria-checked"));
        Assert.NotNull(r.Find(".check").GetAttribute("hidden"));
        Assert.Empty(o.WrapChanges);

        r.Click(r.Find(".trigger"));
        r.Click(r.Find(".wrap"));

        Assert.True(wrapSignal.Value);
        Assert.Equal([true], o.WrapChanges);
    }

    [Fact]
    public void A_radio_item_checks_its_value_in_the_group_and_closes()
    {
        var size = new Signal<string>("small");
        var o = new Options { Size = size };
        using var r = TestRenderer.Render(NewMenu(o));
        r.Click(r.Find(".trigger"));

        r.Click(r.Find(".large"));

        Assert.Equal("large", size.Value);
        Assert.Equal("true", r.Find(".large").GetAttribute("aria-checked"));
        Assert.Equal("checked", r.Find(".large").GetAttribute("data-state"));
        Assert.Equal("false", r.Find(".small").GetAttribute("aria-checked"));
        Assert.Equal(["large"], o.SizeChanges);
        Assert.Equal("closed", r.Find(".content").GetAttribute("data-state"));

        // Checking the checked item again is no change.
        r.Click(r.Find(".trigger"));
        r.Click(r.Find(".large"));
        Assert.Equal(["large"], o.SizeChanges);

        // A caller write follows without reporting.
        size.Value = "small";
        Assert.Equal("true", r.Find(".small").GetAttribute("aria-checked"));
        Assert.Equal(["large"], o.SizeChanges);
    }

    [Fact]
    public void A_controlled_menu_follows_the_callers_signal_without_reporting_caller_writes()
    {
        var open = new Signal<bool>(false);
        var o = new Options { Open = open };
        using var r = TestRenderer.Render(NewMenu(o));
        var trigger = r.Find(".trigger");
        var content = r.Find(".content");

        open.Value = true;
        Assert.Equal("open", content.GetAttribute("data-state"));
        Assert.Equal("true", trigger.GetAttribute("aria-expanded"));
        Assert.Equal("content", FocusedClass(r));

        open.Value = false;
        Assert.Equal("closed", content.GetAttribute("data-state"));
        Assert.Empty(r.FindAll("[data-highlighted]"));
        Assert.Empty(o.OpenChanges);

        // The browser's beforetoggle after the caller closed it is not a dismissal.
        r.Dispatch(content, new DomEvent("beforetoggle") { NewState = "closed" });
        Assert.Empty(o.OpenChanges);

        // A user change reports (and writes the bound signal through the primitive).
        r.Click(trigger);
        Assert.True(open.Value);
        Assert.Equal([true], o.OpenChanges);
    }

    [Fact]
    public void An_uncontrolled_menu_starts_from_DefaultOpen()
    {
        var o = new Options();
        using var r = TestRenderer.Render(NewMenu(o, defaultOpen: true));

        Assert.Equal("open", r.Find(".content").GetAttribute("data-state"));
        Assert.Empty(o.OpenChanges);

        r.KeyDown(r.Find("[data-slot=dropdown-menu-content]"), "Escape");
        Assert.Equal("closed", r.Find(".content").GetAttribute("data-state"));
        Assert.Equal([false], o.OpenChanges);
    }

    [Fact]
    public void The_callers_attributes_land_on_every_part()
    {
        var menu = new DropdownMenu
        {
            Attributes = [Attr("data-testid", "the-root")],
            ChildContent = new Slot(() => new Content[]
            {
                new DropdownMenuTrigger
                {
                    Attributes = [Attr("data-testid", "the-trigger")],
                    ChildContent = new Slot(() => Text("Open")),
                },
                new DropdownMenuContent
                {
                    Attributes = [Attr("data-testid", "the-content")],
                    ChildContent = new Slot(() => new Content[]
                    {
                        new DropdownMenuLabel
                        {
                            Attributes = [Attr("data-testid", "the-label")],
                            ChildContent = new Slot(() => Text("File")),
                        },
                        new DropdownMenuGroup
                        {
                            Attributes = [Attr("data-testid", "the-group"), Attr("aria-label", "File actions")],
                            ChildContent = new Slot(() => new Content[]
                            {
                                new DropdownMenuItem
                                {
                                    Attributes = [Attr("data-testid", "the-item")],
                                    ChildContent = new Slot(() => new Content[]
                                    {
                                        Text("New"),
                                        new DropdownMenuShortcut
                                        {
                                            Attributes = [Attr("data-testid", "the-shortcut")],
                                            ChildContent = new Slot(() => Text("Ctrl+N")),
                                        },
                                    }),
                                },
                            }),
                        },
                        new DropdownMenuSeparator { Attributes = [Attr("data-testid", "the-separator")] },
                        new DropdownMenuCheckboxItem
                        {
                            Attributes = [Attr("data-testid", "the-checkbox-item")],
                            ChildContent = new Slot(() => new Content[]
                            {
                                new DropdownMenuItemIndicator
                                {
                                    Attributes = [Attr("data-testid", "the-indicator")],
                                    ChildContent = new Slot(() => Text("✓")),
                                },
                                Text("Wrap"),
                            }),
                        },
                        new DropdownMenuRadioGroup
                        {
                            Value = new Signal<string>("a"),
                            Attributes = [Attr("data-testid", "the-radio-group"), Attr("aria-label", "Size")],
                            ChildContent = new Slot(() => new Content[]
                            {
                                new DropdownMenuRadioItem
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
        };

        using var r = TestRenderer.Render(menu);

        Assert.Equal("dropdown-menu", r.Find("[data-testid=the-root]").GetAttribute("data-slot"));
        Assert.Equal("dropdown-menu-trigger", r.Find("[data-testid=the-trigger]").GetAttribute("data-slot"));
        var content = r.Find("[data-testid=the-content]");
        Assert.Equal("dropdown-menu-content", content.GetAttribute("data-slot"));
        Assert.Equal(content.GetAttribute("id"), r.Find("[data-testid=the-trigger]").GetAttribute("aria-controls"));
        Assert.Equal("dropdown-menu-label", r.Find("[data-testid=the-label]").GetAttribute("data-slot"));
        Assert.Equal("dropdown-menu-group", r.Find("[data-testid=the-group]").GetAttribute("data-slot"));
        Assert.Equal("File actions", r.Find("[data-testid=the-group]").GetAttribute("aria-label"));
        Assert.Equal("dropdown-menu-item", r.Find("[data-testid=the-item]").GetAttribute("data-slot"));
        Assert.Equal("dropdown-menu-shortcut", r.Find("[data-testid=the-shortcut]").GetAttribute("data-slot"));
        Assert.Equal("dropdown-menu-separator", r.Find("[data-testid=the-separator]").GetAttribute("data-slot"));
        Assert.Equal("dropdown-menu-checkbox-item", r.Find("[data-testid=the-checkbox-item]").GetAttribute("data-slot"));
        Assert.Equal("dropdown-menu-item-indicator", r.Find("[data-testid=the-indicator]").GetAttribute("data-slot"));
        Assert.Equal("dropdown-menu-radio-group", r.Find("[data-testid=the-radio-group]").GetAttribute("data-slot"));
        Assert.Equal("dropdown-menu-radio-item", r.Find("[data-testid=the-radio-item]").GetAttribute("data-slot"));
        // The parts' own wiring survives the caller's attributes.
        Assert.Equal("menu", r.Find("[data-testid=the-trigger]").GetAttribute("aria-haspopup"));
        Assert.Equal("true", r.Find("[data-testid=the-radio-item]").GetAttribute("aria-checked"));
    }

    [Fact]
    public void Parts_outside_a_DropdownMenu_throw_the_context_error()
    {
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new DropdownMenuTrigger()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new DropdownMenuContent()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new DropdownMenuItem()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new DropdownMenuCheckboxItem()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new DropdownMenuRadioGroup()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new DropdownMenuRadioItem()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new DropdownMenuItemIndicator()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new DropdownMenuLabel()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new DropdownMenuGroup()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new DropdownMenuSeparator()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new DropdownMenuShortcut()));
    }
}
