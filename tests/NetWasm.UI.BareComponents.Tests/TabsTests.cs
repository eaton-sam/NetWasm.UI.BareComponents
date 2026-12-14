using System.Collections.Generic;
using NetWasm.UI;
using NetWasm.UI.Reactive;
using NetWasm.UI.Testing;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents.Tests;

/// <summary>
/// Covers <see cref="Tabs"/> and its parts, which wrap the <c>NwUi.Primitives.Tabs</c> primitive:
/// rendering with slots and roving tabindex, tab/panel ARIA wiring (<c>aria-controls</c> /
/// <c>aria-labelledby</c>, <c>hidden</c>, <c>aria-selected</c>), clicking and the arrow/Home/End
/// keyboard path through the primitive (automatic activation, wrapping, disabled skipping,
/// vertical axis), controlled/uncontrolled value (callback only for user changes), disabled
/// tabs, caller attributes on every part, and parts outside the root throwing.
/// </summary>
public class TabsTests
{
    private static Tab MakeTab(string value, string text, bool disabled = false, Content[]? attributes = null) => new()
    {
        Value = value,
        Disabled = disabled,
        Attributes = attributes ?? [],
        ChildContent = new Slot(() => Text(text)),
    };

    private static TabPanel MakePanel(string value, string text, Content[]? attributes = null) => new()
    {
        Value = value,
        Attributes = attributes ?? [],
        ChildContent = new Slot(() => Text(text)),
    };

    private static Tabs StandardTabs(
        List<string>? changes = null,
        Signal<string>? value = null,
        string defaultValue = "",
        bool vertical = false,
        string? dir = null,
        bool firstDisabled = false,
        bool secondDisabled = false,
        Content[]? rootAttributes = null,
        Content[]? listAttributes = null,
        Content[]? tabAttributes = null,
        Content[]? panelAttributes = null) => new()
    {
        Value = value,
        DefaultValue = defaultValue,
        Vertical = vertical,
        Dir = dir,
        OnValueChange = changes is null ? null : changes.Add,
        Attributes = rootAttributes ?? [Attr("data-testid", "tabs-root")],
        ChildContent = new Slot(() => new Content[]
        {
            new TabList
            {
                Attributes = listAttributes ?? [],
                ChildContent = new Slot(() => new Content[]
                {
                    MakeTab("one", "One", disabled: firstDisabled, attributes: tabAttributes),
                    MakeTab("two", "Two", disabled: secondDisabled, attributes: tabAttributes),
                    MakeTab("three", "Three", attributes: tabAttributes),
                }),
            },
            MakePanel("one", "Body 1", panelAttributes),
            MakePanel("two", "Body 2", panelAttributes),
            MakePanel("three", "Body 3", panelAttributes),
        }),
    };

    private static void AssertTab(TestElement tab, bool selected, bool tabStop)
    {
        Assert.Equal(selected ? "true" : "false", tab.GetAttribute("aria-selected"));
        Assert.Equal(selected ? "active" : "inactive", tab.GetAttribute("data-state"));
        Assert.Equal(tabStop ? "0" : "-1", tab.GetAttribute("tabindex"));
    }

    [Fact]
    public void Renders_root_list_tabs_and_panels_linked_with_slots_and_the_first_tab_selected()
    {
        using var r = TestRenderer.Render(StandardTabs());

        var root = r.Find("[data-testid=tabs-root]");
        Assert.Equal("tabs", root.GetAttribute("data-slot"));
        Assert.Equal("horizontal", root.GetAttribute("data-orientation"));

        var list = r.Find("[data-slot=tabs-list]");
        Assert.Equal("div", list.Tag);
        Assert.Equal("tablist", list.GetAttribute("role"));
        Assert.Equal("horizontal", list.GetAttribute("aria-orientation"));

        var tabs = r.FindAll("[data-slot=tabs-trigger]");
        Assert.Equal(3, tabs.Count);
        Assert.Equal(new[] { "one", "two", "three" },
            new[] { tabs[0].GetAttribute("data-slot-value"), tabs[1].GetAttribute("data-slot-value"), tabs[2].GetAttribute("data-slot-value") });
        foreach (var tab in tabs)
        {
            Assert.Equal("button", tab.GetAttribute("type"));
            Assert.Equal("tab", tab.GetAttribute("role"));
            Assert.False(tab.HasAttribute("data-disabled"));
        }

        AssertTab(tabs[0], selected: true, tabStop: true);
        AssertTab(tabs[1], selected: false, tabStop: false);
        AssertTab(tabs[2], selected: false, tabStop: false);

        var panels = r.FindAll("[data-slot=tabs-content]");
        Assert.Equal(3, panels.Count);
        for (var i = 0; i < tabs.Count; i++)
        {
            Assert.Equal("tabpanel", panels[i].GetAttribute("role"));
            Assert.Equal(panels[i].GetAttribute("id"), tabs[i].GetAttribute("aria-controls"));
            Assert.Equal(tabs[i].GetAttribute("id"), panels[i].GetAttribute("aria-labelledby"));
            Assert.Equal(i == 0 ? "active" : "inactive", panels[i].GetAttribute("data-state"));
            Assert.Equal(i == 0, !panels[i].HasAttribute("hidden"));
        }

        Assert.Equal("Body 1", panels[0].Text);
    }

    [Fact]
    public void DefaultValue_selects_that_tab_without_reporting_a_change()
    {
        var changes = new List<string>();
        using var r = TestRenderer.Render(StandardTabs(changes, defaultValue: "two"));

        var tabs = r.FindAll("[data-slot=tabs-trigger]");
        AssertTab(tabs[1], selected: true, tabStop: true);
        Assert.False(r.FindAll("[data-slot=tabs-content]")[1].HasAttribute("hidden"));
        Assert.Empty(changes);
    }

    [Fact]
    public void An_empty_default_selects_the_first_enabled_tab()
    {
        using var r = TestRenderer.Render(StandardTabs(firstDisabled: true));
        var tabs = r.FindAll("[data-slot=tabs-trigger]");

        Assert.True(tabs[0].HasAttribute("disabled"));
        Assert.True(tabs[0].HasAttribute("data-disabled"));
        AssertTab(tabs[0], selected: false, tabStop: false);
        AssertTab(tabs[1], selected: true, tabStop: true);
        Assert.False(r.FindAll("[data-slot=tabs-content]")[1].HasAttribute("hidden"));
    }

    [Fact]
    public void Rtl_reverses_the_horizontal_arrow_keys_and_renders_dir_on_the_root()
    {
        using var r = TestRenderer.Render(StandardTabs(dir: "rtl"));
        var tabs = r.FindAll("[data-slot=tabs-trigger]");

        Assert.Equal("rtl", r.Find("[data-testid=tabs-root]").GetAttribute("dir"));

        r.Focus(tabs[0]);
        TestKit.Press(r, tabs[0], "ArrowLeft");
        AssertTab(tabs[1], selected: true, tabStop: true);
        TestKit.AssertFocused(r, tabs[1]);

        TestKit.Press(r, tabs[1], "ArrowRight");
        AssertTab(tabs[0], selected: true, tabStop: true);
        TestKit.AssertFocused(r, tabs[0]);
    }

    [Fact]
    public void Clicking_a_tab_selects_it_and_reports_once()
    {
        var changes = new List<string>();
        using var r = TestRenderer.Render(StandardTabs(changes));
        var tabs = r.FindAll("[data-slot=tabs-trigger]");
        var panels = r.FindAll("[data-slot=tabs-content]");

        r.Click(tabs[2]);

        AssertTab(tabs[2], selected: true, tabStop: true);
        AssertTab(tabs[0], selected: false, tabStop: false);
        Assert.False(panels[2].HasAttribute("hidden"));
        Assert.True(panels[0].HasAttribute("hidden"));
        Assert.Equal(["three"], changes);

        // Clicking the selected tab again changes nothing and reports nothing.
        r.Click(tabs[2]);
        Assert.Equal(["three"], changes);
    }

    [Fact]
    public void Controlled_tabs_follow_the_callers_signal_without_reporting_caller_writes()
    {
        var changes = new List<string>();
        var value = new Signal<string>("one");
        using var r = TestRenderer.Render(StandardTabs(changes, value));
        var tabs = r.FindAll("[data-slot=tabs-trigger]");

        value.Value = "three";
        AssertTab(tabs[2], selected: true, tabStop: true);
        Assert.Empty(changes);

        // A user change reports (and writes the bound signal).
        r.Click(tabs[0]);
        Assert.Equal("one", value.Value);
        Assert.Equal(["one"], changes);
    }

    [Fact]
    public void Arrow_keys_home_and_end_move_selection_and_focus_wrapping_around()
    {
        var changes = new List<string>();
        using var r = TestRenderer.Render(StandardTabs(changes));
        var tabs = r.FindAll("[data-slot=tabs-trigger]");

        r.Focus(tabs[0]);
        TestKit.Press(r, tabs[0], "ArrowRight");
        AssertTab(tabs[1], selected: true, tabStop: true);
        TestKit.AssertFocused(r, tabs[1]);

        TestKit.Press(r, tabs[1], "ArrowRight");
        AssertTab(tabs[2], selected: true, tabStop: true);
        TestKit.AssertFocused(r, tabs[2]);

        // Wraps past the end.
        TestKit.Press(r, tabs[2], "ArrowRight");
        AssertTab(tabs[0], selected: true, tabStop: true);
        TestKit.AssertFocused(r, tabs[0]);

        TestKit.Press(r, tabs[0], "ArrowLeft");
        AssertTab(tabs[2], selected: true, tabStop: true);
        TestKit.AssertFocused(r, tabs[2]);

        // Home/End jump to the ends.
        TestKit.Home(r, tabs[2]);
        AssertTab(tabs[0], selected: true, tabStop: true);
        TestKit.AssertFocused(r, tabs[0]);

        TestKit.End(r, tabs[0]);
        AssertTab(tabs[2], selected: true, tabStop: true);
        TestKit.AssertFocused(r, tabs[2]);

        Assert.Equal(["two", "three", "one", "three", "one", "three"], changes);
    }

    [Fact]
    public void Vertical_tabs_use_up_and_down_arrows_and_publish_vertical_orientation()
    {
        var changes = new List<string>();
        using var r = TestRenderer.Render(StandardTabs(changes, vertical: true));
        var tabs = r.FindAll("[data-slot=tabs-trigger]");

        Assert.Equal("vertical", r.Find("[data-testid=tabs-root]").GetAttribute("data-orientation"));
        Assert.Equal("vertical", r.Find("[data-slot=tabs-list]").GetAttribute("aria-orientation"));

        r.Focus(tabs[0]);
        TestKit.ArrowDown(r, tabs[0]);
        AssertTab(tabs[1], selected: true, tabStop: true);
        TestKit.AssertFocused(r, tabs[1]);

        TestKit.ArrowUp(r, tabs[1]);
        AssertTab(tabs[0], selected: true, tabStop: true);
        TestKit.AssertFocused(r, tabs[0]);

        // Left/right do nothing on a vertical tab list.
        TestKit.Press(r, tabs[0], "ArrowRight");
        AssertTab(tabs[0], selected: true, tabStop: true);
        TestKit.AssertFocused(r, tabs[0]);

        Assert.Equal(["two", "one"], changes);
    }

    [Fact]
    public void A_disabled_tab_cannot_be_selected_and_is_skipped_by_the_keys()
    {
        var changes = new List<string>();
        using var r = TestRenderer.Render(StandardTabs(changes, secondDisabled: true));
        var tabs = r.FindAll("[data-slot=tabs-trigger]");

        Assert.True(tabs[1].HasAttribute("disabled"));
        Assert.True(tabs[1].HasAttribute("data-disabled"));
        Assert.Equal("-1", tabs[1].GetAttribute("tabindex"));

        r.Click(tabs[1]);
        AssertTab(tabs[0], selected: true, tabStop: true);
        Assert.Empty(changes);

        r.Focus(tabs[0]);
        TestKit.Press(r, tabs[0], "ArrowRight");
        AssertTab(tabs[2], selected: true, tabStop: true);
        TestKit.AssertFocused(r, tabs[2]);
        Assert.Equal(["three"], changes);

        // End lands on the last enabled tab; Home back on the first.
        TestKit.End(r, tabs[2]);
        TestKit.AssertFocused(r, tabs[2]);
        TestKit.Home(r, tabs[2]);
        TestKit.AssertFocused(r, tabs[0]);
    }

    [Fact]
    public void The_callers_attributes_land_on_every_part()
    {
        using var r = TestRenderer.Render(StandardTabs(
            rootAttributes: [Class("tabs-root"), Attr("data-testid", "tabs-root")],
            listAttributes: [Class("tabs-list-x"), Attr("data-testid", "the-list")],
            tabAttributes: [Class("a-tab"), Attr("data-testid", "a-tab")],
            panelAttributes: [Class("a-panel"), Attr("data-testid", "a-panel")]));

        var root = r.Find("[data-testid=tabs-root]");
        Assert.Equal("tabs-root", root.GetAttribute("class"));
        Assert.Equal("tabs", root.GetAttribute("data-slot"));

        var list = r.Find("[data-testid=the-list]");
        Assert.Equal("tabs-list-x", list.GetAttribute("class"));
        Assert.Equal("tabs-list", list.GetAttribute("data-slot"));

        var tab = r.Find("[data-testid=a-tab]");
        Assert.Equal("a-tab", tab.GetAttribute("class"));
        Assert.Equal("tabs-trigger", tab.GetAttribute("data-slot"));

        var panel = r.Find("[data-testid=a-panel]");
        Assert.Equal("a-panel", panel.GetAttribute("class"));
        Assert.Equal("tabs-content", panel.GetAttribute("data-slot"));
    }

    [Fact]
    public void Parts_outside_a_Tabs_throw_the_context_error()
    {
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new TabList()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(MakeTab("one", "One")));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(MakePanel("one", "Body 1")));
    }
}
