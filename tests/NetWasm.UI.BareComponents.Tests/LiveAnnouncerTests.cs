using NetWasm.UI;
using NetWasm.UI.Testing;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents.Tests;

/// <summary>
/// Covers <see cref="LiveAnnouncer"/>: both regions' roles and live attributes (including the
/// functional visually-hidden style), politeness routing, child content rendering, the same
/// message announced twice (clear, then set again on the next tick of the fake clock),
/// rapid announcements superseding each other, and the no-ancestor behavior of
/// <see cref="LiveAnnouncer.TryAnnounce(string, LivePoliteness)"/> (false, message dropped)
/// and <see cref="LiveAnnouncer.Announce(string, LivePoliteness)"/> (throws).
/// </summary>
public class LiveAnnouncerTests
{
    private const string VisuallyHiddenStyle =
        "position:absolute; width:1px; height:1px; padding:0; margin:-1px; overflow:hidden; clip:rect(0,0,0,0); white-space:nowrap; border:0";

    private static LiveAnnouncer AnnouncerWith(AnnounceProbe probe, Content[]? attributes = null)
    {
        var announcer = new LiveAnnouncer { ChildContent = new Slot(() => probe) };
        if (attributes is not null) announcer.Attributes = attributes;
        return announcer;
    }

    [Fact]
    public void Renders_polite_and_assertive_regions_with_their_live_attributes()
    {
        using var r = TestRenderer.Render(AnnouncerWith(new AnnounceProbe()));

        var polite = r.Find("[data-slot=live-announcer-polite]");
        Assert.Equal("div", polite.Tag);
        Assert.Equal("status", polite.GetAttribute("role"));
        Assert.Equal("polite", polite.GetAttribute("aria-live"));
        Assert.Equal(VisuallyHiddenStyle, polite.GetAttribute("style"));
        Assert.Equal("", polite.Text);

        var assertive = r.Find("[data-slot=live-announcer-assertive]");
        Assert.Equal("div", assertive.Tag);
        Assert.Equal("alert", assertive.GetAttribute("role"));
        Assert.Equal("assertive", assertive.GetAttribute("aria-live"));
        Assert.Equal("true", assertive.GetAttribute("aria-atomic"));
        Assert.Equal(VisuallyHiddenStyle, assertive.GetAttribute("style"));
        Assert.Equal("", assertive.Text);
    }

    [Fact]
    public void Renders_child_content_under_the_announcer()
    {
        using var r = TestRenderer.Render(AnnouncerWith(new AnnounceProbe()));

        Assert.Equal("live-announcer", r.Find("[data-slot=live-announcer]").GetAttribute("data-slot"));
        Assert.Equal("Save politely", r.Find("#polite").Text);
        Assert.Equal("Fail assertively", r.Find("#assertive").Text);
    }

    [Fact]
    public void The_callers_attributes_land_on_the_announcer_root()
    {
        var announcer = AnnouncerWith(new AnnounceProbe(), [Attr("data-testid", "announcer")]);

        using var r = TestRenderer.Render(announcer);

        Assert.Equal("live-announcer", r.Find("[data-testid=announcer]").GetAttribute("data-slot"));
    }

    [Fact]
    public void A_polite_announcement_goes_to_the_polite_region_on_the_next_tick()
    {
        using var r = TestRenderer.Render(AnnouncerWith(new AnnounceProbe()));

        r.Click(r.Find("#polite"));

        // Cleared first, set again on the next tick: nothing shows until time moves.
        Assert.Equal("", r.Find("[data-slot=live-announcer-polite]").Text);
        Assert.Equal("", r.Find("[data-slot=live-announcer-assertive]").Text);

        r.AdvanceTime(1);

        Assert.Equal("Saved", r.Find("[data-slot=live-announcer-polite]").Text);
        Assert.Equal("", r.Find("[data-slot=live-announcer-assertive]").Text);
    }

    [Fact]
    public void An_assertive_announcement_goes_to_the_assertive_region_on_the_next_tick()
    {
        using var r = TestRenderer.Render(AnnouncerWith(new AnnounceProbe()));

        r.Click(r.Find("#assertive"));
        r.AdvanceTime(1);

        Assert.Equal("", r.Find("[data-slot=live-announcer-polite]").Text);
        Assert.Equal("Failed", r.Find("[data-slot=live-announcer-assertive]").Text);
    }

    [Fact]
    public void The_same_message_announced_twice_is_reannounced()
    {
        using var r = TestRenderer.Render(AnnouncerWith(new AnnounceProbe()));
        var polite = r.Find("[data-slot=live-announcer-polite]");

        r.Click(r.Find("#polite"));
        r.AdvanceTime(1);
        Assert.Equal("Saved", polite.Text);

        // Second announcement of the same text: the region clears, then the message is
        // set again on the next tick, so a screen reader announces it again.
        r.Click(r.Find("#polite"));
        Assert.Equal("", polite.Text);

        r.AdvanceTime(1);
        Assert.Equal("Saved", polite.Text);
    }

    [Fact]
    public void A_newer_announcement_supersedes_a_pending_one_in_the_same_region()
    {
        var probe = new AnnounceProbe();
        using var r = TestRenderer.Render(AnnouncerWith(probe));

        probe.State!.Announce("First");
        probe.State.Announce("Second");
        r.AdvanceTime(1);

        Assert.Equal("Second", r.Find("[data-slot=live-announcer-polite]").Text);
    }

    [Fact]
    public void Announcing_through_the_context_replaces_the_shown_message()
    {
        var probe = new AnnounceProbe();
        using var r = TestRenderer.Render(AnnouncerWith(probe));

        r.Click(r.Find("#polite"));
        r.AdvanceTime(1);
        Assert.Equal("Saved", r.Find("[data-slot=live-announcer-polite]").Text);

        probe.State!.Announce("Saved again");
        r.AdvanceTime(1);

        Assert.Equal("Saved again", r.Find("[data-slot=live-announcer-polite]").Text);
    }

    [Fact]
    public void TryAnnounce_inside_an_announcer_announces_and_returns_true()
    {
        var probe = new AnnounceProbe();
        using var r = TestRenderer.Render(AnnouncerWith(probe));

        r.Click(r.Find("#try"));
        Assert.True(probe.TryResult);

        r.AdvanceTime(1);
        Assert.Equal("Via helper", r.Find("[data-slot=live-announcer-polite]").Text);
    }

    [Fact]
    public void TryAnnounce_without_an_announcer_ancestor_returns_false_and_drops_the_message()
    {
        var probe = new OutsideProbe();
        using var r = TestRenderer.Render(probe);

        r.Click(r.Find("#outside"));

        Assert.False(probe.TryResult);
        Assert.Equal("Announce", r.Find("#outside").Text);
    }

    [Fact]
    public void Announce_without_an_announcer_ancestor_throws_the_context_error()
    {
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new ThrowingProbe()));
    }

    /// <summary>Buttons announcing politely/assertively, plus one through the static helper; captures the shared state.</summary>
    private sealed class AnnounceProbe : Component
    {
        public LiveAnnouncerState? State;
        public bool TryResult;

        protected override Node Build()
        {
            var state = Use(LiveAnnouncerState.Context);
            State = state;
            return Div(
                Button(Attr("id", "polite"), OnClick(() => state.Announce("Saved")), "Save politely"),
                Button(Attr("id", "assertive"), OnClick(() => state.Announce("Failed", LivePoliteness.Assertive)), "Fail assertively"),
                Button(Attr("id", "try"), OnClick(() => TryResult = LiveAnnouncer.TryAnnounce("Via helper")), "Try via helper"));
        }
    }

    /// <summary>A button announcing through the static helper, with no announcer ancestor.</summary>
    private sealed class OutsideProbe : Component
    {
        public bool TryResult = true;

        protected override Node Build() =>
            Button(Attr("id", "outside"), OnClick(() => TryResult = LiveAnnouncer.TryAnnounce("Hello")), "Announce");
    }

    /// <summary>Calls the throwing static helper while building, outside any announcer.</summary>
    private sealed class ThrowingProbe : Component
    {
        protected override Node Build()
        {
            LiveAnnouncer.Announce("Hello");
            return Div("never reached");
        }
    }
}
