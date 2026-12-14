using System;
using System.Collections.Generic;
using NetWasm.UI;
using NetWasm.UI.Dom;
using NetWasm.UI.Reactive;
using NetWasm.UI.Testing;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents.Tests;

/// <summary>
/// Covers <see cref="Tooltip"/>, <see cref="TooltipTrigger"/>, <see cref="TooltipContent"/>
/// and <see cref="TooltipProvider"/>, which wrap the <c>NwUi.Primitives.Tooltip</c> primitive:
/// rendering and slots, the trigger's <c>aria-describedby</c> wiring, hover delay and the
/// primitive's fixed close grace on the fake clock (<see cref="TestRenderer.AdvanceTime"/>),
/// instant open on keyboard focus, touch being ignored, Escape/click closing, moving into
/// the content, the provider's shared delays and skip window, controlled/uncontrolled state,
/// caller attributes on every part, and parts outside the root throwing.
/// </summary>
public class TooltipTests
{
    // The primitive's fixed grace between the pointer leaving and the close (TooltipState.CloseGraceMs).
    private const int CloseGraceMs = 100;

    private static TooltipTrigger MakeTrigger(string name) => new()
    {
        Attributes = [Class("trigger-" + name), Attr("aria-label", "Add")],
        ChildContent = new Slot(() => Text("+")),
    };

    private static TooltipContent MakeContent(string name, string side = "top", string align = "center") => new()
    {
        Side = side,
        Align = align,
        Attributes = [Class("content-" + name)],
        ChildContent = new Slot(() => Text("Add to library")),
    };

    private static Tooltip NewTooltip(
        string name,
        List<bool>? changes = null,
        Signal<bool>? open = null,
        bool defaultOpen = false,
        int? delayMs = null,
        string side = "top",
        string align = "center",
        Content[]? rootAttributes = null,
        Content[]? triggerAttributes = null,
        Content[]? contentAttributes = null) => new()
    {
        Open = open,
        DefaultOpen = defaultOpen,
        DelayMs = delayMs,
        OnOpenChange = changes is null ? null : changes.Add,
        Attributes = rootAttributes ?? [Attr("data-testid", "tooltip-root-" + name)],
        ChildContent = new Slot(() => new Content[]
        {
            WithAttributes(MakeTrigger(name), triggerAttributes),
            WithAttributes(MakeContent(name, side, align), contentAttributes),
        }),
    };

    private static T WithAttributes<T>(T part, Content[]? attributes) where T : Component
    {
        if (attributes is not null) part.Attributes = attributes;
        return part;
    }

    private static TooltipProvider NewProvider(int delayMs, int skipDelayMs, params Tooltip[] tooltips) => new()
    {
        DelayMs = delayMs,
        SkipDelayMs = skipDelayMs,
        Attributes = [Attr("data-testid", "tooltip-provider")],
        ChildContent = new Slot(() => Array.ConvertAll(tooltips, t => (Content)t)),
    };

    private static (TestElement Trigger, TestElement Content) Parts(TestRenderer r, string name = "a") =>
        (r.Find(".trigger-" + name), r.Find(".content-" + name));

    private static DomEvent Enter(string pointerType = "mouse") => new("pointerenter") { PointerType = pointerType };

    private static DomEvent Leave() => new("pointerleave") { PointerType = "mouse" };

    [Fact]
    public void Renders_provider_root_trigger_and_content_with_slots_and_state()
    {
        using var r = TestRenderer.Render(NewProvider(500, 300, NewTooltip("a")));

        var provider = r.Find("[data-testid=tooltip-provider]");
        Assert.Equal("tooltip-provider", provider.GetAttribute("data-slot"));

        var root = r.Find("[data-testid=tooltip-root-a]");
        Assert.Equal("tooltip", root.GetAttribute("data-slot"));
        Assert.Equal("closed", root.GetAttribute("data-state"));

        var (trigger, content) = Parts(r);
        Assert.Equal("tooltip-trigger", trigger.GetAttribute("data-slot"));
        Assert.Equal("button", trigger.GetAttribute("type"));
        Assert.Equal("Add", trigger.GetAttribute("aria-label"));
        Assert.Null(trigger.GetAttribute("aria-describedby"));
        Assert.Equal("closed", trigger.GetAttribute("data-state"));

        Assert.Equal("tooltip-content", content.GetAttribute("data-slot"));
        Assert.Equal("tooltip", content.GetAttribute("role"));
        Assert.Equal("manual", content.GetAttribute("popover"));
        Assert.Null(content.GetAttribute("tabindex"));
        Assert.Equal("closed", content.GetAttribute("data-state"));
        Assert.Equal("top", content.GetAttribute("data-side"));
        Assert.Equal("center", content.GetAttribute("data-align"));
    }

    [Fact]
    public void Hover_opens_after_the_provider_delay_and_leaving_closes_after_the_grace()
    {
        var changes = new List<bool>();
        using var r = TestRenderer.Render(NewProvider(500, 300, NewTooltip("a", changes)));
        var (trigger, content) = Parts(r);

        TestKit.PointerEnter(r, trigger);
        r.AdvanceTime(499);
        Assert.Equal("closed", content.GetAttribute("data-state"));

        r.AdvanceTime(1);
        Assert.Equal("delayed-open", content.GetAttribute("data-state"));
        Assert.Equal("delayed-open", trigger.GetAttribute("data-state"));
        Assert.Equal("delayed-open", r.Find("[data-testid=tooltip-root-a]").GetAttribute("data-state"));
        Assert.Equal(content.GetAttribute("id"), trigger.GetAttribute("aria-describedby"));
        Assert.Equal([true], changes);

        TestKit.PointerLeave(r, trigger);
        r.AdvanceTime(CloseGraceMs - 1);
        Assert.Equal("delayed-open", content.GetAttribute("data-state"));

        r.AdvanceTime(1);
        Assert.Equal("closed", content.GetAttribute("data-state"));
        Assert.Null(trigger.GetAttribute("aria-describedby"));
        Assert.Equal([true, false], changes);
    }

    [Fact]
    public void Without_a_provider_the_default_delay_is_700ms()
    {
        using var r = TestRenderer.Render(NewTooltip("a"));
        var (trigger, content) = Parts(r);

        r.Dispatch(trigger, Enter());
        r.AdvanceTime(699);
        Assert.Equal("closed", content.GetAttribute("data-state"));

        r.AdvanceTime(1);
        Assert.Equal("delayed-open", content.GetAttribute("data-state"));
    }

    [Fact]
    public void A_per_tooltip_DelayMs_overrides_the_providers()
    {
        using var r = TestRenderer.Render(NewProvider(500, 300, NewTooltip("a", delayMs: 200)));
        var (trigger, content) = Parts(r);

        r.Dispatch(trigger, Enter());
        r.AdvanceTime(199);
        Assert.Equal("closed", content.GetAttribute("data-state"));

        r.AdvanceTime(1);
        Assert.Equal("delayed-open", content.GetAttribute("data-state"));
    }

    [Fact]
    public void Leaving_before_the_delay_cancels_the_opening()
    {
        var changes = new List<bool>();
        using var r = TestRenderer.Render(NewTooltip("a", changes, delayMs: 200));
        var (trigger, content) = Parts(r);

        r.Dispatch(trigger, Enter("pen"));
        r.AdvanceTime(150);
        r.Dispatch(trigger, Leave());
        r.AdvanceTime(500);

        Assert.Equal("closed", content.GetAttribute("data-state"));
        Assert.Empty(changes);
    }

    [Fact]
    public void Touch_does_not_open_it()
    {
        using var r = TestRenderer.Render(NewTooltip("a"));
        var (trigger, content) = Parts(r);

        r.Dispatch(trigger, Enter("touch"));
        r.AdvanceTime(1000);
        Assert.Equal("closed", content.GetAttribute("data-state"));

        // A tap: the focus that follows the press is not keyboard focus.
        r.Dispatch(trigger, new DomEvent("pointerdown") { PointerType = "touch" });
        r.Focus(trigger);
        r.Click(trigger);
        Assert.Equal("closed", content.GetAttribute("data-state"));
    }

    [Fact]
    public void Keyboard_focus_opens_at_once_and_blur_closes_it_without_taking_focus()
    {
        var changes = new List<bool>();
        using var r = TestRenderer.Render(NewTooltip("a", changes));
        var (trigger, content) = Parts(r);

        r.Focus(trigger);

        Assert.Equal("instant-open", content.GetAttribute("data-state"));
        Assert.Equal("instant-open", trigger.GetAttribute("data-state"));
        Assert.Equal(content.GetAttribute("id"), trigger.GetAttribute("aria-describedby"));
        // The tooltip never takes focus.
        Assert.Equal(trigger, r.Focused);
        Assert.Equal([true], changes);

        r.Dispatch(trigger, new DomEvent("focusout"));

        Assert.Equal("closed", content.GetAttribute("data-state"));
        Assert.Equal([true, false], changes);
    }

    [Fact]
    public void Escape_and_a_click_on_the_trigger_close_it()
    {
        var changes = new List<bool>();
        using var r = TestRenderer.Render(NewTooltip("a", changes));
        var (trigger, content) = Parts(r);

        r.Focus(trigger);
        TestKit.Escape(r, trigger);
        Assert.Equal("closed", content.GetAttribute("data-state"));

        // Past the skip window, so the hover waits for the delay again.
        r.AdvanceTime(300);
        r.Dispatch(trigger, Enter());
        r.AdvanceTime(700);
        Assert.Equal("delayed-open", content.GetAttribute("data-state"));

        r.Click(trigger);
        Assert.Equal("closed", content.GetAttribute("data-state"));
        Assert.Equal([true, false, true, false], changes);

        // Escape is only listened for while open.
        TestKit.Escape(r, trigger);
        Assert.Equal([true, false, true, false], changes);
    }

    [Fact]
    public void Moving_the_pointer_into_the_content_keeps_it_open()
    {
        using var r = TestRenderer.Render(NewTooltip("a"));
        var (trigger, content) = Parts(r);
        r.Dispatch(trigger, Enter());
        r.AdvanceTime(700);

        r.Dispatch(trigger, Leave());
        r.AdvanceTime(50);
        r.Dispatch(content, Enter());
        r.AdvanceTime(1000);
        Assert.Equal("delayed-open", content.GetAttribute("data-state"));

        r.Dispatch(content, Leave());
        r.AdvanceTime(CloseGraceMs);
        Assert.Equal("closed", content.GetAttribute("data-state"));
    }

    [Fact]
    public void The_provider_skips_the_delay_right_after_a_tooltip_closed()
    {
        using var r = TestRenderer.Render(NewProvider(500, 300, NewTooltip("a"), NewTooltip("b"), NewTooltip("c")));
        var (a, contentA) = Parts(r, "a");
        var (b, contentB) = Parts(r, "b");
        var (c, contentC) = Parts(r, "c");

        r.Dispatch(a, Enter());
        r.AdvanceTime(499);
        Assert.Equal("closed", contentA.GetAttribute("data-state"));
        r.AdvanceTime(1);
        Assert.Equal("delayed-open", contentA.GetAttribute("data-state"));

        // Straight on to the next trigger, inside the skip window: it opens at once.
        r.Dispatch(a, Leave());
        r.AdvanceTime(CloseGraceMs);
        Assert.Equal("closed", contentA.GetAttribute("data-state"));
        r.AdvanceTime(299 - CloseGraceMs);
        r.Dispatch(b, Enter());
        Assert.Equal("closed", contentA.GetAttribute("data-state"));
        Assert.Equal("instant-open", contentB.GetAttribute("data-state"));

        // Past the skip delay the delay is back.
        r.Dispatch(b, Leave());
        r.AdvanceTime(CloseGraceMs + 300);
        r.Dispatch(c, Enter());
        Assert.Equal("closed", contentC.GetAttribute("data-state"));
        r.AdvanceTime(500);
        Assert.Equal("delayed-open", contentC.GetAttribute("data-state"));
    }

    [Fact]
    public void Opening_one_tooltip_closes_the_other_in_the_same_provider()
    {
        var changes = new List<bool>();
        using var r = TestRenderer.Render(NewProvider(500, 300, NewTooltip("a", changes), NewTooltip("b")));
        var (a, contentA) = Parts(r, "a");
        var (b, contentB) = Parts(r, "b");

        r.Focus(a);
        r.Dispatch(b, Enter());

        Assert.Equal("closed", contentA.GetAttribute("data-state"));
        Assert.Equal("instant-open", contentB.GetAttribute("data-state"));
        Assert.Equal([true, false], changes);
    }

    [Fact]
    public void The_placement_props_are_published_on_the_content()
    {
        using var r = TestRenderer.Render(NewTooltip("a", side: "right", align: "start"));
        var (_, content) = Parts(r);

        Assert.Equal("right", content.GetAttribute("data-side"));
        Assert.Equal("start", content.GetAttribute("data-align"));
    }

    [Fact]
    public void Controlled_tooltip_follows_the_callers_signal_without_reporting_it()
    {
        var open = new Signal<bool>(false);
        var changes = new List<bool>();
        using var r = TestRenderer.Render(NewTooltip("a", changes, open));
        var (trigger, content) = Parts(r);

        open.Value = true;
        Assert.Equal("instant-open", content.GetAttribute("data-state"));
        Assert.Equal(content.GetAttribute("id"), trigger.GetAttribute("aria-describedby"));

        open.Value = false;
        Assert.Equal("closed", content.GetAttribute("data-state"));
        Assert.Empty(changes);

        r.Focus(trigger);
        Assert.True(open.Value);
        Assert.Equal([true], changes);
    }

    [Fact]
    public void DefaultOpen_starts_open()
    {
        using var r = TestRenderer.Render(NewTooltip("a", defaultOpen: true, side: "right"));
        var (trigger, content) = Parts(r);

        Assert.Equal("instant-open", content.GetAttribute("data-state"));
        Assert.Equal("right", content.GetAttribute("data-side"));
        Assert.Equal(content.GetAttribute("id"), trigger.GetAttribute("aria-describedby"));
    }

    [Fact]
    public void The_callers_attributes_land_on_every_part()
    {
        var tooltip = NewTooltip(
            "a",
            rootAttributes: [Attr("data-testid", "the-root")],
            triggerAttributes: [Attr("data-testid", "the-trigger"), Attr("aria-label", "Add")],
            contentAttributes: [Attr("data-testid", "the-content")]);
        using var r = TestRenderer.Render(NewProvider(700, 300, tooltip));

        Assert.Equal("tooltip-provider", r.Find("[data-testid=tooltip-provider]").GetAttribute("data-slot"));
        Assert.Equal("tooltip", r.Find("[data-testid=the-root]").GetAttribute("data-slot"));
        Assert.Equal("tooltip-trigger", r.Find("[data-testid=the-trigger]").GetAttribute("data-slot"));
        var content = r.Find("[data-testid=the-content]");
        Assert.Equal("tooltip-content", content.GetAttribute("data-slot"));
        // The parts' own wiring survives the caller's attributes.
        Assert.Equal("Add", r.Find("[data-testid=the-trigger]").GetAttribute("aria-label"));
        Assert.Equal("tooltip", content.GetAttribute("role"));
    }

    [Fact]
    public void Parts_outside_a_Tooltip_throw_the_context_error()
    {
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(MakeTrigger("a")));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(MakeContent("a")));

        // A provider alone is not enough: the parts still need their Tooltip root.
        var providerOnly = new TooltipProvider
        {
            ChildContent = new Slot(() => MakeTrigger("a")),
        };
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(providerOnly));
    }
}
