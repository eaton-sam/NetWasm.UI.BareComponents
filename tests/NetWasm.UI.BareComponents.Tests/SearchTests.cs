using NetWasm.UI;
using NetWasm.UI.BareComponents.Forms;
using NetWasm.UI.Reactive;
using NetWasm.UI.Testing;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents.Tests;

/// <summary>
/// Covers <see cref="Search"/>: markup (search root, native search input, text-field label
/// wiring), the clear button (shown only while the value is non-empty; clearing fires
/// <c>OnValueChange</c> and returns focus to the input), Enter firing <c>OnSearch</c>, Escape
/// clearing, controlled ownership, and disabled behavior.
/// </summary>
public class SearchTests
{
    private static TextFieldLabel MakeLabel(string text = "Search") => new()
    {
        ChildContent = new Slot(() => Text(text)),
    };

    private static SearchClear MakeClear(string? clearLabel = null)
    {
        var clear = new SearchClear { ChildContent = new Slot(() => Text("×")) };
        if (clearLabel is not null) clear.ClearLabel = clearLabel;
        return clear;
    }

    private static Search Root(Content[] parts, Signal<string>? value = null,
        string defaultValue = "", Action<string>? onValueChange = null,
        Action<string>? onSearch = null, bool disabled = false) => new()
    {
        Id = "query",
        Value = value,
        DefaultValue = defaultValue,
        OnValueChange = onValueChange,
        OnSearch = onSearch,
        Disabled = disabled,
        ChildContent = new Slot(() => parts),
    };

    private static Search StandardRoot(Action<string>? onValueChange = null, Action<string>? onSearch = null,
        string defaultValue = "") =>
        Root(new Content[] { MakeLabel(), new SearchInput(), MakeClear() },
            defaultValue: defaultValue, onValueChange: onValueChange, onSearch: onSearch);

    [Fact]
    public void Renders_search_root_and_input_without_a_clear_button_while_empty()
    {
        using var r = TestRenderer.Render(StandardRoot());

        var root = r.Find("[data-slot=search]");
        Assert.Equal("div", root.Tag);
        Assert.Equal("group", root.GetAttribute("role"));

        var label = r.Find("label[data-slot=text-field-label]");
        Assert.Equal("query", label.GetAttribute("for"));
        Assert.Equal("query-label", label.GetAttribute("id"));

        var input = r.Find("input[data-slot=search-input]");
        Assert.Equal("query", input.GetAttribute("id"));
        Assert.Equal("search", input.GetAttribute("type"));

        Assert.Empty(r.FindAll("[data-slot=search-clear]"));
    }

    [Fact]
    public void Description_wiring_reaches_the_search_input()
    {
        var description = new TextFieldDescription { ChildContent = new Slot(() => Text("Try a breed")) };
        using var r = TestRenderer.Render(Root(new Content[] { MakeLabel(), new SearchInput(), description }));

        Assert.Equal("query-description", r.Find("input").GetAttribute("aria-describedby"));
    }

    [Fact]
    public void Clear_button_appears_with_a_value_as_typing_happens()
    {
        using var r = TestRenderer.Render(StandardRoot(defaultValue: "cats"));

        var clear = r.Find("button[data-slot=search-clear]");
        Assert.Equal("button", clear.GetAttribute("type"));
        Assert.Equal("Clear search", clear.GetAttribute("aria-label"));
        Assert.Equal("×", clear.Text);
    }

    [Fact]
    public void Clearing_fires_OnValueChange_hides_the_button_and_refocuses_the_input()
    {
        var changes = new List<string>();
        using var r = TestRenderer.Render(StandardRoot(onValueChange: changes.Add, defaultValue: "cats"));

        var input = r.Find("input");
        r.Input(input, "dogs");
        Assert.Single(r.FindAll("[data-slot=search-clear]"));

        r.Click(r.Find("[data-slot=search-clear]"));

        Assert.Equal(new[] { "dogs", "" }, changes);
        Assert.Equal("", input.GetProperty("value"));
        Assert.Empty(r.FindAll("[data-slot=search-clear]"));
        TestKit.AssertFocused(r, input);
    }

    [Fact]
    public void Enter_fires_OnSearch_with_the_current_value()
    {
        var searches = new List<string>();
        using var r = TestRenderer.Render(StandardRoot(onSearch: searches.Add));

        var input = r.Find("input");
        r.Input(input, "cats");
        TestKit.Enter(r, input);
        Assert.Equal(new[] { "cats" }, searches);

        r.Input(input, "cats and dogs");
        TestKit.Enter(r, input);
        Assert.Equal(new[] { "cats", "cats and dogs" }, searches);
    }

    [Fact]
    public void Escape_clears_the_value_and_fires_OnValueChange_once()
    {
        var changes = new List<string>();
        using var r = TestRenderer.Render(StandardRoot(onValueChange: changes.Add, defaultValue: "cats"));

        var input = r.Find("input");
        TestKit.Escape(r, input);
        Assert.Equal(new[] { "" }, changes);
        Assert.Equal("", input.GetProperty("value"));
        Assert.Empty(r.FindAll("[data-slot=search-clear]"));

        // Clearing an already-empty box is not a change.
        TestKit.Escape(r, input);
        Assert.Single(changes);
    }

    [Fact]
    public void Controlled_search_keeps_the_callers_value_until_it_writes_back()
    {
        var value = new Signal<string>("dogs");
        var changes = new List<string>();
        var writeBack = false;
        using var r = TestRenderer.Render(Root(new Content[] { MakeLabel(), new SearchInput(), MakeClear() },
            value: value,
            onValueChange: v =>
            {
                changes.Add(v);
                if (writeBack) value.Value = v;
            }));

        var input = r.Find("input");
        Assert.Single(r.FindAll("[data-slot=search-clear]"));

        // Rejected clear: callback fired, value and button stay.
        r.Click(r.Find("[data-slot=search-clear]"));
        Assert.Equal(new[] { "" }, changes);
        Assert.Equal("dogs", value.Peek());
        Assert.Equal("dogs", input.GetProperty("value"));
        Assert.Single(r.FindAll("[data-slot=search-clear]"));

        // With write-back the clear lands and the button leaves.
        writeBack = true;
        r.Click(r.Find("[data-slot=search-clear]"));
        Assert.Equal("", value.Peek());
        Assert.Empty(r.FindAll("[data-slot=search-clear]"));
    }

    [Fact]
    public void The_clear_label_is_overridable()
    {
        using var r = TestRenderer.Render(Root(new Content[] { new SearchInput(), MakeClear("Reset search") },
            defaultValue: "x"));

        Assert.Equal("Reset search", r.Find("[data-slot=search-clear]").GetAttribute("aria-label"));
    }

    [Fact]
    public void Disabled_disables_input_and_clear_and_blocks_clearing()
    {
        var changes = new List<string>();
        using var r = TestRenderer.Render(Root(new Content[] { new SearchInput(), MakeClear() },
            defaultValue: "cats", onValueChange: changes.Add, disabled: true));

        var input = r.Find("input");
        var clear = r.Find("[data-slot=search-clear]");
        Assert.True(input.HasAttribute("disabled"));
        Assert.True(clear.HasAttribute("disabled"));
        Assert.True(clear.HasAttribute("data-disabled"));

        r.Click(clear);
        Assert.Empty(changes);
        Assert.Equal("cats", input.GetProperty("value"));

        TestKit.Escape(r, input);
        Assert.Empty(changes);
    }

    [Fact]
    public void A_part_outside_a_Search_throws()
    {
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new SearchInput()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(MakeClear()));

        var wrongInput = new TextField
        {
            Id = "name",
            ChildContent = new Slot(() => new Content[] { new SearchInput() }),
        };
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(wrongInput));
    }
}
