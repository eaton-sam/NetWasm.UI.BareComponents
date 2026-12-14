using NetWasm.UI;
using NetWasm.UI.BareComponents.Forms;
using NetWasm.UI.Reactive;
using NetWasm.UI.Testing;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents.Tests;

/// <summary>
/// Covers <see cref="Rating"/>: the radiogroup markup and generated items (checked, filled,
/// highlighted and half state), the controlled/uncontrolled value triple (callback only for user
/// selections), keyboard steps including half steps (Arrows by <c>Step</c>, Home/End, clamping,
/// focus movement and the roving tab stop), the hover preview (<c>data-preview</c> on the root,
/// filled/highlighted items, restore on leave), disabled/read-only blocking, the hidden form
/// input, a custom <c>Item</c> slot, caller attributes and reactive props.
/// </summary>
public class RatingTests
{
    private static Rating Root(Signal<double>? value = null, double defaultValue = 0,
        Action<double>? onValueChange = null, int max = 5, double step = 1,
        bool disabled = false, bool readOnly = false, string? name = "score",
        Slot<double>? item = null) => new()
    {
        Value = value,
        DefaultValue = defaultValue,
        OnValueChange = onValueChange,
        Max = max,
        Step = step,
        Disabled = disabled,
        ReadOnly = readOnly,
        Name = name,
        Item = item,
    };

    private static IReadOnlyList<TestElement> Items(TestRenderer r) =>
        r.FindAll("[data-slot=rating-item]");

    private static TestElement HiddenInput(TestRenderer r) =>
        r.Find("[data-slot=rating-hidden-input]");

    private static void AssertTabStops(IReadOnlyList<TestElement> items, int tabStopIndex)
    {
        for (var i = 0; i < items.Count; i++)
        {
            Assert.Equal(i == tabStopIndex ? "0" : "-1", items[i].GetAttribute("tabindex"));
        }
    }

    private static void AssertFilled(IReadOnlyList<TestElement> items, int filledCount)
    {
        for (var i = 0; i < items.Count; i++)
        {
            var filled = i < filledCount;
            Assert.Equal(filled, items[i].HasAttribute("data-filled"));
            Assert.Equal(filled, items[i].HasAttribute("data-highlighted"));
        }
    }

    [Fact]
    public void Renders_a_radiogroup_of_items_with_the_default_value_checked_and_filled()
    {
        using var r = TestRenderer.Render(Root(defaultValue: 3));

        var group = r.Find("[data-slot=rating]");
        Assert.Equal("div", group.Tag);
        Assert.Equal("radiogroup", group.GetAttribute("role"));
        Assert.Equal("horizontal", group.GetAttribute("aria-orientation"));
        Assert.Equal("horizontal", group.GetAttribute("data-orientation"));
        Assert.False(group.HasAttribute("data-disabled"));
        Assert.False(group.HasAttribute("data-readonly"));
        Assert.False(group.HasAttribute("data-preview"));
        Assert.False(group.HasAttribute("aria-disabled"));
        Assert.False(group.HasAttribute("aria-readonly"));

        var items = Items(r);
        Assert.Equal(5, items.Count);
        for (var i = 0; i < items.Count; i++)
        {
            Assert.Equal("button", items[i].Tag);
            Assert.Equal("button", items[i].GetAttribute("type"));
            Assert.Equal("radio", items[i].GetAttribute("role"));
            Assert.Equal("rating-item", items[i].GetAttribute("data-slot"));
            Assert.Equal((i + 1).ToString(), items[i].GetAttribute("data-value"));
            Assert.Equal((i + 1).ToString(), items[i].GetAttribute("data-slot-value"));
            Assert.Equal(i == 0 ? "1 star" : (i + 1) + " stars", items[i].GetAttribute("aria-label"));
            Assert.Equal("★", items[i].Text);
            Assert.False(items[i].HasAttribute("disabled"));
            Assert.False(items[i].HasAttribute("data-half"));
        }

        Assert.Equal("false", items[0].GetAttribute("aria-checked"));
        Assert.Equal("false", items[1].GetAttribute("aria-checked"));
        Assert.Equal("true", items[2].GetAttribute("aria-checked"));
        Assert.Equal("false", items[3].GetAttribute("aria-checked"));
        Assert.Equal("false", items[4].GetAttribute("aria-checked"));
        Assert.True(items[2].HasAttribute("data-checked"));
        Assert.False(items[1].HasAttribute("data-checked"));
        Assert.False(items[3].HasAttribute("data-checked"));
        AssertFilled(items, 3);
        AssertTabStops(items, 2);
    }

    [Fact]
    public void No_rating_checks_nothing_and_the_first_item_is_the_tab_stop()
    {
        using var r = TestRenderer.Render(Root());
        var items = Items(r);

        foreach (var item in items)
        {
            Assert.Equal("false", item.GetAttribute("aria-checked"));
            Assert.False(item.HasAttribute("data-checked"));
        }

        AssertFilled(items, 0);
        AssertTabStops(items, 0);
        Assert.Equal("0", HiddenInput(r).GetProperty("value"));
    }

    [Fact]
    public void Clicking_an_item_selects_it_updates_the_fill_and_the_hidden_input()
    {
        var changes = new List<double>();
        using var r = TestRenderer.Render(Root(defaultValue: 2, onValueChange: changes.Add));
        var items = Items(r);
        Assert.Empty(changes);

        r.Click(items[4]);
        Assert.Single(changes);
        Assert.Equal(5, changes[0]);
        Assert.Equal("true", items[4].GetAttribute("aria-checked"));
        Assert.True(items[4].HasAttribute("data-checked"));
        Assert.False(items[1].HasAttribute("data-checked"));
        AssertFilled(items, 5);
        AssertTabStops(items, 4);
        Assert.Equal("5", HiddenInput(r).GetProperty("value"));
        TestKit.AssertFocused(r, items[4]);

        // Re-clicking the selected item is not a change.
        r.Click(items[4]);
        Assert.Single(changes);

        r.Click(items[0]);
        Assert.Equal(2, changes.Count);
        Assert.Equal(1, changes[1]);
        AssertFilled(items, 1);
        AssertTabStops(items, 0);
        Assert.Equal("1", HiddenInput(r).GetProperty("value"));
    }

    [Fact]
    public void Controlled_value_is_owned_by_the_caller()
    {
        var value = new Signal<double>(2);
        var changes = new List<double>();
        var writeBack = false;
        using var r = TestRenderer.Render(Root(value: value,
            onValueChange: v =>
            {
                changes.Add(v);
                if (writeBack) value.Value = v;
            }));
        var items = Items(r);
        Assert.Equal("true", items[1].GetAttribute("aria-checked"));

        // Rejected selection: callback fires, the caller's value and rendering stay.
        r.Click(items[3]);
        Assert.Single(changes);
        Assert.Equal(4, changes[0]);
        Assert.Equal(2, value.Peek());
        Assert.Equal("false", items[3].GetAttribute("aria-checked"));
        Assert.Equal("true", items[1].GetAttribute("aria-checked"));
        Assert.Equal("2", HiddenInput(r).GetProperty("value"));

        // The caller writing the signal is not a user selection: no callback, display follows.
        value.Value = 5;
        Assert.Single(changes);
        Assert.Equal("true", items[4].GetAttribute("aria-checked"));
        AssertFilled(items, 5);
        AssertTabStops(items, 4);
        Assert.Equal("5", HiddenInput(r).GetProperty("value"));

        writeBack = true;
        r.Click(items[0]);
        Assert.Equal(1, value.Peek());
        Assert.Equal("1", HiddenInput(r).GetProperty("value"));
    }

    [Fact]
    public void Arrow_keys_increase_and_decrease_by_step_and_move_focus()
    {
        var changes = new List<double>();
        using var r = TestRenderer.Render(Root(defaultValue: 3, onValueChange: changes.Add));
        var items = Items(r);

        r.Focus(items[2]);
        TestKit.Press(r, items[2], "ArrowRight");
        Assert.Equal(new[] { 4.0 }, changes);
        TestKit.AssertFocused(r, items[3]);
        AssertTabStops(items, 3);

        TestKit.Press(r, items[3], "ArrowUp");
        Assert.Equal(5, changes[1]);
        TestKit.AssertFocused(r, items[4]);

        // Clamped at Max: no further change, focus stays on the last item.
        TestKit.Press(r, items[4], "ArrowRight");
        Assert.Equal(2, changes.Count);
        TestKit.AssertFocused(r, items[4]);

        TestKit.Press(r, items[4], "ArrowLeft");
        Assert.Equal(4, changes[2]);
        TestKit.AssertFocused(r, items[3]);

        TestKit.Press(r, items[3], "ArrowDown");
        Assert.Equal(3, changes[3]);
        TestKit.AssertFocused(r, items[2]);
        Assert.Equal("3", HiddenInput(r).GetProperty("value"));
    }

    [Fact]
    public void Arrow_keys_clamp_at_zero_and_home_and_end_select_the_extremes()
    {
        var changes = new List<double>();
        using var r = TestRenderer.Render(Root(defaultValue: 1, onValueChange: changes.Add));
        var items = Items(r);

        r.Focus(items[0]);
        TestKit.Press(r, items[0], "ArrowLeft");
        Assert.Equal(new[] { 0.0 }, changes);
        TestKit.AssertFocused(r, items[0]);
        AssertTabStops(items, 0);
        AssertFilled(items, 0);
        Assert.Equal("0", HiddenInput(r).GetProperty("value"));

        // Already at 0: decreasing again fires nothing.
        TestKit.Press(r, items[0], "ArrowDown");
        Assert.Single(changes);

        TestKit.End(r, items[0]);
        Assert.Equal(5, changes[1]);
        TestKit.AssertFocused(r, items[4]);
        AssertTabStops(items, 4);

        TestKit.Home(r, items[4]);
        Assert.Equal(1, changes[2]);
        TestKit.AssertFocused(r, items[0]);
        Assert.Equal("true", items[0].GetAttribute("aria-checked"));
    }

    [Fact]
    public void Half_steps_select_half_ratings_and_check_the_item_above()
    {
        var changes = new List<double>();
        using var r = TestRenderer.Render(Root(defaultValue: 2.5, step: 0.5, onValueChange: changes.Add));
        var items = Items(r);

        Assert.Equal("true", items[2].GetAttribute("aria-checked"));
        Assert.True(items[2].HasAttribute("data-checked"));
        Assert.True(items[2].HasAttribute("data-half"));
        Assert.False(items[1].HasAttribute("data-half"));
        Assert.False(items[3].HasAttribute("data-half"));
        AssertFilled(items, 3);
        AssertTabStops(items, 2);
        Assert.Equal("2.5", HiddenInput(r).GetProperty("value"));
        Assert.Empty(changes);

        r.Focus(items[2]);
        TestKit.Press(r, items[2], "ArrowRight");
        Assert.Equal(new[] { 3.0 }, changes);
        TestKit.AssertFocused(r, items[2]);
        Assert.False(items[2].HasAttribute("data-half"));
        Assert.Equal("3", HiddenInput(r).GetProperty("value"));

        TestKit.Press(r, items[2], "ArrowLeft");
        Assert.Equal(2.5, changes[1]);
        Assert.True(items[2].HasAttribute("data-half"));
        TestKit.AssertFocused(r, items[2]);

        TestKit.Press(r, items[2], "ArrowLeft");
        Assert.Equal(2.0, changes[2]);
        TestKit.AssertFocused(r, items[1]);
        Assert.Equal("true", items[1].GetAttribute("aria-checked"));
        AssertTabStops(items, 1);

        // Home selects the minimum rating (one half step), End the maximum.
        TestKit.Home(r, items[1]);
        Assert.Equal(0.5, changes[3]);
        TestKit.AssertFocused(r, items[0]);
        Assert.True(items[0].HasAttribute("data-half"));
        Assert.Equal("0.5", HiddenInput(r).GetProperty("value"));

        TestKit.End(r, items[0]);
        Assert.Equal(5, changes[4]);
        TestKit.AssertFocused(r, items[4]);
    }

    [Fact]
    public void Hovering_previews_the_value_and_leaving_restores_it()
    {
        var changes = new List<double>();
        using var r = TestRenderer.Render(Root(defaultValue: 2, onValueChange: changes.Add));
        var items = Items(r);
        var group = r.Find("[data-slot=rating]");

        TestKit.PointerEnter(r, items[3]);
        Assert.Equal("4", group.GetAttribute("data-preview"));
        AssertFilled(items, 4);
        // The preview never changes the value: nothing checked moves, no callback, hidden stays.
        Assert.Empty(changes);
        Assert.Equal("true", items[1].GetAttribute("aria-checked"));
        Assert.Equal("false", items[3].GetAttribute("aria-checked"));
        Assert.Equal("2", HiddenInput(r).GetProperty("value"));

        TestKit.PointerEnter(r, items[4]);
        Assert.Equal("5", group.GetAttribute("data-preview"));
        AssertFilled(items, 5);

        // Touch pointers do not preview.
        TestKit.PointerEnter(r, items[0], "touch");
        Assert.Equal("5", group.GetAttribute("data-preview"));

        TestKit.PointerLeave(r, group);
        Assert.False(group.HasAttribute("data-preview"));
        AssertFilled(items, 2);
        Assert.Empty(changes);
    }

    [Fact]
    public void Clicking_a_hovered_item_selects_the_previewed_value()
    {
        var changes = new List<double>();
        using var r = TestRenderer.Render(Root(defaultValue: 1, onValueChange: changes.Add));
        var items = Items(r);

        TestKit.PointerEnter(r, items[2]);
        r.Click(items[2]);
        Assert.Single(changes);
        Assert.Equal(3, changes[0]);
        Assert.False(r.Find("[data-slot=rating]").HasAttribute("data-preview"));
        AssertFilled(items, 3);
        TestKit.AssertFocused(r, items[2]);
    }

    [Fact]
    public void A_disabled_rating_blocks_preview_click_and_keys()
    {
        var changes = new List<double>();
        using var r = TestRenderer.Render(Root(defaultValue: 3, onValueChange: changes.Add, disabled: true));
        var items = Items(r);
        var group = r.Find("[data-slot=rating]");

        Assert.True(group.HasAttribute("data-disabled"));
        Assert.Equal("true", group.GetAttribute("aria-disabled"));
        foreach (var item in items)
        {
            Assert.True(item.HasAttribute("disabled"));
            Assert.True(item.HasAttribute("data-disabled"));
            Assert.Equal("true", item.GetAttribute("aria-disabled"));
        }

        Assert.True(HiddenInput(r).HasAttribute("disabled"));
        Assert.True(HiddenInput(r).HasAttribute("data-disabled"));

        TestKit.PointerEnter(r, items[3]);
        Assert.False(group.HasAttribute("data-preview"));
        AssertFilled(items, 3);

        r.Click(items[3]);
        r.Focus(items[2]);
        TestKit.Press(r, items[2], "ArrowRight");
        TestKit.End(r, items[2]);
        Assert.Empty(changes);
        Assert.Equal("true", items[2].GetAttribute("aria-checked"));
        Assert.Equal("3", HiddenInput(r).GetProperty("value"));
    }

    [Fact]
    public void A_readonly_rating_keeps_items_focusable_but_blocks_changes()
    {
        var changes = new List<double>();
        using var r = TestRenderer.Render(Root(defaultValue: 3, onValueChange: changes.Add, readOnly: true));
        var items = Items(r);
        var group = r.Find("[data-slot=rating]");

        Assert.True(group.HasAttribute("data-readonly"));
        Assert.Equal("true", group.GetAttribute("aria-readonly"));
        foreach (var item in items)
        {
            Assert.True(item.HasAttribute("data-readonly"));
            Assert.Equal("true", item.GetAttribute("aria-readonly"));
            Assert.False(item.HasAttribute("disabled"));
        }

        AssertTabStops(items, 2);
        Assert.True(HiddenInput(r).HasAttribute("readonly"));
        Assert.True(HiddenInput(r).HasAttribute("data-readonly"));

        TestKit.PointerEnter(r, items[4]);
        Assert.False(group.HasAttribute("data-preview"));

        r.Click(items[4]);
        r.Focus(items[2]);
        TestKit.Press(r, items[2], "ArrowRight");
        TestKit.Home(r, items[2]);
        Assert.Empty(changes);
        Assert.Equal("true", items[2].GetAttribute("aria-checked"));
        Assert.Equal("3", HiddenInput(r).GetProperty("value"));
    }

    [Fact]
    public void Disabled_and_readonly_follow_their_signals()
    {
        var disabled = new Signal<bool>(false);
        var readOnly = new Signal<bool>(false);
        var root = Root(defaultValue: 2);
        root.Disabled = disabled;
        root.ReadOnly = readOnly;
        using var r = TestRenderer.Render(root);
        var items = Items(r);
        var group = r.Find("[data-slot=rating]");
        Assert.False(items[0].HasAttribute("disabled"));

        disabled.Value = true;
        Assert.True(group.HasAttribute("data-disabled"));
        Assert.True(items[0].HasAttribute("disabled"));

        disabled.Value = false;
        readOnly.Value = true;
        Assert.False(group.HasAttribute("data-disabled"));
        Assert.True(group.HasAttribute("data-readonly"));
        Assert.False(items[0].HasAttribute("disabled"));

        readOnly.Value = false;
        Assert.False(group.HasAttribute("data-readonly"));
    }

    [Fact]
    public void The_hidden_input_carries_the_name_and_the_formatted_value()
    {
        using var r = TestRenderer.Render(Root(defaultValue: 2.5, step: 0.5, name: "satisfaction"));
        var hidden = HiddenInput(r);

        Assert.Equal("input", hidden.Tag);
        Assert.Equal("text", hidden.GetAttribute("type"));
        Assert.Equal("satisfaction", hidden.GetAttribute("name"));
        Assert.Equal("2.5", hidden.GetProperty("value"));
        Assert.Equal("-1", hidden.GetAttribute("tabindex"));
        Assert.Equal("true", hidden.GetAttribute("aria-hidden"));
        Assert.False(hidden.HasAttribute("disabled"));
    }

    [Fact]
    public void A_custom_max_renders_that_many_items_and_clamps_the_display()
    {
        using var r = TestRenderer.Render(Root(defaultValue: 9, max: 3, name: null));
        var items = Items(r);

        Assert.Equal(3, items.Count);
        Assert.Equal("true", items[2].GetAttribute("aria-checked"));
        AssertFilled(items, 3);
        AssertTabStops(items, 2);
        Assert.Equal("3", HiddenInput(r).GetProperty("value"));
        Assert.False(HiddenInput(r).HasAttribute("name"));
    }

    [Fact]
    public void The_item_slot_receives_the_item_value()
    {
        var slot = new Slot<double>(v => Span(Text(((int)v).ToString())));
        using var r = TestRenderer.Render(Root(defaultValue: 1, item: slot));
        var items = Items(r);

        Assert.Equal(5, items.Count);
        for (var i = 0; i < items.Count; i++)
        {
            Assert.Equal((i + 1).ToString(), items[i].Text);
        }
    }

    [Fact]
    public void The_callers_attributes_land_on_the_root()
    {
        var root = Root();
        root.Attributes = [Attr("data-testid", "the-rating")];
        using var r = TestRenderer.Render(root);

        Assert.Equal("rating", r.Find("[data-testid=the-rating]").GetAttribute("data-slot"));
    }
}
