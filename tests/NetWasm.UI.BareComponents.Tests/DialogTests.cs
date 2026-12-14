using System.Collections.Generic;
using NetWasm.UI;
using NetWasm.UI.Dom;
using NetWasm.UI.Reactive;
using NetWasm.UI.Testing;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents.Tests;

/// <summary>
/// Covers <see cref="Dialog"/> and its parts, which wrap the <c>NwUi.Primitives.Dialog</c>
/// native-dialog primitive: rendering and slots, trigger/close open-close reporting, the
/// trigger's ARIA, title/description labelling, Escape (the native <c>cancel</c>/<c>close</c>
/// events the fake DOM dispatches), backdrop clicks (rect-based hit-testing), focus into the
/// dialog and back to the trigger, controlled/uncontrolled state, caller attributes on every
/// part, and parts outside the root throwing.
/// </summary>
public class DialogTests
{
    private static DialogTrigger MakeTrigger() => new() { ChildContent = new Slot(() => Text("Edit")) };

    private static DialogContent MakeContent(bool closeOnBackdrop = true, bool autoFocus = true, bool parts = true) => new()
    {
        CloseOnBackdrop = closeOnBackdrop,
        AutoFocus = autoFocus,
        ChildContent = new Slot(() => parts
            ? new Content[]
            {
                new DialogTitle { ChildContent = new Slot(() => Text("Edit profile")) },
                new DialogDescription { ChildContent = new Slot(() => Text("Change your name.")) },
                new DialogClose { Attributes = [Class("close")], ChildContent = new Slot(() => Text("Done")) },
            }
            : new Content[]
            {
                new DialogClose { Attributes = [Class("close")], ChildContent = new Slot(() => Text("Done")) },
            }),
    };

    private static Dialog NewDialog(
        List<bool> changes,
        Signal<bool>? open = null,
        bool defaultOpen = false,
        bool closeOnBackdrop = true,
        bool autoFocus = true,
        bool parts = true,
        Content[]? triggerAttributes = null,
        Content[]? contentAttributes = null) => new()
    {
        Open = open,
        DefaultOpen = defaultOpen,
        OnOpenChange = changes.Add,
        Attributes = [Attr("data-testid", "dialog-root")],
        ChildContent = new Slot(() => new Content[]
        {
            WithAttributes(MakeTrigger(), triggerAttributes),
            WithAttributes(MakeContent(closeOnBackdrop, autoFocus, parts), contentAttributes),
        }),
    };

    private static T WithAttributes<T>(T part, Content[]? attributes) where T : Component
    {
        if (attributes is not null) part.Attributes = attributes;
        return part;
    }

    [Fact]
    public void Renders_root_trigger_content_title_description_and_close_with_slots_and_state()
    {
        using var r = TestRenderer.Render(NewDialog([]));

        var root = r.Find("[data-testid=dialog-root]");
        Assert.Equal("dialog", root.GetAttribute("data-slot"));
        Assert.Equal("closed", root.GetAttribute("data-state"));

        var trigger = r.Find("button[data-slot=dialog-trigger]");
        Assert.Equal("Edit", trigger.Text);
        Assert.Equal("dialog", trigger.GetAttribute("aria-haspopup"));
        Assert.Equal("false", trigger.GetAttribute("aria-expanded"));
        Assert.Equal("closed", trigger.GetAttribute("data-state"));

        var dialog = r.Find("dialog[data-slot=dialog-content]");
        Assert.Equal("true", dialog.GetAttribute("aria-modal"));
        Assert.Equal("closed", dialog.GetAttribute("data-state"));
        Assert.Equal(dialog.GetAttribute("id"), trigger.GetAttribute("aria-controls"));

        var title = r.Find("h2[data-slot=dialog-title]");
        Assert.Equal("Edit profile", title.Text);
        Assert.Equal(title.GetAttribute("id"), dialog.GetAttribute("aria-labelledby"));

        var description = r.Find("p[data-slot=dialog-description]");
        Assert.Equal("Change your name.", description.Text);
        Assert.Equal(description.GetAttribute("id"), dialog.GetAttribute("aria-describedby"));

        var close = r.Find("button[data-slot=dialog-close]");
        Assert.Equal("Done", close.Text);
    }

    [Fact]
    public void Without_title_or_description_the_content_does_not_refer_to_them()
    {
        using var r = TestRenderer.Render(NewDialog([], parts: false));

        var dialog = r.Find("dialog");
        Assert.False(dialog.HasAttribute("aria-labelledby"));
        Assert.False(dialog.HasAttribute("aria-describedby"));
    }

    [Fact]
    public void Trigger_opens_close_closes_reporting_each_change_and_refocusing_the_trigger()
    {
        var changes = new List<bool>();
        using var r = TestRenderer.Render(NewDialog(changes));
        var trigger = r.Find("button[data-slot=dialog-trigger]");
        var dialog = r.Find("dialog");

        r.Click(trigger);

        Assert.Equal("true", trigger.GetAttribute("aria-expanded"));
        Assert.Equal("open", dialog.GetAttribute("data-state"));
        Assert.Equal("open", trigger.GetAttribute("data-state"));
        Assert.Equal("open", r.Find("[data-testid=dialog-root]").GetAttribute("data-state"));
        Assert.Equal([true], changes);

        r.Click(r.Find(".close"));

        Assert.Equal("closed", dialog.GetAttribute("data-state"));
        Assert.Equal([true, false], changes);
        Assert.Equal(trigger, r.Focused);
    }

    [Fact]
    public void Escape_cancel_and_the_close_event_it_causes_report_once()
    {
        var changes = new List<bool>();
        using var r = TestRenderer.Render(NewDialog(changes));
        var dialog = r.Find("dialog");
        r.Click(r.Find("button[data-slot=dialog-trigger]"));

        // Escape on a modal dialog: the browser fires cancel, the primitive closes, and the
        // dialog's close event follows — reported once.
        r.Dispatch(dialog, new DomEvent("cancel"));
        r.Dispatch(dialog, new DomEvent("close"));

        Assert.Equal("closed", dialog.GetAttribute("data-state"));
        Assert.Equal([true, false], changes);
    }

    [Fact]
    public void A_native_close_the_component_did_not_ask_for_syncs_the_state_and_reports_once()
    {
        var changes = new List<bool>();
        using var r = TestRenderer.Render(NewDialog(changes));
        var dialog = r.Find("dialog");
        r.Click(r.Find("button[data-slot=dialog-trigger]"));

        // form method="dialog" or a cancel the browser would not let the handler stop.
        r.Dispatch(dialog, new DomEvent("close"));

        Assert.Equal("closed", dialog.GetAttribute("data-state"));
        Assert.Equal([true, false], changes);
    }

    [Fact]
    public void Backdrop_press_and_click_closes_only_when_both_started_on_the_backdrop()
    {
        var changes = new List<bool>();
        var open = new Signal<bool>(true);
        using var r = TestRenderer.Render(NewDialog(changes, open));
        var dialog = r.Find("dialog");
        r.SetRect(dialog, new Rect(100, 100, 400, 300));

        // The dialog's own padding: the target is the dialog, but the point is inside its box.
        r.Dispatch(dialog, new DomEvent("pointerdown", clientX: 120, clientY: 120));
        r.Dispatch(dialog, new DomEvent("click", clientX: 120, clientY: 120));
        Assert.True(open.Value);

        // A drag that starts in the dialog and ends on the backdrop.
        r.Dispatch(dialog, new DomEvent("pointerdown", clientX: 300, clientY: 200));
        r.Dispatch(dialog, new DomEvent("click", clientX: 10, clientY: 10));
        Assert.True(open.Value);

        r.Dispatch(dialog, new DomEvent("pointerdown", clientX: 10, clientY: 10));
        r.Dispatch(dialog, new DomEvent("click", clientX: 10, clientY: 10));
        Assert.False(open.Value);
        Assert.Equal([false], changes);
    }

    [Fact]
    public void With_CloseOnBackdrop_off_a_backdrop_click_stays_open()
    {
        var open = new Signal<bool>(true);
        using var r = TestRenderer.Render(NewDialog([], open, closeOnBackdrop: false));
        var dialog = r.Find("dialog");
        r.SetRect(dialog, new Rect(100, 100, 400, 300));

        r.Dispatch(dialog, new DomEvent("pointerdown", clientX: 10, clientY: 10));
        r.Dispatch(dialog, new DomEvent("click", clientX: 10, clientY: 10));

        Assert.True(open.Value);
        Assert.Equal("open", dialog.GetAttribute("data-state"));
    }

    [Fact]
    public void Controlled_dialog_follows_the_callers_signal_without_reporting_caller_writes()
    {
        var changes = new List<bool>();
        var open = new Signal<bool>(false);
        using var r = TestRenderer.Render(NewDialog(changes, open));
        var dialog = r.Find("dialog");

        open.Value = true;
        Assert.Equal("open", dialog.GetAttribute("data-state"));

        open.Value = false;
        Assert.Equal("closed", dialog.GetAttribute("data-state"));
        Assert.Empty(changes);

        // A user change reports (and, through the primitive, writes the bound signal).
        r.Click(r.Find("button[data-slot=dialog-trigger]"));
        Assert.True(open.Value);
        Assert.Equal([true], changes);
    }

    [Fact]
    public void Uncontrolled_dialog_starts_from_DefaultOpen_and_keeps_its_own_state()
    {
        var changes = new List<bool>();
        using var r = TestRenderer.Render(NewDialog(changes, defaultOpen: true));
        var dialog = r.Find("dialog");
        Assert.Equal("open", dialog.GetAttribute("data-state"));

        r.Click(r.Find(".close"));

        Assert.Equal("closed", dialog.GetAttribute("data-state"));
        Assert.Equal([false], changes);
    }

    [Fact]
    public void Without_auto_focus_opening_focuses_the_dialog_itself()
    {
        // With AutoFocus the browser moves focus into the dialog (the fake DOM's showModal()
        // records the call but moves nothing); with it off the primitive focuses the dialog.
        using var r = TestRenderer.Render(NewDialog([], autoFocus: false));
        var dialog = r.Find("dialog");
        Assert.Equal("-1", dialog.GetAttribute("tabindex"));

        r.Click(r.Find("button[data-slot=dialog-trigger]"));

        Assert.Equal(dialog, r.Focused);
    }

    [Fact]
    public void The_callers_attributes_land_on_every_part()
    {
        var title = new DialogTitle
        {
            Attributes = [Attr("data-testid", "the-title")],
            ChildContent = new Slot(() => Text("Title")),
        };
        var description = new DialogDescription
        {
            Attributes = [Attr("data-testid", "the-description")],
            ChildContent = new Slot(() => Text("Description")),
        };
        var close = new DialogClose
        {
            Attributes = [Attr("data-testid", "the-close")],
            ChildContent = new Slot(() => Text("Done")),
        };
        var dialog = new Dialog
        {
            Attributes = [Attr("data-testid", "the-root")],
            ChildContent = new Slot(() => new Content[]
            {
                WithAttributes(MakeTrigger(), [Attr("data-testid", "the-trigger")]),
                new DialogContent
                {
                    Attributes = [Attr("data-testid", "the-content")],
                    ChildContent = new Slot(() => new Content[] { title, description, close }),
                },
            }),
        };

        using var r = TestRenderer.Render(dialog);

        Assert.Equal("dialog", r.Find("[data-testid=the-root]").GetAttribute("data-slot"));
        Assert.Equal("dialog-trigger", r.Find("[data-testid=the-trigger]").GetAttribute("data-slot"));
        Assert.Equal("dialog-content", r.Find("[data-testid=the-content]").GetAttribute("data-slot"));
        Assert.Equal("dialog-title", r.Find("[data-testid=the-title]").GetAttribute("data-slot"));
        Assert.Equal("dialog-description", r.Find("[data-testid=the-description]").GetAttribute("data-slot"));
        Assert.Equal("dialog-close", r.Find("[data-testid=the-close]").GetAttribute("data-slot"));
        // The parts' own wiring survives the caller's attributes.
        Assert.Equal(
            r.Find("[data-testid=the-title]").GetAttribute("id"),
            r.Find("[data-testid=the-content]").GetAttribute("aria-labelledby"));
    }

    [Fact]
    public void Parts_outside_a_Dialog_throw_the_context_error()
    {
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(MakeTrigger()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(MakeContent()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new DialogTitle()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new DialogDescription()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new DialogClose()));
    }
}
