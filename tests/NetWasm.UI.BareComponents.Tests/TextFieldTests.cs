using NetWasm.UI;
using NetWasm.UI.BareComponents.Forms;
using NetWasm.UI.Reactive;
using NetWasm.UI.Testing;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents.Tests;

/// <summary>
/// Covers <see cref="TextField"/> and its parts: markup and ids wired from the input id (explicit
/// and generated), label/description/error <c>aria-describedby</c> only while rendered, the
/// controlled/uncontrolled value triple (callback only for user input, rejected controlled edits
/// re-synced), disabled/required/read-only/invalid state, the textarea, and caller attributes.
/// </summary>
public class TextFieldTests
{
    private static TextFieldLabel MakeLabel(string text = "Email", Slot? indicator = null) => new()
    {
        ChildContent = new Slot(() => Text(text)),
        RequiredIndicator = indicator,
    };

    private static TextFieldDescription MakeDescription(string text = "We never share it.") => new()
    {
        ChildContent = new Slot(() => Text(text)),
    };

    private static TextFieldError MakeError(string text = "Enter a valid address.") => new()
    {
        ChildContent = new Slot(() => Text(text)),
    };

    private static TextFieldInput MakeInput(string type = "text") => new() { Type = type };

    private static TextField Root(string? id, Content[] parts, Signal<string>? value = null,
        string defaultValue = "", Action<string>? onValueChange = null,
        bool required = false, bool disabled = false, bool readOnly = false, bool invalid = false,
        string? name = null) => new()
    {
        Id = id,
        Value = value,
        DefaultValue = defaultValue,
        OnValueChange = onValueChange,
        Required = required,
        Disabled = disabled,
        ReadOnly = readOnly,
        Invalid = invalid,
        Name = name,
        ChildContent = new Slot(() => parts),
    };

    [Fact]
    public void Renders_root_label_input_description_and_error_with_wired_ids()
    {
        using var r = TestRenderer.Render(Root("email", new Content[]
        {
            MakeLabel(), MakeInput(), MakeDescription(), MakeError(),
        }, defaultValue: "ada@example.com", name: "email"));

        var root = r.Find("[data-slot=text-field]");
        Assert.Equal("div", root.Tag);
        Assert.Equal("group", root.GetAttribute("role"));

        var label = r.Find("label[data-slot=text-field-label]");
        Assert.Equal("email-label", label.GetAttribute("id"));
        Assert.Equal("email", label.GetAttribute("for"));
        Assert.Equal("Email", label.Text);

        var input = r.Find("input[data-slot=text-field-input]");
        Assert.Equal("email", input.GetAttribute("id"));
        Assert.Equal("text", input.GetAttribute("type"));
        Assert.Equal("email", input.GetAttribute("name"));
        Assert.Equal("ada@example.com", input.GetProperty("value"));

        var description = r.Find("[data-slot=text-field-description]");
        Assert.Equal("email-description", description.GetAttribute("id"));
        Assert.Equal("We never share it.", description.Text);

        var error = r.Find("[data-slot=text-field-error]");
        Assert.Equal("email-error", error.GetAttribute("id"));
        Assert.Equal("alert", error.GetAttribute("role"));
        Assert.Equal("Enter a valid address.", error.Text);

        Assert.Equal("email-description email-error", input.GetAttribute("aria-describedby"));
        Assert.False(input.HasAttribute("aria-invalid"));
        Assert.False(input.HasAttribute("aria-required"));
        Assert.False(input.HasAttribute("disabled"));
        Assert.False(input.HasAttribute("readonly"));
    }

    [Fact]
    public void Generates_the_input_id_and_derives_the_part_ids_from_it()
    {
        using var r = TestRenderer.Render(Root(null, new Content[]
        {
            MakeLabel(), MakeInput(), MakeDescription(),
        }));

        var input = r.Find("input");
        var inputId = input.GetAttribute("id");
        Assert.NotNull(inputId);
        Assert.StartsWith("text-field", inputId);

        var label = r.Find("label");
        Assert.Equal(inputId, label.GetAttribute("for"));
        Assert.Equal(inputId + "-label", label.GetAttribute("id"));
        Assert.Equal(inputId + "-description", input.GetAttribute("aria-describedby"));
    }

    [Fact]
    public void Aria_describedby_references_only_the_parts_rendered()
    {
        using (var r = TestRenderer.Render(Root("email", new Content[] { MakeLabel(), MakeInput() })))
        {
            Assert.False(r.Find("input").HasAttribute("aria-describedby"));
        }

        using (var r = TestRenderer.Render(Root("email", new Content[] { MakeLabel(), MakeInput(), MakeDescription() })))
        {
            Assert.Equal("email-description", r.Find("input").GetAttribute("aria-describedby"));
        }

        using (var r = TestRenderer.Render(Root("email", new Content[] { MakeLabel(), MakeInput(), MakeError() })))
        {
            Assert.Equal("email-error", r.Find("input").GetAttribute("aria-describedby"));
        }
    }

    [Fact]
    public void The_input_type_comes_from_the_Type_prop()
    {
        using var r = TestRenderer.Render(Root("email", new Content[] { MakeInput("email") }));

        Assert.Equal("email", r.Find("input").GetAttribute("type"));
    }

    [Fact]
    public void Uncontrolled_edits_fire_the_callback_and_update_the_displayed_value()
    {
        var changes = new List<string>();
        using var r = TestRenderer.Render(Root("name", new Content[] { MakeLabel("Name"), MakeInput() },
            defaultValue: "Ada", onValueChange: changes.Add));

        var input = r.Find("input");
        Assert.Equal("Ada", input.GetProperty("value"));
        Assert.Empty(changes);

        r.Input(input, "Grace");
        Assert.Equal(new[] { "Grace" }, changes);
        Assert.Equal("Grace", input.GetProperty("value"));

        // Typing the same text again is not a change: Controllable.Set suppresses it.
        r.Input(input, "Grace");
        Assert.Single(changes);
    }

    [Fact]
    public void Controlled_value_is_owned_by_the_caller_and_rejected_edits_are_resynced()
    {
        var value = new Signal<string>("Ada");
        var changes = new List<string>();
        var writeBack = false;
        using var r = TestRenderer.Render(Root("name", new Content[] { MakeLabel("Name"), MakeInput() },
            value: value,
            onValueChange: v =>
            {
                changes.Add(v);
                if (writeBack) value.Value = v;
            }));

        var input = r.Find("input");
        Assert.Equal("Ada", input.GetProperty("value"));
        Assert.Empty(changes);

        // The caller rejects the edit (does not write the signal): the callback fires, the
        // signal is untouched, and the displayed text reverts to the controlled value.
        r.Input(input, "Grace");
        Assert.Equal(new[] { "Grace" }, changes);
        Assert.Equal("Ada", value.Peek());
        Assert.Equal("Ada", input.GetProperty("value"));

        // The caller writing the signal is not a user change: no callback, display follows.
        value.Value = "Marie";
        Assert.Single(changes);
        Assert.Equal("Marie", input.GetProperty("value"));

        // Now the callback writes back, so edits land.
        writeBack = true;
        r.Input(input, "Marie Curie");
        Assert.Equal("Marie Curie", value.Peek());
        Assert.Equal("Marie Curie", input.GetProperty("value"));
    }

    [Fact]
    public void Disabled_required_readonly_and_invalid_publish_state_on_root_label_and_input()
    {
        using var r = TestRenderer.Render(Root("email", new Content[] { MakeLabel(), MakeInput() },
            required: true, disabled: true, readOnly: true, invalid: true));

        foreach (var selector in new[] { "[data-slot=text-field]", "[data-slot=text-field-label]", "input[data-slot=text-field-input]" })
        {
            var el = r.Find(selector);
            Assert.True(el.HasAttribute("data-required"), selector);
            Assert.True(el.HasAttribute("data-disabled"), selector);
            Assert.True(el.HasAttribute("data-readonly"), selector);
            Assert.True(el.HasAttribute("data-invalid"), selector);
        }

        var input = r.Find("input");
        Assert.True(input.HasAttribute("disabled"));
        Assert.True(input.HasAttribute("required"));
        Assert.True(input.HasAttribute("readonly"));
        Assert.Equal("true", input.GetAttribute("aria-invalid"));
        Assert.Equal("true", input.GetAttribute("aria-required"));
        Assert.Equal("true", input.GetAttribute("aria-disabled"));
        Assert.Equal("true", input.GetAttribute("aria-readonly"));
    }

    [Fact]
    public void Flags_off_publish_no_data_or_aria_state()
    {
        using var r = TestRenderer.Render(Root("email", new Content[] { MakeLabel(), MakeInput() }));

        var root = r.Find("[data-slot=text-field]");
        Assert.False(root.HasAttribute("data-required"));
        Assert.False(root.HasAttribute("data-disabled"));
        Assert.False(root.HasAttribute("data-readonly"));
        Assert.False(root.HasAttribute("data-invalid"));

        var input = r.Find("input");
        Assert.False(input.HasAttribute("aria-invalid"));
        Assert.False(input.HasAttribute("aria-required"));
        Assert.False(input.HasAttribute("aria-disabled"));
        Assert.False(input.HasAttribute("aria-readonly"));
        Assert.False(input.HasAttribute("disabled"));
        Assert.False(input.HasAttribute("required"));
        Assert.False(input.HasAttribute("readonly"));
    }

    [Fact]
    public void Flags_follow_their_signals_and_readonly_blocks_edits()
    {
        var disabled = new Signal<bool>(false);
        var readOnly = new Signal<bool>(false);
        var changes = new List<string>();
        var root = Root("name", new Content[] { MakeLabel("Name"), MakeInput() }, onValueChange: changes.Add);
        root.Disabled = disabled;
        root.ReadOnly = readOnly;
        using var r = TestRenderer.Render(root);

        var input = r.Find("input");
        r.Input(input, "Ada");
        Assert.Single(changes);

        readOnly.Value = true;
        Assert.True(r.Find("[data-slot=text-field]").HasAttribute("data-readonly"));
        Assert.True(input.HasAttribute("readonly"));
        r.Input(input, "Grace");
        Assert.Single(changes);
        Assert.Equal("Ada", input.GetProperty("value"));

        readOnly.Value = false;
        disabled.Value = true;
        Assert.True(input.HasAttribute("disabled"));
        Assert.Equal("true", input.GetAttribute("aria-disabled"));
        r.Input(input, "Grace");
        Assert.Single(changes);

        disabled.Value = false;
        Assert.False(input.HasAttribute("disabled"));
        r.Input(input, "Grace");
        Assert.Equal(2, changes.Count);
    }

    [Fact]
    public void Required_indicator_shows_the_slot_content_while_required()
    {
        using var r = TestRenderer.Render(Root("email", new Content[]
        {
            MakeLabel(indicator: new Slot(() => Text("*"))), MakeInput(),
        }, required: true));

        var indicator = r.Find("[data-slot=form-control-required-indicator]");
        Assert.Equal("*", indicator.Text);
        Assert.Equal("Email*", r.Find("label").Text);
    }

    [Fact]
    public void Textarea_renders_rows_and_shares_the_value_wiring()
    {
        var changes = new List<string>();
        var textArea = new TextFieldTextArea { Rows = 4 };
        using var r = TestRenderer.Render(Root("bio", new Content[]
        {
            MakeLabel("Bio"), textArea,
        }, defaultValue: "Hello", onValueChange: changes.Add));

        var area = r.Find("textarea[data-slot=text-field-textarea]");
        Assert.Equal("bio", area.GetAttribute("id"));
        Assert.Equal("4", area.GetAttribute("rows"));
        Assert.Equal("Hello", area.GetProperty("value"));

        r.Input(area, "Hello world");
        Assert.Equal(new[] { "Hello world" }, changes);
        Assert.Equal("Hello world", area.GetProperty("value"));
    }

    [Fact]
    public void Textarea_without_rows_publishes_no_rows_attribute()
    {
        using var r = TestRenderer.Render(Root("bio", new Content[] { new TextFieldTextArea() }));

        Assert.False(r.Find("textarea").HasAttribute("rows"));
    }

    [Fact]
    public void The_callers_attributes_land_on_root_label_and_input()
    {
        var label = MakeLabel();
        label.Attributes = [Attr("data-testid", "the-label")];
        var input = MakeInput();
        input.Attributes = [Attr("data-testid", "the-input"), Attr("placeholder", "you@example.com")];
        var root = Root("email", new Content[] { label, input });
        root.Attributes = [Attr("data-testid", "the-root")];

        using var r = TestRenderer.Render(root);

        Assert.Equal("text-field", r.Find("[data-testid=the-root]").GetAttribute("data-slot"));
        Assert.Equal("text-field-label", r.Find("[data-testid=the-label]").GetAttribute("data-slot"));
        var inputEl = r.Find("[data-testid=the-input]");
        Assert.Equal("text-field-input", inputEl.GetAttribute("data-slot"));
        Assert.Equal("you@example.com", inputEl.GetAttribute("placeholder"));
        Assert.Equal("email", inputEl.GetAttribute("id"));
    }

    [Fact]
    public void A_part_outside_a_TextField_throws_the_context_error()
    {
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(MakeLabel()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(MakeInput()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new TextFieldTextArea()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(MakeDescription()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(MakeError()));
    }
}
