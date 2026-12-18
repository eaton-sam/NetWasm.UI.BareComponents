using System.Collections.Generic;
using NetWasm.UI;
using NetWasm.UI.Dom;
using NetWasm.UI.Reactive;
using NetWasm.UI.Testing;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents.Tests;

/// <summary>
/// Covers <see cref="AlertDialog"/> and its parts, which wrap the
/// <c>NwUi.Primitives.AlertDialog</c> primitive: rendering with the alertdialog role and
/// title/description wiring, focus starting on Cancel, backdrop clicks not dismissing by
/// default and closing once when <see cref="AlertDialogContent.CloseOnBackdrop"/> is on
/// (rect-based hit-testing, mirrored from the dialog primitive's backdrop rule), Escape (the
/// native <c>cancel</c> event) cancelling, the action running the caller's handler and closing,
/// cancel closing, controlled/uncontrolled state, caller attributes on every part (including
/// the action's <c>@onclick</c>), and parts outside the root throwing.
/// </summary>
public class AlertDialogTests
{
    private static AlertDialogTrigger MakeTrigger() => new() { ChildContent = new Slot(() => Text("Delete")) };

    private static AlertDialogContent MakeContent(
        Content[]? actionAttributes = null,
        Content[]? cancelAttributes = null,
        bool closeOnBackdrop = false) => new()
    {
        CloseOnBackdrop = closeOnBackdrop,
        ChildContent = new Slot(() => new Content[]
        {
            new AlertDialogTitle { ChildContent = new Slot(() => Text("Delete the file?")) },
            new AlertDialogDescription { ChildContent = new Slot(() => Text("This cannot be undone.")) },
            WithActionAttributes(new AlertDialogAction { Attributes = [Class("action")], ChildContent = new Slot(() => Text("Delete")) }, actionAttributes),
            WithActionAttributes(new AlertDialogCancel { Attributes = [Class("cancel")], ChildContent = new Slot(() => Text("Keep")) }, cancelAttributes),
        }),
    };

    private static T WithActionAttributes<T>(T part, Content[]? attributes) where T : Component
    {
        if (attributes is not null) part.Attributes = attributes;
        return part;
    }

    private static AlertDialog NewAlertDialog(
        List<bool> changes,
        Signal<bool>? open = null,
        bool defaultOpen = false,
        Content[]? actionAttributes = null,
        Content[]? cancelAttributes = null,
        bool closeOnBackdrop = false) => new()
    {
        Open = open,
        DefaultOpen = defaultOpen,
        OnOpenChange = changes.Add,
        Attributes = [Attr("data-testid", "alert-root")],
        ChildContent = new Slot(() => new Content[]
        {
            MakeTrigger(),
            MakeContent(actionAttributes, cancelAttributes, closeOnBackdrop),
        }),
    };

    [Fact]
    public void Renders_root_trigger_content_title_description_action_and_cancel_with_slots_and_state()
    {
        using var r = TestRenderer.Render(NewAlertDialog([]));

        var root = r.Find("[data-testid=alert-root]");
        Assert.Equal("alert-dialog", root.GetAttribute("data-slot"));
        Assert.Equal("closed", root.GetAttribute("data-state"));

        var trigger = r.Find("button[data-slot=alert-dialog-trigger]");
        Assert.Equal("Delete", trigger.Text);
        Assert.Equal("dialog", trigger.GetAttribute("aria-haspopup"));
        Assert.Equal("false", trigger.GetAttribute("aria-expanded"));

        var dialog = r.Find("dialog[data-slot=alert-dialog-content]");
        Assert.Equal("alertdialog", dialog.GetAttribute("role"));
        Assert.Equal("true", dialog.GetAttribute("aria-modal"));
        Assert.Equal("closed", dialog.GetAttribute("data-state"));
        Assert.Equal(dialog.GetAttribute("id"), trigger.GetAttribute("aria-controls"));

        var title = r.Find("h2[data-slot=alert-dialog-title]");
        Assert.Equal(title.GetAttribute("id"), dialog.GetAttribute("aria-labelledby"));

        var description = r.Find("p[data-slot=alert-dialog-description]");
        Assert.Equal(description.GetAttribute("id"), dialog.GetAttribute("aria-describedby"));

        Assert.Equal("Delete", r.Find("button[data-slot=alert-dialog-action]").Text);
        Assert.Equal("Keep", r.Find("button[data-slot=alert-dialog-cancel]").Text);
    }

    [Fact]
    public void Opening_focuses_cancel_and_a_backdrop_click_does_not_dismiss_but_Escape_cancels()
    {
        var changes = new List<bool>();
        using var r = TestRenderer.Render(NewAlertDialog(changes));
        var dialog = r.Find("dialog");
        r.SetRect(dialog, new Rect(100, 100, 400, 300));

        r.Click(r.Find("button[data-slot=alert-dialog-trigger]"));
        Assert.Equal("open", dialog.GetAttribute("data-state"));
        Assert.Equal(r.Find(".cancel"), r.Focused);

        // Outside clicks are ignored: the user must choose Cancel, Action or Escape.
        r.Dispatch(dialog, new DomEvent("pointerdown", clientX: 10, clientY: 10));
        r.Dispatch(dialog, new DomEvent("click", clientX: 10, clientY: 10));
        Assert.Equal("open", dialog.GetAttribute("data-state"));

        // Escape reaches the modal dialog as its native cancel event.
        r.Dispatch(dialog, new DomEvent("cancel"));
        Assert.Equal("closed", dialog.GetAttribute("data-state"));
        Assert.Equal([true, false], changes);
    }

    [Fact]
    public void A_backdrop_click_does_not_close_by_default()
    {
        var changes = new List<bool>();
        var open = new Signal<bool>(true);
        using var r = TestRenderer.Render(NewAlertDialog(changes, open));
        var dialog = r.Find("dialog");
        r.SetRect(dialog, new Rect(100, 100, 400, 300));

        r.Dispatch(dialog, new DomEvent("pointerdown", clientX: 10, clientY: 10));
        r.Dispatch(dialog, new DomEvent("click", clientX: 10, clientY: 10));

        Assert.True(open.Value);
        Assert.Equal("open", dialog.GetAttribute("data-state"));
        Assert.Empty(changes);
    }

    [Fact]
    public void With_CloseOnBackdrop_a_backdrop_click_closes_and_reports_once()
    {
        var changes = new List<bool>();
        var open = new Signal<bool>(true);
        using var r = TestRenderer.Render(NewAlertDialog(changes, open, closeOnBackdrop: true));
        var dialog = r.Find("dialog");
        var trigger = r.Find("button[data-slot=alert-dialog-trigger]");
        r.SetRect(dialog, new Rect(100, 100, 400, 300));

        r.Dispatch(dialog, new DomEvent("pointerdown", clientX: 10, clientY: 10));
        r.Dispatch(dialog, new DomEvent("click", clientX: 10, clientY: 10));

        Assert.False(open.Value);
        Assert.Equal("closed", dialog.GetAttribute("data-state"));
        Assert.Equal("false", trigger.GetAttribute("aria-expanded"));
        Assert.Equal([false], changes);
    }

    [Fact]
    public void With_CloseOnBackdrop_a_click_inside_the_dialog_or_a_drag_from_inside_does_not_close()
    {
        var changes = new List<bool>();
        var open = new Signal<bool>(true);
        using var r = TestRenderer.Render(NewAlertDialog(changes, open, closeOnBackdrop: true));
        var dialog = r.Find("dialog");
        var title = r.Find("[data-slot=alert-dialog-title]");
        r.SetRect(dialog, new Rect(100, 100, 400, 300));

        // The dialog's own padding: the target is the dialog, but the point is inside its box.
        r.Dispatch(dialog, new DomEvent("pointerdown", clientX: 120, clientY: 120));
        r.Dispatch(dialog, new DomEvent("click", clientX: 120, clientY: 120));
        Assert.True(open.Value);

        // A click on the dialog's content (target is a child, not the dialog element).
        r.Dispatch(title, new DomEvent("pointerdown", clientX: 10, clientY: 10));
        r.Dispatch(title, new DomEvent("click", clientX: 10, clientY: 10));
        Assert.True(open.Value);

        // A drag that starts inside the dialog and ends on the backdrop.
        r.Dispatch(dialog, new DomEvent("pointerdown", clientX: 300, clientY: 200));
        r.Dispatch(dialog, new DomEvent("click", clientX: 10, clientY: 10));
        Assert.True(open.Value);
        Assert.Empty(changes);

        r.Dispatch(dialog, new DomEvent("pointerdown", clientX: 10, clientY: 10));
        r.Dispatch(dialog, new DomEvent("click", clientX: 10, clientY: 10));
        Assert.False(open.Value);
        Assert.Equal([false], changes);
    }

    [Fact]
    public void Action_runs_the_callers_handler_then_closes()
    {
        var changes = new List<bool>();
        var actions = 0;
        using var r = TestRenderer.Render(NewAlertDialog(
            changes,
            actionAttributes: [Class("action"), OnClick(() => actions++)]));
        r.Click(r.Find("button[data-slot=alert-dialog-trigger]"));

        r.Click(r.Find(".action"));

        Assert.Equal(1, actions);
        Assert.Equal("closed", r.Find("dialog").GetAttribute("data-state"));
        Assert.Equal([true, false], changes);
    }

    [Fact]
    public void Cancel_closes_and_returns_focus_to_the_trigger()
    {
        var changes = new List<bool>();
        using var r = TestRenderer.Render(NewAlertDialog(changes));
        var trigger = r.Find("button[data-slot=alert-dialog-trigger]");
        r.Click(trigger);
        Assert.Equal(r.Find(".cancel"), r.Focused);

        r.Click(r.Find(".cancel"));

        Assert.Equal("closed", r.Find("dialog").GetAttribute("data-state"));
        Assert.Equal([true, false], changes);
        Assert.Equal(trigger, r.Focused);
    }

    [Fact]
    public void Controlled_dialog_follows_the_callers_signal_without_reporting_caller_writes()
    {
        var changes = new List<bool>();
        var open = new Signal<bool>(false);
        using var r = TestRenderer.Render(NewAlertDialog(changes, open));
        var dialog = r.Find("dialog");

        open.Value = true;
        Assert.Equal("open", dialog.GetAttribute("data-state"));

        open.Value = false;
        Assert.Equal("closed", dialog.GetAttribute("data-state"));
        Assert.Empty(changes);

        r.Click(r.Find("button[data-slot=alert-dialog-trigger]"));
        Assert.True(open.Value);
        Assert.Equal([true], changes);
    }

    [Fact]
    public void Uncontrolled_dialog_starts_from_DefaultOpen_and_cancel_closes_it()
    {
        var changes = new List<bool>();
        using var r = TestRenderer.Render(NewAlertDialog(changes, defaultOpen: true));
        Assert.Equal("open", r.Find("dialog").GetAttribute("data-state"));

        r.Click(r.Find(".cancel"));

        Assert.Equal("closed", r.Find("dialog").GetAttribute("data-state"));
        Assert.Equal([false], changes);
    }

    [Fact]
    public void The_callers_attributes_land_on_every_part()
    {
        var title = new AlertDialogTitle
        {
            Attributes = [Attr("data-testid", "the-title")],
            ChildContent = new Slot(() => Text("Title")),
        };
        var description = new AlertDialogDescription
        {
            Attributes = [Attr("data-testid", "the-description")],
            ChildContent = new Slot(() => Text("Description")),
        };
        var dialog = new AlertDialog
        {
            Attributes = [Attr("data-testid", "the-root")],
            ChildContent = new Slot(() => new Content[]
            {
                new AlertDialogTrigger
                {
                    Attributes = [Attr("data-testid", "the-trigger")],
                    ChildContent = new Slot(() => Text("Open")),
                },
                new AlertDialogContent
                {
                    Attributes = [Attr("data-testid", "the-content")],
                    ChildContent = new Slot(() => new Content[]
                    {
                        title,
                        description,
                        new AlertDialogAction
                        {
                            Attributes = [Attr("data-testid", "the-action")],
                            ChildContent = new Slot(() => Text("Yes")),
                        },
                        new AlertDialogCancel
                        {
                            Attributes = [Attr("data-testid", "the-cancel")],
                            ChildContent = new Slot(() => Text("No")),
                        },
                    }),
                },
            }),
        };

        using var r = TestRenderer.Render(dialog);

        Assert.Equal("alert-dialog", r.Find("[data-testid=the-root]").GetAttribute("data-slot"));
        Assert.Equal("alert-dialog-trigger", r.Find("[data-testid=the-trigger]").GetAttribute("data-slot"));
        Assert.Equal("alert-dialog-content", r.Find("[data-testid=the-content]").GetAttribute("data-slot"));
        Assert.Equal("alert-dialog-title", r.Find("[data-testid=the-title]").GetAttribute("data-slot"));
        Assert.Equal("alert-dialog-description", r.Find("[data-testid=the-description]").GetAttribute("data-slot"));
        Assert.Equal("alert-dialog-action", r.Find("[data-testid=the-action]").GetAttribute("data-slot"));
        Assert.Equal("alert-dialog-cancel", r.Find("[data-testid=the-cancel]").GetAttribute("data-slot"));
        Assert.Equal("alertdialog", r.Find("[data-testid=the-content]").GetAttribute("role"));
    }

    [Fact]
    public void Parts_outside_an_AlertDialog_throw_the_context_error()
    {
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(MakeTrigger()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(MakeContent()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new AlertDialogTitle()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new AlertDialogDescription()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new AlertDialogAction()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new AlertDialogCancel()));
    }
}
