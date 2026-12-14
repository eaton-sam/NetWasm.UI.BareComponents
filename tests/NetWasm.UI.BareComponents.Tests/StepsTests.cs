using System;
using System.Collections.Generic;
using NetWasm.UI;
using NetWasm.UI.Reactive;
using NetWasm.UI.Testing;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents.Tests;

/// <summary>
/// Covers the <see cref="Steps"/> family: the root (orientation, id derivation) and list,
/// default/controlled step with <c>OnStepChange</c> firing only for user navigation,
/// complete/current/upcoming item states (plus Kobalte's attribute trio), trigger
/// navigation, prev/next bounds, per-step content visibility (and force-mount), the
/// trigger/content <c>aria-controls</c>/<c>aria-labelledby</c> cross-references, the
/// indicator's default number and custom content, title/description parts, roving-focus
/// arrow/Home/End movement without activation, linear gating, skippable steps, disabled
/// items, caller attributes, the Kobalte-name trigger aliases, and parts outside the root
/// (or item) throwing.
/// </summary>
public class StepsTests
{
    private static StepsItem MakeItem(int value, bool disabled = false, string? indicatorText = null, Content[]? triggerAttributes = null) => new()
    {
        Value = value,
        Disabled = disabled,
        ChildContent = new Slot(() => new Content[]
        {
            new StepsTrigger
            {
                Attributes = triggerAttributes ?? [],
                ChildContent = new Slot(() => new Content[]
                {
                    indicatorText is null
                        ? new StepsIndicator()
                        : new StepsIndicator { ChildContent = new Slot(() => Text(indicatorText)) },
                    new StepsTitle { ChildContent = new Slot(() => Text("Step " + value.ToString())) },
                    new StepsDescription { ChildContent = new Slot(() => Text("Description " + value.ToString())) },
                }),
            },
            new StepsSeparator(),
        }),
    };

    private static Steps Standard(
        List<int>? changes = null,
        List<int>? invalid = null,
        Signal<int>? step = null,
        int defaultStep = 1,
        int count = 3,
        string orientation = "horizontal",
        bool linear = false,
        Func<int, bool>? isStepValid = null,
        Func<int, bool>? isStepSkippable = null,
        bool forceMountContents = false,
        bool secondDisabled = false,
        string? id = null,
        Content[]? rootAttributes = null,
        Content[]? triggerAttributes = null,
        Action<int>? handler = null)
    {
        var items = new Content[count];
        var contents = new Content[count];
        for (var i = 1; i <= count; i++)
        {
            items[i - 1] = MakeItem(i, disabled: secondDisabled && i == 2, triggerAttributes: triggerAttributes);
            var value = i;
            contents[i - 1] = new StepsContent
            {
                Value = value,
                ForceMount = forceMountContents,
                ChildContent = new Slot(() => Text("Step " + value.ToString() + " content")),
            };
        }

        var parts = new List<Content> { new StepsList { ChildContent = new Slot(() => items) } };
        parts.AddRange(contents);
        parts.Add(new StepsPrev { ChildContent = new Slot(() => Text("Back")) });
        parts.Add(new StepsNext { ChildContent = new Slot(() => Text("Next step")) });

        return new Steps
        {
            Id = id,
            Step = step,
            DefaultStep = defaultStep,
            OnStepChange = handler ?? (changes is null ? null : changes.Add),
            OnStepInvalid = invalid is null ? null : invalid.Add,
            Count = count,
            Orientation = orientation,
            Linear = linear,
            IsStepValid = isStepValid,
            IsStepSkippable = isStepSkippable,
            Attributes = rootAttributes ?? [],
            ChildContent = new Slot(() => parts.ToArray()),
        };
    }

    private static List<string> ItemStates(TestRenderer r)
    {
        var states = new List<string>();
        foreach (var item in r.FindAll("[data-slot=steps-item]")) states.Add(item.GetAttribute("data-state") ?? "");
        return states;
    }

    private static IReadOnlyList<TestElement> Triggers(TestRenderer r) => r.FindAll("[data-slot=steps-trigger]");

    [Fact]
    public void Renders_the_first_step_current_by_default()
    {
        using var r = TestRenderer.Render(Standard(count: 3));

        var root = r.Find("[data-slot=steps]");
        Assert.Equal("div", root.Tag);
        Assert.Equal("horizontal", root.GetAttribute("data-orientation"));
        Assert.Equal("ol", r.Find("[data-slot=steps-list]").Tag);
        Assert.Equal("horizontal", r.Find("[data-slot=steps-list]").GetAttribute("data-orientation"));

        Assert.Equal(new[] { "current", "upcoming", "upcoming" }, ItemStates(r));
        var items = r.FindAll("[data-slot=steps-item]");
        Assert.True(items[0].HasAttribute("data-current"));
        Assert.False(items[0].HasAttribute("data-complete"));
        Assert.False(items[0].HasAttribute("data-incomplete"));
        Assert.True(items[1].HasAttribute("data-incomplete"));
        Assert.Equal("1", items[0].GetAttribute("data-slot-value"));
        Assert.Equal("horizontal", items[0].GetAttribute("data-orientation"));

        var triggers = Triggers(r);
        Assert.Equal(3, triggers.Count);
        Assert.Equal("step", triggers[0].GetAttribute("aria-current"));
        Assert.False(triggers[1].HasAttribute("aria-current"));
        Assert.Equal("0", triggers[0].GetAttribute("tabindex"));
        Assert.Equal("-1", triggers[1].GetAttribute("tabindex"));
        Assert.Equal("button", triggers[0].GetAttribute("type"));

        var contents = r.FindAll("[data-slot=steps-content]");
        Assert.Single(contents);
        Assert.Equal("Step 1 content", contents[0].Text);
        Assert.True(contents[0].HasAttribute("data-current"));

        var prev = r.Find("[data-slot=steps-prev]");
        var next = r.Find("[data-slot=steps-next]");
        Assert.True(prev.HasAttribute("disabled"));
        Assert.True(prev.HasAttribute("data-disabled"));
        Assert.False(next.HasAttribute("disabled"));
    }

    [Fact]
    public void Next_and_prev_navigate_and_move_the_states()
    {
        var changes = new List<int>();
        using var r = TestRenderer.Render(Standard(changes));

        r.Click(r.Find("[data-slot=steps-next]"));
        Assert.Equal(new[] { 2 }, changes);
        Assert.Equal(new[] { "complete", "current", "upcoming" }, ItemStates(r));
        Assert.Equal("Step 2 content", r.Find("[data-slot=steps-content]").Text);

        var items = r.FindAll("[data-slot=steps-item]");
        Assert.True(items[0].HasAttribute("data-complete"));

        r.Click(r.Find("[data-slot=steps-prev]"));
        Assert.Equal(new[] { 2, 1 }, changes);
        Assert.Equal(new[] { "current", "upcoming", "upcoming" }, ItemStates(r));
        Assert.Equal("Step 1 content", r.Find("[data-slot=steps-content]").Text);
    }

    [Fact]
    public void Clicking_a_trigger_jumps_directly_to_that_step()
    {
        var changes = new List<int>();
        using var r = TestRenderer.Render(Standard(changes));

        r.Click(Triggers(r)[2]);
        Assert.Equal(new[] { 3 }, changes);
        Assert.Equal(new[] { "complete", "complete", "current" }, ItemStates(r));
        Assert.Equal("step", Triggers(r)[2].GetAttribute("aria-current"));
        Assert.Equal("0", Triggers(r)[2].GetAttribute("tabindex"));
        Assert.Equal("Step 3 content", r.Find("[data-slot=steps-content]").Text);

        // Clicking the current trigger again changes nothing.
        r.Click(Triggers(r)[2]);
        Assert.Equal(new[] { 3 }, changes);
    }

    [Fact]
    public void Prev_and_next_disable_at_the_ends_and_change_nothing_there()
    {
        var changes = new List<int>();
        using var r = TestRenderer.Render(Standard(changes));

        r.Click(r.Find("[data-slot=steps-prev]"));
        Assert.Empty(changes);
        Assert.Equal(new[] { "current", "upcoming", "upcoming" }, ItemStates(r));

        r.Click(r.Find("[data-slot=steps-next]"));
        r.Click(r.Find("[data-slot=steps-next]"));
        Assert.Equal(new[] { 2, 3 }, changes);

        var next = r.Find("[data-slot=steps-next]");
        Assert.True(next.HasAttribute("disabled"));
        Assert.True(next.HasAttribute("data-disabled"));
        r.Click(next);
        Assert.Equal(new[] { 2, 3 }, changes);
        Assert.False(r.Find("[data-slot=steps-prev]").HasAttribute("disabled"));
    }

    [Fact]
    public void DefaultStep_selects_without_reporting_and_clamps()
    {
        var changes = new List<int>();
        using (var r = TestRenderer.Render(Standard(changes, defaultStep: 2)))
        {
            Assert.Equal(new[] { "complete", "current", "upcoming" }, ItemStates(r));
            Assert.Empty(changes);
        }

        using (var r = TestRenderer.Render(Standard(changes, defaultStep: 99)))
        {
            Assert.Equal(new[] { "complete", "complete", "current" }, ItemStates(r));
        }

        using (var r = TestRenderer.Render(Standard(changes, defaultStep: 0)))
        {
            Assert.Equal(new[] { "current", "upcoming", "upcoming" }, ItemStates(r));
        }

        Assert.Empty(changes);
    }

    [Fact]
    public void Controlled_step_follows_the_caller_signal_without_reporting_caller_writes()
    {
        var changes = new List<int>();
        var step = new Signal<int>(2);
        using var r = TestRenderer.Render(Standard(changes, step: step));

        Assert.Equal(new[] { "complete", "current", "upcoming" }, ItemStates(r));
        Assert.Empty(changes);

        step.Value = 3;
        Assert.Equal(new[] { "complete", "complete", "current" }, ItemStates(r));
        Assert.Empty(changes);

        // A user change reports but does not write the caller's signal.
        r.Click(r.Find("[data-slot=steps-prev]"));
        Assert.Equal(new[] { 2 }, changes);
        Assert.Equal(3, step.Value);
        Assert.Equal(new[] { "complete", "complete", "current" }, ItemStates(r));
    }

    [Fact]
    public void Controlled_step_with_a_writeback_handler_follows_user_changes()
    {
        var step = new Signal<int>(1);
        var changes = new List<int>();
        using var r = TestRenderer.Render(Standard(
            step: step,
            handler: value =>
            {
                step.Value = value;
                changes.Add(value);
            }));

        r.Click(r.Find("[data-slot=steps-next]"));
        Assert.Equal(new[] { 2 }, changes);
        Assert.Equal(2, step.Value);
        Assert.Equal("Step 2 content", r.Find("[data-slot=steps-content]").Text);
    }

    [Fact]
    public void Triggers_and_content_cross_reference_each_other()
    {
        using var r = TestRenderer.Render(Standard());

        for (var expected = 0; expected < 2; expected++)
        {
            var trigger = Triggers(r)[expected];
            var content = r.Find("[data-slot=steps-content]");
            Assert.Equal(content.GetAttribute("id"), trigger.GetAttribute("aria-controls"));
            Assert.Equal(trigger.GetAttribute("id"), content.GetAttribute("aria-labelledby"));

            r.Click(r.Find("[data-slot=steps-next]"));
        }

        foreach (var separator in r.FindAll("[data-slot=steps-separator]"))
        {
            Assert.Equal("true", separator.GetAttribute("aria-hidden"));
        }
    }

    [Fact]
    public void Force_mounted_contents_all_render_but_only_the_current_is_marked()
    {
        using var r = TestRenderer.Render(Standard(forceMountContents: true));

        var contents = r.FindAll("[data-slot=steps-content]");
        Assert.Equal(3, contents.Count);
        Assert.True(contents[0].HasAttribute("data-current"));
        Assert.False(contents[1].HasAttribute("data-current"));
        Assert.False(contents[2].HasAttribute("data-current"));

        // aria-controls is published only while a step is current (its panel is the one
        // mounted by default), even though force-mounting renders every panel here;
        // every panel still labels itself with its trigger.
        var triggers = Triggers(r);
        Assert.Equal(contents[0].GetAttribute("id"), triggers[0].GetAttribute("aria-controls"));
        Assert.Null(triggers[1].GetAttribute("aria-controls"));
        Assert.Null(triggers[2].GetAttribute("aria-controls"));
        for (var i = 0; i < 3; i++)
        {
            Assert.Equal(triggers[i].GetAttribute("id"), contents[i].GetAttribute("aria-labelledby"));
        }
    }

    [Fact]
    public void The_indicator_shows_the_step_number_by_default_and_custom_content_when_given()
    {
        using (var r = TestRenderer.Render(Standard()))
        {
            var texts = new List<string>();
            foreach (var indicator in r.FindAll("[data-slot=steps-indicator]")) texts.Add(indicator.Text);
            Assert.Equal(new[] { "1", "2", "3" }, texts);
        }

        var root = new Steps
        {
            Count = 1,
            ChildContent = new Slot(() => new Content[]
            {
                new StepsList
                {
                    ChildContent = new Slot(() => new Content[] { MakeItem(1, indicatorText: "✓") }),
                },
            }),
        };
        using var r2 = TestRenderer.Render(root);
        Assert.Equal("✓", r2.Find("[data-slot=steps-indicator]").Text);
    }

    [Fact]
    public void Titles_and_descriptions_render_inside_the_items()
    {
        using var r = TestRenderer.Render(Standard());

        var titles = new List<string>();
        foreach (var title in r.FindAll("[data-slot=steps-title]")) titles.Add(title.Text);
        Assert.Equal(new[] { "Step 1", "Step 2", "Step 3" }, titles);

        var descriptions = new List<string>();
        foreach (var description in r.FindAll("[data-slot=steps-description]")) descriptions.Add(description.Text);
        Assert.Equal(new[] { "Description 1", "Description 2", "Description 3" }, descriptions);
        Assert.Equal("current", r.FindAll("[data-slot=steps-title]")[0].GetAttribute("data-state"));
    }

    [Fact]
    public void Vertical_orientation_publishes_everywhere_and_arrows_move_focus_without_changing_the_step()
    {
        var changes = new List<int>();
        using var r = TestRenderer.Render(Standard(changes, orientation: "vertical"));

        Assert.Equal("vertical", r.Find("[data-slot=steps]").GetAttribute("data-orientation"));
        Assert.Equal("vertical", r.Find("[data-slot=steps-list]").GetAttribute("data-orientation"));
        foreach (var item in r.FindAll("[data-slot=steps-item]"))
        {
            Assert.Equal("vertical", item.GetAttribute("data-orientation"));
        }

        var triggers = Triggers(r);
        r.Focus(triggers[0]);
        TestKit.ArrowDown(r, triggers[0]);
        TestKit.AssertFocused(r, triggers[1]);
        Assert.Empty(changes);
        Assert.Equal(new[] { "current", "upcoming", "upcoming" }, ItemStates(r));
        Assert.Equal("0", Triggers(r)[1].GetAttribute("tabindex"));

        // The wrong axis does nothing.
        TestKit.Press(r, triggers[1], "ArrowRight");
        TestKit.AssertFocused(r, triggers[1]);

        TestKit.Home(r, triggers[1]);
        TestKit.AssertFocused(r, triggers[0]);

        TestKit.End(r, triggers[0]);
        TestKit.AssertFocused(r, triggers[2]);
        Assert.Empty(changes);
    }

    [Fact]
    public void Linear_mode_blocks_jumping_ahead_and_reports_the_current_step()
    {
        var changes = new List<int>();
        var invalid = new List<int>();
        using var r = TestRenderer.Render(Standard(changes, invalid, linear: true));

        r.Click(Triggers(r)[2]);
        Assert.Equal(new[] { "current", "upcoming", "upcoming" }, ItemStates(r));
        Assert.Equal(new[] { 1 }, invalid);
        Assert.Empty(changes);

        // Advancing one step (every step valid by default) works, and going back freely.
        r.Click(r.Find("[data-slot=steps-next]"));
        Assert.Equal(new[] { 2 }, changes);
        r.Click(Triggers(r)[0]);
        Assert.Equal(new[] { 2, 1 }, changes);
        Assert.Equal(new[] { 1 }, invalid);
    }

    [Fact]
    public void Linear_mode_blocks_advancing_past_an_invalid_step()
    {
        var changes = new List<int>();
        var invalid = new List<int>();
        using var r = TestRenderer.Render(Standard(changes, invalid, linear: true, isStepValid: step => step != 1));

        r.Click(r.Find("[data-slot=steps-next]"));
        Assert.Equal(new[] { "current", "upcoming", "upcoming" }, ItemStates(r));
        Assert.Equal(new[] { 1 }, invalid);
        Assert.Empty(changes);

        r.Click(Triggers(r)[1]);
        Assert.Equal(new[] { 1, 1 }, invalid);
        Assert.Empty(changes);
    }

    [Fact]
    public void Skippable_steps_are_skipped_by_prev_and_next()
    {
        var changes = new List<int>();
        using var r = TestRenderer.Render(Standard(changes, isStepSkippable: step => step == 2));

        r.Click(r.Find("[data-slot=steps-next]"));
        Assert.Equal(new[] { 3 }, changes);
        Assert.Equal(new[] { "complete", "complete", "current" }, ItemStates(r));

        r.Click(r.Find("[data-slot=steps-prev]"));
        Assert.Equal(new[] { 3, 1 }, changes);
        Assert.Equal(new[] { "current", "upcoming", "upcoming" }, ItemStates(r));
    }

    [Fact]
    public void A_disabled_item_disables_its_trigger_and_is_skipped_by_the_arrows()
    {
        var changes = new List<int>();
        using var r = TestRenderer.Render(Standard(changes, secondDisabled: true));

        var items = r.FindAll("[data-slot=steps-item]");
        Assert.True(items[1].HasAttribute("data-disabled"));
        Assert.False(items[0].HasAttribute("data-disabled"));

        var triggers = Triggers(r);
        Assert.True(triggers[1].HasAttribute("disabled"));
        Assert.True(triggers[1].HasAttribute("data-disabled"));

        r.Click(triggers[1]);
        Assert.Empty(changes);

        r.Focus(triggers[0]);
        TestKit.Press(r, triggers[0], "ArrowRight");
        TestKit.AssertFocused(r, triggers[2]);
        Assert.Empty(changes);
    }

    [Fact]
    public void The_root_id_derives_trigger_and_content_ids()
    {
        using var r = TestRenderer.Render(Standard(id: "wizard"));

        Assert.Equal("wizard", r.Find("[data-slot=steps]").GetAttribute("id"));
        Assert.Equal("wizard-trigger-1", Triggers(r)[0].GetAttribute("id"));
        Assert.Equal("wizard-content-1", r.Find("[data-slot=steps-content]").GetAttribute("id"));
    }

    [Fact]
    public void The_callers_attributes_land_on_each_part()
    {
        using var r = TestRenderer.Render(Standard(
            rootAttributes: [Class("wizard-x"), Attr("data-testid", "the-root")],
            triggerAttributes: [Class("a-trigger"), Attr("data-testid", "a-trigger")]));

        var root = r.Find("[data-testid=the-root]");
        Assert.Equal("wizard-x", root.GetAttribute("class"));
        Assert.Equal("steps", root.GetAttribute("data-slot"));

        var trigger = r.Find("[data-testid=a-trigger]");
        Assert.Equal("a-trigger", trigger.GetAttribute("class"));
        Assert.Equal("steps-trigger", trigger.GetAttribute("data-slot"));
    }

    [Fact]
    public void The_kobalte_name_aliases_render_the_same_buttons()
    {
        var changes = new List<int>();
        var root = new Steps
        {
            Count = 2,
            OnStepChange = changes.Add,
            ChildContent = new Slot(() => new Content[]
            {
                new StepsPrevTrigger { ChildContent = new Slot(() => Text("Back")) },
                new StepsNextTrigger { ChildContent = new Slot(() => Text("Forward")) },
            }),
        };
        using var r = TestRenderer.Render(root);

        Assert.Equal("steps-prev-trigger", r.Find("[data-slot=steps-prev-trigger]").GetAttribute("data-slot"));
        Assert.Equal("steps-next-trigger", r.Find("[data-slot=steps-next-trigger]").GetAttribute("data-slot"));

        r.Click(r.Find("[data-slot=steps-next-trigger]"));
        Assert.Equal(new[] { 2 }, changes);
        r.Click(r.Find("[data-slot=steps-prev-trigger]"));
        Assert.Equal(new[] { 2, 1 }, changes);
    }

    [Fact]
    public void Parts_outside_a_Steps_throw_the_context_error()
    {
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new StepsList()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new StepsItem { Value = 1 }));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new StepsTrigger()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new StepsIndicator()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new StepsTitle()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new StepsDescription()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new StepsSeparator()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new StepsContent { Value = 1 }));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new StepsPrev()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new StepsNext()));
    }
}
