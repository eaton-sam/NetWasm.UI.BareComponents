using System;
using NetWasm.UI;
using NetWasm.UI.BareComponents.Forms;
using NetWasm.UI.BareComponents.Internal;
using NetWasm.UI.BareComponents.Color;
using NetWasm.UI.Reactive;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents;

/// <summary>
/// What the parts of a <see cref="ColorChannelField"/> share: the
/// <see cref="FormControlState"/> every field part hangs off (input id and the
/// disabled flag; required/invalid are constantly false: a channel is edited as part
/// of a color, not as a standalone form field), the ownable color value (see
/// <see cref="Internal.Controllable{T}"/>), the chopped <see cref="ColorChannel"/> this
/// field edits, the read-only flag, and the raw text being edited (the input shows the
/// raw text while focused and the formatted committed channel otherwise). Internal:
/// callers talk to the parts only, and a part used outside its root throws when it
/// reads this context.
/// </summary>
/// <remarks>
/// Modeled on Kobalte's <c>ColorChannelField.Root</c> (a number field bound to one
/// channel of a color) merged with its form-control context, and on this library's
/// <c>NumberField</c> raw-text state machine. It does <em>not</em> compose
/// <see cref="NumberField"/>: that root owns a second form-control group whose parts
/// (label/input/spin buttons/hidden input) would have to be re-exported wholesale, and
/// mapping the channel through a <c>Signal&lt;double?&gt;</c> adapter fights
/// NumberField's controlled-mode display sync (a rejected color commit would leave the
/// adapter showing the rejected number). Owning the color here and reusing
/// NumberField's committed keyboard semantics (raw text, commit/clamp on blur/Enter,
/// Escape revert, arrows/Page/Home/End stepping) keeps exactly one owner of the value.
/// </remarks>
internal sealed class ColorChannelFieldState
{
    /// <summary>The context the <see cref="ColorChannelField"/> root provides and its parts read.</summary>
    public static readonly Context<ColorChannelFieldState> Context = new("NetWasm.UI.BareComponents.ColorChannelField");

    private readonly Signal<string> rawText;
    private readonly Signal<bool> focused = new(false);
    private readonly Signal<int> sync = new(0);

    /// <summary>
    /// Creates the shared state for one channel field.
    /// </summary>
    /// <param name="form">The shared form-control wiring (input id and the disabled flag).</param>
    /// <param name="value">The ownable color value.</param>
    /// <param name="onValueChange">Called with the new color on user commits/steps only, or <see langword="null"/>.</param>
    /// <param name="channel">The channel this field edits.</param>
    /// <param name="readOnly">Whether the field is read-only (reactive).</param>
    /// <param name="boundColor">The ancestor <see cref="ColorState"/> this field is bound to (inside a color picker/swatch picker with no own <c>Value</c>), or <see langword="null"/> standalone.</param>
    /// <param name="boundCallback">This root's own callback while bound (the same <paramref name="onValueChange"/>), or <see langword="null"/> standalone.</param>
    public ColorChannelFieldState(
        FormControlState form,
        Controllable<ColorValue> value,
        Action<ColorValue>? onValueChange,
        ColorChannel channel,
        Prop<bool> readOnly,
        ColorState? boundColor = null,
        Action<ColorValue>? boundCallback = null)
    {
        Form = form;
        ValueState = value;
        OnValueChange = onValueChange;
        Channel = channel;
        ReadOnly = readOnly;
        BoundColor = boundColor;
        BoundCallback = boundCallback;
        rawText = new Signal<string>(FormatCurrentPeek());
    }

    /// <summary>The shared form-control wiring: input id, flags and description/error registrations.</summary>
    public FormControlState Form { get; }

    /// <summary>The ownable color value (controlled signal or one seeded from the default).</summary>
    public Controllable<ColorValue> ValueState { get; }

    /// <summary>The value-change callback, fired only for user commits/steps.</summary>
    public Action<ColorValue>? OnValueChange { get; }

    /// <summary>The channel this field edits, in its displayed domain (see <see cref="ColorChannel"/>).</summary>
    public ColorChannel Channel { get; }

    /// <summary>The ancestor color state this field is bound to, or <see langword="null"/> standalone (when bound, reads/writes go through it and <see cref="ValueState"/> is unused).</summary>
    public ColorState? BoundColor { get; }

    /// <summary>This root's own callback while bound, forwarded to <see cref="ColorState.SetByUser(ColorValue, Action{ColorValue})"/> so it fires alongside the ancestor's.</summary>
    public Action<ColorValue>? BoundCallback { get; }

    /// <summary>The current color (tracked): the bound ancestor's when bound, else this field's own value.</summary>
    public ColorValue CurrentColor() => BoundColor is not null ? BoundColor.Current() : ValueState.Value;

    /// <summary>The current color, without tracking (for event handlers).</summary>
    public ColorValue PeekColor() => BoundColor is not null ? BoundColor.Peek() : ValueState.Signal.Peek();

    /// <summary>Whether the field is read-only. Read inside reactive lambdas to follow the root's prop.</summary>
    public Prop<bool> ReadOnly { get; }

    /// <summary>The channel's lowercase <c>data-channel</c> name.</summary>
    public string ChannelName => ColorChannelInfo.Name(Channel);

    /// <summary>The channel's inclusive minimum in the displayed domain.</summary>
    public double Min => ColorChannelInfo.Min(Channel);

    /// <summary>The channel's inclusive maximum in the displayed domain.</summary>
    public double Max => ColorChannelInfo.Max(Channel);

    /// <summary>The channel's increment step in the displayed domain (1 everywhere).</summary>
    public double Step => ColorChannelInfo.Step(Channel);

    /// <summary>The channel's page-key step in the displayed domain (ten steps).</summary>
    public double LargeStep => ColorChannelInfo.LargeStep(Channel);

    /// <summary>This color's channel value in the displayed domain (tracked).</summary>
    public double CurrentChannel() => CurrentColor().GetChannel(Channel);

    /// <summary><c>aria-valuenow</c> (tracked): the channel value as a plain number in the displayed domain.</summary>
    public string AriaValueNow() => ColorValue.FormatInt(ColorValue.RoundToInt(CurrentChannel()));

    /// <summary><c>aria-valuetext</c> and <c>data-channel-value</c> (tracked): the formatted channel value (<c>"52"</c>, <c>"120°"</c>, <c>"50%"</c>, <c>"75%"</c> for alpha).</summary>
    public string ChannelValueText() => ColorChannelInfo.Format(Channel, CurrentChannel());

    /// <summary>Formats a displayed-domain channel value (see <see cref="ChannelValueText"/>).</summary>
    /// <param name="value">The displayed-domain value.</param>
    public string FormatChannel(double value) => ColorChannelInfo.Format(Channel, value);

    /// <summary>The formatted committed channel value without tracking (for event handlers).</summary>
    public string FormatCurrentPeek() => FormatChannel(PeekColor().GetChannel(Channel));

    /// <summary>
    /// The text the input shows (tracked): the raw text being edited while focused,
    /// otherwise the formatted committed channel value, plus the sync counter so the
    /// binding also re-runs after a revert or a rejected controlled commit. Read inside
    /// the input's value binding.
    /// </summary>
    public string DisplayText()
    {
        _ = sync.Value;
        if (focused.Value) return rawText.Value;
        return ChannelValueText();
    }

    /// <summary>The focus handler: re-syncs the raw text from the committed channel, then marks the field focused so edits show raw.</summary>
    public void HandleFocus()
    {
        ResyncRaw();
        focused.Value = true;
    }

    /// <summary>
    /// The input-event path: stores the raw edited text only. Nothing is parsed,
    /// clamped or reported until a commit (blur/Enter), which is what lets the user type
    /// partial text. Ignored while disabled or read-only (the sync bump re-displays the
    /// committed channel).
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
    }

    /// <summary>The blur handler: commits the raw text, then leaves the editing display.</summary>
    public void HandleBlur()
    {
        Commit();
        focused.Value = false;
    }

    /// <summary>
    /// Commits the raw text: parses it (a trailing <c>%</c> or <c>°</c> suffix is
    /// tolerated), normalizes it into the channel range (clamp, whole-unit rounding;
    /// hue <c>360</c> wraps to <c>0</c> when stored), and writes the resulting color
    /// through the user-change path. Empty or unparseable text reverts and reports
    /// nothing. Ignored (as a revert) while disabled or read-only.
    /// </summary>
    public void Commit()
    {
        if (Form.Disabled.Value || ReadOnly.Value)
        {
            Revert();
            return;
        }

        var text = ColorValue.TrimAscii(rawText.Peek());
        if (text.Length == 0)
        {
            Revert();
            return;
        }

        var parsed = ParseChannelText(text);
        if (!parsed.HasValue)
        {
            Revert();
            return;
        }

        CommitChannel(parsed.Value);
    }

    /// <summary>Reverts the raw text to the formatted committed channel value (Escape, or an invalid/empty commit).</summary>
    public void Revert()
    {
        ResyncRaw();
        BumpSync();
    }

    /// <summary>
    /// Steps the channel by <paramref name="delta"/> in the displayed domain (the
    /// arrow/Page-key path): the base is the parsed raw text when it parses, else the
    /// committed channel value. The result is normalized and committed through the
    /// user-change path (nothing fires when the channel does not move, e.g. stepping
    /// past a bound; hue wraps from <c>360</c> to <c>0</c>). Ignored while disabled or
    /// read-only.
    /// </summary>
    /// <param name="delta">The signed amount to move by (a step or a large step, already signed).</param>
    public void Vary(double delta)
    {
        if (Form.Disabled.Value || ReadOnly.Value) return;
        var baseValue = ParseRawPeek() ?? PeekColor().GetChannel(Channel);
        CommitChannel(baseValue + delta);
    }

    /// <summary>Moves the channel to its minimum (Home). Ignored while disabled or read-only.</summary>
    public void GoToMin()
    {
        if (Form.Disabled.Value || ReadOnly.Value) return;
        CommitChannel(Min);
    }

    /// <summary>Moves the channel to its maximum (End; hue <c>360</c> wraps to <c>0</c> when stored). Ignored while disabled or read-only.</summary>
    public void GoToMax()
    {
        if (Form.Disabled.Value || ReadOnly.Value) return;
        CommitChannel(Max);
    }

    /// <summary>
    /// The commit path for a displayed-domain channel value: normalizes it, replaces
    /// the channel on the current color (see
    /// <see cref="ColorValue.WithChannel(ColorChannel, double)"/>), writes through
    /// <see cref="Internal.Controllable{T}.Set(T, Action{T})"/>, and re-syncs the raw
    /// text from the committed color (so a controlled commit the caller rejected
    /// displays the caller's channel again).
    /// </summary>
    /// <param name="displayValue">The channel value in the displayed domain.</param>
    public void CommitChannel(double displayValue)
    {
        var normalized = ColorChannelInfo.Normalize(Channel, displayValue);
        var next = PeekColor().WithChannel(Channel, normalized);
        if (BoundColor is not null) BoundColor.SetByUser(next, BoundCallback);
        else ValueState.Set(next, OnValueChange);
        ResyncRaw();
    }

    /// <summary>
    /// Parses edited channel text with the culture-free number parser
    /// (<see cref="NumberFieldState.DefaultParse"/>: ASCII digits, an optional sign, one
    /// decimal point), tolerating one trailing <c>%</c> or <c>°</c> suffix and surrounding
    /// spaces. Returns null for empty or invalid text.
    /// </summary>
    /// <param name="text">The text to parse.</param>
    public double? ParseChannelText(string? text)
    {
        var trimmed = ColorValue.TrimAscii(text ?? "");
        if (trimmed.Length > 0 && (trimmed[trimmed.Length - 1] == '%' || trimmed[trimmed.Length - 1] == '\u00B0'))
        {
            trimmed = ColorValue.TrimAscii(trimmed.Substring(0, trimmed.Length - 1));
        }

        return NumberFieldState.DefaultParse(trimmed);
    }

    /// <summary>Re-runs the input's display binding (after a revert).</summary>
    public void BumpSync() => sync.Value = sync.Peek() + 1;

    /// <summary>Sets the raw text back to the formatted committed channel value.</summary>
    public void ResyncRaw() => rawText.Value = FormatCurrentPeek();

    private double? ParseRawPeek()
    {
        var text = ColorValue.TrimAscii(rawText.Peek());
        if (text.Length == 0) return null;
        var parsed = ParseChannelText(text);
        return parsed.HasValue && !double.IsNaN(parsed.Value) && !double.IsInfinity(parsed.Value) ? parsed : null;
    }
}

/// <summary>
/// The <c>data-*</c> state every color-channel-field part publishes: the form-control
/// dataset (<c>data-disabled</c>; required/invalid are constantly absent here) plus
/// <c>data-readonly</c> and <c>data-channel</c> (the channel name). Placed before the
/// caller's splat, so a caller attribute of the same name wins.
/// </summary>
internal static class ColorChannelFieldData
{
    /// <summary>The part's state attributes for <paramref name="state"/> (reactive).</summary>
    /// <param name="state">The shared channel-field state.</param>
    public static Content Dataset(ColorChannelFieldState state) =>
        Spread(
            FormControlData.Dataset(state.Form),
            Attr("data-readonly", () => state.ReadOnly.Value ? "" : null),
            Attr("data-channel", state.ChannelName));

    /// <summary>
    /// The attributes a channel-field label/description/error part forwards to the
    /// shared form-control part it renders: its own <c>data-slot</c> marker,
    /// <c>data-readonly</c> and <c>data-channel</c> first (the inner part's splat
    /// applies them after its own, so the slot wins over <c>form-control-*</c>), then
    /// the caller's attributes (which in turn win).
    /// </summary>
    /// <param name="state">The shared channel-field state.</param>
    /// <param name="slot">The part's slot name, for example <c>"color-channel-field-label"</c>.</param>
    /// <param name="caller">The part's own caller attributes.</param>
    public static Content[] LabelAttributes(ColorChannelFieldState state, string slot, Content[]? caller = null)
    {
        var attributes = new Content[3 + (caller?.Length ?? 0)];
        attributes[0] = Part.Slot(slot);
        attributes[1] = Attr("data-readonly", () => state.ReadOnly.Value ? "" : null);
        attributes[2] = Attr("data-channel", state.ChannelName);
        if (caller is not null) Array.Copy(caller, 0, attributes, 3, caller.Length);
        return attributes;
    }
}

/// <summary>
/// One channel of a color as a numeric spinbutton input (modeled on Kobalte's
/// <c>ColorChannelField.Root</c>): a <c>&lt;div role="group"&gt;</c> that provides the
/// state its parts share (a <see cref="FormControlState"/> with input id, disabled flag
/// and description/error registration, plus the ownable color value and the
/// <see cref="Channel"/>) and renders <see cref="ColorChannelFieldLabel"/>,
/// <see cref="ColorChannelFieldInput"/>, <see cref="ColorChannelFieldDescription"/>
/// and <see cref="ColorChannelFieldError"/> around it. The root publishes
/// <c>data-channel</c> and <c>data-channel-value</c> (the formatted channel value);
/// the input publishes them too, with its <c>aria-valuemin</c>/<c>aria-valuemax</c>/
/// <c>aria-valuenow</c>/<c>aria-valuetext</c> in the channel's displayed domain (see
/// <see cref="ColorChannel"/>: bytes, degrees, or percents, with alpha as a percent).
/// </summary>
/// <remarks>
/// <para>
/// <see cref="Id"/> is the <em>input's</em> id, not the wrapper's (as in
/// <see cref="FormControl"/>): the label's <c>for</c> and the derived
/// <c>&lt;id&gt;-label</c> / <c>&lt;id&gt;-description</c> / <c>&lt;id&gt;-error</c> ids
/// hang off it. When <see cref="Id"/> is null the root generates one with
/// <c>UseId("color-channel-field")</c>.
/// </para>
/// <para>
/// Typing edits raw text; blur and Enter commit (parse, clamp to the channel range,
/// round to a whole unit, replace the channel, parents via
/// <see cref="OnValueChange"/>), invalid or empty text reverts, Escape reverts.
/// ArrowUp/ArrowDown step by one displayed unit, PageUp/PageDown by ten, Home/End jump
/// to the channel bounds (modified keys with Ctrl/Meta/Alt/Shift are left to the
/// browser); every step commits through the user-change path. Every part publishes
/// <c>data-disabled</c>, <c>data-readonly</c> and <c>data-channel</c>.
/// </para>
/// <para>
/// Deviations from Kobalte: the value is an ownable <see cref="ColorValue"/> triple
/// (not Kobalte's color object, and <see cref="Channel"/> selects the channel directly
/// instead of a separate color-space prop; saturation/lightness are the HSL channels,
/// there is no HSV-brightness channel); the callback follows the library convention
/// (<see cref="OnValueChange"/>, not Kobalte's <c>onChange</c>); there are no spin
/// buttons and no hidden form input (Kobalte's <c>IncrementTrigger</c>/
/// <c>DecrementTrigger</c>/<c>HiddenInput</c> parts are not ported: a channel field is
/// normally edited inside a picker, and keyboard stepping covers the number entry);
/// the field is not composed from <see cref="NumberField"/> (see
/// <see cref="ColorChannelFieldState"/> for why; it reuses NumberField's keyboard
/// semantics and culture-free parsing instead); there is no <c>as</c> polymorphism
/// (library-wide v1 decision); inside a <see cref="ColorPicker"/> with no own
/// <see cref="Value"/> the field binds to the picker's shared color (see
/// <see cref="ColorState"/>), and no
/// <c>Required</c>/<c>Invalid</c>/<c>Name</c> props (the shared form-control parts
/// still work, with those flags constantly absent). The error part is named
/// <see cref="ColorChannelFieldError"/> (Kobalte's <c>ErrorMessage</c>). With neither
/// <see cref="Value"/> nor <see cref="DefaultValue"/> the field starts from red
/// (<c>hsl(0, 100%, 50%)</c>), Kobalte's channel-field default. A part used outside a
/// <see cref="ColorChannelField"/> throws the context error
/// (<c>No value provided for context 'NetWasm.UI.BareComponents.ColorChannelField'</c>).
/// </para>
/// </remarks>
public sealed class ColorChannelField : Component
{
    /// <summary>
    /// The input's id. Null (the default) generates one with
    /// <c>UseId("color-channel-field")</c>; the label, description and error ids derive
    /// from it as <c>&lt;id&gt;-label</c>, <c>&lt;id&gt;-description</c> and
    /// <c>&lt;id&gt;-error</c>.
    /// </summary>
    public string? Id { get; set; }

    /// <summary>The channel this field edits (<see cref="ColorChannel.Red"/> by default). Read once at build time.</summary>
    public ColorChannel Channel { get; set; } = ColorChannel.Red;

    /// <summary>The controlled color value. When given, the caller owns the signal and writes it back (typically from <see cref="OnValueChange"/>); the component never writes it. Giving one also opts out of binding to an ancestor <see cref="ColorState"/> (see <see cref="ColorState"/>).</summary>
    public Signal<ColorValue>? Value { get; set; }

    /// <summary>The initial color when uncontrolled (<see cref="Value"/> is null). Null (the default) starts from red (<c>hsl(0, 100%, 50%)</c>), Kobalte's channel-field default. Ignored while bound to an ancestor color.</summary>
    public ColorValue? DefaultValue { get; set; }

    /// <summary>Called with the new color on user commits and steps only; never when the caller writes <see cref="Value"/>.</summary>
    /// <remarks>
    /// Deviation from Kobalte's naming: Kobalte calls this <c>onChange</c>; this library's
    /// convention is <c>OnValueChange</c> (see <c>AGENTS.md</c>).
    /// </remarks>
    public Action<ColorValue>? OnValueChange { get; set; }

    /// <summary>Whether the field is disabled. Publishes <c>data-disabled</c> on the root and every part, disables the input, and blocks commits and steps.</summary>
    public Prop<bool> Disabled { get; set; } = false;

    /// <summary>Whether the field is read-only. Publishes <c>data-readonly</c> on the root and every part, marks the input read-only, and blocks commits and steps (the value stays readable and focusable).</summary>
    public Prop<bool> ReadOnly { get; set; } = false;

    /// <summary>The field's parts: label, input, description and error, in any order.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var hasAncestor = ColorState.Context.TryUse(out var ancestor);
        var bound = hasAncestor && Value is null;
        var boundColor = bound ? ancestor : null;
        var explicitId = Id;
        var inputId = string.IsNullOrEmpty(explicitId) ? UseId("color-channel-field") : explicitId!;
        // While bound the picker's disabled flag disables this field too (OR-ed in).
        var formDisabled = bound ? new Prop<bool>(() => Disabled.Value || ancestor!.Disabled.Value) : Disabled;
        var form = new FormControlState(inputId, false, formDisabled, false);
        var state = new ColorChannelFieldState(
            form,
            new Controllable<ColorValue>(Value, DefaultValue ?? new ColorValue(255, 0, 0, 1.0)),
            OnValueChange,
            Channel,
            ReadOnly,
            boundColor,
            bound ? OnValueChange : null);
        Provide(FormControlState.Context, form);
        Provide(ColorChannelFieldState.Context, state);
        if (bound) Provide(ColorState.Context, boundColor!);
        return Div(
            Part.Slot("color-channel-field"),
            Attr("role", "group"),
            Attr("data-channel-value", () => state.ChannelValueText()),
            ColorChannelFieldData.Dataset(state),
            Splat(Attributes),
            ChildContent is null ? Spread() : ChildContent);
    }
}

/// <summary>
/// The label that names the channel: the shared <see cref="FormControlLabel"/> (native
/// <c>&lt;label&gt;</c>, <c>for</c> at the input, own id <c>&lt;id&gt;-label</c>)
/// re-marked as <c>data-slot="color-channel-field-label"</c> and carrying the
/// channel-field dataset (including <c>data-readonly</c> and <c>data-channel</c>). Must
/// be used inside a <see cref="ColorChannelField"/> (using it outside throws the
/// context error).
/// </summary>
public sealed class ColorChannelFieldLabel : Component
{
    /// <summary>The label's text/content.</summary>
    public Slot? ChildContent { get; set; }

    /// <summary>
    /// Optional content for the required indicator, forwarded to
    /// <see cref="FormControlLabel.RequiredIndicator"/> (a channel field is never
    /// required, so the indicator span never renders).
    /// </summary>
    public Slot? RequiredIndicator { get; set; }

    protected override Node Build()
    {
        var state = Use(ColorChannelFieldState.Context);
        return new FormControlLabel
        {
            ChildContent = ChildContent,
            RequiredIndicator = RequiredIndicator,
            Attributes = ColorChannelFieldData.LabelAttributes(state, "color-channel-field-label", Attributes),
        }.Render();
    }
}

/// <summary>
/// The description that gives the user more information on the channel: the shared
/// <see cref="FormControlDescription"/> (id <c>&lt;id&gt;-description</c>) re-marked as
/// <c>data-slot="color-channel-field-description"</c>. While rendered it registers
/// itself, so the input's <c>aria-describedby</c> references it. Must be used inside a
/// <see cref="ColorChannelField"/> (using it outside throws the context error).
/// </summary>
public sealed class ColorChannelFieldDescription : Component
{
    /// <summary>The description's text/content.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var state = Use(ColorChannelFieldState.Context);
        return new FormControlDescription
        {
            ChildContent = ChildContent,
            Attributes = ColorChannelFieldData.LabelAttributes(state, "color-channel-field-description", Attributes),
        }.Render();
    }
}

/// <summary>
/// The error message that tells the user how to fix the channel: the shared
/// <see cref="FormControlError"/> (id <c>&lt;id&gt;-error</c>, <c>role="alert"</c>)
/// re-marked as <c>data-slot="color-channel-field-error"</c>. While rendered it
/// registers itself, so the input's <c>aria-describedby</c> references it; the caller
/// controls its presence. Must be used inside a <see cref="ColorChannelField"/> (using
/// it outside throws the context error).
/// </summary>
/// <remarks>
/// Deviation from Kobalte's naming: Kobalte calls this part <c>ErrorMessage</c>; this
/// library uses <see cref="ColorChannelFieldError"/> to match
/// <see cref="FormControlError"/>.
/// </remarks>
public sealed class ColorChannelFieldError : Component
{
    /// <summary>The error message's text/content.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var state = Use(ColorChannelFieldState.Context);
        return new FormControlError
        {
            ChildContent = ChildContent,
            Attributes = ColorChannelFieldData.LabelAttributes(state, "color-channel-field-error", Attributes),
        }.Render();
    }
}

/// <summary>
/// The spinbutton input of a <see cref="ColorChannelField"/>: a native
/// <c>&lt;input type="text" inputmode="decimal" role="spinbutton"&gt;</c> with id,
/// <c>disabled</c>/<c>readonly</c> and
/// <c>aria-disabled</c>/<c>aria-readonly</c>/<c>aria-describedby</c> wired from the
/// field state, <c>aria-valuemin</c>/<c>aria-valuemax</c> from the channel range, and
/// <c>aria-valuenow</c>/<c>aria-valuetext</c> plus <c>data-channel-value</c> for the
/// formatted channel value. Typing edits raw text only; blur and Enter commit (parse,
/// clamp, replace the channel), Escape reverts. ArrowUp/ArrowDown step by one
/// displayed unit, PageUp/PageDown by ten, Home/End jump to the bounds, each
/// committing through the user-change path. Must be used inside a
/// <see cref="ColorChannelField"/> (using it outside throws the context error).
/// </summary>
/// <remarks>
/// Extra input attributes (<c>placeholder</c>, <c>aria-label</c> when no label part is
/// used, …) go through the caller's attributes, splatted after the component's own, so
/// a caller <c>type</c> or <c>value</c> attribute wins.
/// </remarks>
public sealed class ColorChannelFieldInput : Component
{
    protected override Node Build()
    {
        var state = Use(ColorChannelFieldState.Context);
        var form = state.Form;
        var min = state.Min;
        var max = state.Max;
        return Input(
            Id(form.InputId),
            Attr("type", "text"),
            Attr("inputmode", "decimal"),
            Attr("autocomplete", "off"),
            Attr("autocorrect", "off"),
            Attr("spellcheck", "false"),
            Attr("role", "spinbutton"),
            Part.Slot("color-channel-field-input"),
            Attr("data-channel-value", () => state.ChannelValueText()),
            Value(() => state.DisplayText()),
            Attr("disabled", () => form.Disabled.Value ? "" : null),
            Attr("readonly", () => state.ReadOnly.Value ? "" : null),
            Attr("aria-valuemin", ColorValue.FormatInt(ColorValue.RoundToInt(min))),
            Attr("aria-valuemax", ColorValue.FormatInt(ColorValue.RoundToInt(max))),
            Attr("aria-valuenow", () => state.AriaValueNow()),
            Attr("aria-valuetext", () => state.ChannelValueText()),
            Attr("aria-disabled", () => form.Disabled.Value ? "true" : null),
            Attr("aria-readonly", () => state.ReadOnly.Value ? "true" : null),
            Attr("aria-describedby", () => form.DescribedBy()),
            ColorChannelFieldData.Dataset(state),
            Splat(Attributes),
            OnInput(e => state.HandleInput(e.Value)),
            On("focus", () => state.HandleFocus()),
            OnBlur(_ => state.HandleBlur()),
            OnKeyDown(e =>
            {
                if (e.Key == "Enter")
                {
                    state.Commit();
                    return;
                }

                if (e.Key == "Escape")
                {
                    state.Revert();
                    return;
                }

                if (e.Ctrl || e.Meta || e.Alt || e.Shift) return;
                switch (e.Key)
                {
                    case "ArrowUp":
                    case "Up":
                        state.Vary(state.Step);
                        break;
                    case "ArrowDown":
                    case "Down":
                        state.Vary(-state.Step);
                        break;
                    case "PageUp":
                        state.Vary(state.LargeStep);
                        break;
                    case "PageDown":
                        state.Vary(-state.LargeStep);
                        break;
                    case "Home":
                        state.GoToMin();
                        break;
                    case "End":
                        state.GoToMax();
                        break;
                }
            }));
    }
}
