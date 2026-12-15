using System;
using NetWasm.UI;
using NetWasm.UI.BareComponents.Forms;
using NetWasm.UI.BareComponents.Internal;
using NetWasm.UI.BareComponents.Color;
using NetWasm.UI.Reactive;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents;

/// <summary>
/// What the parts of a <see cref="ColorField"/> share: the <see cref="FormControlState"/>
/// every field part hangs off (input id, required/disabled flags, rendered
/// description/error registrations, and the <em>effective</em> invalid flag: the
/// caller's <see cref="ColorField.Invalid"/> prop OR-ed with the field's own
/// invalid-text state, see <see cref="SyncInvalid"/>), the ownable color value (see
/// <see cref="Internal.Controllable{T}"/>; null is the empty field), the display
/// <see cref="ColorFormat"/>, the read-only flag, the hidden input's <c>name</c>, and
/// the raw text being edited (the input shows the raw text while focused or while it
/// holds unparseable text, and the formatted committed value otherwise). Internal:
/// callers talk to the parts only, and a part used outside its root throws when it
/// reads this context.
/// </summary>
/// <remarks>
/// Modeled on Kobalte's <c>ColorField.Root</c> (a text field whose value is a color)
/// merged with its form-control context, and on this library's <c>NumberField</c>
/// raw-text state machine. The differences from Kobalte's hex-only string value are
/// spelled out on <see cref="ColorField"/>.
/// </remarks>
internal sealed class ColorFieldState
{
    /// <summary>The context the <see cref="ColorField"/> root provides and its parts read.</summary>
    public static readonly Context<ColorFieldState> Context = new("NetWasm.UI.BareComponents.ColorField");

    private readonly Signal<string> rawText;
    private readonly Signal<bool> focused = new(false);
    private readonly Signal<bool> parseInvalid = new(false);
    private readonly Signal<int> sync = new(0);
    private readonly Signal<bool> effectiveInvalid;
    private readonly Prop<bool> invalidProp;

    /// <summary>
    /// Creates the shared state for one color field.
    /// </summary>
    /// <param name="form">The shared form-control wiring (input id and the required/disabled flags; its invalid flag is the effective one).</param>
    /// <param name="effectiveInvalid">The signal backing the form's invalid flag, kept in sync by <see cref="SyncInvalid"/>.</param>
    /// <param name="invalidProp">The caller's invalid prop, OR-ed into the effective invalid state.</param>
    /// <param name="value">The ownable color value (null is the empty field).</param>
    /// <param name="onValueChange">Called with the parsed color on user commits only, or <see langword="null"/>.</param>
    /// <param name="format">The format the committed value is normalized to for display.</param>
    /// <param name="readOnly">Whether the field is read-only (reactive).</param>
    /// <param name="name">The hidden input's <c>name</c> for form submission, as given to the root.</param>
    /// <param name="boundColor">The ancestor <see cref="ColorState"/> this field is bound to (inside a color picker with no own <c>Value</c>), or <see langword="null"/> standalone. While bound the field always shows a color (the ancestor's, never empty).</param>
    public ColorFieldState(
        FormControlState form,
        Signal<bool> effectiveInvalid,
        Prop<bool> invalidProp,
        Controllable<ColorValue?> value,
        Action<ColorValue?>? onValueChange,
        ColorFormat format,
        Prop<bool> readOnly,
        string? name,
        ColorState? boundColor = null)
    {
        Form = form;
        this.effectiveInvalid = effectiveInvalid;
        this.invalidProp = invalidProp;
        ValueState = value;
        OnValueChange = onValueChange;
        Format = format;
        ReadOnly = readOnly;
        Name = name;
        BoundColor = boundColor;
        rawText = new Signal<string>(FormatCurrentPeek());
    }

    /// <summary>The shared form-control wiring: input id, flags and description/error registrations.</summary>
    public FormControlState Form { get; }

    /// <summary>The ownable color value (controlled signal or one seeded from the default); null is the empty field.</summary>
    public Controllable<ColorValue?> ValueState { get; }

    /// <summary>The value-change callback, fired only for user commits.</summary>
    public Action<ColorValue?>? OnValueChange { get; }

    /// <summary>The display format the committed value is normalized to.</summary>
    public ColorFormat Format { get; }

    /// <summary>Whether the field is read-only. Read inside reactive lambdas to follow the root's prop.</summary>
    public Prop<bool> ReadOnly { get; }

    /// <summary>The hidden input's <c>name</c> for form submission, as given to the root.</summary>
    public string? Name { get; }

    /// <summary>The ancestor color state this field is bound to, or <see langword="null"/> standalone (when bound, reads/writes go through it and <see cref="ValueState"/> is unused).</summary>
    public ColorState? BoundColor { get; }

    /// <summary>The current color (tracked): the bound ancestor's when bound (always present), else this field's own value.</summary>
    public ColorValue? CurrentValue() => BoundColor is not null ? BoundColor.Current() : ValueState.Value;

    /// <summary>The current color, without tracking (for event handlers).</summary>
    public ColorValue? PeekValue() => BoundColor is not null ? BoundColor.Peek() : ValueState.Signal.Peek();

    /// <summary>
    /// The root's invalid sync: writes the effective invalid signal from the caller's
    /// <see cref="ColorField.Invalid"/> prop OR-ed with the invalid-text flag. Run by an
    /// effect in the root, so it re-runs when the prop changes or a commit fails/clears.
    /// </summary>
    public void SyncInvalid()
    {
        var invalid = invalidProp.Value || parseInvalid.Value;
        if (effectiveInvalid.Peek() != invalid) effectiveInvalid.Value = invalid;
    }

    /// <summary>Whether the current raw text failed its last commit (tracked). While true the field publishes <c>data-invalid</c>/<c>aria-invalid</c> and keeps showing the raw text even after blur.</summary>
    public bool ParseInvalid => parseInvalid.Value;

    /// <summary>Formats a color in the field's display <see cref="Format"/> (hex with its alpha byte while translucent, <c>rgb(...)</c>, or <c>hsl(...)</c>).</summary>
    /// <param name="color">The color to format.</param>
    public string FormatColor(ColorValue color)
    {
        switch (Format)
        {
            case ColorFormat.Rgb: return color.ToRgbString();
            case ColorFormat.Hsl: return color.ToHslString();
            default: return color.Alpha < 1.0 ? color.ToHex(includeAlpha: true) : color.ToHex();
        }
    }

    /// <summary>The display format's lowercase <c>data-format</c> name (<c>"hex"</c>, <c>"rgb"</c> or <c>"hsl"</c>).</summary>
    public string FormatName()
    {
        switch (Format)
        {
            case ColorFormat.Rgb: return "rgb";
            case ColorFormat.Hsl: return "hsl";
            default: return "hex";
        }
    }

    /// <summary>The formatted committed value without tracking (for event handlers); empty when there is none.</summary>
    public string FormatCurrentPeek()
    {
        var current = PeekValue();
        return current.HasValue ? FormatColor(current.Value) : "";
    }

    /// <summary>
    /// The text the input shows (tracked): the raw text being edited while focused, the
    /// raw text while it holds a failed commit (so the user can fix it after blur),
    /// otherwise the formatted committed value, plus the sync counter so the binding
    /// also re-runs after a revert or a rejected controlled commit.
    /// </summary>
    public string DisplayText()
    {
        _ = sync.Value;
        if (focused.Value || parseInvalid.Value) return rawText.Value;
        var current = CurrentValue();
        return current.HasValue ? FormatColor(current.Value) : "";
    }

    /// <summary>
    /// The focus handler: re-syncs the raw text from the committed value (unless the
    /// field holds a failed commit, whose raw text the user came back to fix), then
    /// marks the field focused so edits show raw.
    /// </summary>
    public void HandleFocus()
    {
        if (!parseInvalid.Peek()) ResyncRaw();
        focused.Value = true;
    }

    /// <summary>
    /// The input-event path: stores the raw edited text only. Nothing is parsed or
    /// reported until a commit (blur/Enter), so partial text stays on screen. Typing
    /// text that parses again clears the invalid-text flag (the value still only changes
    /// on commit). Ignored while disabled or read-only (the sync bump re-displays the
    /// committed text).
    /// </summary>
    /// <param name="text">The input's new text.</param>
    public void HandleInput(string? text)
    {
        if (Form.Disabled.Value || ReadOnly.Value)
        {
            BumpSync();
            return;
        }

        rawText.Value = text ?? "";
        if (parseInvalid.Peek() && ColorValue.TryParse(rawText.Peek(), out _))
        {
            parseInvalid.Value = false;
        }
    }

    /// <summary>The blur handler: commits the raw text, then leaves the editing display (a failed commit keeps showing the raw text via <see cref="ParseInvalid"/>).</summary>
    public void HandleBlur()
    {
        Commit();
        focused.Value = false;
    }

    /// <summary>
    /// Commits the raw text: a parseable text (any accepted form; see
    /// <see cref="ColorValue.TryParse(string?, out ColorValue)"/>) is written through
    /// the user-change path, clears the invalid-text flag, and the display re-syncs to
    /// the value normalized into the chosen <see cref="Format"/> (so a controlled
    /// commit the caller rejected shows the caller's value again). Unparseable text
    /// (including empty text while a value exists) stays raw, marks the field invalid,
    /// and changes nothing; there is no "clear the value" commit because the value is a
    /// <c>ColorValue</c>, not nullable. Blurring an untouched empty field is a no-op,
    /// not an error. Ignored (as a revert) while disabled or read-only.
    /// </summary>
    public void Commit()
    {
        if (Form.Disabled.Value || ReadOnly.Value)
        {
            Revert();
            return;
        }

        if (ColorValue.TrimAscii(rawText.Peek()).Length == 0)
        {
            if (!PeekValue().HasValue && !parseInvalid.Peek())
            {
                ResyncRaw();
                return;
            }

            parseInvalid.Value = true;
            return;
        }

        if (!ColorValue.TryParse(rawText.Peek(), out var parsed))
        {
            parseInvalid.Value = true;
            BumpSync();
            return;
        }

        parseInvalid.Value = false;
        CommitValue(parsed);
        ResyncRaw();
    }

    /// <summary>Reverts the raw text to the formatted committed value and clears the invalid-text flag (Escape, or an ignored commit).</summary>
    public void Revert()
    {
        parseInvalid.Value = false;
        ResyncRaw();
        BumpSync();
    }

    /// <summary>
    /// The commit path: when bound, writes through the ancestor's user-change path (its
    /// callback fires, then this field's own as the bound callback); standalone, writes the
    /// uncontrolled signal and fires <see cref="OnValueChange"/> through
    /// <see cref="Internal.Controllable{T}.Set(T, Action{T})"/>. Committing the current
    /// color fires nothing either way.
    /// </summary>
    /// <param name="value">The parsed color to commit.</param>
    public void CommitValue(ColorValue value)
    {
        if (BoundColor is not null)
        {
            var own = OnValueChange;
            BoundColor.SetByUser(value, own is null ? null : next => own(next));
            return;
        }

        ValueState.Set(value, OnValueChange);
    }

    /// <summary>Re-runs the input's display binding (after a revert).</summary>
    public void BumpSync() => sync.Value = sync.Peek() + 1;

    /// <summary>Sets the raw text back to the formatted committed value.</summary>
    public void ResyncRaw() => rawText.Value = FormatCurrentPeek();
}

/// <summary>
/// The <c>data-*</c> state every color-field part publishes: the form-control dataset
/// (<c>data-disabled</c>, <c>data-invalid</c>, <c>data-required</c>) plus
/// <c>data-readonly</c> and <c>data-format</c> (the display format name), present as
/// defined while the flag is set. Placed before the caller's splat, so a caller
/// attribute of the same name wins.
/// </summary>
internal static class ColorFieldData
{
    /// <summary>The part's state attributes for <paramref name="state"/> (reactive).</summary>
    /// <param name="state">The shared color-field state.</param>
    public static Content Dataset(ColorFieldState state) =>
        Spread(
            FormControlData.Dataset(state.Form),
            Attr("data-readonly", () => state.ReadOnly.Value ? "" : null),
            Attr("data-format", state.FormatName()));

    /// <summary>
    /// The attributes a color-field label/description/error part forwards to the shared
    /// form-control part it renders: its own <c>data-slot</c> marker, <c>data-readonly</c>
    /// and <c>data-format</c> first (the inner part's splat applies them after its own,
    /// so the slot wins over <c>form-control-*</c>), then the caller's attributes (which
    /// in turn win).
    /// </summary>
    /// <param name="state">The shared color-field state.</param>
    /// <param name="slot">The part's slot name, for example <c>"color-field-label"</c>.</param>
    /// <param name="caller">The part's own caller attributes.</param>
    public static Content[] LabelAttributes(ColorFieldState state, string slot, Content[]? caller = null)
    {
        var attributes = new Content[3 + (caller?.Length ?? 0)];
        attributes[0] = Part.Slot(slot);
        attributes[1] = Attr("data-readonly", () => state.ReadOnly.Value ? "" : null);
        attributes[2] = Attr("data-format", state.FormatName());
        if (caller is not null) Array.Copy(caller, 0, attributes, 3, caller.Length);
        return attributes;
    }
}

/// <summary>
/// A text field that edits a color in any accepted text form (modeled on Kobalte's
/// <c>ColorField.Root</c>): a <c>&lt;div role="group"&gt;</c> that provides the state its
/// parts share (a <see cref="FormControlState"/> with input id, flags and description/error
/// registration, plus the ownable color value) and renders
/// <see cref="ColorFieldLabel"/>, <see cref="ColorFieldInput"/>,
/// <see cref="ColorFieldDescription"/> and <see cref="ColorFieldError"/> around it.
/// While <see cref="Name"/> is set the root also renders the hidden form input itself
/// (<c>data-slot="color-field-hidden-input"</c>) carrying the CSS string.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="Id"/> is the <em>input's</em> id, not the wrapper's (as in
/// <see cref="FormControl"/> and <see cref="TextField"/>): the label's <c>for</c> and
/// the derived <c>&lt;id&gt;-label</c> / <c>&lt;id&gt;-description</c> /
/// <c>&lt;id&gt;-error</c> ids hang off it, and the wrapper gets no <c>id</c> from this
/// prop. When <see cref="Id"/> is null the root generates one with
/// <c>UseId("color-field")</c>.
/// </para>
/// <para>
/// Typing keeps the raw text; Enter and blur commit it. Every form
/// <see cref="ColorValue.TryParse(string?, out ColorValue)"/> accepts parses (hex,
/// <c>rgb(...)</c>/<c>rgba(...)</c>, <c>hsl(...)</c>/<c>hsla(...)</c>), and a successful
/// commit normalizes the display into <see cref="Format"/>. Unparseable text stays raw
/// after blur, publishes <c>data-invalid</c> and <c>aria-invalid</c> (OR-ed with
/// <see cref="Invalid"/>), and does not change the value; typing parseable text again
/// clears the invalid-text flag, and Escape reverts to the committed value. Every part
/// publishes <c>data-disabled</c>, <c>data-required</c>, <c>data-invalid</c>,
/// <c>data-readonly</c> and <c>data-format</c>.
/// </para>
/// <para>
/// Deviations from Kobalte: the value is an ownable <see cref="ColorValue"/> triple
/// (<see cref="Value"/>/<see cref="DefaultValue"/>/<see cref="OnValueChange"/>), not
/// Kobalte's hex <c>string</c> value, so the field parses and formats every color form
/// instead of restricting typed characters to hex digits, and a failed commit keeps the
/// raw text (Kobalte reverts to the last valid hex on blur). <see cref="Format"/> picks
/// the normalized display form only; parsing always accepts all forms. The
/// value-change callback follows the library convention (<see cref="OnValueChange"/>,
/// not Kobalte's <c>onChange</c>), there is no <c>as</c> polymorphism (library-wide v1
/// decision); inside a <see cref="ColorPicker"/> with no own <see cref="Value"/> the
/// field binds to the picker's shared color (see <see cref="ColorState"/>; while bound
/// it always shows a color, never the empty state), there is no <c>validationState</c> enum or
/// <c>Form</c> error distribution yet (<see cref="Invalid"/> is a <see cref="Prop{T}"/>
/// bool, so no <c>data-valid</c> is published; see <see cref="FormControlState"/>),
/// the error part is named <see cref="ColorFieldError"/> (Kobalte's
/// <c>ErrorMessage</c>), the hidden input is rendered by the root when <see cref="Name"/>
/// is set rather than the visible input carrying the name (as <see cref="NumberField"/>
/// does), and a form reset does not restore <see cref="DefaultValue"/>. A part used
/// outside a <see cref="ColorField"/> throws the context error
/// (<c>No value provided for context 'NetWasm.UI.BareComponents.ColorField'</c>).
/// </para>
/// </remarks>
public sealed class ColorField : Component
{
    /// <summary>
    /// The input's id. Null (the default) generates one with <c>UseId("color-field")</c>;
    /// the label, description and error ids derive from it as
    /// <c>&lt;id&gt;-label</c>, <c>&lt;id&gt;-description</c> and <c>&lt;id&gt;-error</c>.
    /// </summary>
    public string? Id { get; set; }

    /// <summary>The controlled color value; null is the empty field. When given, the caller owns the signal and writes it back (typically from <see cref="OnValueChange"/>); the component never writes it. Giving one also opts out of binding to an ancestor <see cref="ColorState"/> (see <see cref="ColorState"/>).</summary>
    public Signal<ColorValue?>? Value { get; set; }

    /// <summary>The initial color when uncontrolled (<see cref="Value"/> is null). Defaults to none (null, the empty field). Ignored while bound to an ancestor color.</summary>
    public ColorValue? DefaultValue { get; set; }

    /// <summary>Called with the parsed color on user commits only; never when the caller writes <see cref="Value"/>.</summary>
    /// <remarks>
    /// Deviation from Kobalte's naming: Kobalte calls this <c>onChange</c>; this library's
    /// convention is <c>OnValueChange</c> (see <c>AGENTS.md</c>).
    /// </remarks>
    public Action<ColorValue?>? OnValueChange { get; set; }

    /// <summary>The format a committed value is normalized to for display (<c>Hex</c> by default). Parsing accepts every form regardless; read once at build time.</summary>
    public ColorFormat Format { get; set; } = ColorFormat.Hex;

    /// <summary>Whether the field is disabled. Publishes <c>data-disabled</c> on the root and every part, disables the input and the hidden input, and blocks commits.</summary>
    public Prop<bool> Disabled { get; set; } = false;

    /// <summary>Whether the field is required. Publishes <c>data-required</c> on the root and every part and marks the input required.</summary>
    public Prop<bool> Required { get; set; } = false;

    /// <summary>Whether the field is read-only. Publishes <c>data-readonly</c> on the root and every part, marks the input read-only, and blocks commits (the value stays readable and focusable).</summary>
    public Prop<bool> ReadOnly { get; set; } = false;

    /// <summary>Whether the field is invalid. Publishes <c>data-invalid</c> on the root and every part; OR-ed with the invalid-text state (a failed commit). The caller renders <see cref="ColorFieldError"/> while invalid.</summary>
    public Prop<bool> Invalid { get; set; } = false;

    /// <summary>
    /// The hidden form input's <c>name</c>, used when submitting an HTML form (its value
    /// is the committed color's CSS string, empty while there is none). When set, the
    /// root renders the hidden input (<c>data-slot="color-field-hidden-input"</c>); when
    /// null it renders none, and the visible input carries no <c>name</c> either way.
    /// </summary>
    public string? Name { get; set; }

    /// <summary>The field's parts: label, input, description and error, in any order.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var hasAncestor = ColorState.Context.TryUse(out var ancestor);
        var bound = hasAncestor && Value is null;
        var boundColor = bound ? ancestor : null;
        var explicitId = Id;
        var inputId = string.IsNullOrEmpty(explicitId) ? UseId("color-field") : explicitId!;
        var effectiveInvalid = new Signal<bool>(false);
        // While bound the picker's disabled flag disables this field too (OR-ed in).
        var formDisabled = bound ? new Prop<bool>(() => Disabled.Value || ancestor!.Disabled.Value) : Disabled;
        var form = new FormControlState(inputId, Required, formDisabled, new Prop<bool>(() => effectiveInvalid.Value));
        var state = new ColorFieldState(
            form,
            effectiveInvalid,
            Invalid,
            new Controllable<ColorValue?>(Value, DefaultValue),
            OnValueChange,
            Format,
            ReadOnly,
            Name,
            boundColor);
        Provide(FormControlState.Context, form);
        Provide(ColorFieldState.Context, state);
        if (bound) Provide(ColorState.Context, boundColor!);
        _ = new Effect(() => state.SyncInvalid());

        Content hidden = string.IsNullOrEmpty(Name)
            ? Spread()
            : Input(
                Attr("type", "hidden"),
                Part.Slot("color-field-hidden-input"),
                Attr("tabindex", "-1"),
                Attr("aria-hidden", "true"),
                Attr("name", () => state.Name),
                Value(() =>
                {
                    var current = state.CurrentValue();
                    return current.HasValue ? current.Value.ToCssString() : "";
                }),
                Attr("disabled", () => form.Disabled.Value ? "" : null),
                ColorFieldData.Dataset(state));

        return Div(
            Part.Slot("color-field"),
            Attr("role", "group"),
            ColorFieldData.Dataset(state),
            Splat(Attributes),
            ChildContent is null ? Spread() : ChildContent,
            hidden);
    }
}

/// <summary>
/// The label that names the field: the shared <see cref="FormControlLabel"/> (native
/// <c>&lt;label&gt;</c>, <c>for</c> at the input, own id <c>&lt;id&gt;-label</c>, required
/// indicator) re-marked as <c>data-slot="color-field-label"</c> and carrying the
/// color-field dataset (including <c>data-readonly</c> and <c>data-format</c>). Must be
/// used inside a <see cref="ColorField"/> (using it outside throws the context error).
/// </summary>
public sealed class ColorFieldLabel : Component
{
    /// <summary>The label's text/content.</summary>
    public Slot? ChildContent { get; set; }

    /// <summary>
    /// Optional content for the required indicator (for example <c>*</c>), forwarded to
    /// <see cref="FormControlLabel.RequiredIndicator"/>.
    /// </summary>
    public Slot? RequiredIndicator { get; set; }

    protected override Node Build()
    {
        var state = Use(ColorFieldState.Context);
        return new FormControlLabel
        {
            ChildContent = ChildContent,
            RequiredIndicator = RequiredIndicator,
            Attributes = ColorFieldData.LabelAttributes(state, "color-field-label", Attributes),
        }.Render();
    }
}

/// <summary>
/// The description that gives the user more information on the field: the shared
/// <see cref="FormControlDescription"/> (id <c>&lt;id&gt;-description</c>) re-marked as
/// <c>data-slot="color-field-description"</c>. While rendered it registers itself, so
/// the input's <c>aria-describedby</c> references it. Must be used inside a
/// <see cref="ColorField"/> (using it outside throws the context error).
/// </summary>
public sealed class ColorFieldDescription : Component
{
    /// <summary>The description's text/content.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var state = Use(ColorFieldState.Context);
        return new FormControlDescription
        {
            ChildContent = ChildContent,
            Attributes = ColorFieldData.LabelAttributes(state, "color-field-description", Attributes),
        }.Render();
    }
}

/// <summary>
/// The error message that tells the user how to fix the field: the shared
/// <see cref="FormControlError"/> (id <c>&lt;id&gt;-error</c>, <c>role="alert"</c>)
/// re-marked as <c>data-slot="color-field-error"</c>. While rendered it registers
/// itself, so the input's <c>aria-describedby</c> references it; the caller controls
/// its presence (typically while the field is invalid, which the root's
/// <c>data-invalid</c> publishes whether it came from the <see cref="ColorField.Invalid"/>
/// prop or from unparseable text). Must be used inside a <see cref="ColorField"/>
/// (using it outside throws the context error).
/// </summary>
/// <remarks>
/// Deviation from Kobalte's naming: Kobalte calls this part <c>ErrorMessage</c>; this
/// library uses <see cref="ColorFieldError"/> to match <see cref="FormControlError"/>.
/// </remarks>
public sealed class ColorFieldError : Component
{
    /// <summary>The error message's text/content.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var state = Use(ColorFieldState.Context);
        return new FormControlError
        {
            ChildContent = ChildContent,
            Attributes = ColorFieldData.LabelAttributes(state, "color-field-error", Attributes),
        }.Render();
    }
}

/// <summary>
/// The text input of a <see cref="ColorField"/>: a native
/// <c>&lt;input type="text"&gt;</c> showing the committed color normalized into the
/// root's <see cref="ColorField.Format"/> (the raw typed text while editing or while it
/// holds a failed commit), with id, <c>disabled</c>/<c>required</c>/<c>readonly</c> and
/// <c>aria-invalid</c>/<c>aria-required</c>/<c>aria-disabled</c>/<c>aria-readonly</c>/
/// <c>aria-describedby</c> wired from the field state. Typing edits raw text only;
/// Enter and blur commit (see <see cref="ColorField"/>), Escape reverts. Must be used
/// inside a <see cref="ColorField"/> (using it outside throws the context error).
/// </summary>
/// <remarks>
/// The visible input deliberately carries no <c>name</c>: when the root's
/// <see cref="ColorField.Name"/> is set, the hidden input carries the CSS string for
/// form submission (as in <see cref="NumberField"/>). Extra input attributes
/// (<c>placeholder</c>, …) go through the caller's attributes, splatted after the
/// component's own, so a caller <c>type</c> or <c>value</c> attribute wins.
/// </remarks>
public sealed class ColorFieldInput : Component
{
    protected override Node Build()
    {
        var state = Use(ColorFieldState.Context);
        var form = state.Form;
        return Input(
            Id(form.InputId),
            Attr("type", "text"),
            Attr("autocomplete", "off"),
            Attr("autocorrect", "off"),
            Attr("spellcheck", "false"),
            Part.Slot("color-field-input"),
            Value(() => state.DisplayText()),
            Attr("disabled", () => form.Disabled.Value ? "" : null),
            Attr("required", () => form.Required.Value ? "" : null),
            Attr("readonly", () => state.ReadOnly.Value ? "" : null),
            Attr("aria-invalid", () => form.AriaInvalid()),
            Attr("aria-required", () => form.AriaRequired()),
            Attr("aria-disabled", () => form.Disabled.Value ? "true" : null),
            Attr("aria-readonly", () => state.ReadOnly.Value ? "true" : null),
            Attr("aria-describedby", () => form.DescribedBy()),
            ColorFieldData.Dataset(state),
            Splat(Attributes),
            OnInput(e => state.HandleInput(e.Value)),
            On("focus", () => state.HandleFocus()),
            OnBlur(_ => state.HandleBlur()),
            OnKeyDown(e =>
            {
                if (e.Key == "Enter") state.Commit();
                else if (e.Key == "Escape") state.Revert();
            }));
    }
}
