using NetWasm.UI;
using NetWasm.UI.BareComponents.Internal;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents.Forms;

/// <summary>
/// The root of a field's shared wiring (modeled on Kobalte's form-control): a wrapper
/// <c>&lt;div&gt;</c> that provides the state its parts share — the input id, the
/// required/disabled/invalid flags, and which description/error parts are rendered, so the
/// input can derive <c>aria-describedby</c>. The label, description and error parts are
/// <see cref="FormControlLabel"/>, <see cref="FormControlDescription"/> and
/// <see cref="FormControlError"/>; the input itself is the caller's element, wired to an
/// explicit <see cref="Id"/>, or a field component such as <see cref="TextField"/>
/// provides its own input part (see the remarks — there is no public input part here).
/// </summary>
/// <remarks>
/// <para>
/// <see cref="Id"/> is the <em>input's</em> id, not the wrapper's: the label's <c>for</c>, the
/// derived label/description/error ids (<c>&lt;id&gt;-label</c>, <c>&lt;id&gt;-description</c>,
/// <c>&lt;id&gt;-error</c>) and a widget input's <c>aria-labelledby</c>/<c>aria-describedby</c>
/// all hang off it. When <see cref="Id"/> is null the root generates one with
/// <c>UseId("form-control")</c>. The wrapper element itself gets no <c>id</c> from this prop
/// (it would duplicate the input's); give the wrapper one through the caller's attributes
/// (a lowercase <c>id="…"</c> in a template, splatted onto the root).
/// </para>
/// <para>
/// Deviations from Kobalte: no <c>name</c>/<c>readOnly</c>/<c>validationState</c> props and no
/// <c>Form</c> error distribution yet (invalid is a <see cref="Prop{T}"/> bool, so no
/// <c>data-valid</c> is published — see <see cref="FormControlState"/>), no per-part custom
/// <c>id</c> props (ids are the deterministic suffixes above), the error id suffix is
/// <c>-error</c> (Kobalte uses <c>-error-message</c>), and no <c>as</c> polymorphism
/// (library-wide v1 decision). Phase 2 is complete and there is still no public input
/// part for <see cref="FormControl"/>: callers pass an explicit <see cref="Id"/> and wire
/// their own input element to it (the shared state is internal, so the caller provides
/// the input's <c>id</c>/<c>aria-*</c> from that <see cref="Id"/>), or use a field
/// component such as <see cref="TextField"/> (or <c>NumberField</c>, <c>Switch</c>, …),
/// which provides its own input part. A part used outside a <see cref="FormControl"/> throws the
/// context error (<c>No value provided for context 'NetWasm.UI.BareComponents.FormControl'</c>).
/// </para>
/// </remarks>
public sealed class FormControl : Component
{
    /// <summary>
    /// The input's id. Null (the default) generates one with <c>UseId("form-control")</c>; the
    /// label, description and error ids derive from it as <c>&lt;id&gt;-label</c>,
    /// <c>&lt;id&gt;-description</c> and <c>&lt;id&gt;-error</c>.
    /// </summary>
    public string? Id { get; set; }

    /// <summary>Whether the field is required. Publishes <c>data-required</c> on the root and every part.</summary>
    public Prop<bool> Required { get; set; } = false;

    /// <summary>Whether the field is disabled. Publishes <c>data-disabled</c> on the root and every part.</summary>
    public Prop<bool> Disabled { get; set; } = false;

    /// <summary>Whether the field is invalid. Publishes <c>data-invalid</c> on the root and every part.</summary>
    public Prop<bool> Invalid { get; set; } = false;

    /// <summary>The field's parts: label, input, description and error, in any order.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var explicitId = Id;
        var inputId = string.IsNullOrEmpty(explicitId) ? UseId("form-control") : explicitId!;
        var state = new FormControlState(inputId, Required, Disabled, Invalid);
        Provide(FormControlState.Context, state);
        return Div(
            Part.Slot("form-control"),
            FormControlData.Dataset(state),
            Splat(Attributes),
            ChildContent is null ? Spread() : ChildContent);
    }
}

/// <summary>
/// The label that names the field: a native <c>&lt;label&gt;</c> whose <c>for</c> points at the
/// input id and whose own id is <c>&lt;id&gt;-label</c>, so a widget input can also reference it
/// with <c>aria-labelledby</c>. Must be used inside a <see cref="FormControl"/> (using it
/// outside throws the context error).
/// </summary>
/// <remarks>
/// While the field is required, the label appends a
/// <c>data-slot="form-control-required-indicator"</c> span after its content: the
/// <see cref="RequiredIndicator"/> slot's content when one is given, otherwise an empty span
/// (a design system can put an asterisk there with CSS). The span appears and leaves with the
/// required flag.
/// </remarks>
public sealed class FormControlLabel : Component
{
    /// <summary>The label's text/content.</summary>
    public Slot? ChildContent { get; set; }

    /// <summary>
    /// Optional content for the required indicator (for example <c>*</c>). Rendered, while the
    /// field is required, inside the indicator span after the label's content; without it the
    /// span renders empty.
    /// </summary>
    public Slot? RequiredIndicator { get; set; }

    protected override Node Build()
    {
        var state = Use(FormControlState.Context);
        state.RegisterLabel();
        OnCleanup(() => state.UnregisterLabel());
        var indicator = RequiredIndicator;
        return Label(
            Id(state.LabelId),
            Attr("for", state.InputId),
            Part.Slot("form-control-label"),
            FormControlData.Dataset(state),
            Splat(Attributes),
            ChildContent is null ? Spread() : ChildContent,
            When(
                () => state.Required.Value,
                () => Span(
                    Part.Slot("form-control-required-indicator"),
                    indicator is null ? Spread() : indicator)));
    }
}

/// <summary>
/// The description that gives the user more information on the field: a <c>&lt;div&gt;</c> with
/// id <c>&lt;id&gt;-description</c>. While it is rendered it registers itself, so the input's
/// <c>aria-describedby</c> references it; it unregisters on cleanup (for example when an
/// <c>@if</c> removes it). Must be used inside a <see cref="FormControl"/> (using it outside
/// throws the context error).
/// </summary>
public sealed class FormControlDescription : Component
{
    /// <summary>The description's text/content.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var state = Use(FormControlState.Context);
        state.RegisterDescription();
        OnCleanup(() => state.UnregisterDescription());
        return Div(
            Id(state.DescriptionId),
            Part.Slot("form-control-description"),
            FormControlData.Dataset(state),
            Splat(Attributes),
            ChildContent is null ? Spread() : ChildContent);
    }
}

/// <summary>
/// The error message that tells the user how to fix the field: a <c>&lt;div&gt;</c> with id
/// <c>&lt;id&gt;-error</c> and <c>role="alert"</c>, so a newly shown error is announced (the
/// <c>alert</c> role is an assertive live region on its own; no explicit <c>aria-live</c> is
/// published, as in Kobalte). While it is rendered it registers itself, so the input's
/// <c>aria-describedby</c> references it; it unregisters on cleanup. Must be used inside a
/// <see cref="FormControl"/> (using it outside throws the context error).
/// </summary>
/// <remarks>
/// Deviations from Kobalte: the error id suffix is <c>-error</c> (Kobalte uses
/// <c>-error-message</c> — see <see cref="FormControl"/>); and Kobalte's error message
/// renders nothing while the field is valid and its id leaves <c>aria-describedby</c>
/// then. Here the part renders whenever the caller renders it, so the caller controls its
/// presence — typically <c>@if (invalid) { &lt;FormControlError&gt;…&lt;/FormControlError&gt; }</c> —
/// and presence is what the registration tracks.
/// </remarks>
public sealed class FormControlError : Component
{
    /// <summary>The error message's text/content.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var state = Use(FormControlState.Context);
        state.RegisterError();
        OnCleanup(() => state.UnregisterError());
        return Div(
            Id(state.ErrorId),
            Part.Slot("form-control-error"),
            Attr("role", "alert"),
            FormControlData.Dataset(state),
            Splat(Attributes),
            ChildContent is null ? Spread() : ChildContent);
    }
}
