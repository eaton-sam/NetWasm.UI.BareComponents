using NetWasm.UI;
using NetWasm.UI.BareComponents.Forms;
using NetWasm.UI.Reactive;
using NetWasm.UI.Testing;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents.Tests;

/// <summary>
/// Covers <see cref="RadioGroup"/> and its parts: markup and ids derived from the item id,
/// checked/indicator/dataset state, the controlled/uncontrolled value triple (callback only
/// for user selections, through the native input change, the control click and the control's
/// Space; Space on the native input itself relies on the browser's native change, with no
/// keydown handler, so it selects exactly once), the
/// roving tabindex (checked item else first enabled) and the orientation-aware arrow keys
/// that move <em>and select</em> (wrap-around, Home/End, disabled skipped), disabled/required
/// state, name, reactive props, caller attributes and outside-root throwing.
/// </summary>
public class RadioGroupTests
{
    private static RadioGroupItemControl MakeControl() => new()
    {
        ChildContent = new Slot(() => new Content[]
        {
            new RadioGroupItemIndicator(),
        }),
    };

    private static RadioGroupItem MakeItem(string value, string? id = null, bool disabled = false) => new()
    {
        Id = id ?? ("pet-" + value),
        Value = value,
        Disabled = disabled,
        ChildContent = new Slot(() => new Content[]
        {
            new RadioGroupItemInput(),
            MakeControl(),
            new RadioGroupItemLabel { ChildContent = new Slot(() => Text(value)) },
        }),
    };

    private static RadioGroup Root(Content[] parts, Signal<string?>? value = null,
        string? defaultValue = null, Action<string?>? onValueChange = null,
        bool disabled = false, bool required = false, string orientation = "vertical",
        string? name = "pet", string? id = "pets") => new()
    {
        Id = id,
        Value = value,
        DefaultValue = defaultValue,
        OnValueChange = onValueChange,
        Disabled = disabled,
        Required = required,
        Orientation = orientation,
        Name = name,
        ChildContent = new Slot(() => parts),
    };

    private static Content[] Pets() => new Content[]
    {
        MakeItem("dogs"), MakeItem("cats"), MakeItem("dragons"),
    };

    // TestRenderer.Click cannot carry the browser's radio activation, so selecting through
    // the native input is dispatched as the change event the browser fires (as in
    // CheckboxTests); clicking a label activates its input the same way in a browser.
    private static void ChangeRadio(TestRenderer r, TestElement input) =>
        r.Dispatch(input, new DomEvent("change", isChecked: true));

    private static void AssertCheckedRadio(TestElement input, bool expected) =>
        Assert.Equal<object>(expected, input.GetProperty("checked"));

    private static void AssertTabStops(IReadOnlyList<TestElement> inputs, int tabStopIndex)
    {
        for (var i = 0; i < inputs.Count; i++)
        {
            Assert.Equal(i == tabStopIndex ? "0" : "-1", inputs[i].GetAttribute("tabindex"));
        }
    }

    [Fact]
    public void Renders_the_radiogroup_items_and_their_parts_with_wired_ids()
    {
        var parts = new Content[]
        {
            new RadioGroupLabel { ChildContent = new Slot(() => Text("Favorite Pet")) },
            MakeItem("dogs", id: "pet-dogs"),
            MakeItem("cats"),
            new RadioGroupDescription { ChildContent = new Slot(() => Text("Be honest")) },
        };
        using var r = TestRenderer.Render(Root(parts, defaultValue: "cats"));

        var group = r.Find("[data-slot=radio-group]");
        Assert.Equal("div", group.Tag);
        Assert.Equal("radiogroup", group.GetAttribute("role"));
        Assert.Equal("vertical", group.GetAttribute("aria-orientation"));
        Assert.Equal("vertical", group.GetAttribute("data-orientation"));
        Assert.Equal("pets", group.GetAttribute("id"));
        Assert.Equal("pets-label", group.GetAttribute("aria-labelledby"));
        Assert.Equal("pets-description", group.GetAttribute("aria-describedby"));
        Assert.False(group.HasAttribute("aria-disabled"));
        Assert.False(group.HasAttribute("data-disabled"));
        Assert.False(group.HasAttribute("aria-required"));

        var items = r.FindAll("[data-slot=radio-group-item]");
        Assert.Equal(2, items.Count);
        Assert.Equal("pet-dogs", items[0].GetAttribute("id"));
        Assert.Equal("dogs", items[0].GetAttribute("data-slot-value"));
        Assert.Equal("group", items[0].GetAttribute("role"));
        Assert.True(items[1].HasAttribute("data-checked"));
        Assert.False(items[0].HasAttribute("data-checked"));

        var inputs = r.FindAll("input");
        Assert.Equal("pet-dogs-input", inputs[0].GetAttribute("id"));
        Assert.Equal("radio", inputs[0].GetAttribute("type"));
        Assert.Equal("pet", inputs[0].GetAttribute("name"));
        Assert.Equal("dogs", inputs[0].GetAttribute("value"));
        AssertCheckedRadio(inputs[0], false);
        AssertCheckedRadio(inputs[1], true);
        // Visibility policy: the input IS the widget and stays visible by default
        // (no hiding style from the library; consumers hide it with their own CSS).
        Assert.False(inputs[0].HasAttribute("style"));
        Assert.Equal("pet-dogs-label", inputs[0].GetAttribute("aria-labelledby"));
        Assert.Equal("pets-description", inputs[0].GetAttribute("aria-describedby"));

        var controls = r.FindAll("[data-slot=radio-group-item-control]");
        Assert.Equal("pet-dogs-control", controls[0].GetAttribute("id"));

        var labels = r.FindAll("label[data-slot=radio-group-item-label]");
        Assert.Equal("pet-dogs-label", labels[0].GetAttribute("id"));
        Assert.Equal("pet-dogs-input", labels[0].GetAttribute("for"));
        Assert.Equal("dogs", labels[0].Text);

        // The indicator (inside the cats control) renders only while cats is selected.
        var indicators = r.FindAll("[data-slot=radio-group-item-indicator]");
        Assert.Single(indicators);
        Assert.Equal("pet-cats-indicator", indicators[0].GetAttribute("id"));
        Assert.True(indicators[0].HasAttribute("data-checked"));
    }

    [Fact]
    public void Selecting_through_the_input_change_updates_value_checked_state_and_indicator()
    {
        var changes = new List<string?>();
        using var r = TestRenderer.Render(Root(Pets(), defaultValue: "cats", onValueChange: changes.Add));
        var inputs = r.FindAll("input");
        Assert.Empty(changes);

        ChangeRadio(r, inputs[2]);
        Assert.Single(changes);
        Assert.Equal("dragons", changes[0]);
        AssertCheckedRadio(inputs[0], false);
        AssertCheckedRadio(inputs[1], false);
        AssertCheckedRadio(inputs[2], true);
        Assert.True(inputs[2].HasAttribute("data-checked"));
        Assert.True(r.FindAll("[data-slot=radio-group-item]")[2].HasAttribute("data-checked"));
        Assert.False(r.FindAll("[data-slot=radio-group-item]")[1].HasAttribute("data-checked"));
        Assert.Single(r.FindAll("[data-slot=radio-group-item-indicator]"));
        Assert.Equal("pet-dragons-indicator",
            r.Find("[data-slot=radio-group-item-indicator]").GetAttribute("id"));

        // Re-selecting the checked input is not a change.
        ChangeRadio(r, inputs[2]);
        Assert.Single(changes);
    }

    [Fact]
    public void The_control_click_and_space_select_and_focus_the_input()
    {
        var changes = new List<string?>();
        using var r = TestRenderer.Render(Root(Pets(), onValueChange: changes.Add));
        var inputs = r.FindAll("input");
        var controls = r.FindAll("[data-slot=radio-group-item-control]");

        r.Click(controls[2]);
        Assert.Single(changes);
        Assert.Equal("dragons", changes[0]);
        AssertCheckedRadio(inputs[2], true);
        TestKit.AssertFocused(r, inputs[2]);

        TestKit.Space(r, controls[0]);
        Assert.Equal(2, changes.Count);
        Assert.Equal("dogs", changes[1]);
        AssertCheckedRadio(inputs[0], true);
        TestKit.AssertFocused(r, inputs[0]);

        // Space on the focused native input has no keydown handler of its own: the
        // browser's native activation fires change (dispatched here as ChangeRadio),
        // which selects exactly once.
        r.Focus(inputs[1]);
        TestKit.Space(r, inputs[1]);
        Assert.Equal(2, changes.Count);
        ChangeRadio(r, inputs[1]);
        Assert.Equal(3, changes.Count);
        Assert.Equal("cats", changes[2]);
        AssertCheckedRadio(inputs[1], true);
    }

    [Fact]
    public void Controlled_value_is_owned_by_the_caller()
    {
        var value = new Signal<string?>(null);
        var changes = new List<string?>();
        var writeBack = false;
        using var r = TestRenderer.Render(Root(Pets(), value: value,
            onValueChange: v =>
            {
                changes.Add(v);
                if (writeBack) value.Value = v;
            }));
        var inputs = r.FindAll("input");
        foreach (var input in inputs) AssertCheckedRadio(input, false);

        // Rejected selection: callback fires, the caller's value and rendering stay (the
        // input's flip is re-synced away).
        ChangeRadio(r, inputs[2]);
        Assert.Single(changes);
        Assert.Equal("dragons", changes[0]);
        Assert.Null(value.Peek());
        AssertCheckedRadio(inputs[2], false);

        // The caller writing the signal is not a user selection: no callback, display follows.
        value.Value = "cats";
        Assert.Single(changes);
        AssertCheckedRadio(inputs[1], true);
        AssertTabStops(inputs, 1);

        writeBack = true;
        ChangeRadio(r, inputs[0]);
        Assert.Equal("dogs", value.Peek());
        AssertCheckedRadio(inputs[0], true);
    }

    [Fact]
    public void The_tab_stop_is_the_checked_item_else_the_first_enabled()
    {
        using (var r = TestRenderer.Render(Root(Pets())))
        {
            AssertTabStops(r.FindAll("input"), 0);
        }

        using (var r = TestRenderer.Render(Root(Pets(), defaultValue: "dragons")))
        {
            AssertTabStops(r.FindAll("input"), 2);
        }

        var parts = new Content[] { MakeItem("dogs", disabled: true), MakeItem("cats"), MakeItem("dragons") };
        using (var r = TestRenderer.Render(Root(parts)))
        {
            AssertTabStops(r.FindAll("input"), 1);
        }
    }

    [Fact]
    public void Vertical_arrows_move_and_select_with_wrap_around()
    {
        var changes = new List<string?>();
        using var r = TestRenderer.Render(Root(Pets(), onValueChange: changes.Add));
        var inputs = r.FindAll("input");

        r.Focus(inputs[0]);
        TestKit.ArrowDown(r, inputs[0]);
        TestKit.AssertFocused(r, inputs[1]);
        AssertCheckedRadio(inputs[1], true);
        AssertTabStops(inputs, 1);

        TestKit.ArrowDown(r, inputs[1]);
        TestKit.AssertFocused(r, inputs[2]);
        AssertCheckedRadio(inputs[2], true);

        // Arrows wrap around in both directions.
        TestKit.ArrowDown(r, inputs[2]);
        TestKit.AssertFocused(r, inputs[0]);
        AssertCheckedRadio(inputs[0], true);
        TestKit.ArrowUp(r, inputs[0]);
        TestKit.AssertFocused(r, inputs[2]);
        AssertCheckedRadio(inputs[2], true);

        Assert.Equal(new string?[] { "cats", "dragons", "dogs", "dragons" }, changes);

        // Horizontal arrows do not navigate (or select in) a vertical group.
        TestKit.Press(r, inputs[2], "ArrowRight");
        TestKit.AssertFocused(r, inputs[2]);
        TestKit.Press(r, inputs[2], "ArrowLeft");
        TestKit.AssertFocused(r, inputs[2]);
        Assert.Equal(4, changes.Count);
    }

    [Fact]
    public void Horizontal_groups_use_left_and_right_arrows()
    {
        var changes = new List<string?>();
        using var r = TestRenderer.Render(Root(Pets(), orientation: "horizontal", onValueChange: changes.Add));
        var group = r.Find("[data-slot=radio-group]");
        Assert.Equal("horizontal", group.GetAttribute("aria-orientation"));
        Assert.Equal("horizontal", group.GetAttribute("data-orientation"));
        var inputs = r.FindAll("input");

        r.Focus(inputs[0]);
        TestKit.Press(r, inputs[0], "ArrowRight");
        TestKit.AssertFocused(r, inputs[1]);
        AssertCheckedRadio(inputs[1], true);

        TestKit.Press(r, inputs[1], "ArrowLeft");
        TestKit.AssertFocused(r, inputs[0]);
        AssertCheckedRadio(inputs[0], true);

        // Vertical arrows do not navigate a horizontal group.
        TestKit.ArrowDown(r, inputs[0]);
        TestKit.AssertFocused(r, inputs[0]);
        TestKit.ArrowUp(r, inputs[0]);
        TestKit.AssertFocused(r, inputs[0]);
        Assert.Equal(2, changes.Count);
    }

    [Fact]
    public void Home_and_End_go_to_the_first_and_last_enabled_item_and_select()
    {
        var changes = new List<string?>();
        var parts = new Content[]
        {
            MakeItem("dogs"), MakeItem("cats"), MakeItem("dragons", disabled: true),
        };
        using var r = TestRenderer.Render(Root(parts, defaultValue: "dogs", onValueChange: changes.Add));
        var inputs = r.FindAll("input");

        r.Focus(inputs[0]);
        TestKit.End(r, inputs[0]);
        // End skips the trailing disabled item.
        TestKit.AssertFocused(r, inputs[1]);
        AssertCheckedRadio(inputs[1], true);

        TestKit.Home(r, inputs[1]);
        TestKit.AssertFocused(r, inputs[0]);
        AssertCheckedRadio(inputs[0], true);
        Assert.Equal(new string?[] { "cats", "dogs" }, changes);
    }

    [Fact]
    public void Disabled_items_are_skipped_by_arrows_and_cannot_be_selected()
    {
        var changes = new List<string?>();
        var parts = new Content[]
        {
            MakeItem("dogs"), MakeItem("cats", disabled: true), MakeItem("dragons"),
        };
        using var r = TestRenderer.Render(Root(parts, onValueChange: changes.Add));
        var inputs = r.FindAll("input");
        var controls = r.FindAll("[data-slot=radio-group-item-control]");

        Assert.True(inputs[1].HasAttribute("disabled"));
        Assert.True(inputs[1].HasAttribute("data-disabled"));
        Assert.True(r.FindAll("[data-slot=radio-group-item]")[1].HasAttribute("data-disabled"));

        r.Focus(inputs[0]);
        TestKit.ArrowDown(r, inputs[0]);
        TestKit.AssertFocused(r, inputs[2]);
        AssertCheckedRadio(inputs[2], true);

        TestKit.ArrowDown(r, inputs[2]);
        TestKit.AssertFocused(r, inputs[0]);

        ChangeRadio(r, inputs[1]);
        r.Click(controls[1]);
        TestKit.Space(r, controls[1]);
        Assert.Equal(2, changes.Count);
        AssertCheckedRadio(inputs[1], false);
    }

    [Fact]
    public void A_disabled_group_disables_every_input_blocks_selection_and_arrows()
    {
        var changes = new List<string?>();
        using var r = TestRenderer.Render(Root(Pets(), onValueChange: changes.Add, disabled: true));
        var inputs = r.FindAll("input");

        var group = r.Find("[data-slot=radio-group]");
        Assert.True(group.HasAttribute("data-disabled"));
        Assert.Equal("true", group.GetAttribute("aria-disabled"));
        foreach (var input in inputs)
        {
            Assert.True(input.HasAttribute("disabled"));
            Assert.True(input.HasAttribute("data-disabled"));
        }

        ChangeRadio(r, inputs[1]);
        r.Click(r.FindAll("[data-slot=radio-group-item-control]")[1]);
        Assert.Empty(changes);
        AssertCheckedRadio(inputs[1], false);

        r.Focus(inputs[0]);
        TestKit.ArrowDown(r, inputs[0]);
        TestKit.AssertFocused(r, inputs[0]);
        AssertCheckedRadio(inputs[0], false);
    }

    [Fact]
    public void Required_publishes_on_the_root_and_every_input()
    {
        using var r = TestRenderer.Render(Root(Pets(), required: true));

        var group = r.Find("[data-slot=radio-group]");
        Assert.True(group.HasAttribute("data-required"));
        Assert.Equal("true", group.GetAttribute("aria-required"));

        foreach (var input in r.FindAll("input"))
        {
            Assert.True(input.HasAttribute("required"));
            Assert.True(input.HasAttribute("data-required"));
        }

        Assert.True(r.Find("[data-slot=radio-group-item]").HasAttribute("data-required"));
    }

    [Fact]
    public void ForceMount_shows_the_indicator_while_unselected()
    {
        var item = new RadioGroupItem
        {
            Id = "pet-cats",
            Value = "cats",
            ChildContent = new Slot(() => new Content[]
            {
                new RadioGroupItemInput(),
                new RadioGroupItemControl
                {
                    ChildContent = new Slot(() => new Content[]
                    {
                        new RadioGroupItemIndicator { ForceMount = true },
                    }),
                },
            }),
        };
        using var r = TestRenderer.Render(Root(new Content[] { item }));

        var indicator = r.Find("[data-slot=radio-group-item-indicator]");
        Assert.False(indicator.HasAttribute("data-checked"));
        Assert.False(r.Find("input").GetProperty("checked") is true);
    }

    [Fact]
    public void An_item_without_a_label_part_publishes_no_aria_labelledby()
    {
        var item = new RadioGroupItem
        {
            Id = "pet-cats",
            Value = "cats",
            ChildContent = new Slot(() => new Content[] { new RadioGroupItemInput() }),
        };
        using var r = TestRenderer.Render(Root(new Content[] { item }));

        Assert.False(r.Find("input").HasAttribute("aria-labelledby"));
    }

    [Fact]
    public void Disabled_follows_its_signal()
    {
        var disabled = new Signal<bool>(false);
        var root = Root(Pets());
        root.Disabled = disabled;
        using var r = TestRenderer.Render(root);
        var inputs = r.FindAll("input");
        Assert.False(inputs[0].HasAttribute("disabled"));

        disabled.Value = true;
        Assert.True(r.Find("[data-slot=radio-group]").HasAttribute("data-disabled"));
        Assert.True(inputs[0].HasAttribute("disabled"));
        AssertTabStops(inputs, -1);

        disabled.Value = false;
        Assert.False(inputs[0].HasAttribute("disabled"));
        AssertTabStops(inputs, 0);
    }

    [Fact]
    public void The_callers_attributes_land_on_the_group_item_and_input()
    {
        var item = MakeItem("dogs");
        item.Attributes = [Attr("data-testid", "the-item")];
        var inputPart = new RadioGroupItemInput { Attributes = [Attr("data-testid", "the-input")] };
        var itemWithInput = new RadioGroupItem
        {
            Id = "pet-cats",
            Value = "cats",
            ChildContent = new Slot(() => new Content[] { inputPart }),
        };
        var root = Root(new Content[] { item, itemWithInput });
        root.Attributes = [Attr("data-testid", "the-group")];

        using var r = TestRenderer.Render(root);

        Assert.Equal("radio-group", r.Find("[data-testid=the-group]").GetAttribute("data-slot"));
        var itemEl = r.Find("[data-testid=the-item]");
        Assert.Equal("radio-group-item", itemEl.GetAttribute("data-slot"));
        Assert.Equal("dogs", itemEl.GetAttribute("data-slot-value"));
        var inputEl = r.Find("[data-testid=the-input]");
        Assert.Equal("radio-group-item-input", inputEl.GetAttribute("data-slot"));
        Assert.Equal("pet-cats-input", inputEl.GetAttribute("id"));
    }

    [Fact]
    public void A_part_outside_its_root_throws_the_context_error()
    {
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(MakeItem("dogs")));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new RadioGroupItemInput()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(MakeControl()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new RadioGroupItemIndicator()));
        Assert.Throws<InvalidOperationException>(() =>
            TestRenderer.Render(new RadioGroupItemLabel { ChildContent = new Slot(() => Text("Dogs")) }));
        Assert.Throws<InvalidOperationException>(() =>
            TestRenderer.Render(new RadioGroupLabel { ChildContent = new Slot(() => Text("Pets")) }));
        Assert.Throws<InvalidOperationException>(() =>
            TestRenderer.Render(new RadioGroupDescription { ChildContent = new Slot(() => Text("Nice")) }));
        Assert.Throws<InvalidOperationException>(() =>
            TestRenderer.Render(new RadioGroupError { ChildContent = new Slot(() => Text("Required")) }));
    }
}
