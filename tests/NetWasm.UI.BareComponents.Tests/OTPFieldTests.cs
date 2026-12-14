using NetWasm.UI;
using NetWasm.UI.BareComponents.Forms;
using NetWasm.UI.Reactive;
using NetWasm.UI.Testing;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents.Tests;

/// <summary>
/// Covers <see cref="OTPField"/> and its parts: per-slot markup and ids, typing/advance,
/// Backspace/Delete, arrow/Home/End focus moves, paste distribution, the character filter,
/// completion (fires once per transition into a full code), the controlled/uncontrolled
/// value triple, the hidden form input, and disabled/read-only state.
/// </summary>
public class OTPFieldTests
{
    private static OtpFieldLabel MakeLabel(string text = "Vault code") => new()
    {
        ChildContent = new Slot(() => Text(text)),
    };

    private static OtpFieldDescription MakeDescription(string text = "Sent to you.") => new()
    {
        ChildContent = new Slot(() => Text(text)),
    };

    private static OtpFieldError MakeError(string text = "Wrong code.") => new()
    {
        ChildContent = new Slot(() => Text(text)),
    };

    private static OtpFieldInput MakeInput() => new();

    private static OtpFieldHiddenInput MakeHidden() => new();

    private static OTPField Root(string? id, Content[] parts, int length = 6,
        Signal<string>? value = null, string defaultValue = "",
        Action<string>? onValueChange = null, Action<string>? onComplete = null,
        bool required = false, bool disabled = false, bool readOnly = false, bool invalid = false,
        string? name = null, Func<char, bool>? isAllowed = null) => new()
    {
        Id = id,
        Length = length,
        Value = value,
        DefaultValue = defaultValue,
        OnValueChange = onValueChange,
        OnComplete = onComplete,
        Required = required,
        Disabled = disabled,
        ReadOnly = readOnly,
        Invalid = invalid,
        Name = name,
        IsAllowed = isAllowed,
        ChildContent = new Slot(() => parts),
    };

    private static List<TestElement> Slots(TestRenderer r) =>
        new(r.FindAll("[data-slot=otp-field-input]"));

    [Fact]
    public void Renders_root_label_slots_description_error_and_hidden_input_with_wired_ids()
    {
        using var r = TestRenderer.Render(Root("code", new Content[]
        {
            MakeLabel(), MakeInput(), MakeDescription(), MakeError(), MakeHidden(),
        }, length: 4, defaultValue: "12", name: "code"));

        var root = r.Find("[data-slot=otp-field]");
        Assert.Equal("div", root.Tag);
        Assert.Equal("group", root.GetAttribute("role"));

        var label = r.Find("label[data-slot=otp-field-label]");
        Assert.Equal("code-label", label.GetAttribute("id"));
        Assert.Equal("code", label.GetAttribute("for"));

        var slots = Slots(r);
        Assert.Equal(4, slots.Count);
        Assert.Equal("code", slots[0].GetAttribute("id"));
        Assert.Equal("code-2", slots[1].GetAttribute("id"));
        Assert.Equal("code-3", slots[2].GetAttribute("id"));
        Assert.Equal("code-4", slots[3].GetAttribute("id"));
        for (var i = 0; i < 4; i++)
        {
            Assert.Equal("text", slots[i].GetAttribute("type"));
            // No maxlength="1": it would truncate pasted/autofilled multi-character
            // codes before the input event (HandleInput enforces one char per slot).
            Assert.False(slots[i].HasAttribute("maxlength"));
            Assert.Equal(i.ToString(), slots[i].GetAttribute("data-index"));
            Assert.Equal("Digit " + (i + 1) + " of 4", slots[i].GetAttribute("aria-label"));
        }

        Assert.Equal("one-time-code", slots[0].GetAttribute("autocomplete"));
        Assert.Equal("off", slots[1].GetAttribute("autocomplete"));
        Assert.Equal("numeric", slots[0].GetAttribute("inputmode"));

        // The default value fills the first slots.
        Assert.Equal("1", slots[0].GetProperty("value"));
        Assert.Equal("2", slots[1].GetProperty("value"));
        Assert.Equal("", slots[2].GetProperty("value"));

        // Roving tabindex: the first empty slot is the tab stop.
        Assert.Equal("-1", slots[0].GetAttribute("tabindex"));
        Assert.Equal("-1", slots[1].GetAttribute("tabindex"));
        Assert.Equal("0", slots[2].GetAttribute("tabindex"));
        Assert.Equal("-1", slots[3].GetAttribute("tabindex"));

        Assert.Equal("code-description code-error", slots[0].GetAttribute("aria-describedby"));

        var hidden = r.Find("[data-slot=otp-field-hidden-input]");
        Assert.Equal("code", hidden.GetAttribute("name"));
        Assert.Equal("12", hidden.GetProperty("value"));
    }

    [Fact]
    public void Each_slot_is_named_by_the_field_label_plus_its_digit_name()
    {
        using (var r = TestRenderer.Render(Root("code", new Content[] { MakeLabel(), MakeInput() }, length: 4)))
        {
            var slots = Slots(r);
            var slotIds = new[] { "code", "code-2", "code-3", "code-4" };
            for (var i = 0; i < 4; i++)
            {
                // aria-labelledby composes the field label id with the hidden
                // slot-name span's id, so both stay in the accessible name.
                Assert.Equal("code-label " + slotIds[i] + "-name", slots[i].GetAttribute("aria-labelledby"));
                var name = r.Find("#" + slotIds[i] + "-name");
                Assert.Equal("Digit " + (i + 1) + " of 4", name.Text);
                Assert.Contains("absolute", name.GetAttribute("style"));
            }
        }

        // Without a label part, each slot is named by its hidden name span alone.
        using (var r = TestRenderer.Render(Root("code", new Content[] { MakeInput() }, length: 2)))
        {
            var slots = Slots(r);
            Assert.Equal("code-name", slots[0].GetAttribute("aria-labelledby"));
            Assert.Equal("code-2-name", slots[1].GetAttribute("aria-labelledby"));
            Assert.Equal("Digit 1 of 2", r.Find("#code-name").Text);
            Assert.Equal("Digit 2 of 2", r.Find("#code-2-name").Text);
        }
    }

    [Fact]
    public void Typing_fills_slots_advances_focus_and_reports_each_edit()
    {
        var changes = new List<string>();
        using var r = TestRenderer.Render(Root("code", new Content[] { MakeInput() },
            length: 4, onValueChange: changes.Add));

        var slots = Slots(r);
        r.Input(slots[0], "1");
        Assert.Equal(new[] { "1" }, changes);
        Assert.Equal("1", slots[0].GetProperty("value"));
        TestKit.AssertFocused(r, slots[1]);

        r.Input(slots[1], "2");
        Assert.Equal(new[] { "1", "12" }, changes);
        TestKit.AssertFocused(r, slots[2]);

        // Typing over a filled slot replaces its character.
        r.Input(slots[0], "9");
        Assert.Equal(new[] { "1", "12", "92" }, changes);
        Assert.Equal("9", slots[0].GetProperty("value"));
        TestKit.AssertFocused(r, slots[1]);
    }

    [Fact]
    public void Completion_fires_once_and_again_only_after_leaving_complete()
    {
        var changes = new List<string>();
        var completions = new List<string>();
        using var r = TestRenderer.Render(Root("code", new Content[] { MakeInput() },
            length: 4, onValueChange: changes.Add, onComplete: completions.Add));

        var slots = Slots(r);
        Assert.Empty(completions);

        r.Input(slots[0], "1");
        r.Input(slots[1], "2");
        r.Input(slots[2], "3");
        Assert.Empty(completions);

        r.Input(slots[3], "4");
        Assert.Equal(new[] { "1234" }, completions);
        TestKit.AssertFocused(r, slots[3]);

        // Replacing a character while complete does not refire.
        r.Input(slots[0], "9");
        Assert.Equal("9234", changes[^1]);
        Assert.Single(completions);

        // Leaving complete and completing again refires.
        TestKit.Press(r, slots[3], "Backspace");
        Assert.Equal("923", changes[^1]);
        Assert.Single(completions);

        r.Input(slots[3], "4");
        Assert.Equal(new[] { "1234", "9234" }, completions);
    }

    [Fact]
    public void A_code_that_starts_complete_does_not_fire_on_mount()
    {
        var completions = new List<string>();
        using var r = TestRenderer.Render(Root("code", new Content[] { MakeInput() },
            length: 4, defaultValue: "1234", onComplete: completions.Add));

        Assert.Empty(completions);
    }

    [Fact]
    public void Backspace_clears_the_slot_or_retreats_and_clears_the_previous_one()
    {
        var changes = new List<string>();
        using var r = TestRenderer.Render(Root("code", new Content[] { MakeInput() },
            length: 4, defaultValue: "12", onValueChange: changes.Add));

        var slots = Slots(r);

        // Slot 2 is empty: Backspace retreats to slot 1 and clears it.
        TestKit.Press(r, slots[2], "Backspace");
        Assert.Equal(new[] { "1" }, changes);
        TestKit.AssertFocused(r, slots[1]);

        // Slot 0 is filled: Backspace clears it and stays.
        TestKit.Press(r, slots[0], "Backspace");
        Assert.Equal(new[] { "1", "" }, changes);
        TestKit.AssertFocused(r, slots[0]);

        // Backspace on an empty first slot is a no-op.
        TestKit.Press(r, slots[0], "Backspace");
        Assert.Equal(2, changes.Count);
    }

    [Fact]
    public void Delete_clears_the_slot_and_keeps_focus()
    {
        var changes = new List<string>();
        using var r = TestRenderer.Render(Root("code", new Content[] { MakeInput() },
            length: 4, defaultValue: "123", onValueChange: changes.Add));

        var slots = Slots(r);
        TestKit.Press(r, slots[1], "Delete");
        Assert.Equal(new[] { "13" }, changes);
        TestKit.AssertFocused(r, slots[1]);
    }

    [Fact]
    public void Arrows_home_and_end_move_focus_without_editing()
    {
        var changes = new List<string>();
        using var r = TestRenderer.Render(Root("code", new Content[] { MakeInput() },
            length: 4, defaultValue: "12", onValueChange: changes.Add));

        var slots = Slots(r);
        TestKit.Press(r, slots[1], "ArrowRight");
        TestKit.AssertFocused(r, slots[2]);

        TestKit.Press(r, slots[2], "ArrowLeft");
        TestKit.AssertFocused(r, slots[1]);

        TestKit.Home(r, slots[1]);
        TestKit.AssertFocused(r, slots[0]);

        TestKit.End(r, slots[0]);
        TestKit.AssertFocused(r, slots[3]);

        // Clamped at the ends.
        TestKit.Press(r, slots[0], "ArrowLeft");
        TestKit.AssertFocused(r, slots[0]);
        TestKit.Press(r, slots[3], "ArrowRight");
        TestKit.AssertFocused(r, slots[3]);

        Assert.Empty(changes);
    }

    [Fact]
    public void A_multi_character_input_distributes_like_a_paste()
    {
        var changes = new List<string>();
        var completions = new List<string>();
        using var r = TestRenderer.Render(Root("code", new Content[] { MakeInput() },
            length: 6, onValueChange: changes.Add, onComplete: completions.Add));

        var slots = Slots(r);
        r.Input(slots[0], "123456");
        Assert.Equal(new[] { "123456" }, changes);
        Assert.Equal(new[] { "123456" }, completions);
        Assert.Equal("6", slots[5].GetProperty("value"));
        TestKit.AssertFocused(r, slots[5]);
    }

    [Fact]
    public void Paste_mid_code_overwrites_from_that_slot_and_focus_follows()
    {
        var changes = new List<string>();
        using var r = TestRenderer.Render(Root("code", new Content[] { MakeInput() },
            length: 6, defaultValue: "123456", onValueChange: changes.Add));

        var slots = Slots(r);
        r.Input(slots[2], "789");
        Assert.Equal(new[] { "127896" }, changes);
        TestKit.AssertFocused(r, slots[5]);
    }

    [Fact]
    public void Disallowed_characters_are_ignored_and_the_filter_is_applied_to_pastes()
    {
        var changes = new List<string>();
        using var r = TestRenderer.Render(Root("code", new Content[] { MakeInput() },
            length: 6, onValueChange: changes.Add));

        var slots = Slots(r);
        r.Input(slots[0], "!");
        Assert.Empty(changes);
        Assert.Equal("", slots[0].GetProperty("value"));

        // The default filter is digits-only (matching Kobalte): letters are dropped
        // from the paste, digits distribute in order.
        r.Input(slots[0], "a1!b2");
        Assert.Equal(new[] { "12" }, changes);
        TestKit.AssertFocused(r, slots[2]);
    }

    [Fact]
    public void A_custom_filter_replaces_the_default_and_drops_the_numeric_inputmode()
    {
        var changes = new List<string>();
        using var r = TestRenderer.Render(Root("code", new Content[] { MakeInput() },
            length: 4, onValueChange: changes.Add,
            isAllowed: c => (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z')));

        var slots = Slots(r);
        // inputmode="numeric" is published only while the default filter is in use.
        Assert.False(slots[0].HasAttribute("inputmode"));

        r.Input(slots[0], "7");
        Assert.Empty(changes);

        r.Input(slots[0], "a");
        Assert.Equal(new[] { "a" }, changes);

        r.Input(slots[1], "2");
        Assert.Equal(new[] { "a" }, changes);

        r.Input(slots[1], "B");
        Assert.Equal(new[] { "a", "aB" }, changes);
    }

    [Fact]
    public void Controlled_value_is_owned_by_the_caller_and_rejected_edits_resync()
    {
        var value = new Signal<string>("");
        var changes = new List<string>();
        var writeBack = false;
        using var r = TestRenderer.Render(Root("code", new Content[] { MakeInput() },
            length: 4, value: value,
            onValueChange: v =>
            {
                changes.Add(v);
                if (writeBack) value.Value = v;
            }));

        var slots = Slots(r);
        r.Input(slots[0], "5");
        Assert.Equal(new[] { "5" }, changes);
        Assert.Equal("", value.Peek());
        Assert.Equal("", slots[0].GetProperty("value"));

        // The caller writing the signal is not a user edit: no callback, display follows.
        value.Value = "42";
        Assert.Single(changes);
        Assert.Equal("4", slots[0].GetProperty("value"));
        Assert.Equal("2", slots[1].GetProperty("value"));

        writeBack = true;
        r.Input(slots[2], "9");
        Assert.Equal("429", value.Peek());
    }

    [Fact]
    public void The_hidden_input_tracks_the_composed_code_and_publishes_no_name_without_one()
    {
        var changes = new List<string>();
        using var r = TestRenderer.Render(Root("code", new Content[] { MakeInput(), MakeHidden() },
            length: 4, defaultValue: "1", onValueChange: changes.Add));

        var hidden = r.Find("[data-slot=otp-field-hidden-input]");
        Assert.False(hidden.HasAttribute("name"));
        Assert.Equal("1", hidden.GetProperty("value"));

        var slots = Slots(r);
        r.Input(slots[1], "2");
        Assert.Equal("12", hidden.GetProperty("value"));
    }

    [Fact]
    public void Disabled_blocks_edits_and_publishes_state_on_every_slot()
    {
        var changes = new List<string>();
        using var r = TestRenderer.Render(Root("code", new Content[] { MakeInput() },
            length: 4, defaultValue: "12", disabled: true, onValueChange: changes.Add));

        var slots = Slots(r);
        foreach (var slot in slots)
        {
            Assert.True(slot.HasAttribute("disabled"), slot.GetAttribute("data-index"));
            Assert.True(slot.HasAttribute("data-disabled"));
            Assert.Equal("true", slot.GetAttribute("aria-disabled"));
        }

        r.Input(slots[2], "9");
        TestKit.Press(r, slots[1], "Backspace");
        Assert.Empty(changes);
        Assert.Equal("2", slots[1].GetProperty("value"));
    }

    [Fact]
    public void Readonly_blocks_edits_but_focus_moves_still_work()
    {
        var changes = new List<string>();
        using var r = TestRenderer.Render(Root("code", new Content[] { MakeInput() },
            length: 4, defaultValue: "12", readOnly: true, onValueChange: changes.Add));

        var slots = Slots(r);
        Assert.True(slots[0].HasAttribute("readonly"));
        Assert.Equal("true", slots[0].GetAttribute("aria-readonly"));
        Assert.True(slots[0].HasAttribute("data-readonly"));

        r.Input(slots[2], "9");
        TestKit.Press(r, slots[0], "Backspace");
        Assert.Empty(changes);

        TestKit.Press(r, slots[0], "ArrowRight");
        TestKit.AssertFocused(r, slots[1]);
    }

    [Fact]
    public void Required_and_invalid_publish_aria_and_data_state_on_slots_and_label()
    {
        using var r = TestRenderer.Render(Root("code",
            new Content[] { MakeLabel(), MakeInput(), MakeHidden() },
            length: 4, required: true, invalid: true));

        var slots = Slots(r);
        foreach (var slot in slots)
        {
            Assert.True(slot.HasAttribute("required"));
            Assert.Equal("true", slot.GetAttribute("aria-required"));
            Assert.Equal("true", slot.GetAttribute("aria-invalid"));
            Assert.True(slot.HasAttribute("data-required"));
            Assert.True(slot.HasAttribute("data-invalid"));
        }

        // The aria-hidden tabindex="-1" hidden input carries no native required:
        // the focusable slots' required/aria-required own the message.
        var hidden = r.Find("[data-slot=otp-field-hidden-input]");
        Assert.False(hidden.HasAttribute("required"));
        Assert.Equal("-1", hidden.GetAttribute("tabindex"));
        Assert.Equal("true", hidden.GetAttribute("aria-hidden"));

        Assert.True(r.Find("[data-slot=otp-field-label]").HasAttribute("data-invalid"));
    }

    [Fact]
    public void The_callers_attributes_land_on_the_root()
    {
        var root = Root("code", new Content[] { MakeInput() });
        root.Attributes = new Content[] { Attr("data-testid", "the-root") };
        using var r = TestRenderer.Render(root);

        Assert.Equal("otp-field", r.Find("[data-testid=the-root]").GetAttribute("data-slot"));
    }

    [Fact]
    public void A_part_outside_an_OTPField_throws_the_context_error()
    {
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(MakeLabel()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(MakeInput()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(MakeHidden()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(MakeDescription()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(MakeError()));
    }
}
