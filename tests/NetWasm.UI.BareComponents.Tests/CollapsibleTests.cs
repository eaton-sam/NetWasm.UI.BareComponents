using System.Collections.Generic;
using NetWasm.UI;
using NetWasm.UI.Reactive;
using NetWasm.UI.Testing;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents.Tests;

/// <summary>
/// Covers <see cref="Collapsible"/>, which wraps the <c>NwUi.Primitives.Disclosure</c>
/// primitive through its two slots (<c>Trigger</c> for the button's content, default content
/// for the panel): rendering, the trigger/panel ARIA linking, <c>data-state</c> on the root,
/// trigger and panel, the panel's <c>hidden</c> behaviour, toggling and change reporting,
/// controlled/uncontrolled state, the disabled trigger, and caller attributes on the root.
/// The collapsible has no separate part components (see the component's docs), so there are
/// no parts-outside-the-root cases: the slots are content, not parts.
/// </summary>
public class CollapsibleTests
{
    private static Collapsible NewCollapsible(
        List<bool>? changes = null,
        Signal<bool>? open = null,
        bool defaultOpen = false,
        Prop<bool>? disabled = null) => new()
    {
        Open = open,
        DefaultOpen = defaultOpen,
        Disabled = disabled ?? false,
        OnOpenChange = changes is null ? null : changes.Add,
        Attributes = [Attr("data-testid", "collapsible-root")],
        Trigger = new Slot(() => Text("Toggle details")),
        ChildContent = new Slot(() => P("The hidden details.")),
    };

    [Fact]
    public void Renders_root_trigger_and_panel_linked_with_closed_state_and_a_hidden_panel()
    {
        using var r = TestRenderer.Render(NewCollapsible());

        var root = r.Find("[data-testid=collapsible-root]");
        Assert.Equal("collapsible", root.GetAttribute("data-slot"));
        Assert.Equal("closed", root.GetAttribute("data-state"));

        var trigger = r.Find("button");
        Assert.Equal("Toggle details", trigger.Text);
        Assert.Equal("button", trigger.GetAttribute("type"));
        Assert.Equal("false", trigger.GetAttribute("aria-expanded"));
        Assert.Equal("closed", trigger.GetAttribute("data-state"));

        var panel = r.Find("[role=region]");
        Assert.Equal("The hidden details.", panel.Text);
        Assert.Equal("closed", panel.GetAttribute("data-state"));
        Assert.True(panel.HasAttribute("hidden"));
        Assert.Equal(panel.GetAttribute("id"), trigger.GetAttribute("aria-controls"));
        Assert.Equal(trigger.GetAttribute("id"), panel.GetAttribute("aria-labelledby"));
    }

    [Fact]
    public void Clicking_the_trigger_toggles_the_panel_and_reports_each_change()
    {
        var changes = new List<bool>();
        using var r = TestRenderer.Render(NewCollapsible(changes));
        var trigger = r.Find("button");
        var panel = r.Find("[role=region]");

        r.Click(trigger);

        Assert.Equal("true", trigger.GetAttribute("aria-expanded"));
        Assert.Equal("open", trigger.GetAttribute("data-state"));
        Assert.Equal("open", panel.GetAttribute("data-state"));
        Assert.Equal("open", r.Find("[data-testid=collapsible-root]").GetAttribute("data-state"));
        Assert.False(panel.HasAttribute("hidden"));
        Assert.Equal([true], changes);

        r.Click(trigger);

        Assert.Equal("false", trigger.GetAttribute("aria-expanded"));
        Assert.Equal("closed", panel.GetAttribute("data-state"));
        Assert.True(panel.HasAttribute("hidden"));
        Assert.Equal([true, false], changes);
    }

    [Fact]
    public void Controlled_collapsible_follows_the_callers_signal_without_reporting_caller_writes()
    {
        var changes = new List<bool>();
        var open = new Signal<bool>(false);
        using var r = TestRenderer.Render(NewCollapsible(changes, open));
        var trigger = r.Find("button");
        var panel = r.Find("[role=region]");

        open.Value = true;
        Assert.Equal("true", trigger.GetAttribute("aria-expanded"));
        Assert.False(panel.HasAttribute("hidden"));

        open.Value = false;
        Assert.Equal("false", trigger.GetAttribute("aria-expanded"));
        Assert.True(panel.HasAttribute("hidden"));
        Assert.Empty(changes);

        // A user change reports (and writes the bound signal).
        r.Click(trigger);
        Assert.True(open.Value);
        Assert.Equal([true], changes);
    }

    [Fact]
    public void Uncontrolled_collapsible_starts_from_DefaultOpen()
    {
        using var r = TestRenderer.Render(NewCollapsible(defaultOpen: true));
        var panel = r.Find("[role=region]");

        Assert.Equal("open", panel.GetAttribute("data-state"));
        Assert.False(panel.HasAttribute("hidden"));
        Assert.Equal("true", r.Find("button").GetAttribute("aria-expanded"));
    }

    [Fact]
    public void A_disabled_trigger_is_disabled_and_publishes_data_disabled()
    {
        using var r = TestRenderer.Render(NewCollapsible(disabled: true));
        var trigger = r.Find("button");

        Assert.True(trigger.HasAttribute("disabled"));
        Assert.True(trigger.HasAttribute("data-disabled"));
    }

    [Fact]
    public void Disabled_follows_its_signal_reactively()
    {
        var disabled = new Signal<bool>(false);
        using var r = TestRenderer.Render(NewCollapsible(disabled: disabled));
        var trigger = r.Find("button");
        Assert.False(trigger.HasAttribute("disabled"));
        Assert.False(trigger.HasAttribute("data-disabled"));

        disabled.Value = true;
        Assert.True(trigger.HasAttribute("disabled"));
        Assert.True(trigger.HasAttribute("data-disabled"));

        disabled.Value = false;
        Assert.False(trigger.HasAttribute("disabled"));
        Assert.False(trigger.HasAttribute("data-disabled"));
    }

    [Fact]
    public void The_callers_attributes_land_on_the_root()
    {
        var collapsible = NewCollapsible();
        collapsible.Attributes = [Class("faq"), Attr("data-testid", "faq")];

        using var r = TestRenderer.Render(collapsible);

        var root = r.Find("[data-testid=faq]");
        Assert.Equal("faq", root.GetAttribute("class"));
        Assert.Equal("collapsible", root.GetAttribute("data-slot"));
        Assert.Equal("closed", root.GetAttribute("data-state"));
    }
}
