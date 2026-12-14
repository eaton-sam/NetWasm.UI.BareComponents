using System.Collections.Generic;
using NetWasm.UI;
using NetWasm.UI.Reactive;
using NetWasm.UI.Testing;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents.Tests;

/// <summary>
/// Covers <see cref="Accordion"/> and its parts, which wrap the
/// <c>NwUi.Primitives.Accordion</c> primitive: rendering with slots and headings, trigger/content
/// ARIA wiring (<c>aria-expanded</c>/<c>aria-controls</c>, <c>aria-labelledby</c>, <c>hidden</c>),
/// single mode (exclusive open, locked open item, collapsible), multiple mode, controlled and
/// uncontrolled state in both modes (callbacks only for user changes), focus-only arrow/Home/End
/// movement skipping disabled items, a disabled root/item, caller attributes on every part, and
/// parts outside their roots throwing.
/// </summary>
public class AccordionTests
{
    private static AccordionItem MakeItem(
        string value,
        bool disabled = false,
        Content[]? itemAttributes = null,
        Content[]? triggerAttributes = null,
        Content[]? contentAttributes = null) => new()
    {
        Value = value,
        Disabled = disabled,
        Attributes = itemAttributes ?? [],
        ChildContent = new Slot(() => new Content[]
        {
            new AccordionTrigger
            {
                Attributes = triggerAttributes ?? [],
                ChildContent = new Slot(() => Text("Trigger " + value)),
            },
            new AccordionContent
            {
                Attributes = contentAttributes ?? [],
                ChildContent = new Slot(() => Text("Content " + value)),
            },
        }),
    };

    private static Accordion StandardAccordion(
        List<string?>? singleChanges = null,
        List<IReadOnlyList<string>>? multipleChanges = null,
        Signal<string?>? value = null,
        string? defaultValue = null,
        Signal<IReadOnlyList<string>>? values = null,
        IReadOnlyList<string>? defaultValues = null,
        bool multiple = false,
        bool collapsible = false,
        bool vertical = true,
        bool disabled = false,
        int headingLevel = 3,
        bool secondDisabled = false,
        Content[]? rootAttributes = null,
        Content[]? itemAttributes = null,
        Content[]? triggerAttributes = null,
        Content[]? contentAttributes = null) => new()
    {
        Value = value,
        DefaultValue = defaultValue,
        OnValueChange = singleChanges is null ? null : singleChanges.Add,
        Collapsible = collapsible,
        Multiple = multiple,
        Values = values,
        DefaultValues = defaultValues,
        OnValuesChange = multipleChanges is null ? null : multipleChanges.Add,
        HeadingLevel = headingLevel,
        Disabled = disabled,
        Vertical = vertical,
        Attributes = rootAttributes ?? [Attr("data-testid", "accordion-root")],
        ChildContent = new Slot(() => new Content[]
        {
            MakeItem("one", itemAttributes: itemAttributes, triggerAttributes: triggerAttributes, contentAttributes: contentAttributes),
            MakeItem("two", disabled: secondDisabled, itemAttributes: itemAttributes, triggerAttributes: triggerAttributes, contentAttributes: contentAttributes),
            MakeItem("three", itemAttributes: itemAttributes, triggerAttributes: triggerAttributes, contentAttributes: contentAttributes),
        }),
    };

    private static void AssertOpen(TestElement trigger, TestElement content, bool open)
    {
        Assert.Equal(open ? "true" : "false", trigger.GetAttribute("aria-expanded"));
        Assert.Equal(open ? "open" : "closed", trigger.GetAttribute("data-state"));
        Assert.Equal(open ? "open" : "closed", content.GetAttribute("data-state"));
        Assert.Equal(open, !content.HasAttribute("hidden"));
    }

    [Fact]
    public void Renders_root_items_triggers_and_contents_linked_with_slots_and_closed_state()
    {
        using var r = TestRenderer.Render(StandardAccordion());

        var root = r.Find("[data-testid=accordion-root]");
        Assert.Equal("accordion", root.GetAttribute("data-slot"));
        Assert.Equal("vertical", root.GetAttribute("data-orientation"));
        Assert.False(root.HasAttribute("data-disabled"));

        var items = r.FindAll("[data-slot=accordion-item]");
        Assert.Equal(3, items.Count);
        Assert.Equal("one", items[0].GetAttribute("data-slot-value"));
        Assert.Equal("two", items[1].GetAttribute("data-slot-value"));
        Assert.Equal("three", items[2].GetAttribute("data-slot-value"));
        foreach (var item in items)
        {
            Assert.Equal("closed", item.GetAttribute("data-state"));
            Assert.Equal("vertical", item.GetAttribute("data-orientation"));
            Assert.False(item.HasAttribute("data-disabled"));
        }

        Assert.Equal(3, r.FindAll("h3").Count);

        var triggers = r.FindAll("[data-slot=accordion-trigger]");
        var contents = r.FindAll("[data-slot=accordion-content]");
        Assert.Equal(3, triggers.Count);
        Assert.Equal(3, contents.Count);
        for (var i = 0; i < triggers.Count; i++)
        {
            Assert.Equal("button", triggers[i].GetAttribute("type"));
            Assert.Equal("Trigger " + items[i].GetAttribute("data-slot-value"), triggers[i].Text);
            AssertOpen(triggers[i], contents[i], open: false);
            Assert.Equal(contents[i].GetAttribute("id"), triggers[i].GetAttribute("aria-controls"));
            Assert.Equal(triggers[i].GetAttribute("id"), contents[i].GetAttribute("aria-labelledby"));
            Assert.Equal("region", contents[i].GetAttribute("role"));
            Assert.Equal("Content " + items[i].GetAttribute("data-slot-value"), contents[i].Text);
        }
    }

    [Fact]
    public void DefaultValue_opens_that_item_only()
    {
        using var r = TestRenderer.Render(StandardAccordion(defaultValue: "two"));
        var triggers = r.FindAll("[data-slot=accordion-trigger]");
        var contents = r.FindAll("[data-slot=accordion-content]");

        AssertOpen(triggers[0], contents[0], open: false);
        AssertOpen(triggers[1], contents[1], open: true);
        AssertOpen(triggers[2], contents[2], open: false);
        Assert.Equal("open", r.FindAll("[data-slot=accordion-item]")[1].GetAttribute("data-state"));
    }

    [Fact]
    public void Single_mode_opens_exclusively_and_reports_each_user_change()
    {
        var changes = new List<string?>();
        using var r = TestRenderer.Render(StandardAccordion(singleChanges: changes));
        var triggers = r.FindAll("[data-slot=accordion-trigger]");
        var contents = r.FindAll("[data-slot=accordion-content]");
        Assert.Empty(changes);

        r.Click(triggers[0]);
        AssertOpen(triggers[0], contents[0], open: true);
        Assert.Equal(new string?[] { "one" }, changes);

        r.Click(triggers[2]);
        AssertOpen(triggers[0], contents[0], open: false);
        AssertOpen(triggers[2], contents[2], open: true);
        Assert.Equal(new string?[] { "one", "three" }, changes);
    }

    [Fact]
    public void A_non_collapsible_single_accordion_keeps_its_open_item_open_and_marks_it_aria_disabled()
    {
        var changes = new List<string?>();
        using var r = TestRenderer.Render(StandardAccordion(singleChanges: changes, defaultValue: "one"));
        var triggers = r.FindAll("[data-slot=accordion-trigger]");
        var contents = r.FindAll("[data-slot=accordion-content]");

        // The locked open trigger is exposed as aria-disabled...
        Assert.Equal("true", triggers[0].GetAttribute("aria-disabled"));
        Assert.False(triggers[1].HasAttribute("aria-disabled"));

        // ...and pressing it changes nothing.
        r.Click(triggers[0]);
        AssertOpen(triggers[0], contents[0], open: true);
        Assert.Empty(changes);
    }

    [Fact]
    public void A_collapsible_single_accordion_closes_its_open_item_with_null_reported()
    {
        var changes = new List<string?>();
        using var r = TestRenderer.Render(StandardAccordion(singleChanges: changes, collapsible: true, defaultValue: "one"));
        var triggers = r.FindAll("[data-slot=accordion-trigger]");
        var contents = r.FindAll("[data-slot=accordion-content]");

        Assert.False(triggers[0].HasAttribute("aria-disabled"));

        r.Click(triggers[0]);
        AssertOpen(triggers[0], contents[0], open: false);
        Assert.Equal(new string?[] { null }, changes);
    }

    [Fact]
    public void Controlled_single_accordion_follows_the_callers_signal_without_reporting_caller_writes()
    {
        var changes = new List<string?>();
        var value = new Signal<string?>(null);
        using var r = TestRenderer.Render(StandardAccordion(singleChanges: changes, value: value, collapsible: true));
        var triggers = r.FindAll("[data-slot=accordion-trigger]");
        var contents = r.FindAll("[data-slot=accordion-content]");

        value.Value = "two";
        AssertOpen(triggers[1], contents[1], open: true);
        Assert.Empty(changes);

        value.Value = null;
        AssertOpen(triggers[1], contents[1], open: false);
        Assert.Empty(changes);

        // A user change reports (and writes the bound signal).
        r.Click(triggers[2]);
        Assert.Equal("three", value.Value);
        Assert.Equal(new string?[] { "three" }, changes);
    }

    [Fact]
    public void Multiple_mode_opens_items_independently_and_reports_the_open_list_in_opened_order()
    {
        var changes = new List<IReadOnlyList<string>>();
        using var r = TestRenderer.Render(StandardAccordion(
            multipleChanges: changes, multiple: true, defaultValues: ["one", "three"]));
        var triggers = r.FindAll("[data-slot=accordion-trigger]");
        var contents = r.FindAll("[data-slot=accordion-content]");

        AssertOpen(triggers[0], contents[0], open: true);
        AssertOpen(triggers[1], contents[1], open: false);
        AssertOpen(triggers[2], contents[2], open: true);
        Assert.Empty(changes);

        // Opening a second item leaves the first open (no collapsible needed to close either).
        r.Click(triggers[1]);
        AssertOpen(triggers[0], contents[0], open: true);
        AssertOpen(triggers[1], contents[1], open: true);
        Assert.Single(changes);
        Assert.Equal(["one", "three", "two"], changes[0]);

        r.Click(triggers[0]);
        AssertOpen(triggers[0], contents[0], open: false);
        AssertOpen(triggers[1], contents[1], open: true);
        Assert.Equal(["three", "two"], changes[1]);
    }

    [Fact]
    public void Controlled_multiple_accordion_follows_the_callers_signal_without_reporting_caller_writes()
    {
        var changes = new List<IReadOnlyList<string>>();
        var values = new Signal<IReadOnlyList<string>>(["one"]);
        using var r = TestRenderer.Render(StandardAccordion(
            multipleChanges: changes, multiple: true, values: values));
        var triggers = r.FindAll("[data-slot=accordion-trigger]");
        var contents = r.FindAll("[data-slot=accordion-content]");

        AssertOpen(triggers[0], contents[0], open: true);

        values.Value = ["two", "three"];
        AssertOpen(triggers[0], contents[0], open: false);
        AssertOpen(triggers[1], contents[1], open: true);
        AssertOpen(triggers[2], contents[2], open: true);
        Assert.Empty(changes);

        r.Click(triggers[0]);
        Assert.Equal(["two", "three", "one"], values.Value);
        Assert.Single(changes);
        Assert.Equal(["two", "three", "one"], changes[0]);
    }

    [Fact]
    public void Arrow_keys_home_and_end_move_focus_only_wrapping_and_skipping_disabled_items()
    {
        using var r = TestRenderer.Render(StandardAccordion(secondDisabled: true));
        var triggers = r.FindAll("[data-slot=accordion-trigger]");
        var contents = r.FindAll("[data-slot=accordion-content]");

        r.Focus(triggers[0]);
        TestKit.ArrowDown(r, triggers[0]);
        // Skips the disabled second item; focus moves do not open anything.
        TestKit.AssertFocused(r, triggers[2]);
        AssertOpen(triggers[2], contents[2], open: false);

        // Wraps past the end.
        TestKit.ArrowDown(r, triggers[2]);
        TestKit.AssertFocused(r, triggers[0]);

        TestKit.ArrowUp(r, triggers[0]);
        TestKit.AssertFocused(r, triggers[2]);

        TestKit.Home(r, triggers[2]);
        TestKit.AssertFocused(r, triggers[0]);

        TestKit.End(r, triggers[0]);
        TestKit.AssertFocused(r, triggers[2]);
    }

    [Fact]
    public void A_horizontal_accordion_uses_left_and_right_arrows()
    {
        using var r = TestRenderer.Render(StandardAccordion(vertical: false));
        var triggers = r.FindAll("[data-slot=accordion-trigger]");

        Assert.Equal("horizontal", r.Find("[data-testid=accordion-root]").GetAttribute("data-orientation"));

        r.Focus(triggers[0]);
        TestKit.Press(r, triggers[0], "ArrowRight");
        TestKit.AssertFocused(r, triggers[1]);

        TestKit.Press(r, triggers[1], "ArrowLeft");
        TestKit.AssertFocused(r, triggers[0]);

        // Up/down do nothing on a horizontal accordion.
        TestKit.ArrowDown(r, triggers[0]);
        TestKit.AssertFocused(r, triggers[0]);
    }

    [Fact]
    public void A_disabled_item_publishes_data_disabled_everywhere_and_cannot_be_opened()
    {
        var changes = new List<string?>();
        using var r = TestRenderer.Render(StandardAccordion(singleChanges: changes, secondDisabled: true));
        var items = r.FindAll("[data-slot=accordion-item]");
        var triggers = r.FindAll("[data-slot=accordion-trigger]");
        var contents = r.FindAll("[data-slot=accordion-content]");

        Assert.True(items[1].HasAttribute("data-disabled"));
        Assert.True(triggers[1].HasAttribute("disabled"));
        Assert.True(triggers[1].HasAttribute("data-disabled"));
        Assert.True(contents[1].HasAttribute("data-disabled"));
        Assert.False(items[0].HasAttribute("data-disabled"));

        r.Click(triggers[1]);
        AssertOpen(triggers[1], contents[1], open: false);
        Assert.Empty(changes);
    }

    [Fact]
    public void A_disabled_root_disables_every_item()
    {
        using var r = TestRenderer.Render(StandardAccordion(disabled: true));
        var root = r.Find("[data-testid=accordion-root]");
        Assert.True(root.HasAttribute("data-disabled"));

        foreach (var trigger in r.FindAll("[data-slot=accordion-trigger]"))
        {
            Assert.True(trigger.HasAttribute("disabled"));
            Assert.True(trigger.HasAttribute("data-disabled"));
        }
    }

    [Fact]
    public void HeadingLevel_picks_the_heading_around_each_trigger()
    {
        using var r = TestRenderer.Render(StandardAccordion(headingLevel: 2));
        Assert.Equal(3, r.FindAll("h2").Count);
        Assert.Empty(r.FindAll("h3"));
    }

    [Fact]
    public void The_callers_attributes_land_on_every_part()
    {
        using var r = TestRenderer.Render(StandardAccordion(
            rootAttributes: [Class("accordion-root"), Attr("data-testid", "accordion-root")],
            itemAttributes: [Class("an-item"), Attr("data-testid", "an-item")],
            triggerAttributes: [Class("a-trigger"), Attr("data-testid", "a-trigger")],
            contentAttributes: [Class("a-content"), Attr("data-testid", "a-content")]));

        var root = r.Find("[data-testid=accordion-root]");
        Assert.Equal("accordion-root", root.GetAttribute("class"));
        Assert.Equal("accordion", root.GetAttribute("data-slot"));

        var item = r.Find("[data-testid=an-item]");
        Assert.Equal("an-item", item.GetAttribute("class"));
        Assert.Equal("accordion-item", item.GetAttribute("data-slot"));

        // The trigger's caller attributes land on its button.
        var trigger = r.Find("[data-testid=a-trigger]");
        Assert.Equal("button", trigger.Tag);
        Assert.Equal("a-trigger", trigger.GetAttribute("class"));
        Assert.Equal("accordion-trigger", trigger.GetAttribute("data-slot"));

        var content = r.Find("[data-testid=a-content]");
        Assert.Equal("a-content", content.GetAttribute("class"));
        Assert.Equal("accordion-content", content.GetAttribute("data-slot"));
    }

    [Fact]
    public void Parts_outside_their_roots_throw_the_context_error()
    {
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(MakeItem("one")));

        var triggerOutsideItem = new AccordionTrigger { ChildContent = new Slot(() => Text("Trigger")) };
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(triggerOutsideItem));

        var contentOutsideItem = new AccordionContent { ChildContent = new Slot(() => Text("Content")) };
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(contentOutsideItem));
    }
}
