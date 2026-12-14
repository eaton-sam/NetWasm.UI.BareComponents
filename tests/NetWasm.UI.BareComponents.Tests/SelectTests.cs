using System.Collections.Generic;
using System.Linq;
using NetWasm.UI;
using NetWasm.UI.Reactive;
using NetWasm.UI.Testing;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents.Tests;

/// <summary>
/// Covers <see cref="Select"/> and its parts, which wrap the <c>NwUi.Primitives.Select</c>
/// primitive: rendering with slots and ARIA (trigger combobox, listbox, options, group label,
/// separator), the placeholder and the selected option's text, click and keyboard
/// opening/selection through the primitive (Enter/Arrow, disabled skipping, focus back to
/// the trigger), controlled/uncontrolled value and open state (callback only for user
/// changes), the hidden form input with <c>Name</c>/<c>Required</c>, placement props, caller
/// attributes on every part, and parts outside the root throwing.
/// </summary>
public class SelectTests
{
    private sealed class Options
    {
        public Signal<string?>? Value { get; set; }
        public string? DefaultValue { get; set; }
        public Signal<bool>? Open { get; set; }
        public bool DefaultOpen { get; set; }
        public Prop<bool> Disabled { get; set; }
        public bool Required { get; set; }
        public string? Name { get; set; }
        public List<string> Changes { get; } = new();
        public List<bool> OpenChanges { get; } = new();
        public string Side { get; set; } = "bottom";
        public string Align { get; set; } = "start";
        public Content[]? RootAttributes { get; set; }
        public Content[]? TriggerAttributes { get; set; }
        public Content[]? ValueAttributes { get; set; }
        public Content[]? ContentAttributes { get; set; }
        public Content[]? ItemAttributes { get; set; }
        public Content[]? GroupAttributes { get; set; }
        public Content[]? LabelAttributes { get; set; }
        public Content[]? SeparatorAttributes { get; set; }
    }

    private static SelectItem MakeItem(string value, string? textValue, string? text, bool disabled = false, Content[]? attributes = null) => new()
    {
        Value = value,
        TextValue = textValue,
        Disabled = disabled,
        Attributes = attributes ?? [],
        ChildContent = text is null ? null : new Slot(() => Text(text)),
    };

    private static Select NewSelect(Options o) => new()
    {
        Value = o.Value,
        DefaultValue = o.DefaultValue,
        OnValueChange = o.Changes.Add,
        Open = o.Open,
        DefaultOpen = o.DefaultOpen,
        OnOpenChange = o.OpenChanges.Add,
        Disabled = o.Disabled,
        Required = o.Required,
        Name = o.Name,
        Attributes = o.RootAttributes ?? [Attr("data-testid", "select-root")],
        ChildContent = new Slot(() => new Content[]
        {
            new SelectTrigger
            {
                Attributes = o.TriggerAttributes ?? [Attr("aria-label", "Fruit")],
                ChildContent = new Slot(() => new Content[]
                {
                    new SelectValue
                    {
                        Placeholder = "Pick a fruit",
                        Attributes = o.ValueAttributes ?? [],
                    }.Render(),
                }),
            },
            new SelectContent
            {
                Side = o.Side,
                Align = o.Align,
                SideOffset = 4,
                Attributes = o.ContentAttributes ?? [],
                ChildContent = new Slot(() => new Content[]
                {
                    new SelectGroup
                    {
                        Attributes = o.GroupAttributes ?? [],
                        ChildContent = new Slot(() => new Content[]
                        {
                            new SelectLabel
                            {
                                Attributes = o.LabelAttributes ?? [],
                                ChildContent = new Slot(() => Text("Fruit")),
                            }.Render(),
                            MakeItem("apple", "Apple", "Apple (fruit)", attributes: o.ItemAttributes),
                            MakeItem("banana", "Banana", null, disabled: true, attributes: o.ItemAttributes),
                            MakeItem("blueberry", "Blueberry", "Blueberry", attributes: o.ItemAttributes),
                        }),
                    }.Render(),
                    new SelectSeparator { Attributes = o.SeparatorAttributes ?? [] }.Render(),
                    MakeItem("cherry", null, null, attributes: o.ItemAttributes),
                }),
            }.Render(),
        }),
    };

    private static (TestElement Root, TestElement Trigger, TestElement List, IReadOnlyList<TestElement> Options) Parts(TestRenderer r) =>
        (r.Find("[data-testid=select-root]"), r.Find("[data-slot=select-trigger]"), r.Find("[data-slot=select-content]"), r.FindAll("[data-slot=select-item]"));

    [Fact]
    public void Renders_root_trigger_list_options_group_and_separator_with_slots_and_the_placeholder()
    {
        using var r = TestRenderer.Render(NewSelect(new Options()));
        var (root, trigger, list, options) = Parts(r);

        Assert.Equal("select", root.GetAttribute("data-slot"));
        Assert.Equal("closed", root.GetAttribute("data-state"));

        Assert.Equal("button", trigger.GetAttribute("type"));
        Assert.Equal("combobox", trigger.GetAttribute("role"));
        Assert.Equal("listbox", trigger.GetAttribute("aria-haspopup"));
        Assert.Equal("false", trigger.GetAttribute("aria-expanded"));
        Assert.Equal("none", trigger.GetAttribute("aria-autocomplete"));
        Assert.Equal(list.GetAttribute("id"), trigger.GetAttribute("aria-controls"));
        Assert.Equal(list.GetAttribute("id"), trigger.GetAttribute("popovertarget"));
        Assert.Equal("closed", trigger.GetAttribute("data-state"));
        Assert.Equal("Pick a fruit", trigger.Text);
        Assert.True(trigger.HasAttribute("data-placeholder"));
        Assert.False(trigger.HasAttribute("aria-required"));
        Assert.Equal("select-value", r.Find("[data-slot=select-value]").GetAttribute("data-slot"));

        Assert.Equal("listbox", list.GetAttribute("role"));
        Assert.Equal("auto", list.GetAttribute("popover"));
        Assert.Equal(trigger.GetAttribute("id"), list.GetAttribute("aria-labelledby"));
        Assert.Equal("closed", list.GetAttribute("data-state"));
        Assert.Equal("bottom", list.GetAttribute("data-side"));
        Assert.Equal("start", list.GetAttribute("data-align"));

        Assert.Equal(4, options.Count);
        Assert.Equal(new[] { "apple", "banana", "blueberry", "cherry" },
            options.Select(x => x.GetAttribute("data-slot-value")).ToArray());
        Assert.All(options, x =>
        {
            Assert.Equal("option", x.GetAttribute("role"));
            Assert.Equal("false", x.GetAttribute("aria-selected"));
            Assert.Equal("unchecked", x.GetAttribute("data-state"));
        });
        Assert.Equal("Apple (fruit)", options[0].Text);
        Assert.Equal("Banana", options[1].Text);
        Assert.Equal("cherry", options[3].Text);
        Assert.Equal("true", options[1].GetAttribute("aria-disabled"));
        Assert.True(options[1].HasAttribute("data-disabled"));
        Assert.False(options[0].HasAttribute("aria-disabled"));
        // The first enabled option is the one focus goes to (roving tabindex).
        Assert.Equal(new[] { "0", "-1", "-1", "-1" }, options.Select(x => x.GetAttribute("tabindex")).ToArray());

        var group = r.Find("[data-slot=select-group]");
        Assert.Equal("group", group.GetAttribute("role"));
        var label = r.Find("[data-slot=select-label]");
        Assert.Equal("Fruit", label.Text);
        Assert.Equal(label.GetAttribute("id"), group.GetAttribute("aria-labelledby"));

        var separator = r.Find("[data-slot=select-separator]");
        Assert.Equal("true", separator.GetAttribute("aria-hidden"));
    }

    [Fact]
    public void DefaultValue_shows_the_options_text_not_its_content_and_marks_it_selected_without_reporting()
    {
        var o = new Options { DefaultValue = "apple" };
        using var r = TestRenderer.Render(NewSelect(o));
        var (_, trigger, _, options) = Parts(r);

        // The TextValue, not the rich content ("Apple (fruit)").
        Assert.Equal("Apple", trigger.Text);
        Assert.False(trigger.HasAttribute("data-placeholder"));
        Assert.Equal("true", options[0].GetAttribute("aria-selected"));
        Assert.Equal("checked", options[0].GetAttribute("data-state"));
        Assert.Equal("unchecked", options[2].GetAttribute("data-state"));
        Assert.Empty(o.Changes);
        Assert.Empty(o.OpenChanges);
    }

    [Fact]
    public void Clicking_the_trigger_opens_on_the_selected_option_and_enter_picks_skipping_the_disabled_one()
    {
        var o = new Options { DefaultValue = "blueberry" };
        using var r = TestRenderer.Render(NewSelect(o));
        var (_, trigger, list, options) = Parts(r);

        r.Click(trigger);

        Assert.Equal("true", trigger.GetAttribute("aria-expanded"));
        Assert.Equal("open", list.GetAttribute("data-state"));
        Assert.Equal(options[2], r.Focused);
        Assert.True(options[2].HasAttribute("data-highlighted"));

        // ArrowUp skips the disabled banana.
        TestKit.ArrowUp(r, options[2]);
        Assert.Equal(options[0], r.Focused);
        Assert.True(options[0].HasAttribute("data-highlighted"));
        Assert.False(options[2].HasAttribute("data-highlighted"));
        Assert.Equal(new[] { "0", "-1", "-1", "-1" }, options.Select(x => x.GetAttribute("tabindex")).ToArray());

        TestKit.Enter(r, options[0]);

        Assert.Equal("Apple", trigger.Text);
        Assert.Equal("false", trigger.GetAttribute("aria-expanded"));
        Assert.Equal(trigger, r.Focused);
        Assert.Equal(new[] { "apple" }, o.Changes);
        Assert.Equal(new[] { true, false }, o.OpenChanges);
        Assert.False(options[0].HasAttribute("data-highlighted"));
        Assert.Equal("true", options[0].GetAttribute("aria-selected"));
        Assert.Equal("checked", options[0].GetAttribute("data-state"));
    }

    [Fact]
    public void ArrowDown_on_the_closed_trigger_opens_on_the_first_enabled_option_and_escape_closes_without_picking()
    {
        var o = new Options();
        using var r = TestRenderer.Render(NewSelect(o));
        var (_, trigger, _, options) = Parts(r);

        TestKit.ArrowDown(r, trigger);

        Assert.Equal("true", trigger.GetAttribute("aria-expanded"));
        Assert.Equal(options[0], r.Focused);

        TestKit.Escape(r, options[0]);

        Assert.Equal("false", trigger.GetAttribute("aria-expanded"));
        Assert.Equal(trigger, r.Focused);
        Assert.Equal("Pick a fruit", trigger.Text);
        Assert.Empty(o.Changes);
        Assert.Equal(new[] { true, false }, o.OpenChanges);
    }

    [Fact]
    public void Space_picks_the_highlighted_option_and_home_and_end_jump_in_the_list()
    {
        var o = new Options();
        using var r = TestRenderer.Render(NewSelect(o));
        var (_, trigger, _, options) = Parts(r);

        r.Click(trigger);
        TestKit.End(r, options[0]);
        Assert.Equal(options[3], r.Focused);
        TestKit.Home(r, options[3]);
        Assert.Equal(options[0], r.Focused);

        TestKit.Space(r, options[0]);

        Assert.Equal("Apple", trigger.Text);
        Assert.Equal("false", trigger.GetAttribute("aria-expanded"));
        Assert.Equal(trigger, r.Focused);
        Assert.Equal(new[] { "apple" }, o.Changes);
    }

    [Fact]
    public void Controlled_select_follows_the_callers_signal_without_reporting_caller_writes()
    {
        var value = new Signal<string?>("apple");
        var o = new Options { Value = value };
        using var r = TestRenderer.Render(NewSelect(o));
        var (_, trigger, _, options) = Parts(r);

        value.Value = "cherry";

        Assert.Equal("cherry", trigger.Text);
        Assert.Equal("true", options[3].GetAttribute("aria-selected"));
        Assert.Equal("false", options[0].GetAttribute("aria-selected"));
        Assert.Empty(o.Changes);

        // A user pick writes the bound signal and reports once.
        r.Click(trigger);
        Assert.Equal(options[3], r.Focused);
        r.Click(options[0]);

        Assert.Equal("apple", value.Value);
        Assert.Equal(new[] { "apple" }, o.Changes);
        Assert.Equal("false", trigger.GetAttribute("aria-expanded"));
        Assert.Equal(new[] { true, false }, o.OpenChanges);
    }

    [Fact]
    public void A_disabled_option_cannot_be_picked_by_click_or_typeahead()
    {
        var o = new Options { DefaultValue = "apple" };
        using var r = TestRenderer.Render(NewSelect(o));
        var (_, trigger, _, options) = Parts(r);

        r.Click(trigger);
        r.Click(options[1]);

        Assert.Equal("Apple", trigger.Text);
        Assert.Equal("true", trigger.GetAttribute("aria-expanded"));
        Assert.Empty(o.Changes);

        // Typeahead "b" lands on blueberry, skipping the disabled banana.
        TestKit.Press(r, options[0], "b");
        Assert.Equal(options[2], r.Focused);
    }

    [Fact]
    public void A_disabled_select_does_not_open_and_can_be_re_enabled()
    {
        var disabled = new Signal<bool>(true);
        var o = new Options { Disabled = disabled };
        using var r = TestRenderer.Render(NewSelect(o));
        var (root, trigger, _, _) = Parts(r);

        Assert.True(trigger.HasAttribute("disabled"));
        Assert.True(trigger.HasAttribute("data-disabled"));
        Assert.True(root.HasAttribute("data-disabled"));

        r.Click(trigger);
        TestKit.ArrowDown(r, trigger);
        TestKit.Press(r, trigger, "b");

        Assert.Equal("false", trigger.GetAttribute("aria-expanded"));
        Assert.Equal("Pick a fruit", trigger.Text);

        disabled.Value = false;
        Assert.False(trigger.HasAttribute("disabled"));
        Assert.False(root.HasAttribute("data-disabled"));
        r.Click(trigger);
        Assert.Equal("true", trigger.GetAttribute("aria-expanded"));
    }

    [Fact]
    public void With_a_name_a_hidden_input_carries_the_value_and_required_applies()
    {
        var o = new Options { DefaultValue = "apple", Name = "fruit", Required = true };
        using var r = TestRenderer.Render(NewSelect(o));
        var (_, trigger, _, options) = Parts(r);
        var input = r.Find("input[name=fruit]");

        Assert.Equal("apple", input.Value);
        Assert.True(input.HasAttribute("required"));
        Assert.Equal("true", trigger.GetAttribute("aria-required"));

        r.Click(trigger);
        r.Click(options[3]);
        Assert.Equal("cherry", input.Value);
    }

    [Fact]
    public void Without_a_name_there_is_no_hidden_input()
    {
        using var r = TestRenderer.Render(NewSelect(new Options()));
        Assert.Empty(r.FindAll("input"));
    }

    [Fact]
    public void The_callers_attributes_land_on_every_part_and_the_placement_props_are_published()
    {
        var o = new Options
        {
            Side = "top",
            Align = "center",
            RootAttributes = [Class("sel-root"), Attr("data-testid", "select-root")],
            TriggerAttributes = [Class("sel-trigger"), Attr("data-testid", "the-trigger")],
            ValueAttributes = [Class("sel-value"), Attr("data-testid", "the-value")],
            ContentAttributes = [Class("sel-content"), Attr("data-testid", "the-content")],
            ItemAttributes = [Class("sel-item"), Attr("data-testid", "an-item")],
            GroupAttributes = [Class("sel-group"), Attr("data-testid", "the-group")],
            LabelAttributes = [Class("sel-label"), Attr("data-testid", "the-label")],
            SeparatorAttributes = [Class("sel-sep"), Attr("data-testid", "the-sep")],
        };
        using var r = TestRenderer.Render(NewSelect(o));

        var root = r.Find("[data-testid=select-root]");
        Assert.Equal("sel-root", root.GetAttribute("class"));
        Assert.Equal("select", root.GetAttribute("data-slot"));

        var trigger = r.Find("[data-testid=the-trigger]");
        Assert.Equal("sel-trigger", trigger.GetAttribute("class"));
        Assert.Equal("select-trigger", trigger.GetAttribute("data-slot"));

        var value = r.Find("[data-testid=the-value]");
        Assert.Equal("sel-value", value.GetAttribute("class"));
        Assert.Equal("select-value", value.GetAttribute("data-slot"));

        var content = r.Find("[data-testid=the-content]");
        Assert.Equal("sel-content", content.GetAttribute("class"));
        Assert.Equal("select-content", content.GetAttribute("data-slot"));
        Assert.Equal("top", content.GetAttribute("data-side"));
        Assert.Equal("center", content.GetAttribute("data-align"));

        var item = r.Find("[data-testid=an-item]");
        Assert.Equal("sel-item", item.GetAttribute("class"));
        Assert.Equal("select-item", item.GetAttribute("data-slot"));

        var group = r.Find("[data-testid=the-group]");
        Assert.Equal("sel-group", group.GetAttribute("class"));
        Assert.Equal("select-group", group.GetAttribute("data-slot"));

        var label = r.Find("[data-testid=the-label]");
        Assert.Equal("sel-label", label.GetAttribute("class"));
        Assert.Equal("select-label", label.GetAttribute("data-slot"));

        var separator = r.Find("[data-testid=the-sep]");
        Assert.Equal("sel-sep", separator.GetAttribute("class"));
        Assert.Equal("select-separator", separator.GetAttribute("data-slot"));
    }

    [Fact]
    public void Parts_outside_a_Select_throw_the_context_error()
    {
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new SelectTrigger()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new SelectValue()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new SelectContent()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(MakeItem("apple", null, "Apple")));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new SelectGroup()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new SelectLabel()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new SelectSeparator()));
    }
}
