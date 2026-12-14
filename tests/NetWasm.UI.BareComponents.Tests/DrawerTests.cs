using System.Collections.Generic;
using NetWasm.UI;
using NetWasm.UI.Dom;
using NetWasm.UI.Reactive;
using NetWasm.UI.Testing;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents.Tests;

/// <summary>
/// Covers <see cref="Drawer"/> and its parts, a side sheet on the dialog primitive: rendering
/// and slots, the dialog role and title/description wiring, trigger/close open-close
/// reporting, Escape (the native <c>cancel</c> event), backdrop dismissal, focus into the
/// drawer and back to the trigger, <c>data-placement</c> (default, explicit and reactive),
/// controlled/uncontrolled state, caller attributes on every part, and parts outside the root
/// throwing.
/// </summary>
public class DrawerTests
{
    private static DrawerTrigger MakeTrigger() => new() { ChildContent = new Slot(() => Text("Open")) };

    private static DrawerContent MakeContent(bool autoFocus = true) => new()
    {
        AutoFocus = autoFocus,
        ChildContent = new Slot(() => new Content[]
        {
            new DrawerTitle { ChildContent = new Slot(() => Text("Settings")) },
            new DrawerDescription { ChildContent = new Slot(() => Text("Adjust the drawer.")) },
            new DrawerClose { Attributes = [Class("close")], ChildContent = new Slot(() => Text("Close")) },
        }),
    };

    private static Drawer NewDrawer(
        List<bool> changes,
        Signal<bool>? open = null,
        bool defaultOpen = false,
        Prop<string>? placement = null,
        bool autoFocus = true) => new()
    {
        Open = open,
        DefaultOpen = defaultOpen,
        Placement = placement ?? "right",
        OnOpenChange = changes.Add,
        Attributes = [Attr("data-testid", "drawer-root")],
        ChildContent = new Slot(() => new Content[]
        {
            MakeTrigger(),
            MakeContent(autoFocus),
        }),
    };

    [Fact]
    public void Renders_root_trigger_content_title_and_close_with_slots_state_and_default_placement()
    {
        using var r = TestRenderer.Render(NewDrawer([]));

        var root = r.Find("[data-testid=drawer-root]");
        Assert.Equal("drawer", root.GetAttribute("data-slot"));
        Assert.Equal("closed", root.GetAttribute("data-state"));

        var trigger = r.Find("button[data-slot=drawer-trigger]");
        Assert.Equal("Open", trigger.Text);
        Assert.Equal("dialog", trigger.GetAttribute("aria-haspopup"));
        Assert.Equal("false", trigger.GetAttribute("aria-expanded"));
        Assert.Equal("closed", trigger.GetAttribute("data-state"));

        var content = r.Find("dialog[data-slot=drawer-content]");
        Assert.Equal("closed", content.GetAttribute("data-state"));
        Assert.Equal("right", content.GetAttribute("data-placement"));
        Assert.Equal(content.GetAttribute("id"), trigger.GetAttribute("aria-controls"));

        var title = r.Find("h2[data-slot=drawer-title]");
        Assert.Equal(title.GetAttribute("id"), content.GetAttribute("aria-labelledby"));

        var description = r.Find("p[data-slot=drawer-description]");
        Assert.Equal(description.GetAttribute("id"), content.GetAttribute("aria-describedby"));

        Assert.Equal("Close", r.Find("button[data-slot=drawer-close]").Text);
    }

    [Fact]
    public void Placement_is_published_on_the_content_and_follows_its_signal_reactively()
    {
        var placement = new Signal<string>("left");
        using var r = TestRenderer.Render(NewDrawer([], placement: placement));
        var content = r.Find("dialog[data-slot=drawer-content]");

        Assert.Equal("left", content.GetAttribute("data-placement"));

        placement.Value = "bottom";
        Assert.Equal("bottom", content.GetAttribute("data-placement"));

        placement.Value = "top";
        Assert.Equal("top", content.GetAttribute("data-placement"));
    }

    [Fact]
    public void An_explicit_placement_string_is_published_verbatim()
    {
        using var r = TestRenderer.Render(NewDrawer([], placement: "bottom"));

        Assert.Equal("bottom", r.Find("dialog[data-slot=drawer-content]").GetAttribute("data-placement"));
    }

    [Fact]
    public void Trigger_opens_close_closes_reporting_each_change_and_refocusing_the_trigger()
    {
        var changes = new List<bool>();
        using var r = TestRenderer.Render(NewDrawer(changes));
        var trigger = r.Find("button[data-slot=drawer-trigger]");
        var content = r.Find("dialog");

        r.Click(trigger);

        Assert.Equal("true", trigger.GetAttribute("aria-expanded"));
        Assert.Equal("open", content.GetAttribute("data-state"));
        Assert.Equal("open", r.Find("[data-testid=drawer-root]").GetAttribute("data-state"));
        Assert.Equal([true], changes);

        r.Click(r.Find(".close"));

        Assert.Equal("closed", content.GetAttribute("data-state"));
        Assert.Equal([true, false], changes);
        Assert.Equal(trigger, r.Focused);
    }

    [Fact]
    public void Escape_cancel_closes_and_reports()
    {
        var changes = new List<bool>();
        using var r = TestRenderer.Render(NewDrawer(changes));
        var content = r.Find("dialog");
        r.Click(r.Find("button[data-slot=drawer-trigger]"));

        // Escape on a modal dialog reaches it as the native cancel event.
        r.Dispatch(content, new DomEvent("cancel"));
        r.Dispatch(content, new DomEvent("close"));

        Assert.Equal("closed", content.GetAttribute("data-state"));
        Assert.Equal([true, false], changes);
    }

    [Fact]
    public void A_backdrop_press_and_click_closes_the_drawer()
    {
        var open = new Signal<bool>(true);
        using var r = TestRenderer.Render(NewDrawer([], open));
        var content = r.Find("dialog");
        r.SetRect(content, new Rect(400, 0, 400, 600));

        r.Dispatch(content, new DomEvent("pointerdown", clientX: 10, clientY: 300));
        r.Dispatch(content, new DomEvent("click", clientX: 10, clientY: 300));

        Assert.False(open.Value);
        Assert.Equal("closed", content.GetAttribute("data-state"));
    }

    [Fact]
    public void Controlled_drawer_follows_the_callers_signal_without_reporting_caller_writes()
    {
        var changes = new List<bool>();
        var open = new Signal<bool>(false);
        using var r = TestRenderer.Render(NewDrawer(changes, open));
        var content = r.Find("dialog");

        open.Value = true;
        Assert.Equal("open", content.GetAttribute("data-state"));

        open.Value = false;
        Assert.Equal("closed", content.GetAttribute("data-state"));
        Assert.Empty(changes);

        r.Click(r.Find("button[data-slot=drawer-trigger]"));
        Assert.True(open.Value);
        Assert.Equal([true], changes);
    }

    [Fact]
    public void Uncontrolled_drawer_starts_from_DefaultOpen_and_keeps_its_own_state()
    {
        var changes = new List<bool>();
        using var r = TestRenderer.Render(NewDrawer(changes, defaultOpen: true));
        var content = r.Find("dialog");
        Assert.Equal("open", content.GetAttribute("data-state"));

        r.Click(r.Find(".close"));

        Assert.Equal("closed", content.GetAttribute("data-state"));
        Assert.Equal([false], changes);
    }

    [Fact]
    public void Without_auto_focus_opening_focuses_the_sheet_itself()
    {
        using var r = TestRenderer.Render(NewDrawer([], autoFocus: false));
        var content = r.Find("dialog");
        Assert.Equal("-1", content.GetAttribute("tabindex"));

        r.Click(r.Find("button[data-slot=drawer-trigger]"));

        Assert.Equal(content, r.Focused);
    }

    [Fact]
    public void The_callers_attributes_land_on_every_part_and_keep_the_placement()
    {
        var title = new DrawerTitle
        {
            Attributes = [Attr("data-testid", "the-title")],
            ChildContent = new Slot(() => Text("Title")),
        };
        var description = new DrawerDescription
        {
            Attributes = [Attr("data-testid", "the-description")],
            ChildContent = new Slot(() => Text("Description")),
        };
        var close = new DrawerClose
        {
            Attributes = [Attr("data-testid", "the-close")],
            ChildContent = new Slot(() => Text("Close")),
        };
        var drawer = new Drawer
        {
            Placement = "left",
            Attributes = [Attr("data-testid", "the-root")],
            ChildContent = new Slot(() => new Content[]
            {
                new DrawerTrigger
                {
                    Attributes = [Attr("data-testid", "the-trigger")],
                    ChildContent = new Slot(() => Text("Open")),
                },
                new DrawerContent
                {
                    Attributes = [Attr("data-testid", "the-content")],
                    ChildContent = new Slot(() => new Content[] { title, description, close }),
                },
            }),
        };

        using var r = TestRenderer.Render(drawer);

        Assert.Equal("drawer", r.Find("[data-testid=the-root]").GetAttribute("data-slot"));
        Assert.Equal("drawer-trigger", r.Find("[data-testid=the-trigger]").GetAttribute("data-slot"));
        var content = r.Find("[data-testid=the-content]");
        Assert.Equal("drawer-content", content.GetAttribute("data-slot"));
        Assert.Equal("left", content.GetAttribute("data-placement"));
        Assert.Equal("drawer-title", r.Find("[data-testid=the-title]").GetAttribute("data-slot"));
        Assert.Equal("drawer-description", r.Find("[data-testid=the-description]").GetAttribute("data-slot"));
        Assert.Equal("drawer-close", r.Find("[data-testid=the-close]").GetAttribute("data-slot"));
    }

    [Fact]
    public void Parts_outside_a_Drawer_throw_the_context_error()
    {
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(MakeTrigger()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(MakeContent()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new DrawerTitle()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new DrawerDescription()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new DrawerClose()));
    }

    [Fact]
    public void Drawer_parts_inside_a_plain_Dialog_also_throw()
    {
        // The parts read the drawer context first, so a dialog's context is not enough.
        var dialog = new Dialog
        {
            ChildContent = new Slot(() => new DrawerTrigger { ChildContent = new Slot(() => Text("Open")) }),
        };

        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(dialog));
    }
}
