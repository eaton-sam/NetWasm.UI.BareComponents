using System.Collections.Generic;
using System.Linq;
using NetWasm.UI;
using NetWasm.UI.Reactive;
using NetWasm.UI.Testing;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents.Tests;

/// <summary>
/// Covers <see cref="Combobox"/> and its parts, which wrap the
/// <c>NwUi.Primitives.Combobox</c> primitive: rendering with slots and ARIA (label/input/
/// listbox wiring, options, group, empty), the caller-filters contract (typing updates
/// <see cref="Combobox.Query"/> and opens the list but hides nothing by itself — the caller
/// renders the matching items), keyboard opening/movement/selection through the primitive
/// (Arrow/Enter/Escape, disabled skipping, custom values), controlled/uncontrolled value,
/// the hidden form input with <c>Name</c>/<c>Required</c>, placement props, caller
/// attributes on every part, and parts outside the root throwing.
/// </summary>
public class ComboboxTests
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

    private sealed class Options
    {
        public Signal<string?>? Value { get; set; }
        public string? DefaultValue { get; set; }
        public Signal<string>? Query { get; set; }
        public Signal<bool>? Open { get; set; }
        public Prop<bool> Disabled { get; set; }
        public bool AllowCustomValue { get; set; }
        public bool Required { get; set; }
        public string? Name { get; set; }
        public string Side { get; set; } = "bottom";
        public string Align { get; set; } = "start";
        public List<string> Changes { get; } = new();
        public List<bool> OpenChanges { get; } = new();
        public Content[]? RootAttributes { get; set; }
        public Content[]? LabelAttributes { get; set; }
        public Content[]? InputAttributes { get; set; }
        public Content[]? ContentAttributes { get; set; }
        public Content[]? ItemAttributes { get; set; }
        public Content[]? EmptyAttributes { get; set; }
        public Content[]? GroupAttributes { get; set; }
        public Content[]? GroupLabelAttributes { get; set; }
    }

    private static ComboboxItem MakeItem(Lang lang, Content[]? attributes = null) => new()
    {
        Value = lang.Value,
        TextValue = lang.Text,
        Disabled = lang.Disabled,
        Attributes = attributes ?? [],
        ChildContent = new Slot(() => Text(lang.Text)),
    };

    // The caller renders every item, unfiltered: typing must not hide any of them (the
    // primitive does not filter; the caller renders what matches the query).
    private static Combobox NewCombobox(Options o) => new()
    {
        Value = o.Value,
        DefaultValue = o.DefaultValue,
        OnValueChange = o.Changes.Add,
        Query = o.Query,
        Open = o.Open,
        OnOpenChange = o.OpenChanges.Add,
        Disabled = o.Disabled,
        AllowCustomValue = o.AllowCustomValue,
        Required = o.Required,
        Name = o.Name,
        Attributes = o.RootAttributes ?? [Attr("data-testid", "combobox-root")],
        ChildContent = new Slot(() => new Content[]
        {
            new ComboboxLabel
            {
                Attributes = o.LabelAttributes ?? [],
                ChildContent = new Slot(() => Text("Language")),
            }.Render(),
            new ComboboxInput { Attributes = o.InputAttributes ?? [] }.Render(),
            new ComboboxContent
            {
                Side = o.Side,
                Align = o.Align,
                SideOffset = 4,
                Attributes = o.ContentAttributes ?? [],
                ChildContent = new Slot(() => new Content[]
                {
                    new ComboboxGroup
                    {
                        Attributes = o.GroupAttributes ?? [],
                        ChildContent = new Slot(() => new Content[]
                        {
                            new ComboboxGroupLabel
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
                    new ComboboxEmpty
                    {
                        Attributes = o.EmptyAttributes ?? [],
                        ChildContent = new Slot(() => Text("No languages")),
                    }.Render(),
                }),
            }.Render(),
        }),
    };

    // The caller filters: the items are the languages whose text contains the query (ASCII
    // case-insensitive, folded by hand — no culture tables), rendered keyed by the query so
    // each new query builds them in order.
    private static Combobox NewFilteredCombobox(Options o)
    {
        var query = o.Query ?? new Signal<string>("");
        return new Combobox
        {
            Value = o.Value,
            DefaultValue = o.DefaultValue,
            OnValueChange = o.Changes.Add,
            Query = query,
            Open = o.Open,
            OnOpenChange = o.OpenChanges.Add,
            Disabled = o.Disabled,
            AllowCustomValue = o.AllowCustomValue,
            Required = o.Required,
            Name = o.Name,
            Attributes = o.RootAttributes ?? [Attr("data-testid", "combobox-root")],
            ChildContent = new Slot(() => new Content[]
            {
                new ComboboxLabel { ChildContent = new Slot(() => Text("Language")) }.Render(),
                new ComboboxInput().Render(),
                new ComboboxContent
                {
                    ChildContent = new Slot(() => new Content[]
                    {
                        Each(
                            () => Languages.Where(l => ContainsIgnoringCase(l.Text, query.Value)).ToList(),
                            l => (query.Value, l.Value),
                            l => MakeItem(l).Render()),
                        new ComboboxEmpty { ChildContent = new Slot(() => Text("No languages")) }.Render(),
                    }),
                }.Render(),
            }),
        };
    }

    private static bool ContainsIgnoringCase(string text, string query)
    {
        for (var start = 0; start + query.Length <= text.Length; start++)
        {
            var i = 0;
            while (i < query.Length && Fold(text[start + i]) == Fold(query[i]))
            {
                i++;
            }

            if (i == query.Length)
            {
                return true;
            }
        }

        return query.Length == 0;
    }

    private static char Fold(char c) => c is >= 'A' and <= 'Z' ? (char)(c + 32) : c;

    private static (TestElement Root, TestElement Input, TestElement List) Parts(TestRenderer r) =>
        (r.Find("[data-testid=combobox-root]"), r.Find("input[data-slot=combobox-input]"), r.Find("[data-slot=combobox-content]"));

    private static string[] OptionTexts(TestRenderer r) =>
        r.FindAll("[data-slot=combobox-item]").Select(x => x.Text).ToArray();

    private static string[] Highlighted(TestRenderer r) =>
        r.FindAll("[data-slot=combobox-item]").Where(x => x.HasAttribute("data-highlighted")).Select(x => x.Text).ToArray();

    private static string? ActiveText(TestRenderer r, TestElement input) =>
        input.GetAttribute("aria-activedescendant") is { } id ? r.Find("#" + id).Text : null;

    [Fact]
    public void Renders_label_input_list_options_group_and_empty_with_slots_and_aria()
    {
        using var r = TestRenderer.Render(NewCombobox(new Options()));
        var (root, input, list) = Parts(r);

        Assert.Equal("combobox", root.GetAttribute("data-slot"));
        Assert.Equal("closed", root.GetAttribute("data-state"));

        var label = r.Find("[data-slot=combobox-label]");
        Assert.Equal("label", label.Tag);
        Assert.Equal("Language", label.Text);
        Assert.Equal(input.GetAttribute("id"), label.GetAttribute("for"));
        Assert.Equal(label.GetAttribute("id"), list.GetAttribute("aria-labelledby"));

        Assert.Equal("text", input.GetAttribute("type"));
        Assert.Equal("combobox", input.GetAttribute("role"));
        Assert.Equal("list", input.GetAttribute("aria-autocomplete"));
        Assert.Equal("false", input.GetAttribute("aria-expanded"));
        Assert.Equal("off", input.GetAttribute("autocomplete"));
        Assert.Equal(list.GetAttribute("id"), input.GetAttribute("aria-controls"));
        Assert.False(input.HasAttribute("aria-activedescendant"));
        Assert.False(input.HasAttribute("aria-haspopup"));
        Assert.Equal("closed", input.GetAttribute("data-state"));

        Assert.Equal("listbox", list.GetAttribute("role"));
        Assert.Equal("manual", list.GetAttribute("popover"));
        Assert.Null(list.GetAttribute("tabindex"));
        Assert.Equal("closed", list.GetAttribute("data-state"));
        Assert.Equal("bottom", list.GetAttribute("data-side"));
        Assert.Equal("start", list.GetAttribute("data-align"));

        var options = r.FindAll("[data-slot=combobox-item]");
        Assert.Equal(new[] { "C#", "F#", "Go", "Rust", "TypeScript" }, OptionTexts(r));
        Assert.Equal(new[] { "cs", "fs", "go", "rs", "ts" },
            options.Select(x => x.GetAttribute("data-slot-value")).ToArray());
        Assert.All(options, x =>
        {
            Assert.Equal("option", x.GetAttribute("role"));
            Assert.Equal("false", x.GetAttribute("aria-selected"));
            Assert.Equal("unchecked", x.GetAttribute("data-state"));
            Assert.NotNull(x.GetAttribute("id"));
            Assert.Null(x.GetAttribute("tabindex"));
        });
        Assert.Equal("true", options[1].GetAttribute("aria-disabled"));
        Assert.True(options[1].HasAttribute("data-disabled"));
        Assert.False(options[0].HasAttribute("aria-disabled"));

        var group = r.Find("[data-slot=combobox-group]");
        Assert.Equal("group", group.GetAttribute("role"));
        Assert.False(group.HasAttribute("hidden"));
        var groupLabel = r.Find("[data-slot=combobox-group-label]");
        Assert.Equal("Languages", groupLabel.Text);
        Assert.Equal(groupLabel.GetAttribute("id"), group.GetAttribute("aria-labelledby"));

        var empty = r.Find("[data-slot=combobox-empty]");
        Assert.Equal("No languages", empty.Text);
        Assert.True(empty.HasAttribute("hidden"));
    }

    [Fact]
    public void DefaultValue_puts_the_selected_options_text_in_the_input_without_reporting()
    {
        var query = new Signal<string>("");
        var o = new Options { DefaultValue = "go", Query = query };
        using var r = TestRenderer.Render(NewCombobox(o));
        var (_, input, _) = Parts(r);

        Assert.Equal("Go", input.Value);
        Assert.Equal("Go", query.Value);
        var go = r.FindAll("[data-slot=combobox-item]")[2];
        Assert.Equal("true", go.GetAttribute("aria-selected"));
        Assert.Equal("checked", go.GetAttribute("data-state"));
        Assert.Empty(o.Changes);
    }

    [Fact]
    public void Typing_updates_the_query_and_opens_the_list_but_filters_nothing_by_itself()
    {
        var query = new Signal<string>("");
        var o = new Options { Query = query };
        using var r = TestRenderer.Render(NewCombobox(o));
        var (_, input, list) = Parts(r);
        r.Focus(input);

        r.Input(input, "t");

        // The query follows the input text and the list opens on the first option...
        Assert.Equal("t", query.Value);
        Assert.Equal(new[] { true }, o.OpenChanges);
        Assert.Equal("true", input.GetAttribute("aria-expanded"));
        Assert.Equal("open", list.GetAttribute("data-state"));
        Assert.Equal(new[] { "C#" }, Highlighted(r));
        Assert.Equal("C#", ActiveText(r, input));
        Assert.Equal(input, r.Focused);

        // ...but the caller rendered every item, so nothing is hidden by the primitive:
        // "t" would match Rust/TypeScript only if the caller filtered.
        Assert.Equal(new[] { "C#", "F#", "Go", "Rust", "TypeScript" }, OptionTexts(r));
        Assert.Empty(o.Changes);
    }

    [Fact]
    public void ArrowDown_opens_on_the_selected_option_arrows_skip_disabled_and_enter_picks()
    {
        var query = new Signal<string>("");
        var o = new Options { DefaultValue = "go", Query = query };
        using var r = TestRenderer.Render(NewCombobox(o));
        var (_, input, _) = Parts(r);
        r.Focus(input);
        Assert.Equal("Go", query.Value);

        // Clear the filter text, close, then open on the selected option.
        r.Input(input, "");
        TestKit.Escape(r, input);
        Assert.Equal("false", input.GetAttribute("aria-expanded"));

        TestKit.ArrowDown(r, input);
        Assert.Equal("true", input.GetAttribute("aria-expanded"));
        Assert.Equal(new[] { "Go" }, Highlighted(r));
        Assert.Equal("Go", ActiveText(r, input));
        Assert.Equal(input, r.Focused);

        TestKit.ArrowUp(r, input); // skips the disabled F#
        Assert.Equal(new[] { "C#" }, Highlighted(r));

        TestKit.End(r, input);
        Assert.Equal(new[] { "TypeScript" }, Highlighted(r));
        TestKit.ArrowDown(r, input); // stops at the end
        Assert.Equal(new[] { "TypeScript" }, Highlighted(r));
        TestKit.Home(r, input);
        Assert.Equal(new[] { "C#" }, Highlighted(r));

        TestKit.ArrowDown(r, input); // skips the disabled F#
        Assert.Equal(new[] { "Go" }, Highlighted(r));
        TestKit.ArrowDown(r, input);
        Assert.Equal(new[] { "Rust" }, Highlighted(r));

        TestKit.Enter(r, input);
        Assert.Equal(new[] { "rs" }, o.Changes);
        Assert.Equal("Rust", query.Value);
        Assert.Equal("Rust", input.Value);
        Assert.Equal("false", input.GetAttribute("aria-expanded"));
        Assert.Equal(input, r.Focused);

        var rust = r.FindAll("[data-slot=combobox-item]")[3];
        Assert.Equal("true", rust.GetAttribute("aria-selected"));
        Assert.Equal("checked", rust.GetAttribute("data-state"));
    }

    [Fact]
    public void A_second_escape_clears_the_input_and_the_value()
    {
        var value = new Signal<string?>("rs");
        var query = new Signal<string>("");
        var o = new Options { Value = value, Query = query };
        using var r = TestRenderer.Render(NewCombobox(o));
        var (_, input, _) = Parts(r);
        Assert.Equal("Rust", query.Value);

        r.Input(input, "Rus");
        TestKit.Escape(r, input);
        Assert.Equal("false", input.GetAttribute("aria-expanded"));
        Assert.Equal("Rus", query.Value);
        Assert.Equal("rs", value.Value);

        TestKit.Escape(r, input);
        Assert.Equal("", query.Value);
        Assert.Equal("", input.Value);
        Assert.Equal("", value.Value);
        Assert.Equal(new[] { "" }, o.Changes);
    }

    [Fact]
    public void Clicks_pick_enabled_options_and_a_disabled_option_cannot_be_picked()
    {
        var value = new Signal<string?>(null);
        var query = new Signal<string>("");
        var o = new Options { Value = value, Query = query };
        using var r = TestRenderer.Render(NewCombobox(o));
        var (_, input, _) = Parts(r);
        r.Focus(input);

        r.Click(input);
        Assert.Equal("true", input.GetAttribute("aria-expanded"));
        var options = r.FindAll("[data-slot=combobox-item]");

        r.Click(options[1]); // disabled F#
        Assert.Null(value.Value);
        Assert.Equal("true", input.GetAttribute("aria-expanded"));
        Assert.Empty(o.Changes);

        r.Click(options[2]); // Go
        Assert.Equal("go", value.Value);
        Assert.Equal("Go", query.Value);
        Assert.Equal("false", input.GetAttribute("aria-expanded"));
        Assert.Equal(input, r.Focused);
        Assert.Equal(new[] { "go" }, o.Changes);
    }

    [Fact]
    public void Controlled_combobox_follows_the_callers_signal_without_reporting_caller_writes()
    {
        var value = new Signal<string?>(null);
        var query = new Signal<string>("");
        var o = new Options { Value = value, Query = query };
        using var r = TestRenderer.Render(NewCombobox(o));
        var (_, input, _) = Parts(r);
        Assert.Equal("", input.Value);

        value.Value = "ts";
        Assert.Equal("TypeScript", input.Value);
        Assert.Equal("checked", r.FindAll("[data-slot=combobox-item]")[4].GetAttribute("data-state"));

        value.Value = null;
        Assert.Equal("", input.Value);
        Assert.Empty(o.Changes);

        // A user pick reports (and writes the bound signal).
        r.Focus(input);
        r.Click(input);
        r.Click(r.FindAll("[data-slot=combobox-item]")[3]); // Rust
        Assert.Equal("rs", value.Value);
        Assert.Equal(new[] { "rs" }, o.Changes);
    }

    [Fact]
    public void With_allow_custom_value_unmatched_text_becomes_the_value()
    {
        var query = new Signal<string>("");
        var o = new Options { Query = query, AllowCustomValue = true };
        using var r = TestRenderer.Render(NewFilteredCombobox(o));
        var (_, input, _) = Parts(r);

        r.Input(input, "Zig");
        Assert.Empty(OptionTexts(r));
        Assert.Empty(Highlighted(r));
        TestKit.Enter(r, input);
        Assert.Equal(new[] { "Zig" }, o.Changes);
        Assert.Equal("Zig", query.Value);
        Assert.Equal("false", input.GetAttribute("aria-expanded"));
    }

    [Fact]
    public void Without_custom_values_the_caller_filtered_empty_message_shows_when_nothing_matches()
    {
        var query = new Signal<string>("");
        var o = new Options { Query = query };
        using var r = TestRenderer.Render(NewFilteredCombobox(o));
        var (_, input, _) = Parts(r);
        r.Focus(input);

        Assert.True(r.Find("[data-slot=combobox-empty]").HasAttribute("hidden"));

        // The caller filters by the query it owns: "r" leaves Rust and TypeScript.
        r.Input(input, "r");
        Assert.Equal(new[] { "Rust", "TypeScript" }, OptionTexts(r));
        Assert.Equal(new[] { "Rust" }, Highlighted(r));
        Assert.Equal("Rust", ActiveText(r, input));
        Assert.True(r.Find("[data-slot=combobox-empty]").HasAttribute("hidden"));

        r.Input(input, "x");
        Assert.Empty(OptionTexts(r));
        Assert.False(input.HasAttribute("aria-activedescendant"));
        var empty = r.Find("[data-slot=combobox-empty]");
        Assert.False(empty.HasAttribute("hidden"));
        Assert.Equal("No languages", empty.Text);
    }

    [Fact]
    public void With_a_name_a_hidden_input_carries_the_value_not_the_text_and_required_applies()
    {
        var o = new Options { DefaultValue = "cs", Name = "language", Required = true };
        using var r = TestRenderer.Render(NewCombobox(o));
        var (_, input, _) = Parts(r);
        var form = r.Find("input[name=language]");

        Assert.Equal("cs", form.Value);
        Assert.True(form.HasAttribute("required"));
        Assert.Equal("true", input.GetAttribute("aria-required"));
        Assert.Null(input.GetAttribute("name"));

        r.Focus(input);
        r.Click(input);
        r.Click(r.FindAll("[data-slot=combobox-item]")[2]); // Go
        Assert.Equal("go", form.Value);
        Assert.Equal(new[] { "go" }, o.Changes);
    }

    [Fact]
    public void A_disabled_combobox_does_not_open_and_disables_the_form_input()
    {
        var disabled = new Signal<bool>(true);
        var o = new Options { Disabled = disabled, Name = "language" };
        using var r = TestRenderer.Render(NewCombobox(o));
        var (root, input, _) = Parts(r);

        Assert.True(input.HasAttribute("disabled"));
        Assert.True(input.HasAttribute("data-disabled"));
        Assert.True(root.HasAttribute("data-disabled"));
        Assert.True(r.Find("input[name=language]").HasAttribute("disabled"));

        TestKit.ArrowDown(r, input);
        r.Click(input);
        Assert.Equal("false", input.GetAttribute("aria-expanded"));

        disabled.Value = false;
        Assert.False(input.HasAttribute("disabled"));
        Assert.False(r.Find("input[name=language]").HasAttribute("disabled"));
    }

    [Fact]
    public void The_callers_attributes_land_on_every_part_and_the_placement_props_are_published()
    {
        var o = new Options
        {
            Side = "top",
            Align = "end",
            RootAttributes = [Class("cb-root"), Attr("data-testid", "combobox-root")],
            LabelAttributes = [Class("cb-label"), Attr("data-testid", "the-label")],
            InputAttributes = [Class("cb-input"), Attr("data-testid", "the-input"), Attr("placeholder", "Search languages")],
            ContentAttributes = [Class("cb-content"), Attr("data-testid", "the-content")],
            ItemAttributes = [Class("cb-item"), Attr("data-testid", "an-item")],
            EmptyAttributes = [Class("cb-empty"), Attr("data-testid", "the-empty")],
            GroupAttributes = [Class("cb-group"), Attr("data-testid", "the-group")],
            GroupLabelAttributes = [Class("cb-grouplabel"), Attr("data-testid", "the-grouplabel")],
        };
        using var r = TestRenderer.Render(NewCombobox(o));

        var root = r.Find("[data-testid=combobox-root]");
        Assert.Equal("cb-root", root.GetAttribute("class"));
        Assert.Equal("combobox", root.GetAttribute("data-slot"));

        var label = r.Find("[data-testid=the-label]");
        Assert.Equal("cb-label", label.GetAttribute("class"));
        Assert.Equal("combobox-label", label.GetAttribute("data-slot"));

        var input = r.Find("[data-testid=the-input]");
        Assert.Equal("cb-input", input.GetAttribute("class"));
        Assert.Equal("combobox-input", input.GetAttribute("data-slot"));
        Assert.Equal("Search languages", input.GetAttribute("placeholder"));

        var content = r.Find("[data-testid=the-content]");
        Assert.Equal("cb-content", content.GetAttribute("class"));
        Assert.Equal("combobox-content", content.GetAttribute("data-slot"));
        Assert.Equal("top", content.GetAttribute("data-side"));
        Assert.Equal("end", content.GetAttribute("data-align"));

        var item = r.Find("[data-testid=an-item]");
        Assert.Equal("cb-item", item.GetAttribute("class"));
        Assert.Equal("combobox-item", item.GetAttribute("data-slot"));

        var empty = r.Find("[data-testid=the-empty]");
        Assert.Equal("cb-empty", empty.GetAttribute("class"));
        Assert.Equal("combobox-empty", empty.GetAttribute("data-slot"));

        var group = r.Find("[data-testid=the-group]");
        Assert.Equal("cb-group", group.GetAttribute("class"));
        Assert.Equal("combobox-group", group.GetAttribute("data-slot"));

        var groupLabel = r.Find("[data-testid=the-grouplabel]");
        Assert.Equal("cb-grouplabel", groupLabel.GetAttribute("class"));
        Assert.Equal("combobox-group-label", groupLabel.GetAttribute("data-slot"));
    }

    [Fact]
    public void Parts_outside_a_Combobox_throw_the_context_error()
    {
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new ComboboxLabel()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new ComboboxInput()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new ComboboxContent()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(MakeItem(Languages[0])));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new ComboboxEmpty()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new ComboboxGroup()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new ComboboxGroupLabel()));
    }
}
