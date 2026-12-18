using System.Collections.Generic;
using NetWasm.UI;
using NetWasm.UI.Dom;
using NetWasm.UI.Reactive;
using NetWasm.UI.Testing;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents.Tests;

/// <summary>
/// Covers the compound <see cref="Collapsible"/> (<see cref="Collapsible"/>,
/// <see cref="CollapsibleTrigger"/> and <see cref="CollapsibleContent"/>): markup, ids, ARIA wiring,
/// state attributes, hidden/FORCE-mount behaviour, clicking and keyboard toggling, controlled and
/// uncontrolled state (callbacks only for user changes), disabled, the content height CSS variable,
/// caller attributes on every part, and parts outside the root throwing.
/// </summary>
public class CollapsibleTests
{
    private static CollapsibleTrigger MakeTrigger(string text = "Toggle details", Content[]? attributes = null) => new()
    {
        Attributes = attributes ?? [],
        ChildContent = new Slot(() => Text(text)),
    };

    private static CollapsibleContent MakeContent(
        string text = "The hidden details.",
        bool forceMount = false,
        Content[]? attributes = null) => new()
    {
        ForceMount = forceMount,
        Attributes = attributes ?? [],
        ChildContent = new Slot(() => P(text)),
    };

    private static Collapsible NewCollapsible(
        List<bool>? changes = null,
        Signal<bool>? open = null,
        bool defaultOpen = false,
        Prop<bool>? disabled = null,
        bool forceMount = false,
        string? id = null,
        Content[]? rootAttributes = null,
        Content[]? triggerAttributes = null,
        Content[]? contentAttributes = null) => new()
    {
        Open = open,
        DefaultOpen = defaultOpen,
        Disabled = disabled ?? false,
        OnOpenChange = changes is null ? null : changes.Add,
        Id = id,
        Attributes = rootAttributes ?? [Attr("data-testid", "collapsible-root")],
        ChildContent = new Slot(() => new Content[]
        {
            MakeTrigger(attributes: triggerAttributes),
            MakeContent(forceMount: forceMount, attributes: contentAttributes),
        }),
    };

    private static (TestElement Root, TestElement Trigger, TestElement Content) Parts(TestRenderer r) =>
        (r.Find("[data-testid=collapsible-root]"),
         r.Find("[data-slot=collapsible-trigger]"),
         r.Find("[data-slot=collapsible-content]"));

    private static void AssertOpen(TestElement root, TestElement trigger, TestElement content, bool open)
    {
        var state = open ? "open" : "closed";
        Assert.Equal(state, root.GetAttribute("data-state"));
        Assert.Equal(state, trigger.GetAttribute("data-state"));
        Assert.Equal(state, content.GetAttribute("data-state"));
        Assert.Equal(open ? "true" : "false", trigger.GetAttribute("aria-expanded"));
        Assert.Equal(open, root.HasAttribute("data-expanded"));
        Assert.Equal(!open, root.HasAttribute("data-closed"));
        Assert.Equal(open, trigger.HasAttribute("data-expanded"));
        Assert.Equal(open, content.HasAttribute("data-expanded"));
    }

    [Fact]
    public void Renders_root_trigger_and_content_linked_with_ids_aria_and_closed_state()
    {
        using var r = TestRenderer.Render(NewCollapsible());
        var (root, trigger, content) = Parts(r);

        Assert.Equal("collapsible", root.GetAttribute("data-slot"));
        Assert.Equal("div", root.Tag);
        Assert.Equal("collapsible-trigger", trigger.GetAttribute("data-slot"));
        Assert.Equal("button", trigger.Tag);
        Assert.Equal("button", trigger.GetAttribute("type"));
        Assert.Equal("Toggle details", trigger.Text);
        Assert.Equal("collapsible-content", content.GetAttribute("data-slot"));
        Assert.Equal("div", content.Tag);
        Assert.Equal("region", content.GetAttribute("role"));
        Assert.Equal("The hidden details.", content.Text);

        var rootId = root.GetAttribute("id");
        Assert.False(string.IsNullOrEmpty(rootId));
        Assert.Equal(rootId + "-trigger", trigger.GetAttribute("id"));
        Assert.Equal(rootId + "-content", content.GetAttribute("id"));
        Assert.Equal(content.GetAttribute("id"), trigger.GetAttribute("aria-controls"));
        Assert.Equal(trigger.GetAttribute("id"), content.GetAttribute("aria-labelledby"));

        AssertOpen(root, trigger, content, open: false);
        Assert.True(content.HasAttribute("hidden"));
        Assert.False(root.HasAttribute("data-disabled"));
        Assert.False(trigger.HasAttribute("data-disabled"));
        Assert.False(content.HasAttribute("data-disabled"));
        Assert.False(trigger.HasAttribute("disabled"));
        Assert.False(trigger.HasAttribute("aria-disabled"));
    }

    [Fact]
    public void An_explicit_Id_is_the_base_of_the_root_trigger_and_content_ids()
    {
        using var r = TestRenderer.Render(NewCollapsible(id: "faq"));
        var (root, trigger, content) = Parts(r);

        Assert.Equal("faq", root.GetAttribute("id"));
        Assert.Equal("faq-trigger", trigger.GetAttribute("id"));
        Assert.Equal("faq-content", content.GetAttribute("id"));
        Assert.Equal("faq-content", trigger.GetAttribute("aria-controls"));
        Assert.Equal("faq-trigger", content.GetAttribute("aria-labelledby"));
    }

    [Fact]
    public void Clicking_the_trigger_toggles_the_panel_and_reports_each_change()
    {
        var changes = new List<bool>();
        using var r = TestRenderer.Render(NewCollapsible(changes));
        var (root, trigger, content) = Parts(r);

        r.Click(trigger);
        AssertOpen(root, trigger, content, open: true);
        Assert.False(content.HasAttribute("hidden"));
        Assert.Equal([true], changes);

        r.Click(trigger);
        AssertOpen(root, trigger, content, open: false);
        Assert.True(content.HasAttribute("hidden"));
        Assert.Equal([true, false], changes);
    }

    [Fact]
    public void Keyboard_Enter_and_Space_toggle_and_Escape_does_nothing()
    {
        var changes = new List<bool>();
        using var r = TestRenderer.Render(NewCollapsible(changes));
        var (root, trigger, content) = Parts(r);

        TestKit.Enter(r, trigger);
        AssertOpen(root, trigger, content, open: true);
        Assert.Equal([true], changes);

        TestKit.Space(r, trigger);
        AssertOpen(root, trigger, content, open: false);
        Assert.Equal([true, false], changes);

        TestKit.Space(r, trigger);
        AssertOpen(root, trigger, content, open: true);
        Assert.Equal([true, false, true], changes);

        TestKit.Enter(r, trigger);
        AssertOpen(root, trigger, content, open: false);
        Assert.Equal([true, false, true, false], changes);

        // Escape has no meaning for a collapsible (Kobalte has no Escape handler).
        TestKit.Escape(r, trigger);
        AssertOpen(root, trigger, content, open: false);
        Assert.Equal(4, changes.Count);
    }

    [Fact]
    public void A_native_click_following_a_keyboard_toggle_is_ignored_once()
    {
        var changes = new List<bool>();
        using var r = TestRenderer.Render(NewCollapsible(changes));
        var (root, trigger, content) = Parts(r);

        // In a browser a key press activates the native button with a click right after keydown.
        TestKit.Enter(r, trigger);
        r.Click(trigger);
        AssertOpen(root, trigger, content, open: true);
        Assert.Equal([true], changes);

        // The next real click toggles as usual.
        r.Click(trigger);
        AssertOpen(root, trigger, content, open: false);
        Assert.Equal([true, false], changes);
    }

    [Fact]
    public void Controlled_collapsible_follows_the_callers_signal_without_reporting_caller_writes()
    {
        var changes = new List<bool>();
        var open = new Signal<bool>(false);
        using var r = TestRenderer.Render(NewCollapsible(changes, open));
        var (root, trigger, content) = Parts(r);

        open.Value = true;
        AssertOpen(root, trigger, content, open: true);

        open.Value = false;
        AssertOpen(root, trigger, content, open: false);
        Assert.Empty(changes);

        // A user change reports, and never writes the caller's signal.
        r.Click(trigger);
        Assert.False(open.Value);
        AssertOpen(root, trigger, content, open: false);
        Assert.Equal([true], changes);

        // The caller writing the signal back opens the panel without a callback.
        open.Value = true;
        AssertOpen(root, trigger, content, open: true);
        Assert.Equal([true], changes);

        // Keyboard activation reports the next user change without writing the signal.
        TestKit.Space(r, trigger);
        Assert.True(open.Value);
        AssertOpen(root, trigger, content, open: true);
        Assert.Equal([true, false], changes);
    }

    [Fact]
    public void Uncontrolled_collapsible_starts_from_DefaultOpen()
    {
        using var r = TestRenderer.Render(NewCollapsible(defaultOpen: true));
        var (root, trigger, content) = Parts(r);

        AssertOpen(root, trigger, content, open: true);
        Assert.False(content.HasAttribute("hidden"));
    }

    [Fact]
    public void Disabled_publishes_data_disabled_on_every_part_and_blocks_activation()
    {
        var changes = new List<bool>();
        using var r = TestRenderer.Render(NewCollapsible(changes, disabled: true));
        var (root, trigger, content) = Parts(r);

        Assert.True(root.HasAttribute("data-disabled"));
        Assert.True(trigger.HasAttribute("data-disabled"));
        Assert.True(trigger.HasAttribute("disabled"));
        Assert.True(content.HasAttribute("data-disabled"));

        r.Click(trigger);
        TestKit.Enter(r, trigger);
        TestKit.Space(r, trigger);

        AssertOpen(root, trigger, content, open: false);
        Assert.Empty(changes);
    }

    [Fact]
    public void Disabled_follows_its_signal_reactively()
    {
        var disabled = new Signal<bool>(false);
        var changes = new List<bool>();
        using var r = TestRenderer.Render(NewCollapsible(changes, disabled: disabled));
        var (root, trigger, content) = Parts(r);

        Assert.False(root.HasAttribute("data-disabled"));
        Assert.False(trigger.HasAttribute("data-disabled"));
        Assert.False(trigger.HasAttribute("disabled"));
        Assert.False(content.HasAttribute("data-disabled"));

        disabled.Value = true;
        Assert.True(root.HasAttribute("data-disabled"));
        Assert.True(trigger.HasAttribute("data-disabled"));
        Assert.True(trigger.HasAttribute("disabled"));
        Assert.True(content.HasAttribute("data-disabled"));

        r.Click(trigger);
        Assert.Empty(changes);

        disabled.Value = false;
        Assert.False(root.HasAttribute("data-disabled"));
        Assert.False(trigger.HasAttribute("data-disabled"));
        Assert.False(trigger.HasAttribute("disabled"));
        Assert.False(content.HasAttribute("data-disabled"));

        r.Click(trigger);
        AssertOpen(root, trigger, content, open: true);
        Assert.Equal([true], changes);
    }

    [Fact]
    public void ForceMount_keeps_the_closed_content_unhidden()
    {
        var changes = new List<bool>();
        using var r = TestRenderer.Render(NewCollapsible(changes, forceMount: true));
        var (root, trigger, content) = Parts(r);

        AssertOpen(root, trigger, content, open: false);
        Assert.False(content.HasAttribute("hidden"));

        r.Click(trigger);
        AssertOpen(root, trigger, content, open: true);
        Assert.Equal([true], changes);

        r.Click(trigger);
        AssertOpen(root, trigger, content, open: false);
        Assert.False(content.HasAttribute("hidden"));
        Assert.Equal([true, false], changes);
    }

    [Fact]
    public void The_content_height_variable_is_published_while_open_and_absent_while_closed()
    {
        using var r = TestRenderer.Render(NewCollapsible());
        var (root, trigger, content) = Parts(r);

        Assert.DoesNotContain("--nwui-collapsible-content-height", content.GetAttribute("style") ?? "");

        // A rect set while closed is not observed; opening measures it once.
        r.SetRect(content, new Rect(0, 0, 300, 120));
        Assert.DoesNotContain("--nwui-collapsible-content-height", content.GetAttribute("style") ?? "");

        r.Click(trigger);
        AssertOpen(root, trigger, content, open: true);
        Assert.Equal("--nwui-collapsible-content-height:120px", content.GetAttribute("style"));

        // While open, a size change refreshes the variable through OnResize.
        r.SetRect(content, new Rect(0, 0, 300, 240.2));
        Assert.Equal("--nwui-collapsible-content-height:241px", content.GetAttribute("style"));

        // Closing removes the variable.
        r.Click(trigger);
        AssertOpen(root, trigger, content, open: false);
        Assert.DoesNotContain("--nwui-collapsible-content-height", content.GetAttribute("style") ?? "");

        // Reopening measures the current size afresh.
        r.SetRect(content, new Rect(0, 0, 300, 88));
        r.Click(trigger);
        Assert.Equal("--nwui-collapsible-content-height:88px", content.GetAttribute("style"));
    }

    [Fact]
    public void A_controlled_open_measures_the_content_after_the_dom_update()
    {
        var open = new Signal<bool>(false);
        using var r = TestRenderer.Render(NewCollapsible(open: open));
        var (_, trigger, content) = Parts(r);

        r.SetRect(content, new Rect(0, 0, 200, 64));
        open.Value = true;

        Assert.Equal("true", trigger.GetAttribute("aria-expanded"));
        Assert.Equal("--nwui-collapsible-content-height:64px", content.GetAttribute("style"));

        open.Value = false;
        Assert.DoesNotContain("--nwui-collapsible-content-height", content.GetAttribute("style") ?? "");
    }

    [Fact]
    public void ForceMount_does_not_publish_the_height_variable_while_closed()
    {
        using var r = TestRenderer.Render(NewCollapsible(forceMount: true));
        var (_, trigger, content) = Parts(r);

        r.SetRect(content, new Rect(0, 0, 300, 120));
        Assert.False(content.HasAttribute("hidden"));
        Assert.DoesNotContain("--nwui-collapsible-content-height", content.GetAttribute("style") ?? "");

        r.Click(trigger);
        Assert.Equal("--nwui-collapsible-content-height:120px", content.GetAttribute("style"));

        r.Click(trigger);
        Assert.False(content.HasAttribute("hidden"));
        Assert.DoesNotContain("--nwui-collapsible-content-height", content.GetAttribute("style") ?? "");
    }

    [Fact]
    public void The_callers_attributes_and_style_land_on_every_part()
    {
        using var r = TestRenderer.Render(NewCollapsible(
            rootAttributes: [Class("faq"), Attr("data-testid", "collapsible-root")],
            triggerAttributes: [Class("faq-trigger"), Attr("aria-label", "Shipping details")],
            contentAttributes: [Class("faq-content"), Attr("style", "color:red")]));

        var (root, trigger, content) = Parts(r);
        Assert.Equal("faq", root.GetAttribute("class"));
        Assert.Equal("collapsible", root.GetAttribute("data-slot"));
        Assert.Equal("closed", root.GetAttribute("data-state"));

        Assert.Equal("faq-trigger", trigger.GetAttribute("class"));
        Assert.Equal("collapsible-trigger", trigger.GetAttribute("data-slot"));
        Assert.Equal("Shipping details", trigger.GetAttribute("aria-label"));

        Assert.Equal("faq-content", content.GetAttribute("class"));
        Assert.Equal("collapsible-content", content.GetAttribute("data-slot"));
        Assert.Equal("region", content.GetAttribute("role"));
        Assert.Equal("color:red", content.GetAttribute("style"));

        // The measured height variable is joined before the caller's style.
        r.SetRect(content, new Rect(0, 0, 300, 96));
        r.Click(trigger);
        var style = content.GetAttribute("style");
        Assert.Contains("--nwui-collapsible-content-height:96px", style);
        Assert.Contains("color:red", style);
    }

    [Fact]
    public void Parts_outside_a_Collapsible_throw_the_context_error()
    {
        var triggerError = Assert.Throws<InvalidOperationException>(() =>
            TestRenderer.Render(new CollapsibleTrigger { ChildContent = new Slot(() => Text("Trigger")) }));
        Assert.Contains("NetWasm.UI.BareComponents.Collapsible", triggerError.Message);

        var contentError = Assert.Throws<InvalidOperationException>(() =>
            TestRenderer.Render(new CollapsibleContent { ChildContent = new Slot(() => Text("Content")) }));
        Assert.Contains("NetWasm.UI.BareComponents.Collapsible", contentError.Message);
    }
}
