using System;
using NetWasm.UI;
using NetWasm.UI.BareComponents.Internal;
using NetWasm.UI.Color;
using NetWasm.UI.Reactive;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents;

/// <summary>
/// What the parts of a <see cref="ColorPicker"/> share: the shared <see cref="ColorState"/>
/// every bound color widget inside the picker edits, the popover's ownable open state,
/// the disabled flag, the hidden input's <c>name</c> and the close-on-select flag.
/// Internal: callers talk to the parts only, and a part used outside its root throws when
/// it reads this context. Modeled on Kobalte's <c>color-picker-context</c>, reduced to the
/// value/open pair this library carries (there is no display-format, color-space,
/// translation or eye-dropper state — see <see cref="ColorPicker"/>).
/// </summary>
internal sealed class ColorPickerState
{
    /// <summary>The context the <see cref="ColorPicker"/> root provides and its parts read.</summary>
    public static readonly Context<ColorPickerState> Context = new("NetWasm.UI.BareComponents.ColorPicker");

    /// <summary>
    /// Creates the shared state for one color picker.
    /// </summary>
    /// <param name="color">The shared color value/disabled state every bound widget edits.</param>
    /// <param name="open">The popover's ownable open state.</param>
    /// <param name="onOpenChange">Called when the user opens/closes the popover, or <see langword="null"/>.</param>
    /// <param name="disabled">Whether the picker is disabled (reactive; the same flag the color state carries).</param>
    /// <param name="name">The hidden input's <c>name</c> for form submission, as given to the root.</param>
    /// <param name="closeOnSelect">Whether selecting a swatch in a bound <see cref="ColorSwatchPicker"/> closes the popover.</param>
    public ColorPickerState(
        ColorState color,
        Controllable<bool> open,
        Action<bool>? onOpenChange,
        Prop<bool> disabled,
        string? name,
        bool closeOnSelect)
    {
        Color = color;
        OpenState = open;
        OnOpenChange = onOpenChange;
        Disabled = disabled;
        Name = name;
        CloseOnSelect = closeOnSelect;
    }

    /// <summary>The shared color value/disabled state.</summary>
    public ColorState Color { get; }

    /// <summary>The popover's ownable open state (controlled signal or one seeded from the default).</summary>
    public Controllable<bool> OpenState { get; }

    /// <summary>The open-change callback, fired only for user changes (the primitive writes the signal first, as <see cref="Popover"/> documents).</summary>
    public Action<bool>? OnOpenChange { get; }

    /// <summary>Whether the picker is disabled. Read inside reactive lambdas to follow the root's prop.</summary>
    public Prop<bool> Disabled { get; }

    /// <summary>The hidden input's <c>name</c> for form submission.</summary>
    public string? Name { get; }

    /// <summary>Whether selecting a swatch in a bound swatch picker closes the popover (Kobalte's <c>closeOnSelect</c>, default false).</summary>
    public bool CloseOnSelect { get; }

    /// <summary>The rendered trigger button (assigned by <see cref="ColorPickerTrigger"/> while it builds, cleared on its cleanup), so a swatch-pick close can return focus to it. Null when no trigger is rendered.</summary>
    public Element? TriggerElement { get; set; }

    /// <summary>
    /// Forwards a primitive-popover open change to the caller's callback. The primitive has
    /// already written the (possibly caller's) signal — the <see cref="Popover"/> convention —
    /// so this only reports. One exception: an <em>opening</em> requested while the picker is
    /// disabled is reverted without reporting — the trigger carries the native
    /// <c>disabled</c> attribute (which blocks the click in a browser), and the primitive's
    /// toggle handler itself is unconditional, so the revert keeps the guarantee anywhere a
    /// click can still be dispatched.
    /// </summary>
    /// <param name="open">The new open state the user chose.</param>
    public void HandlePrimitiveOpenChange(bool open)
    {
        if (open && Disabled.Value)
        {
            OpenState.Signal.Value = false;
            return;
        }

        OnOpenChange?.Invoke(open);
    }

    /// <summary>
    /// Closes the popover through the user-change path: writes the open signal and reports
    /// <see langword="false"/>, once, then returns focus to the trigger on the next tick. The
    /// deferral matters mid-selection: picking a swatch refocuses the picked item right
    /// after this callback returns (the panel's focus restore only runs for a browser
    /// dismissal, not for this programmatic close), so the trigger focus must land after
    /// it — the <c>After(0, …)</c> pattern <see cref="DatePicker"/> uses. The focus is
    /// skipped when the popover was reopened in the meantime.
    /// </summary>
    public void ClosePopover()
    {
        if (!OpenState.Signal.Peek()) return;
        OpenState.Signal.Value = false;
        OnOpenChange?.Invoke(false);
        var trigger = TriggerElement;
        if (trigger is not null)
        {
            _ = After(0, () =>
            {
                if (!OpenState.Signal.Peek()) trigger.Focus();
            });
        }
    }

    /// <summary>Formats a color for display in <paramref name="format"/>: hex with its alpha byte while translucent, <c>rgb(...)</c>, or <c>hsl(...)</c> (the <see cref="ColorField"/> committed forms).</summary>
    /// <param name="color">The color to format.</param>
    /// <param name="format">The display format.</param>
    /// <returns>The formatted color.</returns>
    public static string FormatColor(ColorValue color, ColorFormat format)
    {
        switch (format)
        {
            case ColorFormat.Rgb: return color.ToRgbString();
            case ColorFormat.Hsl: return color.ToHslString();
            default: return color.Alpha < 1.0 ? color.ToHex(includeAlpha: true) : color.ToHex();
        }
    }
}

/// <summary>
/// A color picker (modeled on Kobalte's <c>ColorPicker.Root</c>): a popover anchored to a
/// trigger button, composed from the <see cref="Popover"/> primitive, providing the
/// <see cref="ColorState"/> its bound widgets share — a <see cref="ColorArea"/>,
/// <see cref="ColorSlider"/>, <see cref="ColorWheel"/>, <see cref="ColorField"/>,
/// <see cref="ColorChannelField"/> and <see cref="ColorSwatchPicker"/> placed inside it
/// with no <see cref="Value"/> of their own all read and write the picker's one color
/// (see <see cref="ColorState"/> for the binding rule; giving a widget its own
/// <see cref="ColorArea.Value"/>-style signal opts it out) — and rendering
/// <see cref="ColorPickerTrigger"/>, <see cref="ColorPickerContent"/> and the value
/// display parts around it. The root is a <c>&lt;div role="group"&gt;</c> publishing
/// <c>data-state="open"|"closed"</c> for the popover, <c>data-color</c> (hex) and the
/// <c>--nwui-color-picker-value</c> custom property (the current color's CSS string). While
/// <see cref="Name"/> is set the root also renders the hidden form input itself
/// (<c>data-slot="color-picker-hidden-input"</c>) carrying the CSS string.
/// </summary>
/// <remarks>
/// <para>
/// The color is an ownable triple (<see cref="Value"/>/<see cref="DefaultValue"/>/
/// <see cref="OnValueChange"/>; without either it starts from red
/// (<c>hsl(0, 100%, 50%)</c>), the color widgets' default) and the popover its own ownable
/// triple (<see cref="Open"/>/<see cref="DefaultOpen"/>/<see cref="OnOpenChange"/>): the
/// trigger toggles it, Escape and an outside click dismiss it, and — with
/// <see cref="CloseOnSelect"/> — picking a swatch in a bound swatch picker closes it.
/// Disabled (<see cref="Disabled"/>) disables the trigger, the hidden input and every
/// bound widget, and blocks opening. Callbacks fire only for user changes.
/// </para>
/// <para>
/// Deviations from Kobalte: there are no <c>Portal</c>/<c>Anchor</c>/<c>Arrow</c>/
/// <c>CloseButton</c> parts (the native popover is already in the top layer, the trigger is
/// the anchor, and the trigger/Escape/outside click close it — a bare
/// <see cref="PopoverClose"/> may be placed in the content); the placement props live on
/// <see cref="ColorPickerContent"/> as separate <c>Side</c>/<c>Align</c> strings rather than
/// one composite <c>placement</c> (with <c>gutter</c>/<c>shift</c>/<c>flip</c>/<c>modal</c>
/// options) on the root; there is no display-<c>format</c> state, <c>FormatSelect</c>/
/// <c>FormatTrigger</c> parts, <c>EyeDropperTrigger</c>, <c>translations</c>, or
/// <c>onChangeEnd</c> aggregation (bound widgets keep their own change-end callbacks —
/// <see cref="ColorPickerValueText.Format"/> picks its display form per part instead); there
/// are no <c>Label</c>/<c>Description</c>/<c>ErrorMessage</c> parts and no
/// <c>required</c>/<c>readOnly</c>/<c>validationState</c> (name the trigger, content and
/// root with <c>aria-label</c>/<c>aria-labelledby</c> attributes); the hidden input is
/// rendered by the root when <see cref="Name"/> is set rather than an explicit
/// <c>HiddenInput</c> part (the <see cref="DatePicker"/> precedent), carrying the CSS
/// string rather than Kobalte's hex; the content stays mounted while closed
/// (<c>data-state="closed"</c>, hidden by the browser as a closed popover) instead of
/// unmounting; the value/open callbacks follow the library convention
/// (<see cref="OnValueChange"/>/<see cref="OnOpenChange"/>); there is no <c>as</c>
/// polymorphism (library-wide v1 decision); and a form reset does not restore
/// <see cref="DefaultValue"/>. A part used outside a <see cref="ColorPicker"/> throws the
/// context error (<c>No value provided for context
/// 'NetWasm.UI.BareComponents.ColorPicker'</c>).
/// </para>
/// </remarks>
public sealed class ColorPicker : Component
{
    /// <summary>
    /// The root element's id. Null (the default) generates one with
    /// <c>UseId("color-picker")</c>. A caller <c>id</c> attribute splatted on the root wins
    /// over it.
    /// </summary>
    public string? Id { get; set; }

    /// <summary>The controlled color, shared with every bound widget inside the picker. When given, the caller owns the signal and writes it back (typically from <see cref="OnValueChange"/>); the component never writes it.</summary>
    public Signal<ColorValue>? Value { get; set; }

    /// <summary>The initial color when uncontrolled (<see cref="Value"/> is null). Null (the default) starts from red (<c>hsl(0, 100%, 50%)</c>), the color widgets' default.</summary>
    public ColorValue? DefaultValue { get; set; }

    /// <summary>Called with the new color on user changes only (area/slider/wheel/field edits, swatch picks) — never when the caller writes <see cref="Value"/>.</summary>
    /// <remarks>
    /// Deviation from Kobalte's naming: Kobalte calls this <c>onChange</c>; this library's
    /// convention is <c>OnValueChange</c> (see <c>AGENTS.md</c>).
    /// </remarks>
    public Action<ColorValue>? OnValueChange { get; set; }

    /// <summary>The controlled popover open state, owned by the caller. Leave it null (the default) to let the picker keep its own, seeded from <see cref="DefaultOpen"/>.</summary>
    public Signal<bool>? Open { get; set; }

    /// <summary>The initial popover open state when <see cref="Open"/> is not set.</summary>
    public bool DefaultOpen { get; set; }

    /// <summary>Called with the new state when the user opens or closes the popover (trigger toggle, swatch pick with <see cref="CloseOnSelect"/>, Escape, light dismiss) — never when the caller writes <see cref="Open"/>.</summary>
    public Action<bool>? OnOpenChange { get; set; }

    /// <summary>Whether picking a swatch in a bound <see cref="ColorSwatchPicker"/> inside this picker closes the popover (Kobalte's <c>closeOnSelect</c>). Off by default.</summary>
    public bool CloseOnSelect { get; set; }

    /// <summary>Whether the picker is disabled. Publishes <c>data-disabled</c> on the root and every part, disables the trigger and the hidden input and every bound widget, and blocks opening and color changes.</summary>
    public Prop<bool> Disabled { get; set; } = false;

    /// <summary>
    /// The hidden form input's <c>name</c>, used when submitting an HTML form (its value
    /// is the current color's CSS string). When set, the root renders the hidden input
    /// (<c>data-slot="color-picker-hidden-input"</c>); when null it renders none.
    /// </summary>
    public string? Name { get; set; }

    /// <summary>The picker's parts: trigger, content (with the caller's area, sliders, fields and swatch picker), in any order.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var openState = new Controllable<bool>(Open, DefaultOpen);
        var colorState = new ColorState(
            new Controllable<ColorValue>(Value, DefaultValue ?? ColorState.DefaultColor),
            OnValueChange,
            Disabled);
        var state = new ColorPickerState(
            colorState,
            openState,
            OnOpenChange,
            Disabled,
            Name,
            CloseOnSelect);
        Provide(ColorState.Context, colorState);
        Provide(ColorPickerState.Context, state);
        var explicitId = Id;
        var rootId = string.IsNullOrEmpty(explicitId) ? UseId("color-picker") : explicitId!;

        Content hidden = string.IsNullOrEmpty(Name)
            ? Spread()
            : Input(
                Attr("type", "hidden"),
                Part.Slot("color-picker-hidden-input"),
                Attr("tabindex", "-1"),
                Attr("aria-hidden", "true"),
                Attr("name", () => state.Name),
                Value(() => state.Color.Current().ToCssString()),
                Attr("disabled", () => state.Disabled.Value ? "" : null),
                DataState.Disabled(() => state.Disabled.Value));

        var custom = ChildContent;
        var group = new Slot(() => Div(
            Id(rootId),
            Part.Slot("color-picker"),
            Attr("role", "group"),
            Attr("data-color", () => ColorChannelDisplay.Hex(state.Color.Current())),
            DataState.State(() => openState.Value),
            DataState.Disabled(() => state.Disabled.Value),
            Splat(new Content[]
            {
                Style(() => "--nwui-color-picker-value:" + state.Color.Current().ToCssString()),
                Splat(Attributes),
            }),
            custom is null ? Spread() : custom,
            hidden));

        return new Popover
        {
            Open = openState.Signal,
            DefaultOpen = false,
            OnOpenChange = state.HandlePrimitiveOpenChange,
            ChildContent = group,
        }.Render();
    }
}

/// <summary>
/// The button that opens and closes the picker's popover (Kobalte's
/// <c>ColorPicker.Trigger</c> — the popover's trigger, which is also its anchor): a native
/// <c>&lt;button&gt;</c> with <c>aria-haspopup="dialog"</c>, a reactive
/// <c>aria-expanded</c>/<c>aria-controls</c> and <c>data-state</c> from the popover,
/// disabled (with <c>data-disabled</c>) while the picker is disabled. Its accessible name
/// defaults to <c>"Choose color"</c>; a caller's <c>aria-label</c> attribute wins. Without
/// content it shows the current color as a <see cref="ColorSwatch"/> (with the
/// checkerboard hint); with content (typically a <see cref="ColorPickerValueSwatch"/>
/// and/or <see cref="ColorPickerValueText"/>) it shows that. Must be used inside a
/// <see cref="ColorPicker"/> (using it outside throws the context error).
/// </summary>
/// <remarks>
/// Deviation from Kobalte: there is no Intl color name in the accessible name (no
/// <c>"Select color, vibrant Red"</c> here) and no label part to prefix one — use a caller
/// <c>aria-label</c> (or <c>aria-labelledby</c> at a caller-rendered label) when the plain
/// <c>"Choose color"</c> is not enough.
/// </remarks>
public sealed class ColorPickerTrigger : Component
{
    /// <summary>The trigger's content (for example a <see cref="ColorPickerValueSwatch"/> and <see cref="ColorPickerValueText"/>). Null shows the current color as a <see cref="ColorSwatch"/>.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var state = Use(ColorPickerState.Context);
        var merged = new Content[4 + Attributes.Length];
        merged[0] = Part.Slot("color-picker-trigger");
        merged[1] = Attr("aria-label", I18n.Translate(I18nKeys.ColorPickerChooseColor, "Choose color"));
        merged[2] = Attr("disabled", () => state.Disabled.Value ? "" : null);
        merged[3] = DataState.Disabled(() => state.Disabled.Value);
        Array.Copy(Attributes, 0, merged, 4, Attributes.Length);
        var custom = ChildContent;
        var node = new PopoverTrigger
        {
            Attributes = merged,
            ChildContent = custom is null
                ? new Slot(() => new ColorSwatch
                {
                    Color = new Prop<ColorValue?>(() => state.Color.Current()),
                    Checkerboard = true,
                })
                : custom,
        }.Render();
        if (node is Element element)
        {
            state.TriggerElement = element;
            OnCleanup(() =>
            {
                if (ReferenceEquals(state.TriggerElement, element))
                {
                    state.TriggerElement = null;
                }
            });
        }

        return node;
    }
}

/// <summary>
/// The popover panel of a <see cref="ColorPicker"/> (Kobalte's <c>ColorPicker.Content</c>,
/// the popover content part): the primitive popover panel (<c>role="dialog"</c>, placement
/// props below) re-marked as <c>data-slot="color-picker-content"</c>, publishing
/// <c>data-state="open"|"closed"</c> plus <c>data-side</c>/<c>data-align</c> telling where
/// it actually ended up after collision handling. It contains the caller's widgets — a
/// <see cref="ColorArea"/>, sliders, fields and a <see cref="ColorSwatchPicker"/> — which
/// bind to the picker's shared color. Give it an accessible name with <c>aria-label</c> or
/// <c>aria-labelledby</c> attributes. Must be used inside a <see cref="ColorPicker"/>
/// (using it outside throws the context error).
/// </summary>
/// <remarks>
/// Deviations from Kobalte: the placement props are separate <c>Side</c>/<c>Align</c>
/// strings (the primitive's) instead of one composite <c>placement</c> plus
/// <c>gutter</c>/<c>shift</c>/<c>flip</c> options on the root; there is no <c>Portal</c>
/// part (the native popover is already in the top layer) and no label-derived
/// <c>aria-labelledby</c>/<c>aria-label</c> fallback (there is no label part — see
/// <see cref="ColorPicker"/>); the panel stays in the DOM while closed (hidden by the
/// browser as a closed popover) with <c>data-state="closed"</c> instead of unmounting.
/// </remarks>
public sealed class ColorPickerContent : Component
{
    /// <summary>The side of the trigger to place the panel on: <c>top</c>, <c>right</c>, <c>bottom</c> (default) or <c>left</c>.</summary>
    public string Side { get; set; } = "bottom";

    /// <summary>How to line the panel up with the trigger along that side: <c>start</c> (left or top edges), <c>center</c> (default) or <c>end</c> (right or bottom edges).</summary>
    public string Align { get; set; } = "center";

    /// <summary>The gap between the trigger and the panel, in pixels.</summary>
    public double SideOffset { get; set; }

    /// <summary>Moves the panel along the side, in pixels, away from the aligned edge.</summary>
    public double AlignOffset { get; set; }

    /// <summary>The distance to keep from the viewport edges when avoiding collisions, in pixels.</summary>
    public double CollisionPadding { get; set; }

    /// <summary>Flips the panel to the other side and shifts it to stay in the viewport. On by default.</summary>
    public bool AvoidCollisions { get; set; } = true;

    /// <summary>Moves focus to the first tabbable element in the panel (or the panel itself) when it opens. On by default.</summary>
    public bool AutoFocus { get; set; } = true;

    /// <summary>The panel's content: the caller's color widgets.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        _ = Use(ColorPickerState.Context);
        return new PopoverContent
        {
            Side = Side,
            Align = Align,
            SideOffset = SideOffset,
            AlignOffset = AlignOffset,
            CollisionPadding = CollisionPadding,
            AvoidCollisions = AvoidCollisions,
            AutoFocus = AutoFocus,
            Attributes = Part.WithSlot("color-picker-content", Attributes),
            ChildContent = ChildContent,
        }.Render();
    }
}

/// <summary>
/// The picker's color as text (Kobalte's <c>ColorPicker.ValueText</c>): a
/// <c>&lt;span&gt;</c> publishing <c>data-color</c>/<c>data-disabled</c> and rendering the
/// current color formatted in <see cref="Format"/> (hex by default — Kobalte's default
/// display format — with its alpha byte while translucent). Typically placed inside
/// <see cref="ColorPickerTrigger"/> or beside the widgets. Must be used inside a
/// <see cref="ColorPicker"/> (using it outside throws the context error).
/// </summary>
/// <remarks>
/// As on <see cref="SliderValueLabel"/>, <see cref="ChildContent"/> here overrides the
/// computed text when given; Kobalte's value text always renders the computed text.
/// </remarks>
public sealed class ColorPickerValueText : Component
{
    /// <summary>The format the color is displayed in (<see cref="ColorFormat.Hex"/> by default; alpha forms while translucent). Read once at build time; published as <c>data-format</c>.</summary>
    public ColorFormat Format { get; set; } = ColorFormat.Hex;

    /// <summary>Optional overriding content. Without it the part renders the formatted current color.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var state = Use(ColorPickerState.Context);
        var format = Format;
        var formatName = format == ColorFormat.Rgb ? "rgb" : format == ColorFormat.Hsl ? "hsl" : "hex";
        Content content;
        if (ChildContent is not null) content = ChildContent;
        else content = Text(() => ColorPickerState.FormatColor(state.Color.Current(), format));
        return Span(
            Part.Slot("color-picker-value-text"),
            Attr("data-color", () => ColorChannelDisplay.Hex(state.Color.Current())),
            Attr("data-format", formatName),
            DataState.Disabled(() => state.Disabled.Value),
            Splat(Attributes),
            content);
    }
}

/// <summary>
/// A <see cref="ColorSwatch"/> showing the picker's color (Kobalte's
/// <c>ColorPicker.ValueSwatch</c>): the swatch publishes <c>data-color</c>/<c>data-alpha</c>
/// and the <c>--nwui-color</c>/<c>--nwui-color-alpha</c> custom properties for the current
/// color, re-marked as <c>data-slot="color-picker-value-swatch"</c>. Typically placed
/// inside <see cref="ColorPickerTrigger"/>. Must be used inside a <see cref="ColorPicker"/>
/// (using it outside throws the context error).
/// </summary>
/// <remarks>
/// Deviation from Kobalte: like <see cref="ColorSwatch"/> it publishes
/// <c>role="img"</c> with the color's CSS string as its default accessible name
/// (<c>"Transparent"</c> at alpha 0) instead of an Intl color name; a caller
/// <c>aria-label</c> forwarded through the attributes wins over that default. A caller
/// <c>data-color</c> coming through the forwarded attributes does not override the
/// swatch's own reactive publication.
/// </remarks>
public sealed class ColorPickerValueSwatch : Component
{
    /// <summary>Whether the swatch shows the color's alpha. When false, the swatch shows the opaque color. On by default. Reactive.</summary>
    public Prop<bool> RespectAlpha { get; set; } = true;

    /// <summary>Whether the swatch hints at a transparency checkerboard (forwarded to the swatch's <c>Checkerboard</c>). Reactive.</summary>
    public Prop<bool> Checkerboard { get; set; } = false;

    /// <summary>The swatch's content (usually none, or a visually-hidden name for the color).</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var state = Use(ColorPickerState.Context);
        var respectAlpha = RespectAlpha;
        var merged = new Content[2 + Attributes.Length];
        merged[0] = Part.Slot("color-picker-value-swatch");
        merged[1] = DataState.Disabled(() => state.Disabled.Value);
        Array.Copy(Attributes, 0, merged, 2, Attributes.Length);
        return new ColorSwatch
        {
            Color = new Prop<ColorValue?>(() =>
            {
                var current = state.Color.Current();
                return respectAlpha.Value ? current : current.WithAlpha(1.0);
            }),
            Checkerboard = Checkerboard,
            ChildContent = ChildContent,
            Attributes = merged,
        }.Render();
    }
}
