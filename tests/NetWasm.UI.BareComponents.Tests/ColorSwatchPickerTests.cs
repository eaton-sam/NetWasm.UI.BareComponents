using System;
using System.Collections.Generic;
using NetWasm.UI;
using NetWasm.UI.BareComponents;
using NetWasm.UI.BareComponents.Color;
using NetWasm.UI.Dom;
using NetWasm.UI.Reactive;
using NetWasm.UI.Testing;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents.Tests;

/// <summary>
/// Covers <see cref="ColorSwatchPicker"/> and its items: listbox/option markup and ARIA
/// (selected/disabled/highlighted state, value marker, color variables, built-in and
/// inherited swatches, the selected-only indicator), roving tabindex (selected/first
/// tab stop, grid arrows across and between rows, stack arrows, Home/End, no wrapping,
/// disabled skipping), click/Enter/Space selection, the controlled/uncontrolled triple
/// (callback only for user picks), disabled state, caller attributes, and outside-root
/// throwing. Grid rects are laid out three per row with <see cref="TestRenderer.SetRect"/>.
/// </summary>
public class ColorSwatchPickerTests
{
    private static readonly ColorValue Red = new(255, 0, 0, 1);
    private static readonly ColorValue Lime = new(0, 255, 0, 1);
    private static readonly ColorValue Blue = new(0, 0, 255, 1);
    private static readonly ColorValue Yellow = new(255, 255, 0, 1);
    private static readonly ColorValue Cyan = new(0, 255, 255, 1);
    private static readonly ColorValue Magenta = new(255, 0, 255, 1);
    private static readonly ColorValue Black = new(0, 0, 0, 1);
    private static readonly ColorValue White = new(255, 255, 255, 1);

    private static readonly ColorValue[] Colors = { Red, Lime, Blue, Yellow, Cyan, Magenta, Black, White };

    private static ColorSwatchPickerItem MakeItem(ColorValue color, bool disabled = false, string? colorName = null, Slot? content = null) => new()
    {
        Color = color,
        Disabled = disabled,
        ColorName = colorName,
        ChildContent = content,
    };

    private static Content[] MakeItems(int disabledIndex = -1)
    {
        var items = new Content[Colors.Length];
        for (var i = 0; i < Colors.Length; i++)
        {
            items[i] = MakeItem(Colors[i], disabled: i == disabledIndex);
        }

        return items;
    }

    private static ColorSwatchPicker Root(
        Content[] items,
        List<ColorValue>? changes = null,
        Signal<ColorValue>? value = null,
        ColorValue? defaultValue = null,
        Action<ColorValue>? onValueChange = null,
        string layout = "grid",
        bool disabled = false) => new()
    {
        Value = value,
        DefaultValue = defaultValue,
        OnValueChange = onValueChange ?? (changes is null ? null : new Action<ColorValue>(changes.Add)),
        Layout = layout,
        Disabled = disabled,
        Attributes = new Content[] { Attr("aria-label", "Colors"), Attr("data-testid", "swatches") },
        ChildContent = new Slot(() => items),
    };

    private static IReadOnlyList<TestElement> Items(TestRenderer r) => r.FindAll("[data-slot=color-swatch-picker-item]");

    // Lays the items out in rows of three, 20px apart (the Kobalte test's grid).
    private static void MockGrid(TestRenderer r, IReadOnlyList<TestElement> items)
    {
        for (var i = 0; i < items.Count; i++)
        {
            var row = i / 3;
            var column = i % 3;
            r.SetRect(items[i], new Rect(column * 20, row * 20, 16, 16));
        }
    }

    private static void AssertSelected(TestElement item, bool selected)
    {
        Assert.Equal(selected ? "true" : "false", item.GetAttribute("aria-selected"));
        Assert.Equal(selected, item.HasAttribute("data-selected"));
    }

    [Fact]
    public void Renders_a_listbox_of_options_with_the_default_selected_and_their_colors()
    {
        var changes = new List<ColorValue>();
        using var r = TestRenderer.Render(Root(MakeItems(), changes, defaultValue: Blue));

        var root = r.Find("[data-testid=swatches]");
        Assert.Equal("div", root.Tag);
        Assert.Equal("listbox", root.GetAttribute("role"));
        Assert.Equal("color-swatch-picker", root.GetAttribute("data-slot"));
        Assert.Equal("grid", root.GetAttribute("data-layout"));
        Assert.Null(root.GetAttribute("aria-orientation"));
        Assert.Equal("Colors", root.GetAttribute("aria-label"));
        Assert.False(root.HasAttribute("data-disabled"));
        Assert.False(root.HasAttribute("aria-disabled"));
        Assert.Equal("#0000FF", root.GetAttribute("data-color"));

        var items = Items(r);
        Assert.Equal(8, items.Count);
        for (var i = 0; i < items.Count; i++)
        {
            Assert.Equal("option", items[i].GetAttribute("role"));
            Assert.Equal(ColorChannelDisplayHex(Colors[i]), items[i].GetAttribute("data-slot-value"));
            Assert.Equal(ColorChannelDisplayHex(Colors[i]), items[i].GetAttribute("data-color"));
            Assert.False(items[i].HasAttribute("data-disabled"));
            AssertSelected(items[i], i == 2);
            // The built-in swatch presents the item's color.
            Assert.Equal(ColorChannelDisplayHex(Colors[i]), r.FindAll("[data-slot=color-swatch]")[i].GetAttribute("data-color"));
        }

        Assert.Equal("rgb(255, 0, 0)", items[0].GetAttribute("aria-label"));
        Assert.Contains("--nwui-color-swatch-picker-item-color:rgb(255, 0, 0)", items[0].GetAttribute("style"));

        // The selected item is the tab stop; the list is entered there.
        Assert.Equal("0", items[2].GetAttribute("tabindex"));
        Assert.Equal("-1", items[0].GetAttribute("tabindex"));
        Assert.Empty(changes);
    }

    private static string ColorChannelDisplayHex(ColorValue color) =>
        color.Alpha < 1.0 ? color.ToHex(includeAlpha: true) : color.ToHex();

    [Fact]
    public void Names_items_from_color_name_transparency_and_caller_attributes()
    {
        var transparent = MakeItem(new ColorValue(255, 0, 0, 0));
        var named = MakeItem(Red, colorName: "Fire");
        var labelled = MakeItem(Lime);
        labelled.Attributes = new Content[] { Attr("aria-label", "Brand green") };
        using var r = TestRenderer.Render(Root(new Content[] { transparent, named, labelled }));

        var items = Items(r);
        Assert.Equal("transparent", items[0].GetAttribute("aria-label"));
        Assert.Equal("Fire", items[1].GetAttribute("aria-label"));
        Assert.Equal("Brand green", items[2].GetAttribute("aria-label"));
    }

    [Fact]
    public void A_nested_swatch_inherits_the_item_color_and_the_indicator_shows_only_when_selected()
    {
        var items = new Content[]
        {
            MakeItem(Red, content: new Slot(() => new Content[]
            {
                new ColorSwatch(),
                new ColorSwatchPickerItemIndicator { ChildContent = new Slot(() => Text("✓")) },
            })),
            MakeItem(Lime, content: new Slot(() => new Content[]
            {
                // An explicit color on the nested swatch wins over the item's.
                new ColorSwatch { Color = (ColorValue?)Blue },
                new ColorSwatchPickerItemIndicator { ChildContent = new Slot(() => Text("✓")) },
            })),
        };
        using var r = TestRenderer.Render(Root(items, defaultValue: Lime));

        var swatches = r.FindAll("[data-slot=color-swatch]");
        Assert.Equal("#FF0000", swatches[0].GetAttribute("data-color"));
        Assert.Equal("#0000FF", swatches[1].GetAttribute("data-color"));

        var indicators = r.FindAll("[data-slot=color-swatch-picker-item-indicator]");
        Assert.Single(indicators);
        Assert.Equal("true", indicators[0].GetAttribute("aria-hidden"));
        Assert.Equal("✓", indicators[0].Text);
        Assert.True(indicators[0].HasAttribute("data-selected"));
    }

    [Fact]
    public void Grid_arrows_move_across_rows_and_between_rows_without_wrapping()
    {
        using var r = TestRenderer.Render(Root(MakeItems()));
        var items = Items(r);
        MockGrid(r, items);

        r.Focus(items[0]);
        TestKit.AssertFocused(r, items[0]);
        Assert.True(items[0].HasAttribute("data-highlighted"));

        TestKit.Press(r, items[0], "ArrowRight");
        TestKit.AssertFocused(r, items[1]);
        Assert.Equal("0", items[1].GetAttribute("tabindex"));
        Assert.Equal("-1", items[0].GetAttribute("tabindex"));

        // Right crosses into the next row; left crosses back.
        TestKit.Press(r, items[1], "ArrowRight");
        TestKit.Press(r, items[2], "ArrowRight");
        TestKit.AssertFocused(r, items[3]);
        TestKit.Press(r, items[3], "ArrowLeft");
        TestKit.AssertFocused(r, items[2]);

        // Down moves to the closest center in the next row.
        TestKit.Press(r, items[2], "ArrowDown");
        TestKit.AssertFocused(r, items[5]);
        // The last row is short: column 2's closest below is column 1 (item 7).
        TestKit.Press(r, items[5], "ArrowDown");
        TestKit.AssertFocused(r, items[7]);
        // No row below: focus stays (never wraps).
        TestKit.Press(r, items[7], "ArrowDown");
        TestKit.AssertFocused(r, items[7]);
        TestKit.Press(r, items[7], "ArrowRight");
        TestKit.AssertFocused(r, items[7]);

        TestKit.Press(r, items[7], "ArrowUp");
        TestKit.AssertFocused(r, items[4]);
        TestKit.Press(r, items[4], "ArrowUp");
        TestKit.AssertFocused(r, items[1]);
        TestKit.Press(r, items[1], "ArrowUp");
        TestKit.AssertFocused(r, items[1]);

        TestKit.Home(r, items[1]);
        TestKit.AssertFocused(r, items[0]);
        TestKit.Press(r, items[0], "ArrowLeft");
        TestKit.AssertFocused(r, items[0]);

        TestKit.End(r, items[0]);
        TestKit.AssertFocused(r, items[7]);
    }

    [Fact]
    public void Grid_arrows_fall_back_to_the_build_order_without_rects()
    {
        using var r = TestRenderer.Render(Root(MakeItems()));
        var items = Items(r);

        r.Focus(items[0]);
        TestKit.Press(r, items[0], "ArrowDown");
        TestKit.AssertFocused(r, items[1]);
        TestKit.Press(r, items[1], "ArrowUp");
        TestKit.AssertFocused(r, items[0]);
    }

    [Fact]
    public void Stack_layout_moves_with_up_and_down_only()
    {
        using var r = TestRenderer.Render(Root(MakeItems(), layout: "stack"));
        var root = r.Find("[data-testid=swatches]");
        Assert.Equal("stack", root.GetAttribute("data-layout"));
        Assert.Equal("vertical", root.GetAttribute("aria-orientation"));

        var items = Items(r);
        r.Focus(items[0]);
        TestKit.Press(r, items[0], "ArrowDown");
        TestKit.AssertFocused(r, items[1]);
        TestKit.Press(r, items[1], "ArrowRight");
        TestKit.AssertFocused(r, items[1]);
        TestKit.Press(r, items[1], "ArrowLeft");
        TestKit.AssertFocused(r, items[1]);
        TestKit.Press(r, items[1], "ArrowUp");
        TestKit.AssertFocused(r, items[0]);
        TestKit.End(r, items[0]);
        TestKit.AssertFocused(r, items[7]);
        TestKit.Press(r, items[7], "ArrowDown");
        TestKit.AssertFocused(r, items[7]);
    }

    [Fact]
    public void Disabled_items_are_skipped_by_arrows_home_and_end_and_cannot_be_picked()
    {
        var changes = new List<ColorValue>();
        using var r = TestRenderer.Render(Root(MakeItems(disabledIndex: 1), changes));
        var items = Items(r);
        MockGrid(r, items);

        Assert.Equal("true", items[1].GetAttribute("aria-disabled"));
        Assert.True(items[1].HasAttribute("data-disabled"));
        Assert.Equal("-1", items[1].GetAttribute("tabindex"));

        r.Focus(items[0]);
        TestKit.Press(r, items[0], "ArrowRight");
        TestKit.AssertFocused(r, items[2]);

        r.Click(items[1]);
        TestKit.Enter(r, items[1]);
        Assert.Empty(changes);
    }

    [Fact]
    public void The_tab_stop_starts_at_the_first_enabled_item_without_a_matching_selection()
    {
        using var r = TestRenderer.Render(Root(MakeItems(disabledIndex: 0)));
        var items = Items(r);

        Assert.Equal("-1", items[0].GetAttribute("tabindex"));
        Assert.Equal("0", items[1].GetAttribute("tabindex"));
    }

    [Fact]
    public void Click_enter_and_space_select_but_focus_does_not_and_repicking_fires_nothing()
    {
        var changes = new List<ColorValue>();
        using var r = TestRenderer.Render(Root(MakeItems(), changes));
        var items = Items(r);
        MockGrid(r, items);

        r.Focus(items[0]);
        TestKit.Press(r, items[0], "ArrowRight");
        Assert.Empty(changes);
        AssertSelected(items[1], false);

        TestKit.Enter(r, items[1]);
        Assert.Equal(new[] { Lime }, changes);
        AssertSelected(items[1], true);
        AssertSelected(items[0], false);

        TestKit.Press(r, items[1], "ArrowRight");
        TestKit.Space(r, items[2]);
        Assert.Equal(new[] { Lime, Blue }, changes);
        AssertSelected(items[2], true);

        r.Click(items[3]);
        Assert.Equal(new[] { Lime, Blue, Yellow }, changes);
        AssertSelected(items[3], true);
        AssertSelected(items[2], false);
        TestKit.AssertFocused(r, items[3]);

        // Re-picking the selected swatch (click or Enter) fires nothing and never empties.
        r.Click(items[3]);
        TestKit.Enter(r, items[3]);
        Assert.Equal(3, changes.Count);
        AssertSelected(items[3], true);

        // Escape is not handled here (an enclosing popover/dialog may close on it).
        TestKit.Escape(r, items[3]);
        Assert.Equal(3, changes.Count);
        AssertSelected(items[3], true);
    }

    [Fact]
    public void Controlled_value_is_owned_by_the_caller_and_callbacks_fire_only_for_user_picks()
    {
        var value = new Signal<ColorValue>(Red);
        var changes = new List<ColorValue>();
        var writeBack = false;
        using var r = TestRenderer.Render(Root(MakeItems(), value: value,
            onValueChange: next =>
            {
                changes.Add(next);
                if (writeBack) value.Value = next;
            }));
        var items = Items(r);
        AssertSelected(items[0], true);

        // Rejected pick: callback fires, the caller's value and the selection stay.
        r.Click(items[2]);
        Assert.Equal(new[] { Blue }, changes);
        Assert.Equal(Red, value.Peek());
        AssertSelected(items[0], true);
        AssertSelected(items[2], false);

        // The caller writing the signal is not a user pick: no callback, selection follows.
        value.Value = Cyan;
        Assert.Single(changes);
        AssertSelected(items[4], true);
        AssertSelected(items[0], false);

        writeBack = true;
        r.Click(items[1]);
        Assert.Equal(new[] { Blue, Lime }, changes);
        Assert.Equal(Lime, value.Peek());
        AssertSelected(items[1], true);
    }

    [Fact]
    public void A_disabled_picker_disables_every_item_and_blocks_picks()
    {
        var changes = new List<ColorValue>();
        using var r = TestRenderer.Render(Root(MakeItems(), changes, disabled: true));
        var root = r.Find("[data-testid=swatches]");
        Assert.True(root.HasAttribute("data-disabled"));
        Assert.Equal("true", root.GetAttribute("aria-disabled"));

        var items = Items(r);
        foreach (var item in items)
        {
            Assert.Equal("true", item.GetAttribute("aria-disabled"));
            Assert.True(item.HasAttribute("data-disabled"));
            Assert.Equal("-1", item.GetAttribute("tabindex"));
        }

        r.Click(items[0]);
        TestKit.Enter(r, items[0]);
        Assert.Empty(changes);
    }

    [Fact]
    public void The_callers_attributes_land_on_the_root_and_the_items()
    {
        var item = MakeItem(Red);
        item.Attributes = new Content[] { Attr("data-testid", "the-item"), Attr("class", "item-x") };
        var root = Root(new Content[] { item, MakeItem(Lime) });
        root.Attributes = new Content[] { Attr("data-testid", "the-root"), Attr("aria-label", "Palette") };
        using var r = TestRenderer.Render(root);

        var rootEl = r.Find("[data-testid=the-root]");
        Assert.Equal("color-swatch-picker", rootEl.GetAttribute("data-slot"));
        Assert.Equal("listbox", rootEl.GetAttribute("role"));
        var itemEl = r.Find("[data-testid=the-item]");
        Assert.Equal("color-swatch-picker-item", itemEl.GetAttribute("data-slot"));
        Assert.Equal("item-x", itemEl.GetAttribute("class"));
        Assert.Equal("option", itemEl.GetAttribute("role"));
    }

    [Fact]
    public void Parts_outside_a_ColorSwatchPicker_throw_the_context_error()
    {
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(MakeItem(Red)));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new ColorSwatchPickerItemIndicator()));
    }
}
