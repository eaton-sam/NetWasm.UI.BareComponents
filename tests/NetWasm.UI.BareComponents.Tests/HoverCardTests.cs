using System.Collections.Generic;
using NetWasm.UI;
using NetWasm.UI.Dom;
using NetWasm.UI.Reactive;
using NetWasm.UI.Testing;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents.Tests;

/// <summary>
/// Covers <see cref="HoverCard"/> and its parts: a hover-intent wrapper over the popover
/// primitive. Rendering and slots, the trigger's ARIA, the open/close delays on the fake
/// clock (<see cref="TestRenderer.AdvanceTime"/>), cancelling a pending open or close by
/// re-entering, pointer and focus in the content keeping the card open, the immediate open
/// on focus and the delayed close on blur, touch being ignored by the hover intent, the
/// inherited click toggle and light dismiss (<c>beforetoggle</c>, as in the popover tests),
/// placement <c>data-*</c> attributes, controlled/uncontrolled state, caller attributes and
/// handlers on every part, timer disposal on removal, and parts outside the root throwing.
/// </summary>
public class HoverCardTests
{
    private static HoverCardTrigger MakeTrigger(Content[]? attributes = null)
    {
        var trigger = new HoverCardTrigger { ChildContent = new Slot(() => Text("@sam")) };
        if (attributes is not null) trigger.Attributes = attributes;
        return trigger;
    }

    private static HoverCardContent MakeContent(
        string side = "bottom",
        string align = "center",
        bool autoFocus = false,
        Content[]? attributes = null)
    {
        var content = new HoverCardContent
        {
            Side = side,
            Align = align,
            AutoFocus = autoFocus,
            ChildContent = new Slot(() => P("Sam — building components.")),
        };
        if (attributes is not null) content.Attributes = attributes;
        return content;
    }

    private static HoverCard NewHoverCard(
        List<bool>? changes = null,
        Signal<bool>? open = null,
        bool defaultOpen = false,
        int openDelay = 200,
        int closeDelay = 100,
        string side = "bottom",
        string align = "center",
        bool autoFocus = false,
        Content[]? rootAttributes = null,
        Content[]? triggerAttributes = null,
        Content[]? contentAttributes = null) => new()
    {
        Open = open,
        DefaultOpen = defaultOpen,
        OnOpenChange = changes is null ? null : changes.Add,
        OpenDelay = openDelay,
        CloseDelay = closeDelay,
        Attributes = rootAttributes ?? [Attr("data-testid", "hover-card-root")],
        ChildContent = new Slot(() => new Content[]
        {
            MakeTrigger(triggerAttributes),
            MakeContent(side, align, autoFocus, contentAttributes),
        }),
    };

    private static (TestElement Root, TestElement Trigger, TestElement Content) Parts(TestRenderer r, string rootTestId = "hover-card-root") =>
        (r.Find($"[data-testid={rootTestId}]"),
         r.Find("button[data-slot=hover-card-trigger]"),
         r.Find("[data-slot=hover-card-content]"));

    [Fact]
    public void Renders_root_trigger_and_content_with_slots_state_and_trigger_aria()
    {
        using var r = TestRenderer.Render(NewHoverCard());
        var (root, trigger, content) = Parts(r);

        Assert.Equal("hover-card", root.GetAttribute("data-slot"));
        Assert.Equal("closed", root.GetAttribute("data-state"));

        Assert.Equal("@sam", trigger.Text);
        Assert.Equal("button", trigger.GetAttribute("type"));
        Assert.Equal("dialog", trigger.GetAttribute("aria-haspopup"));
        Assert.Equal("false", trigger.GetAttribute("aria-expanded"));
        Assert.Equal("closed", trigger.GetAttribute("data-state"));

        Assert.Equal("dialog", content.GetAttribute("role"));
        Assert.Equal("auto", content.GetAttribute("popover"));
        Assert.Equal("closed", content.GetAttribute("data-state"));
        Assert.Equal("bottom", content.GetAttribute("data-side"));
        Assert.Equal("center", content.GetAttribute("data-align"));
        // A hover card does not steal focus on open.
        Assert.Null(content.GetAttribute("tabindex"));
        Assert.Equal(content.GetAttribute("id"), trigger.GetAttribute("aria-controls"));

        Assert.Equal("Sam — building components.", content.Text);
    }

    [Fact]
    public void Hover_opens_after_OpenDelay_and_leaving_closes_after_CloseDelay()
    {
        var changes = new List<bool>();
        using var r = TestRenderer.Render(NewHoverCard(changes));
        var (root, trigger, content) = Parts(r);

        TestKit.PointerEnter(r, trigger);
        r.AdvanceTime(199);
        Assert.Equal("closed", content.GetAttribute("data-state"));
        Assert.Empty(changes);

        r.AdvanceTime(1);
        Assert.Equal("open", content.GetAttribute("data-state"));
        Assert.Equal("open", root.GetAttribute("data-state"));
        Assert.Equal("true", trigger.GetAttribute("aria-expanded"));
        Assert.Equal([true], changes);

        TestKit.PointerLeave(r, trigger);
        r.AdvanceTime(99);
        Assert.Equal("open", content.GetAttribute("data-state"));

        r.AdvanceTime(1);
        Assert.Equal("closed", content.GetAttribute("data-state"));
        Assert.Equal([true, false], changes);
    }

    [Fact]
    public void The_delays_default_to_700_and_300()
    {
        using var r = TestRenderer.Render(new HoverCard
        {
            ChildContent = new Slot(() => new Content[]
            {
                new HoverCardTrigger { ChildContent = new Slot(() => Text("@sam")) },
                new HoverCardContent { ChildContent = new Slot(() => Text("Preview")) },
            }),
        });
        var trigger = r.Find("button[data-slot=hover-card-trigger]");
        var content = r.Find("[data-slot=hover-card-content]");

        TestKit.PointerEnter(r, trigger);
        r.AdvanceTime(699);
        Assert.Equal("closed", content.GetAttribute("data-state"));
        r.AdvanceTime(1);
        Assert.Equal("open", content.GetAttribute("data-state"));

        TestKit.PointerLeave(r, trigger);
        r.AdvanceTime(299);
        Assert.Equal("open", content.GetAttribute("data-state"));
        r.AdvanceTime(1);
        Assert.Equal("closed", content.GetAttribute("data-state"));
    }

    [Fact]
    public void Leaving_before_the_open_delay_cancels_the_opening()
    {
        var changes = new List<bool>();
        using var r = TestRenderer.Render(NewHoverCard(changes));
        var trigger = r.Find("button[data-slot=hover-card-trigger]");
        var content = r.Find("[data-slot=hover-card-content]");

        TestKit.PointerEnter(r, trigger);
        r.AdvanceTime(100);
        TestKit.PointerLeave(r, trigger);
        r.AdvanceTime(1000);

        Assert.Equal("closed", content.GetAttribute("data-state"));
        Assert.Empty(changes);
    }

    [Fact]
    public void Re_entering_the_trigger_cancels_a_pending_close()
    {
        var changes = new List<bool>();
        using var r = TestRenderer.Render(NewHoverCard(changes));
        var trigger = r.Find("button[data-slot=hover-card-trigger]");
        var content = r.Find("[data-slot=hover-card-content]");

        TestKit.PointerEnter(r, trigger);
        r.AdvanceTime(200);
        Assert.Equal("open", content.GetAttribute("data-state"));

        TestKit.PointerLeave(r, trigger);
        r.AdvanceTime(50);
        TestKit.PointerEnter(r, trigger);
        r.AdvanceTime(1000);
        Assert.Equal("open", content.GetAttribute("data-state"));
        Assert.Equal([true], changes);

        TestKit.PointerLeave(r, trigger);
        r.AdvanceTime(100);
        Assert.Equal("closed", content.GetAttribute("data-state"));
        Assert.Equal([true, false], changes);
    }

    [Fact]
    public void Pointer_events_on_the_content_keep_it_open_and_leaving_it_closes()
    {
        var changes = new List<bool>();
        using var r = TestRenderer.Render(NewHoverCard(changes));
        var trigger = r.Find("button[data-slot=hover-card-trigger]");
        var content = r.Find("[data-slot=hover-card-content]");

        TestKit.PointerEnter(r, trigger);
        r.AdvanceTime(200);
        Assert.Equal("open", content.GetAttribute("data-state"));

        // Leave the trigger, then move into the content before the close delay elapses.
        TestKit.PointerLeave(r, trigger);
        r.AdvanceTime(50);
        TestKit.PointerEnter(r, content);
        r.AdvanceTime(1000);
        Assert.Equal("open", content.GetAttribute("data-state"));
        Assert.Equal([true], changes);

        TestKit.PointerLeave(r, content);
        r.AdvanceTime(99);
        Assert.Equal("open", content.GetAttribute("data-state"));
        r.AdvanceTime(1);
        Assert.Equal("closed", content.GetAttribute("data-state"));
        Assert.Equal([true, false], changes);
    }

    [Fact]
    public void Focus_opens_immediately_and_blur_closes_after_the_close_delay()
    {
        var changes = new List<bool>();
        using var r = TestRenderer.Render(NewHoverCard(changes));
        var trigger = r.Find("button[data-slot=hover-card-trigger]");
        var content = r.Find("[data-slot=hover-card-content]");

        r.Focus(trigger);

        // No AdvanceTime: focus opens at once.
        Assert.Equal("open", content.GetAttribute("data-state"));
        Assert.Equal([true], changes);

        r.Dispatch(trigger, new DomEvent("blur"));
        r.AdvanceTime(99);
        Assert.Equal("open", content.GetAttribute("data-state"));

        r.AdvanceTime(1);
        Assert.Equal("closed", content.GetAttribute("data-state"));
        Assert.Equal([true, false], changes);
    }

    [Fact]
    public void Focusout_closes_after_the_close_delay_too()
    {
        var changes = new List<bool>();
        using var r = TestRenderer.Render(NewHoverCard(changes));
        var trigger = r.Find("button[data-slot=hover-card-trigger]");
        var content = r.Find("[data-slot=hover-card-content]");

        r.Focus(trigger);
        Assert.Equal("open", content.GetAttribute("data-state"));

        r.Dispatch(trigger, new DomEvent("focusout"));
        r.AdvanceTime(100);

        Assert.Equal("closed", content.GetAttribute("data-state"));
        Assert.Equal([true, false], changes);
    }

    [Fact]
    public void Focus_supersedes_a_pending_hover_open_without_a_second_report()
    {
        var changes = new List<bool>();
        using var r = TestRenderer.Render(NewHoverCard(changes));
        var trigger = r.Find("button[data-slot=hover-card-trigger]");
        var content = r.Find("[data-slot=hover-card-content]");

        TestKit.PointerEnter(r, trigger);
        r.AdvanceTime(100);
        r.Focus(trigger);

        Assert.Equal("open", content.GetAttribute("data-state"));
        r.AdvanceTime(1000);
        Assert.Equal([true], changes);
    }

    [Fact]
    public void Touch_pointer_events_do_not_open_it_but_a_tap_toggles_it()
    {
        using var r = TestRenderer.Render(NewHoverCard());
        var trigger = r.Find("button[data-slot=hover-card-trigger]");
        var content = r.Find("[data-slot=hover-card-content]");

        TestKit.PointerEnter(r, trigger, "touch");
        r.AdvanceTime(1000);
        Assert.Equal("closed", content.GetAttribute("data-state"));

        // The press reaches the trigger as a click, which toggles through the primitive.
        r.Click(trigger);
        Assert.Equal("open", content.GetAttribute("data-state"));
    }

    [Fact]
    public void Clicking_the_trigger_toggles_through_the_primitive()
    {
        var changes = new List<bool>();
        using var r = TestRenderer.Render(NewHoverCard(changes));
        var trigger = r.Find("button[data-slot=hover-card-trigger]");
        var content = r.Find("[data-slot=hover-card-content]");

        r.Click(trigger);
        Assert.Equal("open", content.GetAttribute("data-state"));
        Assert.Equal([true], changes);

        r.Click(trigger);
        Assert.Equal("closed", content.GetAttribute("data-state"));
        Assert.Equal([true, false], changes);
    }

    [Fact]
    public void A_light_dismiss_closes_reports_and_cancels_the_pending_close()
    {
        var changes = new List<bool>();
        using var r = TestRenderer.Render(NewHoverCard(changes));
        var trigger = r.Find("button[data-slot=hover-card-trigger]");
        var content = r.Find("[data-slot=hover-card-content]");

        TestKit.PointerEnter(r, trigger);
        r.AdvanceTime(200);

        // Start the delayed close, then the browser's Escape/outside-click close arrives.
        TestKit.PointerLeave(r, trigger);
        r.Dispatch(content, new DomEvent("beforetoggle") { NewState = "closed" });

        Assert.Equal("closed", content.GetAttribute("data-state"));
        Assert.Equal([true, false], changes);

        // No stale timer reopens or re-reports anything.
        r.AdvanceTime(1000);
        Assert.Equal("closed", content.GetAttribute("data-state"));
        Assert.Equal([true, false], changes);
    }

    [Fact]
    public void Controlled_hover_card_follows_the_callers_signal_without_reporting_caller_writes()
    {
        var changes = new List<bool>();
        var open = new Signal<bool>(false);
        using var r = TestRenderer.Render(NewHoverCard(changes, open));
        var trigger = r.Find("button[data-slot=hover-card-trigger]");
        var content = r.Find("[data-slot=hover-card-content]");

        open.Value = true;
        Assert.Equal("open", content.GetAttribute("data-state"));

        open.Value = false;
        Assert.Equal("closed", content.GetAttribute("data-state"));
        Assert.Empty(changes);

        // A user change (the hover timer) reports and writes the bound signal.
        TestKit.PointerEnter(r, trigger);
        r.AdvanceTime(200);
        Assert.True(open.Value);
        Assert.Equal([true], changes);
    }

    [Fact]
    public void Uncontrolled_hover_card_starts_from_DefaultOpen()
    {
        var changes = new List<bool>();
        using var r = TestRenderer.Render(NewHoverCard(changes, defaultOpen: true));
        var content = r.Find("[data-slot=hover-card-content]");

        Assert.Equal("open", content.GetAttribute("data-state"));
        Assert.Empty(changes);
    }

    [Fact]
    public void The_placement_props_and_opted_in_AutoFocus_are_published_on_the_content()
    {
        using var r = TestRenderer.Render(NewHoverCard(side: "right", align: "start", autoFocus: true));
        var content = r.Find("[data-slot=hover-card-content]");

        Assert.Equal("right", content.GetAttribute("data-side"));
        Assert.Equal("start", content.GetAttribute("data-align"));
        Assert.Equal("-1", content.GetAttribute("tabindex"));
    }

    [Fact]
    public void The_callers_attributes_and_handlers_land_on_every_part()
    {
        var callerEntered = false;
        var hoverCard = NewHoverCard(
            rootAttributes: [Attr("data-testid", "the-root")],
            triggerAttributes:
            [
                Attr("data-testid", "the-trigger"),
                On("pointerenter", () => callerEntered = true),
            ],
            contentAttributes: [Attr("data-testid", "the-content"), Attr("aria-label", "Sam")]);

        using var r = TestRenderer.Render(hoverCard);

        Assert.Equal("hover-card", r.Find("[data-testid=the-root]").GetAttribute("data-slot"));
        var trigger = r.Find("[data-testid=the-trigger]");
        Assert.Equal("hover-card-trigger", trigger.GetAttribute("data-slot"));
        var content = r.Find("[data-testid=the-content]");
        Assert.Equal("hover-card-content", content.GetAttribute("data-slot"));
        Assert.Equal("Sam", content.GetAttribute("aria-label"));

        // The caller's own pointerenter handler runs alongside the hover intent.
        TestKit.PointerEnter(r, trigger);
        Assert.True(callerEntered);
        r.AdvanceTime(200);
        Assert.Equal("open", content.GetAttribute("data-state"));
    }

    [Fact]
    public void Removing_the_hover_card_disposes_its_pending_timers()
    {
        var host = new ConditionalHoverCard();
        using var r = TestRenderer.Render(host);
        var trigger = r.Find("button[data-slot=hover-card-trigger]");

        TestKit.PointerEnter(r, trigger);
        host.Show.Value = false;
        r.AdvanceTime(1000);

        Assert.Empty(host.Changes);
    }

    [Fact]
    public void Parts_outside_a_HoverCard_throw_the_context_error()
    {
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(MakeTrigger()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(MakeContent()));
    }

    [Fact]
    public void HoverCard_parts_inside_a_plain_Popover_also_throw()
    {
        // The parts read the HoverCard context first, so a popover's context is not enough.
        var popover = new Popover
        {
            ChildContent = new Slot(() => new Content[]
            {
                new HoverCardTrigger { ChildContent = new Slot(() => Text("@sam")) },
            }),
        };

        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(popover));
    }

    /// <summary>A hover card whose presence is driven by a signal, for the timer-disposal test.</summary>
    private sealed class ConditionalHoverCard : Component
    {
        public readonly Signal<bool> Show = new(true);
        public readonly List<bool> Changes = new();

        protected override Node Build() =>
            Div(When(() => Show.Value, () => Div(NewHoverCard(Changes))));
    }
}
