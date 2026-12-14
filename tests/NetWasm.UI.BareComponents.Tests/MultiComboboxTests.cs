using System.Collections.Generic;
using System.Linq;
using NetWasm.UI;
using NetWasm.UI.Dom;
using NetWasm.UI.Reactive;
using NetWasm.UI.Testing;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents.Tests;

/// <summary>
/// Covers <see cref="MultiCombobox"/> and its parts, which wrap the
/// <c>NwUi.Primitives.MultiCombobox</c> primitive: rendering with slots and ARIA (label,
/// chips container and chips, input, multiselectable listbox, options, group, empty),
/// toggling options by keyboard and click (the list stays open, the query empties), chip
/// removal and Backspace removal, controlled/uncontrolled values (the caller renders the
/// chips from <see cref="MultiCombobox.Values"/>; callback only for user changes), the hidden
/// form inputs with <c>Name</c>/<c>Required</c>, placement props, caller attributes on every
/// part, and parts outside the root throwing.
/// </summary>
public class MultiComboboxTests
{
    private sealed record Lang(string Value, string Text, bool Disabled = false);

    private static readonly Lang[] Languages =
    [
        new("cs", "C#"),
        new("fs", "F#", Disabled: true),
        new("go", "Go"),
        new("rs", "Rust"),
        new("ts", "TypeScript"),
    ];

    private static string TextOf(string value)
    {
        foreach (var lang in Languages)
        {
            if (lang.Value == value)
            {
                return lang.Text;
            }
        }

        return value;
    }

    private sealed class Options
    {
        public Signal<IReadOnlyList<string>>? Values { get; set; }
        public IReadOnlyList<string>? DefaultValues { get; set; }
        public Signal<string>? Query { get; set; }
        public Signal<bool>? Open { get; set; }
        public Prop<bool> Disabled { get; set; }
        public bool Required { get; set; }
        public string? Name { get; set; }
        public string Side { get; set; } = "bottom";
        public string Align { get; set; } = "start";
        public List<string> Changes { get; } = new();
        public List<bool> OpenChanges { get; } = new();
        public Content[]? RootAttributes { get; set; }
        public Content[]? LabelAttributes { get; set; }
        public Content[]? ChipsAttributes { get; set; }
        public Content[]? ChipAttributes { get; set; }
        public Content[]? ChipRemoveAttributes { get; set; }
        public Content[]? InputAttributes { get; set; }
        public Content[]? ContentAttributes { get; set; }
        public Content[]? ItemAttributes { get; set; }
        public Content[]? EmptyAttributes { get; set; }
        public Content[]? GroupAttributes { get; set; }
        public Content[]? GroupLabelAttributes { get; set; }
    }

    private static MultiComboboxItem MakeItem(Lang lang, Content[]? attributes = null) => new()
    {
        Value = lang.Value,
        TextValue = lang.Text,
        Disabled = lang.Disabled,
        Attributes = attributes ?? [],
        ChildContent = new Slot(() => Text(lang.Text)),
    };

    // Controlled: the caller renders a chip per value, keyed by the value, and (here) every
    // item unfiltered — the primitive hides nothing itself, the caller filters by the query.
    private static MultiCombobox NewMultiCombobox(Options o)
    {
        var values = o.Values;
        return new MultiCombobox
        {
            Values = values,
            DefaultValues = o.DefaultValues,
            OnValuesChange = v => o.Changes.Add(string.Join(",", v)),
            Query = o.Query,
            Open = o.Open,
            OnOpenChange = o.OpenChanges.Add,
            Disabled = o.Disabled,
            Required = o.Required,
            Name = o.Name,
            Attributes = o.RootAttributes ?? [Attr("data-testid", "multi-root")],
            ChildContent = new Slot(() => new Content[]
            {
                new MultiComboboxLabel
                {
                    Attributes = o.LabelAttributes ?? [],
                    ChildContent = new Slot(() => Text("Languages")),
                }.Render(),
                new MultiComboboxChips
                {
                    Attributes = o.ChipsAttributes ?? [],
                    ChildContent = new Slot(() => new Content[]
                    {
                        values is null
                            ? Spread()
                            : Each(
                                values,
                                v => v,
                                v => new MultiComboboxChip
                                {
                                    Value = v,
                                    Attributes = o.ChipAttributes ?? [Class("chip")],
                                    ChildContent = new Slot(() => new Content[]
                                    {
                                        Text(TextOf(v)),
                                        new MultiComboboxChipRemove
                                        {
                                            Attributes = o.ChipRemoveAttributes ?? [Attr("aria-label", "Remove " + TextOf(v))],
                                            ChildContent = new Slot(() => Text("×")),
                                        }.Render(),
                                    }),
                                }.Render()),
                        new MultiComboboxInput { Attributes = o.InputAttributes ?? [] }.Render(),
                    }),
                }.Render(),
                new MultiComboboxContent
                {
                    Side = o.Side,
                    Align = o.Align,
                    SideOffset = 4,
                    Attributes = o.ContentAttributes ?? [],
                    ChildContent = new Slot(() => new Content[]
                    {
                        new MultiComboboxGroup
                        {
                            Attributes = o.GroupAttributes ?? [],
                            ChildContent = new Slot(() => new Content[]
                            {
                                new MultiComboboxGroupLabel
                                {
                                    Attributes = o.GroupLabelAttributes ?? [],
                                    ChildContent = new Slot(() => Text("Languages")),
                                }.Render(),
                                MakeItem(Languages[0], o.ItemAttributes).Render(),
                                MakeItem(Languages[1], o.ItemAttributes).Render(),
                                MakeItem(Languages[2], o.ItemAttributes).Render(),
                                MakeItem(Languages[3], o.ItemAttributes).Render(),
                                MakeItem(Languages[4], o.ItemAttributes).Render(),
                            }),
                        }.Render(),
                        new MultiComboboxEmpty
                        {
                            Attributes = o.EmptyAttributes ?? [],
                            ChildContent = new Slot(() => Text("No languages")),
                        }.Render(),
                    }),
                }.Render(),
            }),
        };
    }

    private static (TestElement Root, TestElement Input, TestElement List) Parts(TestRenderer r) =>
        (r.Find("[data-testid=multi-root]"), r.Find("input[data-slot=multi-combobox-input]"), r.Find("[data-slot=multi-combobox-content]"));

    private static string[] Chips(TestRenderer r) =>
        r.FindAll("[data-slot=multi-combobox-chip]").Select(x => x.GetAttribute("data-value")!).ToArray();

    private static string[] Checked(TestRenderer r) =>
        r.FindAll("[data-slot=multi-combobox-item]").Where(x => x.GetAttribute("aria-selected") == "true").Select(x => x.Text).ToArray();

    private static string[] Highlighted(TestRenderer r) =>
        r.FindAll("[data-slot=multi-combobox-item]").Where(x => x.HasAttribute("data-highlighted")).Select(x => x.Text).ToArray();

    private static Signal<IReadOnlyList<string>> Values(params string[] values) => new(values);

    [Fact]
    public void Renders_label_chips_input_and_a_multiselectable_list_with_every_part()
    {
        var o = new Options { Values = Values("go", "cs") };
        using var r = TestRenderer.Render(NewMultiCombobox(o));
        var (root, input, list) = Parts(r);

        Assert.Equal("multi-combobox", root.GetAttribute("data-slot"));
        Assert.Equal("closed", root.GetAttribute("data-state"));

        var label = r.Find("[data-slot=multi-combobox-label]");
        Assert.Equal("label", label.Tag);
        Assert.Equal(input.GetAttribute("id"), label.GetAttribute("for"));
        Assert.Equal(label.GetAttribute("id"), list.GetAttribute("aria-labelledby"));

        Assert.Equal("combobox", input.GetAttribute("role"));
        Assert.Equal("list", input.GetAttribute("aria-autocomplete"));
        Assert.Equal("false", input.GetAttribute("aria-expanded"));
        Assert.Equal(list.GetAttribute("id"), input.GetAttribute("aria-controls"));
        Assert.Equal("closed", input.GetAttribute("data-state"));

        Assert.Equal("multi-combobox-chips", r.Find("[data-slot=multi-combobox-chips]").GetAttribute("data-slot"));
        Assert.Equal(new[] { "go", "cs" }, Chips(r));
        var chips = r.FindAll("[data-slot=multi-combobox-chip]");
        Assert.Equal(new[] { "go", "cs" }, chips.Select(x => x.GetAttribute("data-slot-value")).ToArray());
        Assert.Contains("Go", chips[0].Text);
        var remove = r.Find(".chip[data-value=go] button");
        Assert.Equal("multi-combobox-chip-remove", remove.GetAttribute("data-slot"));
        Assert.Equal("button", remove.GetAttribute("type"));
        Assert.Equal("Remove Go", remove.GetAttribute("aria-label"));

        Assert.Equal("listbox", list.GetAttribute("role"));
        Assert.Equal("true", list.GetAttribute("aria-multiselectable"));
        Assert.Equal("manual", list.GetAttribute("popover"));
        Assert.Equal("bottom", list.GetAttribute("data-side"));
        Assert.Equal("start", list.GetAttribute("data-align"));

        Assert.Equal(new[] { "C#", "Go" }, Checked(r));
        var options = r.FindAll("[data-slot=multi-combobox-item]");
        Assert.Equal("checked", options[0].GetAttribute("data-state"));
        Assert.Equal("unchecked", options[1].GetAttribute("data-state"));
        Assert.Equal("true", options[1].GetAttribute("aria-disabled"));
        Assert.True(options[1].HasAttribute("data-disabled"));

        var group = r.Find("[data-slot=multi-combobox-group]");
        Assert.Equal("group", group.GetAttribute("role"));
        Assert.False(group.HasAttribute("hidden"));
        var groupLabel = r.Find("[data-slot=multi-combobox-group-label]");
        Assert.Equal(groupLabel.GetAttribute("id"), group.GetAttribute("aria-labelledby"));

        Assert.True(r.Find("[data-slot=multi-combobox-empty]").HasAttribute("hidden"));
    }

    [Fact]
    public void Enter_toggles_the_highlighted_option_keeps_the_list_open_and_empties_the_query()
    {
        var values = Values();
        var query = new Signal<string>("");
        var o = new Options { Values = values, Query = query };
        using var r = TestRenderer.Render(NewMultiCombobox(o));
        var (_, input, list) = Parts(r);
        r.Focus(input);

        r.Input(input, "r");
        Assert.Equal(new[] { "C#" }, Highlighted(r));

        TestKit.Enter(r, input);
        Assert.Equal(new[] { "cs" }, values.Value);
        Assert.Equal("", query.Value);
        Assert.Equal("true", input.GetAttribute("aria-expanded"));
        Assert.Equal("open", list.GetAttribute("data-state"));
        Assert.Equal(new[] { "C#" }, Highlighted(r));
        Assert.Equal(new[] { "C#" }, Checked(r));
        Assert.Equal(new[] { "cs" }, Chips(r));
        Assert.Equal(input, r.Focused);

        TestKit.ArrowDown(r, input); // skips the disabled F#
        Assert.Equal(new[] { "Go" }, Highlighted(r));
        TestKit.Enter(r, input);
        Assert.Equal(new[] { "cs", "go" }, values.Value);
        Assert.Equal(new[] { "C#", "Go" }, Checked(r));

        // Picking a selected option takes it out.
        TestKit.ArrowUp(r, input);
        TestKit.Enter(r, input);
        Assert.Equal(new[] { "go" }, values.Value);
        Assert.Equal(new[] { "Go" }, Checked(r));
        Assert.Equal(new[] { "cs", "cs,go", "go" }, o.Changes);
        Assert.Equal("true", input.GetAttribute("aria-expanded"));
    }

    [Fact]
    public void ArrowDown_opens_on_the_first_option_and_ArrowUp_on_the_last_skipping_disabled()
    {
        var o = new Options { Values = Values() };
        using var r = TestRenderer.Render(NewMultiCombobox(o));
        var (_, input, _) = Parts(r);
        r.Focus(input);

        TestKit.ArrowDown(r, input);
        Assert.Equal("true", input.GetAttribute("aria-expanded"));
        Assert.Equal(new[] { "C#" }, Highlighted(r));
        TestKit.ArrowDown(r, input); // skips the disabled F#
        Assert.Equal(new[] { "Go" }, Highlighted(r));
        Assert.Equal(
            r.FindAll("[data-slot=multi-combobox-item]").First(x => x.HasAttribute("data-highlighted")).GetAttribute("id"),
            input.GetAttribute("aria-activedescendant"));
        Assert.Equal(input, r.Focused);

        TestKit.Escape(r, input);
        Assert.Equal("false", input.GetAttribute("aria-expanded"));
        TestKit.ArrowUp(r, input);
        Assert.Equal(new[] { "TypeScript" }, Highlighted(r));
    }

    [Fact]
    public void Clicks_toggle_options_and_the_chip_remove_button_removes_its_value()
    {
        var values = Values("cs");
        var o = new Options { Values = values };
        using var r = TestRenderer.Render(NewMultiCombobox(o));
        var (_, input, _) = Parts(r);
        r.Focus(input);
        r.Click(input);
        Assert.Equal("true", input.GetAttribute("aria-expanded"));
        var options = r.FindAll("[data-slot=multi-combobox-item]");

        r.Dispatch(options[2], new DomEvent("pointermove"));
        Assert.Equal(new[] { "Go" }, Highlighted(r));
        Assert.Equal(input, r.Focused);

        r.Click(options[1]); // disabled
        Assert.Equal(new[] { "cs" }, values.Value);

        r.Click(options[2]); // Go toggles on
        Assert.Equal(new[] { "cs", "go" }, values.Value);
        Assert.Equal("true", input.GetAttribute("aria-expanded"));
        Assert.Equal(input, r.Focused);
        Assert.Equal(new[] { "cs", "go" }, Chips(r));

        r.Click(r.Find(".chip[data-value=cs] button"));
        Assert.Equal(new[] { "go" }, values.Value);
        Assert.Equal(new[] { "go" }, Chips(r));
        Assert.Equal(new[] { "Go" }, Checked(r));
        Assert.Equal(input, r.Focused);
        Assert.Equal(new[] { "cs,go", "go" }, o.Changes);
    }

    [Fact]
    public void Backspace_in_an_empty_input_removes_the_last_value()
    {
        var values = Values("cs", "go");
        var query = new Signal<string>("");
        var o = new Options { Values = values, Query = query };
        using var r = TestRenderer.Render(NewMultiCombobox(o));
        var (_, input, _) = Parts(r);
        r.Focus(input);

        r.Input(input, "r");
        TestKit.Press(r, input, "Backspace");
        Assert.Equal(new[] { "cs", "go" }, values.Value);
        Assert.Empty(o.Changes);

        r.Input(input, "");
        TestKit.Press(r, input, "Backspace");
        Assert.Equal(new[] { "cs" }, values.Value);
        Assert.Equal(new[] { "cs" }, Chips(r));

        TestKit.Press(r, input, "Backspace");
        Assert.Empty(values.Value);
        Assert.Empty(Chips(r));

        TestKit.Press(r, input, "Backspace");
        Assert.Empty(values.Value);
        Assert.Equal(new[] { "cs", "" }, o.Changes);
    }

    [Fact]
    public void Values_set_from_outside_update_the_options_and_chips_without_a_report()
    {
        var values = Values();
        var o = new Options { Values = values };
        using var r = TestRenderer.Render(NewMultiCombobox(o));

        values.Value = new[] { "ts", "rs" };
        Assert.Equal(new[] { "Rust", "TypeScript" }, Checked(r));
        Assert.Equal(new[] { "ts", "rs" }, Chips(r));

        // DefaultValues are ignored once a controlled signal is given.
        Assert.Equal("unchecked", r.FindAll("[data-slot=multi-combobox-item]")[0].GetAttribute("data-state"));

        values.Value = System.Array.Empty<string>();
        Assert.Empty(Checked(r));
        Assert.Empty(Chips(r));
        Assert.Empty(o.Changes);
    }

    [Fact]
    public void DefaultValues_seed_the_checked_options_without_reporting()
    {
        var o = new Options { DefaultValues = new[] { "cs", "go" } };
        using var r = TestRenderer.Render(NewMultiCombobox(o));

        Assert.Equal(new[] { "C#", "Go" }, Checked(r));
        Assert.Empty(o.Changes);
    }

    [Fact]
    public void A_disabled_multi_combobox_does_not_open_or_change()
    {
        var values = Values("cs");
        var disabled = new Signal<bool>(true);
        var o = new Options { Values = values, Disabled = disabled, Name = "langs" };
        using var r = TestRenderer.Render(NewMultiCombobox(o));
        var (_, input, _) = Parts(r);

        Assert.True(input.HasAttribute("disabled"));
        Assert.True(input.HasAttribute("data-disabled"));
        Assert.True(r.Find("[data-slot=multi-combobox-chips]").HasAttribute("data-disabled"));
        Assert.True(r.Find(".chip button").HasAttribute("disabled"));
        Assert.True(r.Find("input[name=langs]").HasAttribute("disabled"));

        TestKit.ArrowDown(r, input);
        r.Click(input);
        TestKit.Press(r, input, "Backspace");
        Assert.Equal("false", input.GetAttribute("aria-expanded"));
        Assert.Equal(new[] { "cs" }, values.Value);
        Assert.Empty(o.Changes);

        disabled.Value = false;
        Assert.False(r.Find("input[name=langs]").HasAttribute("disabled"));
        Assert.False(r.Find(".chip button").HasAttribute("disabled"));
    }

    [Fact]
    public void With_a_name_each_value_has_a_hidden_form_input_and_required_needs_one()
    {
        var values = Values("go", "cs");
        var o = new Options { Values = values, Name = "langs", Required = true };
        using var r = TestRenderer.Render(NewMultiCombobox(o));
        var (_, input, _) = Parts(r);
        string[] Submitted() => r.FindAll("input[name=langs]").Select(x => x.GetAttribute("value")!).ToArray();

        Assert.Equal(new[] { "go", "cs" }, Submitted());
        Assert.All(r.FindAll("input[name=langs]"), x => Assert.Equal("hidden", x.GetAttribute("type")));
        Assert.Equal("true", input.GetAttribute("aria-required"));
        Assert.Null(input.GetAttribute("name"));

        // Toggle Go off from the keyboard: ArrowDown highlights C# first, then Go.
        r.Focus(input);
        TestKit.ArrowDown(r, input);
        TestKit.ArrowDown(r, input);
        Assert.Equal(new[] { "Go" }, Highlighted(r));
        TestKit.Enter(r, input);
        Assert.Equal(new[] { "cs" }, Submitted());

        values.Value = System.Array.Empty<string>();
        Assert.Empty(Submitted());
        Assert.Equal(new[] { "cs" }, o.Changes);
    }

    [Fact]
    public void A_group_with_no_options_is_hidden_and_its_label_still_names_it()
    {
        using var r = TestRenderer.Render(new MultiCombobox
        {
            ChildContent = new Slot(() => new Content[]
            {
                new MultiComboboxInput { Attributes = [Attr("aria-label", "Languages")] }.Render(),
                new MultiComboboxContent
                {
                    ChildContent = new Slot(() => new Content[]
                    {
                        new MultiComboboxGroup
                        {
                            ChildContent = new Slot(() => new Content[]
                            {
                                new MultiComboboxGroupLabel { ChildContent = new Slot(() => Text("Empty group")) }.Render(),
                            }),
                        }.Render(),
                        new MultiComboboxItem { Value = "cs" }.Render(),
                    }),
                }.Render(),
            }),
        });

        var group = r.Find("[data-slot=multi-combobox-group]");
        Assert.Equal("group", group.GetAttribute("role"));
        Assert.True(group.HasAttribute("hidden"));
        var label = r.Find("[data-slot=multi-combobox-group-label]");
        Assert.Equal("Empty group", label.Text);
        Assert.Equal(label.GetAttribute("id"), group.GetAttribute("aria-labelledby"));
    }

    [Fact]
    public void The_callers_attributes_land_on_every_part_and_the_placement_props_are_published()
    {
        var o = new Options
        {
            Values = Values("cs"),
            Side = "top",
            Align = "end",
            RootAttributes = [Class("mc-root"), Attr("data-testid", "multi-root")],
            LabelAttributes = [Class("mc-label"), Attr("data-testid", "the-label")],
            ChipsAttributes = [Class("mc-chips"), Attr("data-testid", "the-chips")],
            ChipAttributes = [Class("mc-chip"), Attr("data-testid", "a-chip")],
            ChipRemoveAttributes = [Class("mc-remove"), Attr("data-testid", "the-remove"), Attr("aria-label", "Remove C#")],
            InputAttributes = [Class("mc-input"), Attr("data-testid", "the-input"), Attr("placeholder", "Add a language")],
            ContentAttributes = [Class("mc-content"), Attr("data-testid", "the-content")],
            ItemAttributes = [Class("mc-item"), Attr("data-testid", "an-item")],
            EmptyAttributes = [Class("mc-empty"), Attr("data-testid", "the-empty")],
            GroupAttributes = [Class("mc-group"), Attr("data-testid", "the-group")],
            GroupLabelAttributes = [Class("mc-grouplabel"), Attr("data-testid", "the-grouplabel")],
        };
        using var r = TestRenderer.Render(NewMultiCombobox(o));

        var root = r.Find("[data-testid=multi-root]");
        Assert.Equal("mc-root", root.GetAttribute("class"));
        Assert.Equal("multi-combobox", root.GetAttribute("data-slot"));

        var label = r.Find("[data-testid=the-label]");
        Assert.Equal("mc-label", label.GetAttribute("class"));
        Assert.Equal("multi-combobox-label", label.GetAttribute("data-slot"));

        var chips = r.Find("[data-testid=the-chips]");
        Assert.Equal("mc-chips", chips.GetAttribute("class"));
        Assert.Equal("multi-combobox-chips", chips.GetAttribute("data-slot"));

        var chip = r.Find("[data-testid=a-chip]");
        Assert.Equal("mc-chip", chip.GetAttribute("class"));
        Assert.Equal("multi-combobox-chip", chip.GetAttribute("data-slot"));

        var remove = r.Find("[data-testid=the-remove]");
        Assert.Equal("mc-remove", remove.GetAttribute("class"));
        Assert.Equal("multi-combobox-chip-remove", remove.GetAttribute("data-slot"));

        var input = r.Find("[data-testid=the-input]");
        Assert.Equal("mc-input", input.GetAttribute("class"));
        Assert.Equal("multi-combobox-input", input.GetAttribute("data-slot"));
        Assert.Equal("Add a language", input.GetAttribute("placeholder"));

        var content = r.Find("[data-testid=the-content]");
        Assert.Equal("mc-content", content.GetAttribute("class"));
        Assert.Equal("multi-combobox-content", content.GetAttribute("data-slot"));
        Assert.Equal("top", content.GetAttribute("data-side"));
        Assert.Equal("end", content.GetAttribute("data-align"));

        var item = r.Find("[data-testid=an-item]");
        Assert.Equal("mc-item", item.GetAttribute("class"));
        Assert.Equal("multi-combobox-item", item.GetAttribute("data-slot"));

        var empty = r.Find("[data-testid=the-empty]");
        Assert.Equal("mc-empty", empty.GetAttribute("class"));
        Assert.Equal("multi-combobox-empty", empty.GetAttribute("data-slot"));

        var group = r.Find("[data-testid=the-group]");
        Assert.Equal("mc-group", group.GetAttribute("class"));
        Assert.Equal("multi-combobox-group", group.GetAttribute("data-slot"));

        var groupLabel = r.Find("[data-testid=the-grouplabel]");
        Assert.Equal("mc-grouplabel", groupLabel.GetAttribute("class"));
        Assert.Equal("multi-combobox-group-label", groupLabel.GetAttribute("data-slot"));
    }

    [Fact]
    public void Parts_outside_a_MultiCombobox_throw_the_context_error()
    {
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new MultiComboboxLabel()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new MultiComboboxChips()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new MultiComboboxChip()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new MultiComboboxChipRemove()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new MultiComboboxInput()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new MultiComboboxContent()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(MakeItem(Languages[0])));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new MultiComboboxEmpty()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new MultiComboboxGroup()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new MultiComboboxGroupLabel()));
    }
}
