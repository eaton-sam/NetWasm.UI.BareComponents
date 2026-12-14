using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using NetWasm.UI;
using NetWasm.UI.Reactive;
using NetWasm.UI.Testing;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents.Tests;

/// <summary>
/// Covers <see cref="ToastProvider"/>, <see cref="ToastRegion"/>, <see cref="ToastList"/> and
/// the toast parts: show/dismiss through the static context API, the default rendering's parts
/// and ARIA, queue order, auto-dismiss on the fake clock
/// (<see cref="TestRenderer.AdvanceTime"/>) through the closing phase, persistent toasts,
/// pause-on-hover with a full-duration restart, the progress fill, newest-N trimming, the
/// action and close buttons, Escape, focus returning to the region, the focus hotkey
/// (default and chorded), a custom <see cref="ToastList.ToastContent"/> slot, caller
/// attributes, timer disposal on removal, swipe-to-dismiss (offset style/state, threshold
/// boundary, timer pause and resume, direction restriction, the touch buffer, pointercancel,
/// the interactive-element guard and the swipe callbacks), update-in-place (content, order,
/// timer/progress restart, unknown ids) and promise toasts (loading then success/error,
/// already-settled tasks, the factory overload), and parts outside their roots (and the
/// static API outside a provider) throwing.
/// </summary>
public class ToastTests
{
    private sealed class Host : Component
    {
        public ToastOptions Next { get; set; } = new() { Title = "Saved", Description = "Your changes were saved." };
        public string? LastId;
        public int Duration { get; set; } = 5000;
        public int MaxVisible { get; set; } = 3;
        public string? Hotkey { get; set; } = "F8";
        public ToastSwipeDirection SwipeDirection { get; set; } = ToastSwipeDirection.Right;
        public int SwipeThreshold { get; set; } = 50;
        public ToastOptions? UpdateOptions { get; set; }
        public bool LastUpdateResult;
        public TaskCompletionSource<string>? PromiseSource;
        public string? PromiseId;
        public Slot<ToastRecord>? ToastContent { get; set; }
        public Content[]? ProviderAttributes { get; set; }
        public Content[]? RegionAttributes { get; set; }

        protected override Node Build() => new ToastProvider
        {
            Duration = Duration,
            MaxVisible = MaxVisible,
            Hotkey = Hotkey,
            SwipeDirection = SwipeDirection,
            SwipeThreshold = SwipeThreshold,
            Attributes = ProviderAttributes ?? [Attr("data-testid", "provider")],
            ChildContent = new Slot(() => new Content[]
            {
                Footer(
                    Button(Class("show-btn"), OnClick(() => LastId = ToastProvider.Show(Next)), "Show"),
                    Button(Class("dismiss-btn"), OnClick(() =>
                    {
                        if (LastId is not null) ToastProvider.Dismiss(LastId);
                    }), "Dismiss last"),
                    Button(Class("update-btn"), OnClick(() =>
                    {
                        LastUpdateResult = ToastProvider.Update(LastId ?? "", UpdateOptions ?? new ToastOptions());
                    }), "Update last"),
                    Button(Class("promise-btn"), OnClick(() =>
                    {
                        var source = new TaskCompletionSource<string>();
                        PromiseSource = source;
                        PromiseId = ToastProvider.Promise(source.Task,
                            new ToastOptions { Title = "Loading", Description = "Please wait.", Duration = 0 },
                            data => new ToastOptions { Title = "Done: " + data, Duration = 0 },
                            ex => new ToastOptions { Title = "Failed: " + ex.Message, Duration = 0 });
                    }), "Promise"),
                    Button(Class("promise-done-btn"), OnClick(() =>
                    {
                        PromiseId = ToastProvider.Promise(Task.FromResult("data"),
                            new ToastOptions { Title = "Loading", Duration = 0 },
                            data => new ToastOptions { Title = "Done: " + data, Duration = 0 },
                            ex => new ToastOptions { Title = "Failed: " + ex.Message, Duration = 0 });
                    }), "Promise completed"),
                    Button(Class("promise-factory-btn"), OnClick(() =>
                    {
                        PromiseId = ToastProvider.Promise(() => Task.FromException<string>(new InvalidOperationException("nope")),
                            new ToastOptions { Title = "Loading", Duration = 0 },
                            data => new ToastOptions { Title = "Done: " + data, Duration = 0 },
                            ex => new ToastOptions { Title = "Failed: " + ex.Message, Duration = 0 });
                    }), "Promise factory"),
                    Button(Class("promise-factory-ok-btn"), OnClick(() =>
                    {
                        PromiseId = ToastProvider.Promise(() => Task.FromResult("made"),
                            new ToastOptions { Title = "Loading", Duration = 0 },
                            data => new ToastOptions { Title = "Done: " + data, Duration = 0 },
                            ex => new ToastOptions { Title = "Failed: " + ex.Message, Duration = 0 });
                    }), "Promise factory ok"),
                    Button(Class("promise-throw-btn"), OnClick(() =>
                    {
                        PromiseId = ToastProvider.Promise(Task.FromResult("data"),
                            new ToastOptions { Title = "Loading", Duration = 0 },
                            _ => throw new InvalidOperationException("factory boom"),
                            ex => new ToastOptions { Title = "Failed: " + ex.Message, Duration = 0 });
                    }), "Promise throwing factory")),
                new ToastRegion
                {
                    Attributes = RegionAttributes ?? [Class("region")],
                    ChildContent = new Slot(() => new Content[]
                    {
                        new ToastList
                        {
                            ToastContent = ToastContent,
                            Attributes = [Class("list")],
                        },
                    }),
                },
            }),
        }.Render();
    }

    private static ToastOptions Options(string title, string? description = null, int? duration = null) => new()
    {
        Title = title,
        Description = description ?? "",
        Duration = duration,
    };

    private static void Show(Host host, TestRenderer r, ToastOptions options)
    {
        host.Next = options;
        r.Click(r.Find(".show-btn"));
    }

    private static int ToastCount(TestRenderer r) => r.FindAll("[data-slot=toast]").Count;

    private static List<string> Titles(TestRenderer r)
    {
        var titles = new List<string>();
        foreach (var toast in r.FindAll("[data-slot=toast]"))
        {
            var title = toast.GetAttribute("aria-labelledby");
            titles.Add(title is null ? "" : r.Find("#" + title).Text);
        }

        return titles;
    }

    [Fact]
    public void Show_renders_the_default_toast_with_its_parts_and_aria()
    {
        var host = new Host();
        using var r = TestRenderer.Render(host);
        var actions = new List<string>();
        Show(host, r, new ToastOptions
        {
            Title = "Saved",
            Description = "Your changes were saved.",
            ActionLabel = "Undo",
            Action = () => actions.Add("undo"),
        });

        Assert.NotNull(host.LastId);
        var region = r.Find(".region");
        Assert.Equal("section", region.Tag);
        Assert.Equal("toast-region", region.GetAttribute("data-slot"));
        Assert.Equal("region", region.GetAttribute("role"));
        // The host's configured hotkey is folded into the region's accessible name.
        Assert.Equal("Notifications (F8)", region.GetAttribute("aria-label"));
        Assert.Equal("-1", region.GetAttribute("tabindex"));
        Assert.Equal("toast-provider", r.Find("[data-testid=provider]").GetAttribute("data-slot"));
        Assert.Equal("ol", r.Find(".list").Tag);
        Assert.Equal("toast-list", r.Find(".list").GetAttribute("data-slot"));

        var toast = r.Find("[data-slot=toast]");
        Assert.Equal("li", toast.Tag);
        Assert.Equal("status", toast.GetAttribute("role"));
        Assert.Equal("polite", toast.GetAttribute("aria-live"));
        Assert.Equal("true", toast.GetAttribute("aria-atomic"));
        Assert.Equal("open", toast.GetAttribute("data-state"));

        var title = r.Find("[data-slot=toast-title]");
        Assert.Equal("Saved", title.Text);
        Assert.Equal(title.GetAttribute("id"), toast.GetAttribute("aria-labelledby"));
        var description = r.Find("[data-slot=toast-description]");
        Assert.Equal("Your changes were saved.", description.Text);
        Assert.Equal(description.GetAttribute("id"), toast.GetAttribute("aria-describedby"));

        Assert.Equal("Undo", r.Find("[data-slot=toast-action]").Text);
        var close = r.Find("[data-slot=toast-close]");
        Assert.Equal("button", close.Tag);
        Assert.Equal("Close", close.GetAttribute("aria-label"));

        Assert.Equal("true", r.Find("[data-slot=toast-progress]").GetAttribute("aria-hidden"));
        Assert.Equal("100%", r.Find("[data-slot=toast-progress-fill]").GetAttribute("data-percentage"));
    }

    [Fact]
    public void Shown_toasts_queue_in_show_order()
    {
        var host = new Host();
        using var r = TestRenderer.Render(host);

        Show(host, r, Options("First"));
        Show(host, r, Options("Second"));
        Show(host, r, Options("Third"));

        Assert.Equal(3, ToastCount(r));
        Assert.Equal(["First", "Second", "Third"], Titles(r));
    }

    [Fact]
    public void A_toast_auto_dismisses_through_its_closing_phase()
    {
        var host = new Host();
        using var r = TestRenderer.Render(host);
        Show(host, r, Options("Timed", duration: 1000));

        r.AdvanceTime(999);
        Assert.Equal("open", r.Find("[data-slot=toast]").GetAttribute("data-state"));

        // The duration fires the close; the toast spends the exit window closing, then leaves.
        r.AdvanceTime(1);
        Assert.Equal("closing", r.Find("[data-slot=toast]").GetAttribute("data-state"));

        r.AdvanceTime(149);
        Assert.Equal(1, ToastCount(r));

        r.AdvanceTime(1);
        Assert.Equal(0, ToastCount(r));
    }

    [Fact]
    public void The_provider_duration_applies_when_the_options_give_none()
    {
        var host = new Host { Duration = 800 };
        using var r = TestRenderer.Render(host);
        Show(host, r, Options("Timed"));

        r.AdvanceTime(799);
        Assert.Equal("open", r.Find("[data-slot=toast]").GetAttribute("data-state"));

        r.AdvanceTime(1);
        Assert.Equal("closing", r.Find("[data-slot=toast]").GetAttribute("data-state"));
    }

    [Fact]
    public void A_persistent_toast_never_auto_dismisses()
    {
        var host = new Host();
        using var r = TestRenderer.Render(host);
        Show(host, r, Options("Sticky", duration: 0));

        r.AdvanceTime(60000);

        Assert.Equal(1, ToastCount(r));
        Assert.Equal("open", r.Find("[data-slot=toast]").GetAttribute("data-state"));
        Assert.Empty(r.FindAll("[data-slot=toast-progress]"));
    }

    [Fact]
    public void Hovering_pauses_the_timer_and_leaving_restarts_the_full_duration()
    {
        var host = new Host();
        using var r = TestRenderer.Render(host);
        Show(host, r, Options("Hoverable", duration: 1000));
        var toast = r.Find("[data-slot=toast]");

        r.AdvanceTime(500);
        TestKit.PointerEnter(r, toast);
        r.AdvanceTime(2000);
        Assert.Equal("open", toast.GetAttribute("data-state"));

        // Resume restarts the full duration (documented), not the remaining 500 ms.
        TestKit.PointerLeave(r, toast);
        r.AdvanceTime(999);
        Assert.Equal("open", toast.GetAttribute("data-state"));

        r.AdvanceTime(1);
        Assert.Equal("closing", toast.GetAttribute("data-state"));
    }

    [Fact]
    public void The_progress_fill_counts_down()
    {
        var host = new Host();
        using var r = TestRenderer.Render(host);
        Show(host, r, Options("Progress", duration: 1000));

        r.AdvanceTime(500);

        Assert.Equal("50%", r.Find("[data-slot=toast-progress-fill]").GetAttribute("data-percentage"));
    }

    [Fact]
    public void Showing_beyond_MaxVisible_begins_closing_the_oldest()
    {
        var host = new Host { MaxVisible = 2 };
        using var r = TestRenderer.Render(host);

        Show(host, r, Options("First"));
        Show(host, r, Options("Second"));
        Show(host, r, Options("Third"));

        var toasts = r.FindAll("[data-slot=toast]");
        Assert.Equal(3, toasts.Count);
        Assert.Equal("closing", toasts[0].GetAttribute("data-state"));
        Assert.Equal("open", toasts[1].GetAttribute("data-state"));
        Assert.Equal("open", toasts[2].GetAttribute("data-state"));

        r.AdvanceTime(150);
        Assert.Equal(["Second", "Third"], Titles(r));
    }

    [Fact]
    public void The_close_button_dismisses_and_focus_returns_to_the_region()
    {
        var host = new Host();
        using var r = TestRenderer.Render(host);
        Show(host, r, Options("Closable", duration: 0));

        var close = r.Find("[data-slot=toast-close]");
        r.Focus(close);
        r.Click(close);

        Assert.Equal("closing", r.Find("[data-slot=toast]").GetAttribute("data-state"));

        var region = r.Find(".region");
        Assert.Equal(region, r.Focused);
    }

    [Fact]
    public void The_action_button_invokes_the_action_and_dismisses()
    {
        var host = new Host();
        using var r = TestRenderer.Render(host);
        var actions = new List<string>();
        Show(host, r, new ToastOptions
        {
            Title = "Deleted",
            ActionLabel = "Undo",
            Action = () => actions.Add("undo"),
            Duration = 0,
        });

        r.Click(r.Find("[data-slot=toast-action]"));

        Assert.Equal(["undo"], actions);
        Assert.Equal("closing", r.Find("[data-slot=toast]").GetAttribute("data-state"));
    }

    [Fact]
    public void Escape_in_a_toast_dismisses_it()
    {
        var host = new Host();
        using var r = TestRenderer.Render(host);
        Show(host, r, Options("Escapable", duration: 0));

        TestKit.Escape(r, r.Find("[data-slot=toast]"));

        Assert.Equal("closing", r.Find("[data-slot=toast]").GetAttribute("data-state"));
    }

    [Fact]
    public void The_static_Dismiss_closes_the_shown_toast()
    {
        var host = new Host();
        using var r = TestRenderer.Render(host);
        Show(host, r, Options("Dismissable", duration: 0));
        Assert.NotNull(host.LastId);

        r.Click(r.Find(".dismiss-btn"));
        Assert.Equal("closing", r.Find("[data-slot=toast]").GetAttribute("data-state"));

        r.AdvanceTime(150);
        Assert.Equal(0, ToastCount(r));

        // Dismissing an unknown id is a no-op (no throw).
        r.Click(r.Find(".dismiss-btn"));
        Assert.Equal(0, ToastCount(r));
    }

    [Fact]
    public void An_assertive_toast_announces_assertively()
    {
        var host = new Host();
        using var r = TestRenderer.Render(host);
        Show(host, r, new ToastOptions { Title = "Urgent", Politeness = LivePoliteness.Assertive, Duration = 0 });

        Assert.Equal("assertive", r.Find("[data-slot=toast]").GetAttribute("aria-live"));
    }

    [Fact]
    public void The_default_hotkey_focuses_the_region()
    {
        var host = new Host();
        using var r = TestRenderer.Render(host);
        var region = r.Find(".region");
        Assert.Null(r.Focused);

        r.DispatchDocument(new DomEvent("keydown", key: "F9"));
        Assert.Null(r.Focused);

        r.DispatchDocument(new DomEvent("keydown", key: "F8"));
        Assert.Equal(region, r.Focused);
    }

    [Fact]
    public void A_chorded_hotkey_needs_its_modifiers()
    {
        var host = new Host { Hotkey = "Alt+T" };
        using var r = TestRenderer.Render(host);
        var region = r.Find(".region");

        r.DispatchDocument(new DomEvent("keydown", key: "t"));
        Assert.Null(r.Focused);

        r.DispatchDocument(new DomEvent("keydown", key: "t", modifiers: EventModifiers.Alt));
        Assert.Equal(region, r.Focused);
    }

    [Fact]
    public void The_default_hotkey_is_F6_and_the_region_name_carries_it()
    {
        using var r = TestRenderer.Render(new ToastProvider
        {
            ChildContent = new Slot(() => new Content[]
            {
                new ToastRegion
                {
                    ChildContent = new Slot(() => new Content[] { new ToastList() }),
                },
            }),
        });
        var region = r.Find("[data-slot=toast-region]");
        Assert.Equal("Notifications (F6)", region.GetAttribute("aria-label"));

        // F6 (not the old F8) is the default focus hotkey.
        r.DispatchDocument(new DomEvent("keydown", key: "F8"));
        Assert.Null(r.Focused);
        r.DispatchDocument(new DomEvent("keydown", key: "F6"));
        Assert.Equal(region, r.Focused);

        // With no hotkey the region keeps the plain name and no key focuses it.
        // Dispose r first: TestRenderer is global, so a second Render stalls on its gate while r is live.
        r.Dispose();
        var host = new Host { Hotkey = null };
        using var r2 = TestRenderer.Render(host);
        Assert.Equal("Notifications", r2.Find(".region").GetAttribute("aria-label"));
        r2.DispatchDocument(new DomEvent("keydown", key: "F6"));
        Assert.Null(r2.Focused);

        // A caller aria-label on the region wins over the folded hotkey name.
        // Dispose r2 first: TestRenderer is global, so a third Render stalls on its gate while r2 is live.
        r2.Dispose();
        var labelled = new Host { RegionAttributes = new Content[] { Class("region"), Attr("aria-label", "Alerts") } };
        using var r3 = TestRenderer.Render(labelled);
        Assert.Equal("Alerts", r3.Find(".region").GetAttribute("aria-label"));
    }

    [Fact]
    public void A_custom_ToastContent_slot_renders_instead_of_the_default_parts()
    {
        var host = new Host
        {
            ToastContent = new Slot<ToastRecord>(record => new Content[]
            {
                Span(Class("custom-body"), Text("Custom: " + record.Title)),
                new ToastClose(),
            }),
        };
        using var r = TestRenderer.Render(host);
        Show(host, r, Options("Custom", duration: 0));

        Assert.Equal("Custom: Custom", r.Find(".custom-body").Text);
        Assert.Empty(r.FindAll("[data-slot=toast-title]"));
        Assert.Equal("open", r.Find("[data-slot=toast]").GetAttribute("data-state"));

        // The parts in the custom rendering still work through the per-toast context.
        r.Click(r.Find("[data-slot=toast-close]"));
        Assert.Equal("closing", r.Find("[data-slot=toast]").GetAttribute("data-state"));
    }

    [Fact]
    public void Rich_content_replaces_the_title_and_description_parts()
    {
        var host = new Host();
        using var r = TestRenderer.Render(host);
        Show(host, r, new ToastOptions
        {
            Title = "Not rendered",
            Content = new Slot(() => Span(Class("rich"), Text("Rich body"))),
            Duration = 0,
        });

        Assert.Equal("Rich body", r.Find(".rich").Text);
        Assert.Empty(r.FindAll("[data-slot=toast-title]"));
        Assert.Single(r.FindAll("[data-slot=toast-close]"));
    }

    [Fact]
    public void The_callers_attributes_land_on_the_provider_and_region()
    {
        var host = new Host
        {
            ProviderAttributes = [Attr("data-testid", "the-provider")],
            RegionAttributes = [Class("region"), Attr("aria-label", "Alerts")],
        };
        using var r = TestRenderer.Render(host);

        Assert.Equal("toast-provider", r.Find("[data-testid=the-provider]").GetAttribute("data-slot"));
        var region = r.Find(".region");
        Assert.Equal("toast-region", region.GetAttribute("data-slot"));
        Assert.Equal("Alerts", region.GetAttribute("aria-label"));
    }

    [Fact]
    public void Removing_the_provider_disposes_its_timers()
    {
        var host = new ConditionalHost();
        using var r = TestRenderer.Render(host);
        Show(host.Inner, r, Options("Timed", duration: 1000));
        Assert.Equal(1, ToastCount(r));

        host.Show.Value = false;
        r.AdvanceTime(10000);

        Assert.Equal(0, ToastCount(r));
    }

    [Fact]
    public void Parts_outside_a_provider_and_a_toast_throw_the_context_error()
    {
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new ToastRegion()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new ToastList()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new Toast()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new ToastTitle()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new ToastDescription()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new ToastAction()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new ToastClose()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new ToastProgress()));

        // A toast part directly in the provider (outside any toast) throws too.
        var bare = new ToastProvider
        {
            ChildContent = new Slot(() => new ToastTitle()),
        };
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(bare));
    }

    [Fact]
    public void The_static_api_outside_a_provider_throws_and_the_try_forms_return_false()
    {
        var probe = new StaticProbe();
        using var r = TestRenderer.Render(probe);

        r.Click(r.Find(".try-show"));
        Assert.False(probe.TryShowResult);
        Assert.Null(probe.TryShowId);

        r.Click(r.Find(".try-dismiss"));
        Assert.False(probe.TryDismissResult);

        r.Click(r.Find(".try-update"));
        Assert.False(probe.TryUpdateResult);

        // Dispose r first: TestRenderer is global, so a second Render stalls on its gate while r is still live.
        r.Dispose();
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new ThrowingStaticProbe()));
    }

    [Fact]
    public void Swiping_right_publishes_the_offset_style_and_state_and_dismisses_past_the_threshold()
    {
        var host = new Host();
        using var r = TestRenderer.Render(host);
        Show(host, r, Options("Swipe me", duration: 0));
        var toast = r.Find("[data-slot=toast]");

        Assert.Equal("right", toast.GetAttribute("data-swipe-direction"));
        Assert.Null(toast.GetAttribute("data-swipe"));
        Assert.Null(toast.GetAttribute("data-swiping"));

        TestKit.PointerDownAt(r, toast, 100, 100);
        TestKit.PointerMove(r, toast, 130, 100);
        Assert.Equal("start", toast.GetAttribute("data-swipe"));
        Assert.Equal("", toast.GetAttribute("data-swiping"));
        Assert.Contains("--nwui-toast-swipe-x:30px", toast.GetAttribute("style"));
        Assert.Contains("--nwui-toast-swipe-y:0px", toast.GetAttribute("style"));

        TestKit.PointerMove(r, toast, 170, 100);
        Assert.Equal("move", toast.GetAttribute("data-swipe"));
        Assert.Contains("--nwui-toast-swipe-x:70px", toast.GetAttribute("style"));

        TestKit.PointerUp(r, toast, 170, 100);
        Assert.Equal("closing", toast.GetAttribute("data-state"));
        Assert.Equal("end", toast.GetAttribute("data-swipe"));
        Assert.Null(toast.GetAttribute("data-swiping"));
        Assert.Contains("--nwui-toast-swipe-end-x:70px", toast.GetAttribute("style"));
        Assert.DoesNotContain("--nwui-toast-swipe-x:", toast.GetAttribute("style"));

        r.AdvanceTime(150);
        Assert.Equal(0, ToastCount(r));
    }

    [Fact]
    public void The_timer_pauses_while_swiping_and_a_release_at_the_threshold_resumes_it()
    {
        var host = new Host();
        using var r = TestRenderer.Render(host);
        Show(host, r, Options("Timed", duration: 1000));
        var toast = r.Find("[data-slot=toast]");

        r.AdvanceTime(400);
        TestKit.PointerDownAt(r, toast, 0, 0);
        TestKit.PointerMove(r, toast, 50, 0);
        Assert.Equal("start", toast.GetAttribute("data-swipe"));
        Assert.Contains("--nwui-toast-swipe-x:50px", toast.GetAttribute("style"));

        // While the swipe is held, the auto-dismiss timer must not fire.
        r.AdvanceTime(5000);
        Assert.Equal("open", toast.GetAttribute("data-state"));

        // Exactly the threshold does not dismiss (Kobalte compares strictly): the offset
        // resets, the style variables go away and the timer resumes at the full duration.
        TestKit.PointerUp(r, toast, 50, 0);
        Assert.Equal("cancel", toast.GetAttribute("data-swipe"));
        Assert.Null(toast.GetAttribute("data-swiping"));
        Assert.DoesNotContain("--nwui-toast-swipe", toast.GetAttribute("style"));
        Assert.Equal("open", toast.GetAttribute("data-state"));

        r.AdvanceTime(999);
        Assert.Equal("open", toast.GetAttribute("data-state"));
        r.AdvanceTime(1);
        Assert.Equal("closing", toast.GetAttribute("data-state"));
    }

    [Fact]
    public void A_swipe_against_the_allowed_direction_never_starts()
    {
        var host = new Host();
        using var r = TestRenderer.Render(host);
        Show(host, r, Options("Timed", duration: 1000));
        var toast = r.Find("[data-slot=toast]");

        TestKit.PointerDownAt(r, toast, 100, 100);
        TestKit.PointerMove(r, toast, 60, 100);
        TestKit.PointerMove(r, toast, 0, 100);
        Assert.Null(toast.GetAttribute("data-swipe"));
        Assert.DoesNotContain("--nwui-toast-swipe", toast.GetAttribute("style"));

        TestKit.PointerUp(r, toast, 0, 100);
        Assert.Equal("open", toast.GetAttribute("data-state"));

        // The timer was never paused by the aborted gesture.
        r.AdvanceTime(1000);
        Assert.Equal("closing", toast.GetAttribute("data-state"));
    }

    [Fact]
    public void A_drag_starting_on_the_action_or_close_button_does_not_swipe_and_the_click_still_works()
    {
        var host = new Host();
        using var r = TestRenderer.Render(host);
        var actions = new List<string>();
        Show(host, r, new ToastOptions
        {
            Title = "Guarded",
            ActionLabel = "Undo",
            Action = () => actions.Add("undo"),
            Duration = 0,
        });
        var toast = r.Find("[data-slot=toast]");

        TestKit.PointerDownAt(r, r.Find("[data-slot=toast-action]"), 100, 100);
        TestKit.PointerMove(r, toast, 180, 100);
        Assert.Null(toast.GetAttribute("data-swipe"));
        TestKit.PointerUp(r, toast, 180, 100);
        Assert.Equal("open", toast.GetAttribute("data-state"));

        // The action click was not eaten by the would-be swipe.
        r.Click(r.Find("[data-slot=toast-action]"));
        Assert.Equal(["undo"], actions);
        Assert.Equal("closing", toast.GetAttribute("data-state"));
        r.AdvanceTime(150);
        Assert.Equal(0, ToastCount(r));

        Show(host, r, Options("Guarded too", duration: 0));
        toast = r.Find("[data-slot=toast]");
        TestKit.PointerDownAt(r, r.Find("[data-slot=toast-close]"), 100, 100);
        TestKit.PointerMove(r, toast, 180, 100);
        Assert.Null(toast.GetAttribute("data-swipe"));
        TestKit.PointerUp(r, toast, 180, 100);
        Assert.Equal("open", toast.GetAttribute("data-state"));

        r.Click(r.Find("[data-slot=toast-close]"));
        Assert.Equal("closing", toast.GetAttribute("data-state"));
    }

    [Fact]
    public void Swiping_left_dismisses_when_the_provider_allows_left()
    {
        var host = new Host { SwipeDirection = ToastSwipeDirection.Left };
        using var r = TestRenderer.Render(host);
        Show(host, r, Options("Lefty", duration: 0));
        var toast = r.Find("[data-slot=toast]");
        Assert.Equal("left", toast.GetAttribute("data-swipe-direction"));

        // Rightwards is against the allowed direction: no gesture.
        TestKit.PointerDownAt(r, toast, 200, 0);
        TestKit.PointerMove(r, toast, 280, 0);
        Assert.Null(toast.GetAttribute("data-swipe"));
        TestKit.PointerUp(r, toast, 280, 0);

        TestKit.PointerDownAt(r, toast, 200, 0);
        TestKit.PointerMove(r, toast, 120, 0);
        Assert.Contains("--nwui-toast-swipe-x:-80px", toast.GetAttribute("style"));
        TestKit.PointerUp(r, toast, 120, 0);
        Assert.Equal("closing", toast.GetAttribute("data-state"));
        Assert.Contains("--nwui-toast-swipe-end-x:-80px", toast.GetAttribute("style"));
    }

    [Fact]
    public void Swiping_up_dismisses_when_the_provider_allows_up()
    {
        var host = new Host { SwipeDirection = ToastSwipeDirection.Up };
        using var r = TestRenderer.Render(host);
        Show(host, r, Options("Uppy", duration: 0));
        var toast = r.Find("[data-slot=toast]");
        Assert.Equal("up", toast.GetAttribute("data-swipe-direction"));

        // Rightwards is against the allowed (vertical) direction: no gesture.
        TestKit.PointerDownAt(r, toast, 100, 100);
        TestKit.PointerMove(r, toast, 180, 100);
        Assert.Null(toast.GetAttribute("data-swipe"));
        TestKit.PointerUp(r, toast, 180, 100);

        TestKit.PointerDownAt(r, toast, 100, 100);
        TestKit.PointerMove(r, toast, 100, 20);
        Assert.Equal("start", toast.GetAttribute("data-swipe"));
        Assert.Contains("--nwui-toast-swipe-x:0px", toast.GetAttribute("style"));
        Assert.Contains("--nwui-toast-swipe-y:-80px", toast.GetAttribute("style"));
        TestKit.PointerUp(r, toast, 100, 20);
        Assert.Equal("closing", toast.GetAttribute("data-state"));
        Assert.Contains("--nwui-toast-swipe-end-y:-80px", toast.GetAttribute("style"));
    }

    [Fact]
    public void A_pen_swipe_dismisses_past_the_threshold()
    {
        var host = new Host();
        using var r = TestRenderer.Render(host);
        Show(host, r, Options("Pen swipe", duration: 0));
        var toast = r.Find("[data-slot=toast]");

        TestKit.PointerDownAt(r, toast, 0, 0, "pen");
        TestKit.PointerMove(r, toast, 80, 0, "pen");
        Assert.Equal("start", toast.GetAttribute("data-swipe"));
        Assert.Contains("--nwui-toast-swipe-x:80px", toast.GetAttribute("style"));
        TestKit.PointerUp(r, toast, 80, 0, "pen");
        Assert.Equal("closing", toast.GetAttribute("data-state"));
    }

    [Fact]
    public void A_touch_swipe_uses_the_larger_move_start_buffer()
    {
        var host = new Host();
        using var r = TestRenderer.Render(host);
        Show(host, r, Options("Touchy", duration: 0));
        var toast = r.Find("[data-slot=toast]");

        TestKit.PointerDownAt(r, toast, 0, 0, "touch");
        TestKit.PointerMove(r, toast, 5, 0, "touch");
        Assert.Null(toast.GetAttribute("data-swipe"));

        TestKit.PointerMove(r, toast, 20, 0, "touch");
        Assert.Equal("start", toast.GetAttribute("data-swipe"));
        Assert.Contains("--nwui-toast-swipe-x:20px", toast.GetAttribute("style"));

        // 20 px is past the touch buffer (the gesture started) but short of the threshold.
        TestKit.PointerUp(r, toast, 20, 0, "touch");
        Assert.Equal("cancel", toast.GetAttribute("data-swipe"));
        Assert.Equal("open", toast.GetAttribute("data-state"));
    }

    [Fact]
    public void Pointercancel_cancels_a_swipe_without_dismissing_and_resumes_the_timer()
    {
        var host = new Host();
        using var r = TestRenderer.Render(host);
        Show(host, r, Options("Cancel me", duration: 1000));
        var toast = r.Find("[data-slot=toast]");

        TestKit.PointerDownAt(r, toast, 0, 0);
        TestKit.PointerMove(r, toast, 80, 0);
        Assert.Equal("start", toast.GetAttribute("data-swipe"));

        TestKit.PointerCancel(r, toast, 80, 0);
        Assert.Equal("cancel", toast.GetAttribute("data-swipe"));
        Assert.Null(toast.GetAttribute("data-swiping"));
        Assert.DoesNotContain("--nwui-toast-swipe", toast.GetAttribute("style"));
        Assert.Equal("open", toast.GetAttribute("data-state"));

        r.AdvanceTime(999);
        Assert.Equal("open", toast.GetAttribute("data-state"));
        r.AdvanceTime(1);
        Assert.Equal("closing", toast.GetAttribute("data-state"));
    }

    [Fact]
    public void The_swipe_callbacks_fire_with_the_clamped_delta()
    {
        var host = new Host();
        using var r = TestRenderer.Render(host);
        var events = new List<string>();
        Show(host, r, new ToastOptions
        {
            Title = "Events",
            Duration = 0,
            OnSwipeStart = d => events.Add("start:" + d.X + "," + d.Y),
            OnSwipeMove = d => events.Add("move:" + d.X + "," + d.Y),
            OnSwipeCancel = d => events.Add("cancel:" + d.X + "," + d.Y),
            OnSwipeEnd = d => events.Add("end:" + d.X + "," + d.Y),
        });
        var toast = r.Find("[data-slot=toast]");

        // The vertical drift is clamped away: only the rightwards travel is reported.
        TestKit.PointerDownAt(r, toast, 100, 10);
        TestKit.PointerMove(r, toast, 140, 15);
        TestKit.PointerMove(r, toast, 180, 50);
        TestKit.PointerUp(r, toast, 180, 50);

        Assert.Equal(["start:40,0", "move:80,0", "end:80,0"], events);
    }

    [Fact]
    public void Update_replaces_title_description_and_action_in_place_keeping_id_and_order()
    {
        var host = new Host();
        using var r = TestRenderer.Render(host);
        Show(host, r, Options("First", duration: 0));
        var firstId = host.LastId;
        Show(host, r, new ToastOptions { Title = "Second", Description = "old desc", Duration = 0 });
        var secondId = host.LastId;
        Show(host, r, Options("Third", duration: 0));
        Assert.NotNull(firstId);
        Assert.NotNull(secondId);
        Assert.Empty(r.FindAll("[data-slot=toast-action]"));
        var labelledByBefore = r.FindAll("[data-slot=toast]")[1].GetAttribute("aria-labelledby");

        var actions = new List<string>();
        host.LastId = secondId;
        host.UpdateOptions = new ToastOptions
        {
            Title = "Updated",
            Description = "new desc",
            ActionLabel = "Retry",
            Action = () => actions.Add("retry"),
            Duration = 0,
        };
        r.Click(r.Find(".update-btn"));

        Assert.True(host.LastUpdateResult);
        Assert.Equal(3, ToastCount(r));
        Assert.Equal(["First", "Updated", "Third"], Titles(r));
        // The id (and so the labelled-by target derived from it) survives the update.
        Assert.Equal(secondId + "-title", labelledByBefore);
        Assert.Equal(labelledByBefore, r.FindAll("[data-slot=toast]")[1].GetAttribute("aria-labelledby"));
        // "First"/"Third" have no description, so the updated toast's is the only one.
        Assert.Equal("new desc", r.Find("[data-slot=toast-description]").Text);
        Assert.Equal("Retry", r.Find("[data-slot=toast-action]").Text);

        // The replacement's action is the live one.
        r.Click(r.Find("[data-slot=toast-action]"));
        Assert.Equal(["retry"], actions);
        Assert.Equal("closing", r.FindAll("[data-slot=toast]")[1].GetAttribute("data-state"));
    }

    [Fact]
    public void Update_restarts_the_timer_and_progress_from_the_new_duration()
    {
        var host = new Host();
        using var r = TestRenderer.Render(host);
        Show(host, r, Options("Loading...", duration: 0));
        Assert.Empty(r.FindAll("[data-slot=toast-progress]"));

        host.UpdateOptions = Options("Done", duration: 1000);
        r.Click(r.Find(".update-btn"));
        Assert.True(host.LastUpdateResult);
        Assert.Equal(["Done"], Titles(r));
        Assert.Equal("100%", r.Find("[data-slot=toast-progress-fill]").GetAttribute("data-percentage"));

        r.AdvanceTime(500);
        Assert.Equal("50%", r.Find("[data-slot=toast-progress-fill]").GetAttribute("data-percentage"));

        r.AdvanceTime(500);
        Assert.Equal("closing", r.Find("[data-slot=toast]").GetAttribute("data-state"));
    }

    [Fact]
    public void Updating_a_timed_toast_to_persistent_removes_its_progress_and_timer()
    {
        var host = new Host();
        using var r = TestRenderer.Render(host);
        Show(host, r, Options("Timed", duration: 1000));
        Assert.Single(r.FindAll("[data-slot=toast-progress]"));

        host.UpdateOptions = Options("Sticky now", duration: 0);
        r.Click(r.Find(".update-btn"));
        Assert.True(host.LastUpdateResult);
        Assert.Empty(r.FindAll("[data-slot=toast-progress]"));

        r.AdvanceTime(60000);
        Assert.Equal(1, ToastCount(r));
        Assert.Equal("open", r.Find("[data-slot=toast]").GetAttribute("data-state"));
    }

    [Fact]
    public void Updating_an_unknown_id_returns_false_and_changes_nothing()
    {
        var host = new Host();
        using var r = TestRenderer.Render(host);
        Show(host, r, Options("Only", duration: 0));

        host.LastId = "toast-999";
        host.UpdateOptions = Options("Nope", duration: 0);
        r.Click(r.Find(".update-btn"));

        Assert.False(host.LastUpdateResult);
        Assert.Equal(1, ToastCount(r));
        Assert.Equal(["Only"], Titles(r));
    }

    [Fact]
    public async Task Promise_shows_the_loading_toast_then_updates_to_success()
    {
        var host = new Host();
        using var r = TestRenderer.Render(host);

        r.Click(r.Find(".promise-btn"));
        Assert.NotNull(host.PromiseId);
        Assert.Equal(["Loading"], Titles(r));

        host.PromiseSource!.SetResult("data");
        await Until(() => Titles(r).Count == 1 && Titles(r)[0] == "Done: data");

        Assert.Equal(1, ToastCount(r));
        Assert.Equal(["Done: data"], Titles(r));
    }

    [Fact]
    public async Task Promise_updates_to_error_when_the_task_faults()
    {
        var host = new Host();
        using var r = TestRenderer.Render(host);

        r.Click(r.Find(".promise-btn"));
        Assert.Equal(["Loading"], Titles(r));

        host.PromiseSource!.SetException(new InvalidOperationException("boom"));
        await Until(() => Titles(r).Count == 1 && Titles(r)[0] == "Failed: boom");

        Assert.Equal(1, ToastCount(r));
        Assert.Equal(["Failed: boom"], Titles(r));
    }

    [Fact]
    public void Promise_with_an_already_resolved_task_updates_immediately()
    {
        var host = new Host();
        using var r = TestRenderer.Render(host);

        // The await completes synchronously, so the loading toast is already replaced by the
        // time the click returns — the completion path needs no clock or microtask pumping.
        r.Click(r.Find(".promise-done-btn"));

        Assert.NotNull(host.PromiseId);
        Assert.Equal(["Done: data"], Titles(r));
    }

    [Fact]
    public void Promise_with_a_faulted_task_factory_updates_to_error_immediately()
    {
        var host = new Host();
        using var r = TestRenderer.Render(host);

        r.Click(r.Find(".promise-factory-btn"));

        Assert.NotNull(host.PromiseId);
        Assert.Equal(["Failed: nope"], Titles(r));
    }

    [Fact]
    public void Promise_with_a_succeeding_task_factory_updates_to_success_immediately()
    {
        var host = new Host();
        using var r = TestRenderer.Render(host);

        r.Click(r.Find(".promise-factory-ok-btn"));

        Assert.NotNull(host.PromiseId);
        Assert.Equal(["Done: made"], Titles(r));
    }

    [Fact]
    public void A_throwing_success_factory_routes_to_the_error_toast()
    {
        var host = new Host();
        using var r = TestRenderer.Render(host);

        r.Click(r.Find(".promise-throw-btn"));

        Assert.NotNull(host.PromiseId);
        Assert.Equal(["Failed: factory boom"], Titles(r));
    }

    [Fact]
    public async Task A_promise_completing_after_dismissal_does_not_resurrect_the_toast()
    {
        var host = new Host();
        using var r = TestRenderer.Render(host);

        r.Click(r.Find(".promise-btn"));
        Assert.Equal(["Loading"], Titles(r));

        // Dismiss while pending: the completion's update must be a no-op.
        r.Click(r.Find("[data-slot=toast-close]"));
        Assert.Equal("closing", r.Find("[data-slot=toast]").GetAttribute("data-state"));

        host.PromiseSource!.SetResult("data");
        // Give the completion continuation its turns: its update must be a no-op on the
        // closing toast, so nothing observable changes before the exit window elapses.
        for (var i = 0; i < 100; i++) await Task.Yield();
        Assert.Equal(["Loading"], Titles(r));

        r.AdvanceTime(150);
        for (var i = 0; i < 100; i++) await Task.Yield();

        Assert.Equal(0, ToastCount(r));
        Assert.Empty(Titles(r));
    }

    [Fact]
    public void The_static_Update_and_Promise_outside_a_provider_throw()
    {
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new ThrowingUpdateProbe()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new ThrowingPromiseProbe()));
    }

    /// <summary>
    /// Polls <paramref name="condition"/> across <c>await Task.Yield()</c> so a promise
    /// toast's asynchronous continuation (posted to the test's synchronization context) gets
    /// to run; bounded so a broken completion fails by assertion below instead of hanging.
    /// </summary>
    private static async Task Until(Func<bool> condition)
    {
        for (var i = 0; i < 10000; i++)
        {
            if (condition()) return;
            await Task.Yield();
        }
    }

    /// <summary>A toast host whose presence is driven by a signal, for the timer-disposal test.</summary>
    private sealed class ConditionalHost : Component
    {
        public readonly Signal<bool> Show = new(true);
        public readonly Host Inner = new();

        protected override Node Build() =>
            Div(When(() => Show.Value, () => Div(Inner)));
    }

    /// <summary>The Try statics called from handlers with no provider ancestor.</summary>
    private sealed class StaticProbe : Component
    {
        public bool TryShowResult = true;
        public string? TryShowId = "unset";
        public bool TryDismissResult = true;
        public bool TryUpdateResult = true;

        protected override Node Build() => Div(
            Button(Class("try-show"), OnClick(() => TryShowResult = ToastProvider.TryShow(new ToastOptions { Title = "Nope" }, out TryShowId)), "Try show"),
            Button(Class("try-dismiss"), OnClick(() => TryDismissResult = ToastProvider.TryDismiss("toast-1")), "Try dismiss"),
            Button(Class("try-update"), OnClick(() => TryUpdateResult = ToastProvider.TryUpdate("toast-1", new ToastOptions { Title = "Nope" })), "Try update"));
    }

    /// <summary>Calls the throwing static Show while building, outside any provider.</summary>
    private sealed class ThrowingStaticProbe : Component
    {
        protected override Node Build()
        {
            _ = ToastProvider.Show(new ToastOptions { Title = "Nope" });
            return Div("never reached");
        }
    }

    /// <summary>Calls the throwing static Update while building, outside any provider.</summary>
    private sealed class ThrowingUpdateProbe : Component
    {
        protected override Node Build()
        {
            _ = ToastProvider.Update("toast-1", new ToastOptions { Title = "Nope" });
            return Div("never reached");
        }
    }

    /// <summary>Calls the throwing static Promise while building, outside any provider.</summary>
    private sealed class ThrowingPromiseProbe : Component
    {
        protected override Node Build()
        {
            _ = ToastProvider.Promise(Task.FromResult("x"),
                new ToastOptions { Title = "Nope" },
                _ => new ToastOptions(),
                _ => new ToastOptions());
            return Div("never reached");
        }
    }
}
