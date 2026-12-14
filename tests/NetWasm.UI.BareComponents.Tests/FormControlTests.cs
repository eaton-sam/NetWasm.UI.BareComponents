using NetWasm.UI;
using NetWasm.UI.BareComponents.Forms;
using NetWasm.UI.Reactive;
using NetWasm.UI.Testing;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents.Tests;

/// <summary>
/// Covers <see cref="FormControl"/> and its parts: ids wired from the input id (explicit and
/// generated), a probe input reading the shared state (<c>aria-describedby</c> from the parts
/// actually rendered, <c>aria-invalid</c>/<c>aria-required</c>), the required indicator,
/// data-state attributes, caller attributes on each part, parts reacting to the flags, and a
/// part used outside the root throwing.
/// </summary>
public class FormControlTests
{
    private static FormControlLabel MakeLabel(string text = "Email", Slot? indicator = null) => new()
    {
        ChildContent = new Slot(() => Text(text)),
        RequiredIndicator = indicator,
    };

    private static FormControlDescription MakeDescription(string text = "We never share it.") => new()
    {
        ChildContent = new Slot(() => Text(text)),
    };

    private static FormControlError MakeError(string text = "Enter a valid address.") => new()
    {
        ChildContent = new Slot(() => Text(text)),
    };

    private static FormControl Root(string? id, Content[] parts, bool required = false, bool disabled = false, bool invalid = false) => new()
    {
        Id = id,
        Required = required,
        Disabled = disabled,
        Invalid = invalid,
        ChildContent = new Slot(() => parts),
    };

    [Fact]
    public void Renders_root_label_description_error_and_input_with_wired_ids()
    {
        using var r = TestRenderer.Render(Root("email", new Content[]
        {
            MakeLabel(), new ProbeInput(), MakeDescription(), MakeError(),
        }));

        var root = r.Find("[data-slot=form-control]");
        Assert.Equal("div", root.Tag);

        var label = r.Find("label[data-slot=form-control-label]");
        Assert.Equal("email-label", label.GetAttribute("id"));
        Assert.Equal("email", label.GetAttribute("for"));
        Assert.Equal("Email", label.Text);

        var input = r.Find("input");
        Assert.Equal("email", input.GetAttribute("id"));

        var description = r.Find("[data-slot=form-control-description]");
        Assert.Equal("email-description", description.GetAttribute("id"));
        Assert.Equal("We never share it.", description.Text);

        var error = r.Find("[data-slot=form-control-error]");
        Assert.Equal("email-error", error.GetAttribute("id"));
        Assert.Equal("alert", error.GetAttribute("role"));
        // role="alert" is its own assertive live region; no contradicting aria-live.
        Assert.False(error.HasAttribute("aria-live"));
        Assert.Equal("Enter a valid address.", error.Text);

        Assert.Equal("email-description email-error", input.GetAttribute("aria-describedby"));
    }

    [Fact]
    public void Generates_the_input_id_and_derives_the_part_ids_from_it()
    {
        using var r = TestRenderer.Render(Root(null, new Content[]
        {
            MakeLabel(), new ProbeInput(), MakeDescription(),
        }));

        var input = r.Find("input");
        var inputId = input.GetAttribute("id");
        Assert.NotNull(inputId);
        Assert.StartsWith("form-control", inputId);

        var label = r.Find("label");
        Assert.Equal(inputId, label.GetAttribute("for"));
        Assert.Equal(inputId + "-label", label.GetAttribute("id"));

        Assert.Equal(inputId + "-description", r.Find("[data-slot=form-control-description]").GetAttribute("id"));
        Assert.Equal(inputId + "-description", input.GetAttribute("aria-describedby"));
    }

    [Fact]
    public void Aria_describedby_references_only_the_parts_rendered()
    {
        // Label and input only: nothing to describe by.
        using (var r = TestRenderer.Render(Root("email", new Content[] { MakeLabel(), new ProbeInput() })))
        {
            Assert.False(r.Find("input").HasAttribute("aria-describedby"));
        }

        using (var r = TestRenderer.Render(Root("email", new Content[] { MakeLabel(), new ProbeInput(), MakeDescription() })))
        {
            Assert.Equal("email-description", r.Find("input").GetAttribute("aria-describedby"));
        }

        using (var r = TestRenderer.Render(Root("email", new Content[] { MakeLabel(), new ProbeInput(), MakeError() })))
        {
            Assert.Equal("email-error", r.Find("input").GetAttribute("aria-describedby"));
        }
    }

    [Fact]
    public void Aria_describedby_follows_parts_that_leave_and_return()
    {
        var field = new DynamicField();
        using var r = TestRenderer.Render(field);

        Assert.Equal("email-description", r.Find("input").GetAttribute("aria-describedby"));

        field.ShowDescription.Value = false;
        Assert.False(r.Find("input").HasAttribute("aria-describedby"));
        Assert.Empty(r.FindAll("[data-slot=form-control-description]"));

        field.ShowDescription.Value = true;
        Assert.Equal("email-description", r.Find("input").GetAttribute("aria-describedby"));
    }

    [Fact]
    public void Required_invalid_and_disabled_publish_data_attributes_on_root_and_parts()
    {
        using var r = TestRenderer.Render(Root("email", new Content[]
        {
            MakeLabel(), new ProbeInput(), MakeDescription(), MakeError(),
        }, required: true, disabled: true, invalid: true));

        foreach (var selector in new[]
        {
            "[data-slot=form-control]",
            "[data-slot=form-control-label]",
            "[data-slot=form-control-description]",
            "[data-slot=form-control-error]",
        })
        {
            var el = r.Find(selector);
            Assert.True(el.HasAttribute("data-required"), selector);
            Assert.True(el.HasAttribute("data-disabled"), selector);
            Assert.True(el.HasAttribute("data-invalid"), selector);
        }

        var input = r.Find("input");
        Assert.Equal("true", input.GetAttribute("aria-invalid"));
        Assert.Equal("true", input.GetAttribute("aria-required"));
        Assert.True(input.HasAttribute("disabled"));
    }

    [Fact]
    public void Flags_off_publish_no_data_attributes_and_no_aria_flags()
    {
        using var r = TestRenderer.Render(Root("email", new Content[] { MakeLabel(), new ProbeInput() }));

        var root = r.Find("[data-slot=form-control]");
        Assert.False(root.HasAttribute("data-required"));
        Assert.False(root.HasAttribute("data-disabled"));
        Assert.False(root.HasAttribute("data-invalid"));

        var input = r.Find("input");
        Assert.False(input.HasAttribute("aria-invalid"));
        Assert.False(input.HasAttribute("aria-required"));
        Assert.False(input.HasAttribute("disabled"));
    }

    [Fact]
    public void Flags_follow_their_signals_reactively()
    {
        var field = new DynamicField();
        using var r = TestRenderer.Render(field);

        var input = r.Find("input");
        Assert.False(r.Find("[data-slot=form-control]").HasAttribute("data-invalid"));

        field.InvalidState.Value = true;

        Assert.True(r.Find("[data-slot=form-control]").HasAttribute("data-invalid"));
        Assert.Equal("true", input.GetAttribute("aria-invalid"));

        field.InvalidState.Value = false;
        Assert.False(r.Find("[data-slot=form-control]").HasAttribute("data-invalid"));
        Assert.False(input.HasAttribute("aria-invalid"));
    }

    [Fact]
    public void Required_indicator_shows_the_slot_content_while_required()
    {
        using var r = TestRenderer.Render(Root("email", new Content[]
        {
            MakeLabel(indicator: new Slot(() => Text("*"))), new ProbeInput(),
        }, required: true));

        var indicator = r.Find("[data-slot=form-control-required-indicator]");
        Assert.Equal("span", indicator.Tag);
        Assert.Equal("*", indicator.Text);
        // The indicator sits inside the label, after its text.
        Assert.Equal("Email*", r.Find("label").Text);
    }

    [Fact]
    public void Required_indicator_is_an_empty_span_when_no_indicator_content_is_given()
    {
        using var r = TestRenderer.Render(Root("email", new Content[] { MakeLabel(), new ProbeInput() }, required: true));

        var indicator = r.Find("[data-slot=form-control-required-indicator]");
        Assert.Equal("", indicator.Text);
    }

    [Fact]
    public void Required_indicator_is_absent_while_not_required_and_follows_the_flag()
    {
        var field = new DynamicField();
        using var r = TestRenderer.Render(field);

        Assert.Empty(r.FindAll("[data-slot=form-control-required-indicator]"));

        field.RequiredState.Value = true;
        Assert.Single(r.FindAll("[data-slot=form-control-required-indicator]"));

        field.RequiredState.Value = false;
        Assert.Empty(r.FindAll("[data-slot=form-control-required-indicator]"));
    }

    [Fact]
    public void The_callers_attributes_land_on_each_parts_root()
    {
        var label = MakeLabel();
        label.Attributes = [Attr("data-testid", "the-label")];
        var description = MakeDescription();
        description.Attributes = [Attr("data-testid", "the-description")];
        var error = MakeError();
        error.Attributes = [Attr("data-testid", "the-error")];
        var root = Root("email", new Content[] { label, new ProbeInput(), description, error });
        root.Attributes = [Attr("data-testid", "the-root")];

        using var r = TestRenderer.Render(root);

        Assert.Equal("form-control", r.Find("[data-testid=the-root]").GetAttribute("data-slot"));
        Assert.Equal("form-control-label", r.Find("[data-testid=the-label]").GetAttribute("data-slot"));
        Assert.Equal("form-control-description", r.Find("[data-testid=the-description]").GetAttribute("data-slot"));
        Assert.Equal("form-control-error", r.Find("[data-testid=the-error]").GetAttribute("data-slot"));
    }

    [Fact]
    public void A_part_outside_a_FormControl_throws_the_context_error()
    {
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(MakeLabel()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(MakeDescription()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(MakeError()));
    }

    /// <summary>An input reading the shared state the way a field component's input would.</summary>
    private sealed class ProbeInput : Component
    {
        protected override Node Build()
        {
            var state = Use(FormControlState.Context);
            return Input(
                Attr("id", state.InputId),
                Attr("aria-labelledby", () => state.AriaLabelledBy()),
                Attr("aria-describedby", () => state.DescribedBy()),
                Attr("aria-invalid", () => state.AriaInvalid()),
                Attr("aria-required", () => state.AriaRequired()),
                Attr("disabled", () => state.Disabled.Value ? "" : null));
        }
    }

    /// <summary>A field whose invalid/required flags and description presence are driven by signals.</summary>
    private sealed class DynamicField : Component
    {
        public readonly Signal<bool> InvalidState = new(false);
        public readonly Signal<bool> RequiredState = new(false);
        public readonly Signal<bool> ShowDescription = new(true);

        protected override Node Build()
        {
            var root = new FormControl
            {
                Id = "email",
                Invalid = InvalidState,
                Required = RequiredState,
                ChildContent = new Slot(() => new Content[]
                {
                    new FormControlLabel { ChildContent = new Slot(() => Text("Email")) },
                    new ProbeInput(),
                    When(() => ShowDescription.Value, () => Div(new FormControlDescription
                    {
                        ChildContent = new Slot(() => Text("Help")),
                    })),
                }),
            };
            return Div(root);
        }
    }
}
