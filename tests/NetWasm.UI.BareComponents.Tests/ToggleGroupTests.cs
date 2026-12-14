using NetWasm.UI;
using NetWasm.UI.BareComponents.Forms;
using NetWasm.UI.Reactive;
using NetWasm.UI.Testing;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents.Tests;

/// <summary>
/// Covers <see cref="ToggleGroup"/> and its items: single vs multiple selection value lists,
/// the controlled/uncontrolled value triple (callback only for user toggles), the group
/// owning a <see cref="ToggleButton"/> placed inside it, roving tabindex (one tab stop,
/// arrows/Home/End moving focus and the tab stop, disabled items skipped, orientation),
/// disabled state, reactive values and caller attributes.
/// </summary>
public class ToggleGroupTests
{
    private static ToggleGroupItem MakeItem(string value, string text, bool disabled = false) => new()
    {
        Value = value,
        Disabled = disabled,
        ChildContent = new Slot(() => Text(text)),
    };

    private static ToggleButton MakeButton(string value, string text, bool defaultPressed = false,
        Action<bool>? onPressedChange = null, bool disabled = false) => new()
    {
        Value = value,
        DefaultPressed = defaultPressed,
        OnPressedChange = onPressedChange,
        Disabled = disabled,
        ChildContent = new Slot(() => Text(text)),
    };

    private static ToggleGroup Root(Content[] items, bool multiple = false,
        Signal<IReadOnlyList<string>>? value = null, IReadOnlyList<string>? defaultValue = null,
        Action<IReadOnlyList<string>>? onValueChange = null, bool disabled = false,
        string orientation = "horizontal") => new()
    {
        Multiple = multiple,
        Value = value,
        DefaultValue = defaultValue,
        OnValueChange = onValueChange,
        Disabled = disabled,
        Orientation = orientation,
        ChildContent = new Slot(() => items),
    };

    private static ToggleGroup StandardRoot(Action<IReadOnlyList<string>>? onValueChange = null,
        IReadOnlyList<string>? defaultValue = null, bool multiple = false) =>
        Root(new Content[] { MakeItem("left", "Left"), MakeItem("center", "Center"), MakeItem("right", "Right") },
            multiple: multiple, defaultValue: defaultValue, onValueChange: onValueChange);

    private static void AssertPressed(TestElement button, bool pressed)
    {
        Assert.Equal(pressed ? "true" : "false", button.GetAttribute("aria-pressed"));
        Assert.Equal(pressed, button.HasAttribute("data-pressed"));
    }

    [Fact]
    public void Renders_the_group_and_its_items_with_the_default_value_pressed()
    {
        using var r = TestRenderer.Render(StandardRoot(defaultValue: new[] { "center" }));

        var group = r.Find("[data-slot=toggle-group]");
        Assert.Equal("div", group.Tag);
        Assert.Equal("group", group.GetAttribute("role"));
        Assert.Equal("horizontal", group.GetAttribute("data-orientation"));
        Assert.False(group.HasAttribute("data-disabled"));

        var items = r.FindAll("button");
        Assert.Equal(3, items.Count);
        Assert.Equal("Left", items[0].Text);
        foreach (var item in items)
        {
            Assert.Equal("button", item.GetAttribute("type"));
            Assert.Equal("toggle-group-item", item.GetAttribute("data-slot"));
            Assert.Equal("horizontal", item.GetAttribute("data-orientation"));
        }

        Assert.Equal("left", items[0].GetAttribute("data-slot-value"));
        Assert.Equal("center", items[1].GetAttribute("data-slot-value"));
        Assert.Equal("right", items[2].GetAttribute("data-slot-value"));

        AssertPressed(items[0], false);
        AssertPressed(items[1], true);
        AssertPressed(items[2], false);
    }

    [Fact]
    public void Single_mode_clicks_select_exclusively_and_again_to_clear()
    {
        var changes = new List<IReadOnlyList<string>>();
        using var r = TestRenderer.Render(StandardRoot(onValueChange: changes.Add, defaultValue: new[] { "left" }));
        var items = r.FindAll("button");
        Assert.Empty(changes);

        r.Click(items[1]);
        Assert.Single(changes);
        Assert.Equal(new[] { "center" }, changes[0]);
        AssertPressed(items[0], false);
        AssertPressed(items[1], true);
        AssertPressed(items[2], false);

        // Clicking the pressed item clears the selection (empty is allowed).
        r.Click(items[1]);
        Assert.Equal(2, changes.Count);
        Assert.Empty(changes[1]);
        AssertPressed(items[1], false);

        // The previously reported list is a snapshot: later toggles do not mutate it.
        r.Click(items[2]);
        Assert.Equal(new[] { "right" }, changes[2]);
        Assert.Empty(changes[1]);
    }

    [Fact]
    public void Multiple_mode_accumulates_and_removes_values_keeping_the_order()
    {
        var changes = new List<IReadOnlyList<string>>();
        using var r = TestRenderer.Render(StandardRoot(onValueChange: changes.Add, multiple: true));
        var items = r.FindAll("button");

        r.Click(items[2]);
        Assert.Equal(new[] { "right" }, changes[0]);
        r.Click(items[0]);
        Assert.Equal(new[] { "right", "left" }, changes[1]);
        AssertPressed(items[0], true);
        AssertPressed(items[1], false);
        AssertPressed(items[2], true);

        r.Click(items[2]);
        Assert.Equal(new[] { "left" }, changes[2]);
        AssertPressed(items[0], true);
        AssertPressed(items[2], false);
    }

    [Fact]
    public void Controlled_value_is_owned_by_the_caller()
    {
        var values = new Signal<IReadOnlyList<string>>(new[] { "left" });
        var changes = new List<IReadOnlyList<string>>();
        var writeBack = false;
        using var r = TestRenderer.Render(Root(
            new Content[] { MakeItem("left", "Left"), MakeItem("center", "Center"), MakeItem("right", "Right") },
            value: values,
            onValueChange: v =>
            {
                changes.Add(v);
                if (writeBack) values.Value = v;
            }));
        var items = r.FindAll("button");
        AssertPressed(items[0], true);

        // Rejected toggle: callback fires, the caller's list and rendering stay.
        r.Click(items[1]);
        Assert.Single(changes);
        Assert.Equal(new[] { "center" }, changes[0]);
        Assert.Equal(new[] { "left" }, values.Peek());
        AssertPressed(items[0], true);
        AssertPressed(items[1], false);

        // The caller writing the signal is not a user toggle: no callback.
        values.Value = new[] { "right" };
        Assert.Single(changes);
        AssertPressed(items[0], false);
        AssertPressed(items[2], true);

        writeBack = true;
        r.Click(items[0]);
        Assert.Equal(new[] { "left" }, values.Peek());
        AssertPressed(items[0], true);
    }

    [Fact]
    public void A_ToggleButton_inside_the_group_is_owned_by_the_group()
    {
        var ownChanges = new List<bool>();
        var groupChanges = new List<IReadOnlyList<string>>();
        using var r = TestRenderer.Render(Root(new Content[]
        {
            MakeButton("bold", "Bold", defaultPressed: true, onPressedChange: ownChanges.Add),
            MakeButton("italic", "Italic"),
        }, onValueChange: groupChanges.Add));
        var items = r.FindAll("button");

        // The group's (empty) value wins over the button's own DefaultPressed.
        AssertPressed(items[0], false);
        Assert.Equal("toggle-button", items[0].GetAttribute("data-slot"));
        Assert.Equal("bold", items[0].GetAttribute("data-slot-value"));

        r.Click(items[0]);
        Assert.Empty(ownChanges);
        Assert.Single(groupChanges);
        Assert.Equal(new[] { "bold" }, groupChanges[0]);
        AssertPressed(items[0], true);
    }

    [Fact]
    public void Roving_tabindex_starts_on_the_first_enabled_item_and_arrows_move_focus_and_the_tab_stop()
    {
        using var r = TestRenderer.Render(StandardRoot());
        var items = r.FindAll("button");

        Assert.Equal("0", items[0].GetAttribute("tabindex"));
        Assert.Equal("-1", items[1].GetAttribute("tabindex"));
        Assert.Equal("-1", items[2].GetAttribute("tabindex"));

        r.Focus(items[0]);
        TestKit.Press(r, items[0], "ArrowRight");
        TestKit.AssertFocused(r, items[1]);
        Assert.Equal("-1", items[0].GetAttribute("tabindex"));
        Assert.Equal("0", items[1].GetAttribute("tabindex"));
        Assert.Equal("-1", items[2].GetAttribute("tabindex"));

        TestKit.Press(r, items[1], "ArrowRight");
        TestKit.AssertFocused(r, items[2]);

        // Arrows wrap around.
        TestKit.Press(r, items[2], "ArrowRight");
        TestKit.AssertFocused(r, items[0]);
        TestKit.Press(r, items[0], "ArrowLeft");
        TestKit.AssertFocused(r, items[2]);

        // The vertical arrows do not navigate a horizontal group.
        TestKit.Press(r, items[2], "ArrowUp");
        TestKit.AssertFocused(r, items[2]);
        TestKit.Press(r, items[2], "ArrowDown");
        TestKit.AssertFocused(r, items[2]);

        // Home/End move to the first/last item.
        TestKit.Home(r, items[2]);
        TestKit.AssertFocused(r, items[0]);
        Assert.Equal("0", items[0].GetAttribute("tabindex"));
        TestKit.End(r, items[0]);
        TestKit.AssertFocused(r, items[2]);
        Assert.Equal("0", items[2].GetAttribute("tabindex"));

        // Arrow/Home/End never change the selection.
        foreach (var item in items) AssertPressed(item, false);
    }

    [Fact]
    public void Vertical_groups_use_up_and_down_arrows()
    {
        using var r = TestRenderer.Render(Root(
            new Content[] { MakeItem("a", "A"), MakeItem("b", "B"), MakeItem("c", "C") },
            orientation: "vertical"));
        var items = r.FindAll("button");

        Assert.Equal("vertical", r.Find("[data-slot=toggle-group]").GetAttribute("data-orientation"));
        foreach (var item in items)
        {
            Assert.Equal("vertical", item.GetAttribute("data-orientation"));
        }

        r.Focus(items[0]);
        TestKit.ArrowDown(r, items[0]);
        TestKit.AssertFocused(r, items[1]);

        // Horizontal arrows do not navigate a vertical group.
        TestKit.Press(r, items[1], "ArrowRight");
        TestKit.AssertFocused(r, items[1]);
        TestKit.Press(r, items[1], "ArrowLeft");
        TestKit.AssertFocused(r, items[1]);

        TestKit.ArrowUp(r, items[1]);
        TestKit.AssertFocused(r, items[0]);
        TestKit.ArrowUp(r, items[0]);
        TestKit.AssertFocused(r, items[2]);

        TestKit.Home(r, items[2]);
        TestKit.AssertFocused(r, items[0]);
        TestKit.End(r, items[0]);
        TestKit.AssertFocused(r, items[2]);
    }

    [Fact]
    public void Disabled_items_are_skipped_by_arrows_home_and_end_and_cannot_be_toggled()
    {
        var changes = new List<IReadOnlyList<string>>();
        using var r = TestRenderer.Render(Root(new Content[]
        {
            MakeItem("a", "A"), MakeItem("b", "B", disabled: true), MakeItem("c", "C"),
        }, onValueChange: changes.Add));
        var items = r.FindAll("button");

        Assert.True(items[1].HasAttribute("disabled"));
        Assert.True(items[1].HasAttribute("data-disabled"));
        Assert.False(items[1].HasAttribute("data-pressed"));

        r.Focus(items[0]);
        TestKit.Press(r, items[0], "ArrowRight");
        TestKit.AssertFocused(r, items[2]);
        TestKit.Press(r, items[2], "ArrowLeft");
        TestKit.AssertFocused(r, items[0]);

        TestKit.End(r, items[0]);
        TestKit.AssertFocused(r, items[2]);
        TestKit.Home(r, items[2]);
        TestKit.AssertFocused(r, items[0]);

        r.Click(items[1]);
        Assert.Empty(changes);
        AssertPressed(items[1], false);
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
        Assert.Equal("0", items[1].GetAttribute("tabindex"));

        // And wrapping past the disabled tail with ArrowRight lands back on the first item.
        TestKit.Press(r, items[1], "ArrowRight");
        TestKit.AssertFocused(r, items[0]);
    }

    [Fact]
    public void Focusing_and_clicking_an_item_make_it_the_tab_stop()
    {
        var changes = new List<IReadOnlyList<string>>();
        using var r = TestRenderer.Render(StandardRoot(onValueChange: changes.Add));
        var items = r.FindAll("button");

        r.Focus(items[2]);
        Assert.Equal("0", items[2].GetAttribute("tabindex"));
        Assert.Equal("-1", items[0].GetAttribute("tabindex"));

        r.Click(items[1]);
        Assert.Equal("0", items[1].GetAttribute("tabindex"));
        Assert.Equal("-1", items[2].GetAttribute("tabindex"));
        AssertPressed(items[1], true);
    }

    [Fact]
    public void A_disabled_group_disables_every_item_and_blocks_toggles_and_moves()
    {
        var changes = new List<IReadOnlyList<string>>();
        var disabledGroup = Root(
            new Content[] { MakeItem("a", "A"), MakeItem("b", "B") },
            onValueChange: changes.Add, disabled: true);
        using var r = TestRenderer.Render(disabledGroup);
        var items = r.FindAll("button");

        Assert.True(r.Find("[data-slot=toggle-group]").HasAttribute("data-disabled"));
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
    }

    [Fact]
    public void Flags_follow_their_signals()
    {
        var disabled = new Signal<bool>(false);
        var root = StandardRoot();
        root.Disabled = disabled;
        using var r = TestRenderer.Render(root);
        var items = r.FindAll("button");
        Assert.False(items[0].HasAttribute("disabled"));

        disabled.Value = true;
        Assert.True(r.Find("[data-slot=toggle-group]").HasAttribute("data-disabled"));
        Assert.True(items[0].HasAttribute("disabled"));
        Assert.True(items[0].HasAttribute("data-disabled"));

        disabled.Value = false;
        Assert.False(items[0].HasAttribute("disabled"));
        Assert.False(r.Find("[data-slot=toggle-group]").HasAttribute("data-disabled"));
    }

    [Fact]
    public void The_callers_attributes_land_on_the_group_and_the_items()
    {
        var item = MakeItem("a", "A");
        item.Attributes = [Attr("data-testid", "the-item")];
        var root = Root(new Content[] { item, MakeItem("b", "B") });
        root.Attributes = [Attr("data-testid", "the-group")];

        using var r = TestRenderer.Render(root);

        Assert.Equal("toggle-group", r.Find("[data-testid=the-group]").GetAttribute("data-slot"));
        var itemEl = r.Find("[data-testid=the-item]");
        Assert.Equal("toggle-group-item", itemEl.GetAttribute("data-slot"));
        Assert.Equal("a", itemEl.GetAttribute("data-slot-value"));
    }

    [Fact]
    public void A_ToggleGroupItem_outside_a_group_throws_but_a_ToggleButton_does_not()
    {
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(MakeItem("a", "A")));

        using var r = TestRenderer.Render(MakeButton("a", "A"));
        Assert.Equal("a", r.Find("button").GetAttribute("data-slot-value"));
    }
}
