using System.Collections.Generic;
using NetWasm.UI;
using NetWasm.UI.Dom;
using NetWasm.UI.Reactive;
using NetWasm.UI.Testing;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents.Tests;

/// <summary>
/// Covers the local <see cref="Tabs"/> implementation and its parts: rendering with slots and
/// roving tabindex, tab/panel ARIA wiring (<c>aria-controls</c> / <c>aria-labelledby</c>,
/// <c>hidden</c>, <c>aria-selected</c>), clicking and the arrow/Home/End keyboard path
/// (automatic and manual activation, wrapping, disabled skipping, orientation, RTL), the root
/// and per-tab disabled props, controlled/uncontrolled value (callbacks only for user changes,
/// controlled mode never writing the caller's signal), ids from one root <see cref="Tabs.Id"/>,
/// <see cref="TabsIndicator"/> geometry and its CSS variables, caller attributes on every part,
/// and parts outside the root throwing.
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
        string orientation = "horizontal",
        string activationMode = "automatic",
        Prop<bool>? disabled = null,
        string? dir = null,
        bool firstDisabled = false,
        bool secondDisabled = false,
        bool includeIndicator = false,
        string? id = null,
        Content[]? rootAttributes = null,
        Content[]? listAttributes = null,
        Content[]? tabAttributes = null,
        Content[]? panelAttributes = null,
        Content[]? indicatorAttributes = null) => new()
    {
        Value = value,
        DefaultValue = defaultValue,
        Orientation = orientation,
        ActivationMode = activationMode,
        Disabled = disabled ?? false,
        Dir = dir,
        Id = id,
        OnValueChange = changes is null ? null : changes.Add,
        Attributes = rootAttributes ?? [Attr("data-testid", "tabs-root")],
        ChildContent = new Slot(() => new Content[]
        {
            new TabList
            {
                Attributes = listAttributes ?? [],
                ChildContent = new Slot(() =>
                {
                    var parts = new List<Content>
                    {
                        MakeTab("one", "One", disabled: firstDisabled, attributes: tabAttributes),
                        MakeTab("two", "Two", disabled: secondDisabled, attributes: tabAttributes),
                        MakeTab("three", "Three", attributes: tabAttributes),
                    };
                    if (!includeIndicator) return parts.ToArray();
                    parts.Add(new TabsIndicator { Attributes = indicatorAttributes ?? [] });
                    return parts.ToArray();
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
        Assert.Equal(selected, tab.HasAttribute("data-selected"));
    }

    [Fact]
    public void Renders_root_list_tabs_and_panels_linked_with_slots_ids_aria_and_the_first_tab_selected()
    {
        using var r = TestRenderer.Render(StandardTabs());

        var root = r.Find("[data-testid=tabs-root]");
        Assert.Equal("div", root.Tag);
        Assert.Equal("tabs", root.GetAttribute("data-slot"));
        Assert.Equal("horizontal", root.GetAttribute("data-orientation"));
        Assert.False(root.HasAttribute("data-disabled"));
        var rootId = root.GetAttribute("id");
        Assert.False(string.IsNullOrEmpty(rootId));

        var list = r.Find("[data-slot=tabs-list]");
        Assert.Equal("div", list.Tag);
        Assert.Equal("tablist", list.GetAttribute("role"));
        Assert.Equal("horizontal", list.GetAttribute("aria-orientation"));
        Assert.Equal("horizontal", list.GetAttribute("data-orientation"));

        var tabs = r.FindAll("[data-slot=tabs-trigger]");
        Assert.Equal(3, tabs.Count);
        Assert.Equal(new[] { "one", "two", "three" },
            new[] { tabs[0].GetAttribute("data-slot-value"), tabs[1].GetAttribute("data-slot-value"), tabs[2].GetAttribute("data-slot-value") });
        Assert.Equal(rootId + "-trigger-one", tabs[0].GetAttribute("id"));
        Assert.Equal(rootId + "-trigger-two", tabs[1].GetAttribute("id"));
        foreach (var tab in tabs)
        {
            Assert.Equal("button", tab.Tag);
            Assert.Equal("button", tab.GetAttribute("type"));
            Assert.Equal("tab", tab.GetAttribute("role"));
            Assert.Equal("horizontal", tab.GetAttribute("data-orientation"));
            Assert.False(tab.HasAttribute("data-disabled"));
            Assert.False(tab.HasAttribute("disabled"));
            Assert.False(tab.HasAttribute("aria-disabled"));
        }

        AssertTab(tabs[0], selected: true, tabStop: true);
        AssertTab(tabs[1], selected: false, tabStop: false);
        AssertTab(tabs[2], selected: false, tabStop: false);

        var panels = r.FindAll("[data-slot=tabs-content]");
        Assert.Equal(3, panels.Count);
        Assert.Equal(rootId + "-content-one", panels[0].GetAttribute("id"));
        Assert.Equal(rootId + "-content-two", panels[1].GetAttribute("id"));
        for (var i = 0; i < tabs.Count; i++)
        {
            Assert.Equal("div", panels[i].Tag);
            Assert.Equal("tabpanel", panels[i].GetAttribute("role"));
            Assert.Equal("0", panels[i].GetAttribute("tabindex"));
            Assert.Equal("horizontal", panels[i].GetAttribute("data-orientation"));
            Assert.Equal(panels[i].GetAttribute("id"), tabs[i].GetAttribute("aria-controls"));
            Assert.Equal(tabs[i].GetAttribute("id"), panels[i].GetAttribute("aria-labelledby"));
            Assert.Equal(i == 0 ? "active" : "inactive", panels[i].GetAttribute("data-state"));
            Assert.Equal(i == 0, panels[i].HasAttribute("data-selected"));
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
        AssertTab(tabs[0], selected: false, tabStop: false);
        AssertTab(tabs[1], selected: true, tabStop: true);
        AssertTab(tabs[2], selected: false, tabStop: false);
        Assert.False(r.FindAll("[data-slot=tabs-content]")[1].HasAttribute("hidden"));
        Assert.True(r.FindAll("[data-slot=tabs-content]")[0].HasAttribute("hidden"));
        Assert.Empty(changes);
    }

    [Fact]
    public void An_empty_default_selects_the_first_enabled_tab()
    {
        using var r = TestRenderer.Render(StandardTabs(firstDisabled: true));
        var tabs = r.FindAll("[data-slot=tabs-trigger]");

        Assert.True(tabs[0].HasAttribute("disabled"));
        Assert.True(tabs[0].HasAttribute("data-disabled"));
        Assert.Equal("true", tabs[0].GetAttribute("aria-disabled"));
        AssertTab(tabs[0], selected: false, tabStop: false);
        AssertTab(tabs[1], selected: true, tabStop: true);
        Assert.False(r.FindAll("[data-slot=tabs-content]")[1].HasAttribute("hidden"));
    }

    [Fact]
    public void An_explicit_Id_is_the_base_of_the_tab_and_panel_ids()
    {
        using var r = TestRenderer.Render(StandardTabs(id: "account"));
        var root = r.Find("[data-testid=tabs-root]");
        var tabs = r.FindAll("[data-slot=tabs-trigger]");
        var panels = r.FindAll("[data-slot=tabs-content]");

        Assert.Equal("account", root.GetAttribute("id"));
        Assert.Equal("account-trigger-one", tabs[0].GetAttribute("id"));
        Assert.Equal("account-content-one", panels[0].GetAttribute("id"));
        Assert.Equal("account-content-one", tabs[0].GetAttribute("aria-controls"));
        Assert.Equal("account-trigger-one", panels[0].GetAttribute("aria-labelledby"));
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
    public void Rtl_does_not_swap_the_up_and_down_arrows_of_vertical_tabs()
    {
        using var r = TestRenderer.Render(StandardTabs(dir: "rtl", orientation: "vertical"));
        var tabs = r.FindAll("[data-slot=tabs-trigger]");

        r.Focus(tabs[0]);
        TestKit.ArrowDown(r, tabs[0]);
        AssertTab(tabs[1], selected: true, tabStop: true);
        TestKit.AssertFocused(r, tabs[1]);

        TestKit.ArrowUp(r, tabs[1]);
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
        using var r = TestRenderer.Render(StandardTabs(changes, value: value));
        var tabs = r.FindAll("[data-slot=tabs-trigger]");

        value.Value = "three";
        AssertTab(tabs[2], selected: true, tabStop: true);
        Assert.Empty(changes);

        // A user change reports but never writes the caller's signal.
        r.Click(tabs[0]);
        Assert.Equal("three", value.Value);
        AssertTab(tabs[2], selected: true, tabStop: true);
        Assert.Equal(["one"], changes);

        // The caller writes the signal back from its callback.
        value.Value = "one";
        AssertTab(tabs[0], selected: true, tabStop: true);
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

        // Up/down do nothing on a horizontal list.
        TestKit.ArrowUp(r, tabs[2]);
        TestKit.ArrowDown(r, tabs[2]);
        AssertTab(tabs[2], selected: true, tabStop: true);
        TestKit.AssertFocused(r, tabs[2]);

        Assert.Equal(["two", "three", "one", "three", "one", "three"], changes);
    }

    [Fact]
    public void Vertical_tabs_use_up_and_down_arrows_and_publish_vertical_orientation()
    {
        var changes = new List<string>();
        using var r = TestRenderer.Render(StandardTabs(changes, orientation: "vertical"));
        var tabs = r.FindAll("[data-slot=tabs-trigger]");

        Assert.Equal("vertical", r.Find("[data-testid=tabs-root]").GetAttribute("data-orientation"));
        Assert.Equal("vertical", r.Find("[data-slot=tabs-list]").GetAttribute("aria-orientation"));
        Assert.Equal("vertical", r.Find("[data-slot=tabs-list]").GetAttribute("data-orientation"));
        Assert.All(tabs, tab => Assert.Equal("vertical", tab.GetAttribute("data-orientation")));
        Assert.All(r.FindAll("[data-slot=tabs-content]"), panel => Assert.Equal("vertical", panel.GetAttribute("data-orientation")));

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
    public void Manual_activation_moves_focus_only_and_Enter_or_Space_selects()
    {
        var changes = new List<string>();
        using var r = TestRenderer.Render(StandardTabs(changes, activationMode: "manual", defaultValue: "one"));
        var tabs = r.FindAll("[data-slot=tabs-trigger]");
        var panels = r.FindAll("[data-slot=tabs-content]");

        r.Focus(tabs[0]);
        TestKit.Press(r, tabs[0], "ArrowRight");
        TestKit.AssertFocused(r, tabs[1]);
        AssertTab(tabs[0], selected: true, tabStop: true);
        AssertTab(tabs[1], selected: false, tabStop: false);
        Assert.False(panels[0].HasAttribute("hidden"));
        Assert.True(panels[1].HasAttribute("hidden"));
        Assert.Empty(changes);

        // Arrows keep moving focus without selecting.
        TestKit.Press(r, tabs[1], "ArrowRight");
        TestKit.AssertFocused(r, tabs[2]);
        AssertTab(tabs[2], selected: false, tabStop: false);
        Assert.Empty(changes);

        // Enter selects the focused tab.
        TestKit.Enter(r, tabs[2]);
        AssertTab(tabs[2], selected: true, tabStop: true);
        TestKit.AssertFocused(r, tabs[2]);
        Assert.False(panels[2].HasAttribute("hidden"));
        Assert.Equal(["three"], changes);

        // Space also selects, and Home/End still move focus only.
        TestKit.Home(r, tabs[2]);
        TestKit.AssertFocused(r, tabs[0]);
        AssertTab(tabs[2], selected: true, tabStop: true);
        TestKit.Space(r, tabs[0]);
        AssertTab(tabs[0], selected: true, tabStop: true);
        Assert.Equal(["three", "one"], changes);

        TestKit.End(r, tabs[0]);
        TestKit.AssertFocused(r, tabs[2]);
        AssertTab(tabs[0], selected: true, tabStop: true);
        Assert.Equal(["three", "one"], changes);

        // Tab is left alone (the browser moves focus out of the list).
        TestKit.Tab(r, tabs[2]);
        AssertTab(tabs[0], selected: true, tabStop: true);
        TestKit.AssertFocused(r, tabs[2]);
    }

    [Fact]
    public void A_disabled_tab_cannot_be_selected_and_is_skipped_by_the_keys()
    {
        var changes = new List<string>();
        using var r = TestRenderer.Render(StandardTabs(changes, secondDisabled: true));
        var tabs = r.FindAll("[data-slot=tabs-trigger]");

        Assert.True(tabs[1].HasAttribute("disabled"));
        Assert.True(tabs[1].HasAttribute("data-disabled"));
        Assert.Equal("true", tabs[1].GetAttribute("aria-disabled"));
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
    public void The_tab_stop_falls_back_to_the_first_enabled_tab_when_the_selected_tab_is_disabled()
    {
        using var r = TestRenderer.Render(StandardTabs(defaultValue: "two", secondDisabled: true));
        var tabs = r.FindAll("[data-slot=tabs-trigger]");

        AssertTab(tabs[0], selected: false, tabStop: true);
        AssertTab(tabs[1], selected: true, tabStop: false);
        AssertTab(tabs[2], selected: false, tabStop: false);
    }

    [Fact]
    public void Root_disabled_disables_every_tab_and_blocks_selection()
    {
        var changes = new List<string>();
        using var r = TestRenderer.Render(StandardTabs(changes, defaultValue: "one", disabled: true));
        var root = r.Find("[data-testid=tabs-root]");
        var tabs = r.FindAll("[data-slot=tabs-trigger]");

        Assert.True(root.HasAttribute("data-disabled"));
        foreach (var tab in tabs)
        {
            Assert.True(tab.HasAttribute("disabled"));
            Assert.True(tab.HasAttribute("data-disabled"));
            Assert.Equal("true", tab.GetAttribute("aria-disabled"));
            Assert.Equal("-1", tab.GetAttribute("tabindex"));
        }

        r.Click(tabs[1]);
        r.Focus(tabs[0]);
        TestKit.Press(r, tabs[0], "ArrowRight");
        TestKit.Enter(r, tabs[0]);

        AssertTab(tabs[0], selected: true, tabStop: false);
        AssertTab(tabs[1], selected: false, tabStop: false);
        Assert.Empty(changes);
    }

    [Fact]
    public void Disabled_props_follow_their_signals_reactively()
    {
        var changes = new List<string>();
        var rootDisabled = new Signal<bool>(false);
        var tabDisabled = new Signal<bool>(false);
        using var r = TestRenderer.Render(new Tabs
        {
            DefaultValue = "one",
            Disabled = rootDisabled,
            OnValueChange = changes.Add,
            Attributes = [Attr("data-testid", "tabs-root")],
            ChildContent = new Slot(() => new Content[]
            {
                new TabList
                {
                    ChildContent = new Slot(() => new Content[]
                    {
                        MakeTab("one", "One"),
                        new Tab { Value = "two", Disabled = tabDisabled, ChildContent = new Slot(() => Text("Two")) },
                    }),
                },
                MakePanel("one", "Body 1"),
                MakePanel("two", "Body 2"),
            }),
        });
        var root = r.Find("[data-testid=tabs-root]");
        var tabs = r.FindAll("[data-slot=tabs-trigger]");

        Assert.False(root.HasAttribute("data-disabled"));
        Assert.False(tabs[1].HasAttribute("disabled"));

        tabDisabled.Value = true;
        Assert.True(tabs[1].HasAttribute("disabled"));
        Assert.True(tabs[1].HasAttribute("data-disabled"));
        r.Click(tabs[1]);
        Assert.Empty(changes);

        tabDisabled.Value = false;
        r.Click(tabs[1]);
        AssertTab(tabs[1], selected: true, tabStop: true);
        Assert.Equal(["two"], changes);

        rootDisabled.Value = true;
        Assert.True(root.HasAttribute("data-disabled"));
        Assert.All(tabs, tab => Assert.True(tab.HasAttribute("disabled")));
        Assert.All(tabs, tab => Assert.Equal("-1", tab.GetAttribute("tabindex")));
        r.Click(tabs[0]);
        Assert.Equal(["two"], changes);

        rootDisabled.Value = false;
        Assert.False(root.HasAttribute("data-disabled"));
        Assert.All(tabs, tab => Assert.False(tab.HasAttribute("disabled")));
        AssertTab(tabs[1], selected: true, tabStop: true);
        r.Click(tabs[0]);
        AssertTab(tabs[0], selected: true, tabStop: true);
        Assert.Equal(["two", "one"], changes);
    }

    [Fact]
    public void A_controlled_value_matching_no_tab_selects_nothing_and_falls_back_to_the_first_enabled_tab_stop()
    {
        var changes = new List<string>();
        var value = new Signal<string>("bogus");
        using var r = TestRenderer.Render(StandardTabs(changes, value: value));
        var tabs = r.FindAll("[data-slot=tabs-trigger]");
        var panels = r.FindAll("[data-slot=tabs-content]");

        Assert.All(tabs, tab => Assert.Equal("false", tab.GetAttribute("aria-selected")));
        Assert.Equal("0", tabs[0].GetAttribute("tabindex"));
        Assert.Equal("-1", tabs[1].GetAttribute("tabindex"));
        Assert.Equal("-1", tabs[2].GetAttribute("tabindex"));
        Assert.All(panels, panel => Assert.True(panel.HasAttribute("hidden")));
        Assert.Empty(changes);

        value.Value = "three";
        AssertTab(tabs[2], selected: true, tabStop: true);
        Assert.False(panels[2].HasAttribute("hidden"));
        Assert.Empty(changes);
    }

    [Fact]
    public void The_callers_attributes_land_on_every_part_with_list_aria_label()
    {
        using var r = TestRenderer.Render(StandardTabs(
            includeIndicator: true,
            rootAttributes: [Class("tabs-root"), Attr("data-testid", "tabs-root")],
            listAttributes: [Class("tabs-list-x"), Attr("aria-label", "Sections")],
            tabAttributes: [Class("a-tab"), Attr("data-testid", "a-tab")],
            panelAttributes: [Class("a-panel"), Attr("data-testid", "a-panel")],
            indicatorAttributes: [Class("an-indicator"), Attr("style", "color:red")]));

        var root = r.Find("[data-testid=tabs-root]");
        Assert.Equal("tabs-root", root.GetAttribute("class"));
        Assert.Equal("tabs", root.GetAttribute("data-slot"));

        var list = r.Find("[data-slot=tabs-list]");
        Assert.Equal("tabs-list-x", list.GetAttribute("class"));
        Assert.Equal("tabs-list", list.GetAttribute("data-slot"));
        Assert.Equal("Sections", list.GetAttribute("aria-label"));

        var tab = r.Find("[data-testid=a-tab]");
        Assert.Equal("a-tab", tab.GetAttribute("class"));
        Assert.Equal("tabs-trigger", tab.GetAttribute("data-slot"));

        var panel = r.Find("[data-testid=a-panel]");
        Assert.Equal("a-panel", panel.GetAttribute("class"));
        Assert.Equal("tabs-content", panel.GetAttribute("data-slot"));

        var indicator = r.Find("[data-slot=tabs-indicator]");
        Assert.Equal("an-indicator", indicator.GetAttribute("class"));
        Assert.Equal("tabs-indicator", indicator.GetAttribute("data-slot"));
        Assert.Contains("color:red", indicator.GetAttribute("style"));
    }

    [Fact]
    public void TabsIndicator_renders_inside_the_list_and_publishes_selected_tab_geometry()
    {
        using var r = TestRenderer.Render(StandardTabs(includeIndicator: true, defaultValue: "one"));
        var list = r.Find("[data-slot=tabs-list]");
        var indicator = r.Find("[data-slot=tabs-indicator]");
        var tabs = r.FindAll("[data-slot=tabs-trigger]");

        Assert.Equal("span", indicator.Tag);
        Assert.Equal("true", indicator.GetAttribute("aria-hidden"));
        Assert.Equal("tabs-indicator", indicator.GetAttribute("data-slot"));
        Assert.Equal("horizontal", indicator.GetAttribute("data-orientation"));
        Assert.Equal("active", indicator.GetAttribute("data-state"));
        Assert.Equal("one", indicator.GetAttribute("data-value"));

        r.SetRect(list, new Rect(100, 50, 400, 40));
        r.SetRect(tabs[0], new Rect(160, 50, 80, 40));
        r.SetRect(tabs[1], new Rect(250, 50, 90, 40));
        r.SetRect(tabs[2], new Rect(350, 50, 70, 40));

        // Geometry is relative to the tab list (left = 160 - 100, width = 80).
        Assert.Equal("--nwui-tabs-indicator-left:60px;--nwui-tabs-indicator-width:80px", indicator.GetAttribute("style"));

        // Selecting another tab re-measures.
        r.Click(tabs[1]);
        Assert.Equal("two", indicator.GetAttribute("data-value"));
        Assert.Equal("active", indicator.GetAttribute("data-state"));
        Assert.Equal("--nwui-tabs-indicator-left:150px;--nwui-tabs-indicator-width:90px", indicator.GetAttribute("style"));

        // A resize of the selected tab refreshes the variables through OnResize.
        r.SetRect(tabs[1], new Rect(250, 50, 120, 40));
        Assert.Equal("--nwui-tabs-indicator-left:150px;--nwui-tabs-indicator-width:120px", indicator.GetAttribute("style"));

        // A window resize re-measures against the (moved) list.
        r.SetRect(list, new Rect(80, 50, 420, 40));
        r.DispatchWindow(new DomEvent("resize"));
        Assert.Equal("--nwui-tabs-indicator-left:170px;--nwui-tabs-indicator-width:120px", indicator.GetAttribute("style"));
    }

    [Fact]
    public void TabsIndicator_publishes_top_and_height_for_vertical_tabs()
    {
        using var r = TestRenderer.Render(StandardTabs(
            includeIndicator: true,
            orientation: "vertical",
            defaultValue: "one",
            indicatorAttributes: [Attr("style", "color:red")]));
        var list = r.Find("[data-slot=tabs-list]");
        var indicator = r.Find("[data-slot=tabs-indicator]");
        var tabs = r.FindAll("[data-slot=tabs-trigger]");

        Assert.Equal("vertical", indicator.GetAttribute("data-orientation"));

        r.SetRect(list, new Rect(10, 20, 180, 150));
        r.SetRect(tabs[0], new Rect(18, 50, 120, 32));
        var style = indicator.GetAttribute("style");
        Assert.Contains("--nwui-tabs-indicator-top:30px", style);
        Assert.Contains("--nwui-tabs-indicator-height:32px", style);
        Assert.DoesNotContain("--nwui-tabs-indicator-left", style);
        Assert.DoesNotContain("--nwui-tabs-indicator-width", style);
        // The caller's style joins after the geometry variables.
        Assert.Contains("color:red", style);
        Assert.True(style!.IndexOf("--nwui-tabs-indicator-top", System.StringComparison.Ordinal)
            < style.IndexOf("color:red", System.StringComparison.Ordinal));
    }

    [Fact]
    public void TabsIndicator_is_inactive_without_a_selected_tab_and_publishes_no_variables()
    {
        var value = new Signal<string>("bogus");
        using var r = TestRenderer.Render(StandardTabs(value: value, includeIndicator: true));
        var indicator = r.Find("[data-slot=tabs-indicator]");
        var tabs = r.FindAll("[data-slot=tabs-trigger]");

        r.SetRect(r.Find("[data-slot=tabs-list]"), new Rect(0, 0, 300, 40));
        r.SetRect(tabs[0], new Rect(10, 0, 80, 40));

        Assert.Equal("inactive", indicator.GetAttribute("data-state"));
        Assert.Null(indicator.GetAttribute("data-value"));
        Assert.Equal("", indicator.GetAttribute("style") ?? "");

        // Selecting a known value wakes it up.
        value.Value = "one";
        Assert.Equal("active", indicator.GetAttribute("data-state"));
        Assert.Equal("one", indicator.GetAttribute("data-value"));
        Assert.Equal("--nwui-tabs-indicator-left:10px;--nwui-tabs-indicator-width:80px", indicator.GetAttribute("style"));

        // Clearing the controlled value hides the variables again.
        value.Value = "";
        Assert.Equal("inactive", indicator.GetAttribute("data-state"));
        Assert.Null(indicator.GetAttribute("data-value"));
        Assert.Equal("", indicator.GetAttribute("style") ?? "");
    }

    [Fact]
    public void Parts_outside_a_Tabs_throw_the_context_error()
    {
        var listError = Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new TabList()));
        Assert.Contains("NetWasm.UI.BareComponents.Tabs", listError.Message);

        var tabError = Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(MakeTab("one", "One")));
        Assert.Contains("NetWasm.UI.BareComponents.Tabs", tabError.Message);

        var panelError = Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(MakePanel("one", "Body 1")));
        Assert.Contains("NetWasm.UI.BareComponents.Tabs", panelError.Message);

        var indicatorError = Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new TabsIndicator()));
        Assert.Contains("NetWasm.UI.BareComponents.Tabs", indicatorError.Message);
    }
}
