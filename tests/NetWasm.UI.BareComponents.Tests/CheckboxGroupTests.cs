using NetWasm.UI;
using NetWasm.UI.BareComponents.Forms;
using NetWasm.UI.Reactive;
using NetWasm.UI.Testing;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents.Tests;

/// <summary>
/// Covers <see cref="CheckboxGroup"/> and its parts: the group-owned checkboxes (checked state
/// is membership in the group's values, changes update the list and fire both callbacks), the
/// select-all checkbox (none/some/all, registration order, values outside the items kept),
/// disabled/required/name propagation, the controlled triple (callback only for user changes),
/// label/description/error wiring, reactive props, caller attributes and outside-root throwing.
/// Standalone <see cref="Checkbox"/> behavior is covered in <see cref="CheckboxTests"/>.
/// </summary>
public class CheckboxGroupTests
{
    private static CheckboxControl MakeControl() => new()
    {
        ChildContent = new Slot(() => new Content[]
        {
            new CheckboxIndicator { ChildContent = new Slot(() => Text("✓")) },
        }),
    };

    private static Checkbox MakeItem(string value, string? id = null, bool disabled = false,
        bool defaultChecked = false, Action<bool>? onCheckedChange = null) => new()
    {
        Id = id ?? ("fruit-" + value),
        Value = value,
        Disabled = disabled,
        DefaultChecked = defaultChecked,
        OnCheckedChange = onCheckedChange,
        ChildContent = new Slot(() => new Content[]
        {
            new CheckboxInput(),
            MakeControl(),
            new CheckboxLabel { ChildContent = new Slot(() => Text(value)) },
        }),
    };

    private static CheckboxGroupSelectAll MakeSelectAll() => new()
    {
        ChildContent = new Slot(() => new Content[]
        {
            new CheckboxInput(),
            MakeControl(),
            new CheckboxLabel { ChildContent = new Slot(() => Text("All")) },
        }),
    };

    private static CheckboxGroup Root(Content[] parts, Signal<IReadOnlyList<string>>? value = null,
        IReadOnlyList<string>? defaultValue = null, Action<IReadOnlyList<string>>? onValueChange = null,
        bool disabled = false, bool required = false, string? name = null, string? id = "fruits") => new()
    {
        Id = id,
        Value = value,
        DefaultValue = defaultValue,
        OnValueChange = onValueChange,
        Disabled = disabled,
        Required = required,
        Name = name,
        ChildContent = new Slot(() => parts),
    };

    private static Content[] Fruits() => new Content[]
    {
        MakeItem("apple"), MakeItem("banana"), MakeItem("cherry"),
    };

    private static Content[] WithSelectAll() => new Content[]
    {
        MakeSelectAll(), MakeItem("apple"), MakeItem("banana"), MakeItem("cherry"),
    };

    // TestRenderer cannot carry a checked state on Click/Change, so a native checkbox toggle
    // is dispatched as the change event the browser fires (as in CheckboxTests).
    private static void ChangeChecked(TestRenderer r, TestElement input, bool value) =>
        r.Dispatch(input, new DomEvent("change", isChecked: value));

    private static void AssertChecked(TestElement input, bool expected) =>
        Assert.Equal<object>(expected, input.GetProperty("checked"));

    [Fact]
    public void Renders_the_group_with_label_description_and_error_wired_to_the_root()
    {
        var parts = new Content[]
        {
            new CheckboxGroupLabel { ChildContent = new Slot(() => Text("Fruits")) },
            MakeItem("apple"),
            new CheckboxGroupDescription { ChildContent = new Slot(() => Text("Pick some")) },
            new CheckboxGroupError { ChildContent = new Slot(() => Text("Pick at least one")) },
        };
        using var r = TestRenderer.Render(Root(parts));

        var group = r.Find("[data-slot=checkbox-group]");
        Assert.Equal("div", group.Tag);
        Assert.Equal("group", group.GetAttribute("role"));
        Assert.Equal("fruits", group.GetAttribute("id"));
        Assert.Equal("fruits-label", group.GetAttribute("aria-labelledby"));
        Assert.Equal("fruits-description fruits-error", group.GetAttribute("aria-describedby"));
        Assert.False(group.HasAttribute("aria-disabled"));
        Assert.False(group.HasAttribute("data-disabled"));
        Assert.False(group.HasAttribute("data-required"));

        var label = r.Find("label[data-slot=checkbox-group-label]");
        Assert.Equal("fruits-label", label.GetAttribute("id"));
        Assert.Equal("Fruits", label.Text);

        Assert.Equal("fruits-description", r.Find("[data-slot=checkbox-group-description]").GetAttribute("id"));
        var error = r.Find("[data-slot=checkbox-group-error]");
        Assert.Equal("fruits-error", error.GetAttribute("id"));
        Assert.Equal("alert", error.GetAttribute("role"));

        // The group's form state does not leak into the items: the apple checkbox keeps its
        // own input id and wiring.
        var input = r.Find("input");
        Assert.Equal("fruit-apple", input.GetAttribute("id"));
        Assert.False(input.HasAttribute("aria-describedby"));
    }

    [Fact]
    public void Default_values_drive_the_child_checkboxes_and_toggles_update_the_list()
    {
        var changes = new List<IReadOnlyList<string>>();
        using var r = TestRenderer.Render(Root(Fruits(), defaultValue: new[] { "banana" }, onValueChange: changes.Add));
        var inputs = r.FindAll("input");
        var roots = r.FindAll("[data-slot=checkbox]");

        Assert.Empty(changes);
        AssertChecked(inputs[0], false);
        AssertChecked(inputs[1], true);
        AssertChecked(inputs[2], false);
        Assert.True(roots[0].HasAttribute("data-unchecked"));
        Assert.True(roots[1].HasAttribute("data-checked"));
        Assert.True(roots[2].HasAttribute("data-unchecked"));
        Assert.Single(r.FindAll("[data-slot=checkbox-indicator]"));

        ChangeChecked(r, inputs[0], true);
        Assert.Single(changes);
        Assert.Equal(new[] { "banana", "apple" }, changes[0]);
        AssertChecked(inputs[0], true);
        Assert.True(roots[0].HasAttribute("data-checked"));
        Assert.Equal(2, r.FindAll("[data-slot=checkbox-indicator]").Count);

        ChangeChecked(r, inputs[1], false);
        Assert.Equal(2, changes.Count);
        Assert.Equal(new[] { "apple" }, changes[1]);
        AssertChecked(inputs[1], false);
        Assert.True(roots[1].HasAttribute("data-unchecked"));

        // The previously reported lists are snapshots: later toggles do not mutate them.
        Assert.Equal(new[] { "banana", "apple" }, changes[0]);
    }

    [Fact]
    public void The_items_own_checked_callback_fires_with_their_new_state()
    {
        var itemChanges = new List<bool>();
        var groupChanges = new List<IReadOnlyList<string>>();
        var parts = new Content[]
        {
            MakeItem("apple", onCheckedChange: itemChanges.Add),
            MakeItem("banana"),
        };
        using var r = TestRenderer.Render(Root(parts, onValueChange: groupChanges.Add));
        var inputs = r.FindAll("input");

        ChangeChecked(r, inputs[0], true);
        Assert.Equal(new[] { true }, itemChanges);
        Assert.Single(groupChanges);
        Assert.Equal(new[] { "apple" }, groupChanges[0]);

        ChangeChecked(r, inputs[0], false);
        Assert.Equal(new[] { true, false }, itemChanges);
    }

    [Fact]
    public void Controlled_values_are_owned_by_the_caller_and_rejected_changes_resync()
    {
        var values = new Signal<IReadOnlyList<string>>(new[] { "cherry" });
        var changes = new List<IReadOnlyList<string>>();
        var writeBack = false;
        using var r = TestRenderer.Render(Root(Fruits(), value: values,
            onValueChange: v =>
            {
                changes.Add(v);
                if (writeBack) values.Value = v;
            }));
        var inputs = r.FindAll("input");
        AssertChecked(inputs[2], true);

        // Rejected toggle: callback fires, the caller's list and rendering stay (the native
        // input's flip is re-synced away).
        ChangeChecked(r, inputs[0], true);
        Assert.Single(changes);
        Assert.Equal(new[] { "cherry", "apple" }, changes[0]);
        Assert.Equal(new[] { "cherry" }, values.Peek());
        AssertChecked(inputs[0], false);
        Assert.True(r.FindAll("[data-slot=checkbox]")[0].HasAttribute("data-unchecked"));

        // The caller writing the signal is not a user change: no callback, display follows.
        values.Value = new[] { "apple" };
        Assert.Single(changes);
        AssertChecked(inputs[0], true);
        AssertChecked(inputs[2], false);

        writeBack = true;
        ChangeChecked(r, inputs[2], true);
        Assert.Equal(new[] { "apple", "cherry" }, values.Peek());
        AssertChecked(inputs[2], true);
    }

    [Fact]
    public void A_checkbox_without_a_value_inside_the_group_keeps_its_standalone_state()
    {
        var ownChanges = new List<bool>();
        var groupChanges = new List<IReadOnlyList<string>>();
        var valueless = new Checkbox
        {
            Id = "standalone-in-group",
            DefaultChecked = true,
            OnCheckedChange = ownChanges.Add,
            ChildContent = new Slot(() => new Content[]
            {
                new CheckboxInput(),
                new CheckboxLabel { ChildContent = new Slot(() => Text("Standalone")) },
            }),
        };
        var parts = new Content[] { MakeSelectAll(), valueless, MakeItem("apple") };
        using var r = TestRenderer.Render(Root(parts, onValueChange: groupChanges.Add));
        var inputs = r.FindAll("input");

        // The valueless checkbox is checked on its own; the select-all (registered: apple
        // only) is neither checked nor indeterminate.
        AssertChecked(inputs[0], false);
        Assert.Equal<object>(false, inputs[0].GetProperty("indeterminate"));
        AssertChecked(inputs[1], true);
        AssertChecked(inputs[2], false);

        ChangeChecked(r, inputs[1], false);
        Assert.Equal(new[] { false }, ownChanges);
        Assert.Empty(groupChanges);
        AssertChecked(inputs[2], false);
    }

    [Fact]
    public void Select_all_is_unchecked_some_and_checked_as_the_items_change()
    {
        var changes = new List<IReadOnlyList<string>>();
        using var r = TestRenderer.Render(Root(WithSelectAll(), onValueChange: changes.Add));
        var inputs = r.FindAll("input");
        var allInput = inputs[0];
        var selectAll = r.Find("[data-slot=checkbox-group-select-all]");

        AssertChecked(allInput, false);
        Assert.Equal<object>(false, allInput.GetProperty("indeterminate"));
        Assert.True(selectAll.HasAttribute("data-unchecked"));

        ChangeChecked(r, inputs[1], true);
        Assert.Equal(new[] { "apple" }, changes[0]);
        AssertChecked(allInput, false);
        Assert.Equal<object>(true, allInput.GetProperty("indeterminate"));
        Assert.True(selectAll.HasAttribute("data-indeterminate"));
        Assert.False(selectAll.HasAttribute("data-checked"));

        ChangeChecked(r, inputs[3], true);
        ChangeChecked(r, inputs[2], true);
        AssertChecked(allInput, true);
        Assert.Equal<object>(false, allInput.GetProperty("indeterminate"));
        Assert.True(selectAll.HasAttribute("data-checked"));
        Assert.False(selectAll.HasAttribute("data-indeterminate"));

        // Unchecking the select-all clears every registered item.
        ChangeChecked(r, allInput, false);
        Assert.Empty(changes[^1]);
        AssertChecked(allInput, false);
        Assert.Equal<object>(false, allInput.GetProperty("indeterminate"));
        foreach (var input in inputs) AssertChecked(input, false);

        // Checking it selects all, in registration (build) order.
        ChangeChecked(r, allInput, true);
        Assert.Equal(new[] { "apple", "banana", "cherry" }, changes[^1]);
        foreach (var input in inputs) AssertChecked(input, true);
    }

    [Fact]
    public void Select_all_appends_only_the_missing_values_in_registration_order()
    {
        var changes = new List<IReadOnlyList<string>>();
        using var r = TestRenderer.Render(Root(WithSelectAll(),
            defaultValue: new[] { "banana" }, onValueChange: changes.Add));
        var inputs = r.FindAll("input");

        ChangeChecked(r, inputs[0], true);
        Assert.Single(changes);
        Assert.Equal(new[] { "banana", "apple", "cherry" }, changes[0]);
    }

    [Fact]
    public void Select_all_clearing_keeps_values_no_registered_item_owns()
    {
        var changes = new List<IReadOnlyList<string>>();
        using var r = TestRenderer.Render(Root(WithSelectAll(),
            defaultValue: new[] { "apple", "banana", "cherry", "outside" }, onValueChange: changes.Add));
        var inputs = r.FindAll("input");

        ChangeChecked(r, inputs[0], false);
        Assert.Single(changes);
        Assert.Equal(new[] { "outside" }, changes[0]);
        AssertChecked(inputs[0], false);
    }

    [Fact]
    public void The_select_all_control_toggles_all_and_none()
    {
        var changes = new List<IReadOnlyList<string>>();
        var parts = new Content[] { MakeSelectAll(), MakeItem("a"), MakeItem("b") };
        using var r = TestRenderer.Render(Root(parts, onValueChange: changes.Add));
        var control = r.FindAll("[data-slot=checkbox-control]")[0];

        r.Click(control);
        Assert.Single(changes);
        Assert.Equal(new[] { "a", "b" }, changes[0]);

        // Clicking again (now all checked) clears.
        r.Click(control);
        Assert.Equal(2, changes.Count);
        Assert.Empty(changes[1]);
    }

    [Fact]
    public void The_select_alls_own_callback_fires_only_when_the_group_list_changes()
    {
        // A select-all checkbox built directly (as CheckboxGroupSelectAll builds it),
        // with its own callback attached: with no registered items, toggling it
        // changes nothing, so neither callback fires.
        var ownChanges = new List<bool>();
        var groupChanges = new List<IReadOnlyList<string>>();
        var parent = new Checkbox
        {
            Id = "all",
            SelectAllParent = true,
            OnCheckedChange = ownChanges.Add,
            ChildContent = new Slot(() => new Content[]
            {
                new CheckboxInput(),
                MakeControl(),
                new CheckboxLabel { ChildContent = new Slot(() => Text("All")) },
            }),
        };
        using (var r = TestRenderer.Render(Root(new Content[] { parent }, onValueChange: groupChanges.Add)))
        {
            r.Click(r.Find("[data-slot=checkbox-control]"));
            ChangeChecked(r, r.Find("input"), true);
            Assert.Empty(ownChanges);
            Assert.Empty(groupChanges);
        }

        // With an item registered, toggling the select-all changes the list and
        // fires both callbacks; toggling back changes it again.
        var ownChanges2 = new List<bool>();
        var groupChanges2 = new List<IReadOnlyList<string>>();
        var parent2 = new Checkbox
        {
            Id = "all",
            SelectAllParent = true,
            OnCheckedChange = ownChanges2.Add,
            ChildContent = new Slot(() => new Content[]
            {
                new CheckboxInput(),
                MakeControl(),
                new CheckboxLabel { ChildContent = new Slot(() => Text("All")) },
            }),
        };
        using (var r = TestRenderer.Render(Root(new Content[] { parent2, MakeItem("apple") },
            onValueChange: groupChanges2.Add)))
        {
            var control = r.FindAll("[data-slot=checkbox-control]")[0];
            r.Click(control);
            Assert.Equal(new[] { true }, ownChanges2);
            Assert.Single(groupChanges2);
            Assert.Equal(new[] { "apple" }, groupChanges2[0]);

            r.Click(control);
            Assert.Equal(new[] { true, false }, ownChanges2);
            Assert.Equal(2, groupChanges2.Count);
            Assert.Empty(groupChanges2[1]);
        }
    }

    [Fact]
    public void A_disabled_group_disables_every_item_and_the_select_all_and_blocks_changes()
    {
        var changes = new List<IReadOnlyList<string>>();
        using var r = TestRenderer.Render(Root(WithSelectAll(),
            defaultValue: new[] { "apple" }, onValueChange: changes.Add, disabled: true));
        var inputs = r.FindAll("input");

        var group = r.Find("[data-slot=checkbox-group]");
        Assert.True(group.HasAttribute("data-disabled"));
        Assert.Equal("true", group.GetAttribute("aria-disabled"));

        foreach (var input in inputs)
        {
            Assert.True(input.HasAttribute("disabled"));
            Assert.True(input.HasAttribute("data-disabled"));
        }

        Assert.True(r.Find("[data-slot=checkbox-group-select-all]").HasAttribute("data-disabled"));
        foreach (var root in r.FindAll("[data-slot=checkbox]"))
        {
            Assert.True(root.HasAttribute("data-disabled"));
        }

        ChangeChecked(r, inputs[1], false);
        ChangeChecked(r, inputs[0], true);
        r.Click(r.FindAll("[data-slot=checkbox-control]")[0]);
        Assert.Empty(changes);
        AssertChecked(inputs[1], true);
    }

    [Fact]
    public void An_items_own_disabled_state_is_kept_inside_an_enabled_group()
    {
        var parts = new Content[] { MakeItem("apple"), MakeItem("banana", disabled: true) };
        using var r = TestRenderer.Render(Root(parts));
        var inputs = r.FindAll("input");

        Assert.False(r.Find("[data-slot=checkbox-group]").HasAttribute("data-disabled"));
        Assert.False(inputs[0].HasAttribute("disabled"));
        Assert.True(inputs[1].HasAttribute("disabled"));
        Assert.True(inputs[1].HasAttribute("data-disabled"));
    }

    [Fact]
    public void Required_is_presentational_on_the_group_and_not_inherited_by_the_items()
    {
        var parts = new Content[]
        {
            new CheckboxGroupLabel { ChildContent = new Slot(() => Text("Fruits")) },
            MakeItem("apple"),
        };
        using var r = TestRenderer.Render(Root(parts, required: true));

        var group = r.Find("[data-slot=checkbox-group]");
        Assert.True(group.HasAttribute("data-required"));
        Assert.Equal("true", group.GetAttribute("aria-required"));
        Assert.True(r.Find("[data-slot=checkbox-group-label]").HasAttribute("data-required"));

        var input = r.Find("input");
        Assert.False(input.HasAttribute("required"));
        Assert.False(input.HasAttribute("data-required"));
    }

    [Fact]
    public void The_group_name_is_submitted_by_every_item_but_not_by_the_select_all()
    {
        using var r = TestRenderer.Render(Root(WithSelectAll(), name: "fruits"));
        var inputs = r.FindAll("input");

        Assert.False(inputs[0].HasAttribute("name"));
        Assert.Equal("fruits", inputs[1].GetAttribute("name"));
        Assert.Equal("apple", inputs[1].GetAttribute("value"));
        Assert.Equal("fruits", inputs[2].GetAttribute("name"));
        Assert.Equal("banana", inputs[2].GetAttribute("value"));
        Assert.Equal("fruits", inputs[3].GetAttribute("name"));
        Assert.Equal("cherry", inputs[3].GetAttribute("value"));
    }

    [Fact]
    public void Disabled_follows_its_signal()
    {
        var disabled = new Signal<bool>(false);
        var root = Root(Fruits());
        root.Disabled = disabled;
        using var r = TestRenderer.Render(root);
        var inputs = r.FindAll("input");
        Assert.False(inputs[0].HasAttribute("disabled"));

        disabled.Value = true;
        Assert.True(r.Find("[data-slot=checkbox-group]").HasAttribute("data-disabled"));
        Assert.True(inputs[0].HasAttribute("disabled"));
        Assert.True(r.FindAll("[data-slot=checkbox]")[0].HasAttribute("data-disabled"));

        disabled.Value = false;
        Assert.False(inputs[0].HasAttribute("disabled"));
        Assert.False(r.Find("[data-slot=checkbox-group]").HasAttribute("data-disabled"));
    }

    [Fact]
    public void The_callers_attributes_land_on_the_group_and_the_select_all()
    {
        var selectAll = MakeSelectAll();
        selectAll.Attributes = [Attr("data-testid", "the-select-all")];
        var root = Root(new Content[] { selectAll, MakeItem("apple") });
        root.Attributes = [Attr("data-testid", "the-group")];

        using var r = TestRenderer.Render(root);

        Assert.Equal("checkbox-group", r.Find("[data-testid=the-group]").GetAttribute("data-slot"));
        Assert.Equal("checkbox-group-select-all", r.Find("[data-testid=the-select-all]").GetAttribute("data-slot"));
    }

    [Fact]
    public void A_part_outside_a_group_throws_the_context_error()
    {
        Assert.Throws<InvalidOperationException>(() =>
            TestRenderer.Render(new CheckboxGroupLabel { ChildContent = new Slot(() => Text("Fruits")) }));
        Assert.Throws<InvalidOperationException>(() =>
            TestRenderer.Render(new CheckboxGroupDescription { ChildContent = new Slot(() => Text("Pick some")) }));
        Assert.Throws<InvalidOperationException>(() =>
            TestRenderer.Render(new CheckboxGroupError { ChildContent = new Slot(() => Text("Required")) }));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(MakeSelectAll()));
    }

    [Fact]
    public void A_standalone_checkbox_with_a_value_outside_any_group_behaves_as_before()
    {
        var changes = new List<bool>();
        var checkbox = MakeItem("apple", onCheckedChange: changes.Add);
        using var r = TestRenderer.Render(checkbox);
        var input = r.Find("input");

        AssertChecked(input, false);
        ChangeChecked(r, input, true);
        Assert.Equal(new[] { true }, changes);
        AssertChecked(input, true);
        Assert.True(r.Find("[data-slot=checkbox]").HasAttribute("data-checked"));
    }
}
