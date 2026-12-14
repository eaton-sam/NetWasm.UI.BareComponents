using NetWasm.UI;
using NetWasm.UI.BareComponents.Forms;
using NetWasm.UI.Reactive;
using NetWasm.UI.Testing;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents.Tests;

/// <summary>
/// Covers <see cref="SegmentedControl"/> and its items: single selection (a selected item
/// cannot be cleared), the radiogroup markup and item state (<c>role="radio"</c>,
/// <c>aria-checked</c>, <c>data-state</c>), the controlled/uncontrolled value triple (callback
/// only for user selections), roving tabindex (selected item else first enabled) with
/// arrow keys that move <em>and select</em> (wrap-around, Home/End, disabled skipped,
/// orientation), disabled state, reactive props, caller attributes and outside-root throwing.
/// </summary>
public class SegmentedControlTests
{
    private static SegmentedControlItem MakeItem(string value, string text, bool disabled = false) => new()
    {
        Value = value,
        Disabled = disabled,
        ChildContent = new Slot(() => Text(text)),
    };

    private static SegmentedControl Root(Content[] items, Signal<string?>? value = null,
        string? defaultValue = null, Action<string?>? onValueChange = null, bool disabled = false,
        string orientation = "horizontal") => new()
    {
        Value = value,
        DefaultValue = defaultValue,
        OnValueChange = onValueChange,
        Disabled = disabled,
        Orientation = orientation,
        ChildContent = new Slot(() => items),
    };

    private static SegmentedControl StandardRoot(Action<string?>? onValueChange = null,
        string? defaultValue = null) =>
        Root(new Content[]
        {
            MakeItem("left", "Left"), MakeItem("center", "Center"), MakeItem("right", "Right"),
        }, defaultValue: defaultValue, onValueChange: onValueChange);

    private static void AssertSelected(TestElement item, bool selected)
    {
        Assert.Equal(selected ? "true" : "false", item.GetAttribute("aria-checked"));
        Assert.Equal(selected ? "active" : "inactive", item.GetAttribute("data-state"));
        Assert.Equal(selected, item.HasAttribute("data-checked"));
    }

    [Fact]
    public void Renders_the_radiogroup_and_its_items_with_the_default_value_selected()
    {
        using var r = TestRenderer.Render(StandardRoot(defaultValue: "center"));

        var group = r.Find("[data-slot=segmented-control]");
        Assert.Equal("div", group.Tag);
        Assert.Equal("radiogroup", group.GetAttribute("role"));
        Assert.Equal("horizontal", group.GetAttribute("aria-orientation"));
        Assert.Equal("horizontal", group.GetAttribute("data-orientation"));
        Assert.False(group.HasAttribute("data-disabled"));

        var items = r.FindAll("button");
        Assert.Equal(3, items.Count);
        Assert.Equal("Left", items[0].Text);
        foreach (var item in items)
        {
            Assert.Equal("button", item.GetAttribute("type"));
            Assert.Equal("radio", item.GetAttribute("role"));
            Assert.Equal("segmented-control-item", item.GetAttribute("data-slot"));
            Assert.Equal("horizontal", item.GetAttribute("data-orientation"));
        }

        Assert.Equal("left", items[0].GetAttribute("data-slot-value"));
        Assert.Equal("center", items[1].GetAttribute("data-slot-value"));
        Assert.Equal("right", items[2].GetAttribute("data-slot-value"));

        AssertSelected(items[0], false);
        AssertSelected(items[1], true);
        AssertSelected(items[2], false);
    }

    [Fact]
    public void Clicks_select_exclusively_and_reclicking_the_selected_item_changes_nothing()
    {
        var changes = new List<string?>();
        using var r = TestRenderer.Render(StandardRoot(onValueChange: changes.Add, defaultValue: "left"));
        var items = r.FindAll("button");
        Assert.Empty(changes);

        r.Click(items[1]);
        Assert.Single(changes);
        Assert.Equal("center", changes[0]);
        AssertSelected(items[0], false);
        AssertSelected(items[1], true);
        AssertSelected(items[2], false);

        // Unlike ToggleGroup's single mode, the selection cannot be cleared by re-clicking.
        r.Click(items[1]);
        Assert.Single(changes);
        AssertSelected(items[1], true);

        r.Click(items[2]);
        Assert.Equal(2, changes.Count);
        Assert.Equal("right", changes[1]);
        AssertSelected(items[2], true);
    }

    [Fact]
    public void Controlled_value_is_owned_by_the_caller()
    {
        var value = new Signal<string?>(null);
        var changes = new List<string?>();
        var writeBack = false;
        using var r = TestRenderer.Render(Root(new Content[]
        {
            MakeItem("left", "Left"), MakeItem("center", "Center"), MakeItem("right", "Right"),
        }, value: value,
            onValueChange: v =>
            {
                changes.Add(v);
                if (writeBack) value.Value = v;
            }));
        var items = r.FindAll("button");
        foreach (var item in items) AssertSelected(item, false);
        Assert.Equal("0", items[0].GetAttribute("tabindex"));

        // Rejected selection: callback fires, the caller's value and rendering stay.
        r.Click(items[1]);
        Assert.Single(changes);
        Assert.Equal("center", changes[0]);
        Assert.Null(value.Peek());
        foreach (var item in items) AssertSelected(item, false);

        // The caller writing the signal is not a user selection: no callback, and the tab
        // stop follows the selected item.
        value.Value = "right";
        Assert.Single(changes);
        AssertSelected(items[2], true);
        Assert.Equal("0", items[2].GetAttribute("tabindex"));
        Assert.Equal("-1", items[0].GetAttribute("tabindex"));

        writeBack = true;
        r.Click(items[0]);
        Assert.Equal("left", value.Peek());
        AssertSelected(items[0], true);
    }

    [Fact]
    public void Arrows_move_and_select_with_wrap_around_in_a_horizontal_control()
    {
        var changes = new List<string?>();
        using var r = TestRenderer.Render(StandardRoot(onValueChange: changes.Add));
        var items = r.FindAll("button");

        Assert.Equal("0", items[0].GetAttribute("tabindex"));
        Assert.Equal("-1", items[1].GetAttribute("tabindex"));
        Assert.Equal("-1", items[2].GetAttribute("tabindex"));

        r.Focus(items[0]);
        TestKit.Press(r, items[0], "ArrowRight");
        TestKit.AssertFocused(r, items[1]);
        AssertSelected(items[1], true);
        Assert.Equal("0", items[1].GetAttribute("tabindex"));

        TestKit.Press(r, items[1], "ArrowRight");
        TestKit.AssertFocused(r, items[2]);
        AssertSelected(items[2], true);

        // Arrows wrap around and keep selecting.
        TestKit.Press(r, items[2], "ArrowRight");
        TestKit.AssertFocused(r, items[0]);
        AssertSelected(items[0], true);
        TestKit.Press(r, items[0], "ArrowLeft");
        TestKit.AssertFocused(r, items[2]);
        AssertSelected(items[2], true);

        Assert.Equal(new string?[] { "center", "right", "left", "right" }, changes);

        // Vertical arrows do not navigate a horizontal control.
        TestKit.ArrowUp(r, items[2]);
        TestKit.AssertFocused(r, items[2]);
        TestKit.ArrowDown(r, items[2]);
        TestKit.AssertFocused(r, items[2]);
        Assert.Equal(4, changes.Count);

        // Home/End jump to the ends and select them.
        TestKit.Home(r, items[2]);
        TestKit.AssertFocused(r, items[0]);
        AssertSelected(items[0], true);
        TestKit.End(r, items[0]);
        TestKit.AssertFocused(r, items[2]);
        AssertSelected(items[2], true);
    }

    [Fact]
    public void Vertical_controls_use_up_and_down_arrows()
    {
        var changes = new List<string?>();
        using var r = TestRenderer.Render(Root(new Content[]
        {
            MakeItem("list", "List"), MakeItem("grid", "Grid"), MakeItem("board", "Board"),
        }, orientation: "vertical", onValueChange: changes.Add));
        var items = r.FindAll("button");

        Assert.Equal("vertical", r.Find("[data-slot=segmented-control]").GetAttribute("data-orientation"));
        foreach (var item in items)
        {
            Assert.Equal("vertical", item.GetAttribute("data-orientation"));
        }

        r.Focus(items[0]);
        TestKit.ArrowDown(r, items[0]);
        TestKit.AssertFocused(r, items[1]);
        AssertSelected(items[1], true);

        // Horizontal arrows do not navigate a vertical control.
        TestKit.Press(r, items[1], "ArrowRight");
        TestKit.AssertFocused(r, items[1]);
        TestKit.Press(r, items[1], "ArrowLeft");
        TestKit.AssertFocused(r, items[1]);

        TestKit.ArrowUp(r, items[1]);
        TestKit.AssertFocused(r, items[0]);
        AssertSelected(items[0], true);
        TestKit.ArrowUp(r, items[0]);
        TestKit.AssertFocused(r, items[2]);
        AssertSelected(items[2], true);

        TestKit.Home(r, items[2]);
        TestKit.AssertFocused(r, items[0]);
        AssertSelected(items[0], true);
        TestKit.End(r, items[0]);
        TestKit.AssertFocused(r, items[2]);
        AssertSelected(items[2], true);
        Assert.Equal(5, changes.Count);
    }

    [Fact]
    public void Disabled_items_are_skipped_by_arrows_home_and_end_and_cannot_be_selected()
    {
        var changes = new List<string?>();
        using var r = TestRenderer.Render(Root(new Content[]
        {
            MakeItem("a", "A"), MakeItem("b", "B", disabled: true), MakeItem("c", "C"),
        }, onValueChange: changes.Add));
        var items = r.FindAll("button");

        Assert.True(items[1].HasAttribute("disabled"));
        Assert.True(items[1].HasAttribute("data-disabled"));
        AssertSelected(items[1], false);

        r.Focus(items[0]);
        TestKit.Press(r, items[0], "ArrowRight");
        TestKit.AssertFocused(r, items[2]);
        AssertSelected(items[2], true);
        TestKit.Press(r, items[2], "ArrowLeft");
        TestKit.AssertFocused(r, items[0]);
        AssertSelected(items[0], true);

        TestKit.End(r, items[0]);
        TestKit.AssertFocused(r, items[2]);
        TestKit.Home(r, items[2]);
        TestKit.AssertFocused(r, items[0]);

        r.Click(items[1]);
        Assert.Equal(4, changes.Count);
        AssertSelected(items[1], false);
    }

    [Fact]
    public void The_first_item_disabled_gives_the_tab_stop_to_the_first_enabled_one()
    {
        using var r = TestRenderer.Render(Root(new Content[]
        {
            MakeItem("a", "A", disabled: true), MakeItem("b", "B"), MakeItem("c", "C"),
        }));
        var items = r.FindAll("button");

        Assert.Equal("-1", items[0].GetAttribute("tabindex"));
        Assert.Equal("0", items[1].GetAttribute("tabindex"));
        Assert.Equal("-1", items[2].GetAttribute("tabindex"));

        TestKit.Home(r, items[1]);
        TestKit.AssertFocused(r, items[1]);
        AssertSelected(items[1], true);
    }

    [Fact]
    public void End_skips_a_trailing_disabled_item()
    {
        using var r = TestRenderer.Render(Root(new Content[]
        {
            MakeItem("a", "A"), MakeItem("b", "B"), MakeItem("c", "C", disabled: true),
        }));
        var items = r.FindAll("button");

        r.Focus(items[0]);
        TestKit.End(r, items[0]);
        TestKit.AssertFocused(r, items[1]);
        AssertSelected(items[1], true);
        Assert.Equal("0", items[1].GetAttribute("tabindex"));

        TestKit.Press(r, items[1], "ArrowRight");
        TestKit.AssertFocused(r, items[0]);
        AssertSelected(items[0], true);
    }

    [Fact]
    public void Focusing_an_item_makes_it_the_tab_stop_while_nothing_is_selected()
    {
        using var r = TestRenderer.Render(StandardRoot());
        var items = r.FindAll("button");

        r.Focus(items[2]);
        Assert.Equal("0", items[2].GetAttribute("tabindex"));
        Assert.Equal("-1", items[0].GetAttribute("tabindex"));
        foreach (var item in items) AssertSelected(item, false);

        // Clicking selects and keeps the tab stop there.
        r.Click(items[1]);
        AssertSelected(items[1], true);
        Assert.Equal("0", items[1].GetAttribute("tabindex"));
        Assert.Equal("-1", items[2].GetAttribute("tabindex"));
    }

    [Fact]
    public void A_disabled_control_disables_every_item_and_blocks_selection_and_moves()
    {
        var changes = new List<string?>();
        using var r = TestRenderer.Render(Root(new Content[]
        {
            MakeItem("a", "A"), MakeItem("b", "B"),
        }, onValueChange: changes.Add, disabled: true));
        var items = r.FindAll("button");

        Assert.True(r.Find("[data-slot=segmented-control]").HasAttribute("data-disabled"));
        foreach (var item in items)
        {
            Assert.True(item.HasAttribute("disabled"));
            Assert.True(item.HasAttribute("data-disabled"));
        }

        r.Click(items[0]);
        Assert.Empty(changes);

        r.Focus(items[0]);
        TestKit.Press(r, items[0], "ArrowRight");
        TestKit.AssertFocused(r, items[0]);
        AssertSelected(items[0], false);
    }

    [Fact]
    public void Disabled_follows_its_signal()
    {
        var disabled = new Signal<bool>(false);
        var root = StandardRoot();
        root.Disabled = disabled;
        using var r = TestRenderer.Render(root);
        var items = r.FindAll("button");
        Assert.False(items[0].HasAttribute("disabled"));

        disabled.Value = true;
        Assert.True(r.Find("[data-slot=segmented-control]").HasAttribute("data-disabled"));
        Assert.True(items[0].HasAttribute("disabled"));
        Assert.True(items[0].HasAttribute("data-disabled"));

        disabled.Value = false;
        Assert.False(items[0].HasAttribute("disabled"));
        Assert.False(r.Find("[data-slot=segmented-control]").HasAttribute("data-disabled"));
    }

    [Fact]
    public void The_callers_attributes_land_on_the_control_and_the_items()
    {
        var item = MakeItem("a", "A");
        item.Attributes = [Attr("data-testid", "the-item")];
        var root = Root(new Content[] { item, MakeItem("b", "B") });
        root.Attributes = [Attr("data-testid", "the-control")];

        using var r = TestRenderer.Render(root);

        Assert.Equal("segmented-control", r.Find("[data-testid=the-control]").GetAttribute("data-slot"));
        var itemEl = r.Find("[data-testid=the-item]");
        Assert.Equal("segmented-control-item", itemEl.GetAttribute("data-slot"));
        Assert.Equal("a", itemEl.GetAttribute("data-slot-value"));
    }

    [Fact]
    public void An_item_outside_a_control_throws_the_context_error()
    {
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(MakeItem("a", "A")));
    }
}
