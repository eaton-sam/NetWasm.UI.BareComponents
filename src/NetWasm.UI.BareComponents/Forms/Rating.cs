using System;
using System.Collections.Generic;
using NetWasm.UI;
using NetWasm.UI.BareComponents.Internal;
using NetWasm.UI.Reactive;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents.Forms;

/// <summary>
/// What the items of a <see cref="Rating"/> share: the ownable rating value (see
/// <see cref="Internal.Controllable{T}"/>), the normalized <see cref="Max"/>/<see cref="Step"/>,
/// the disabled/read-only flags and the input <c>name</c>, plus the hover preview (null while
/// the pointer is not over an item). Internal: the rating generates its own items, so no part
/// reads this context from outside — it is provided for symmetry with the other compound
/// components and for the items' own bindings.
/// </summary>
/// <remarks>
/// Modeled on Kobalte's <c>rating-context</c>, simplified to the generated-items shape
/// documented on <see cref="Rating"/>: values are snapped to the <see cref="Step"/> grid and
/// clamped to <c>[0, Max]</c> on every read and write (a caller-supplied signal outside the
/// range displays clamped without being rewritten).
/// </remarks>
internal sealed class RatingState
{
    /// <summary>The context the <see cref="Rating"/> root provides.</summary>
    public static readonly Context<RatingState> Context = new("NetWasm.UI.BareComponents.Rating");

    private readonly Signal<double?> preview = new(null);

    /// <summary>
    /// Creates the shared state for one rating.
    /// </summary>
    /// <param name="value">The ownable rating value.</param>
    /// <param name="onValueChange">Called with the new value on user selections only, or <see langword="null"/>.</param>
    /// <param name="max">The maximum rating (normalized to at least 1 by the root).</param>
    /// <param name="step">The step between ratings (normalized to a positive value by the root).</param>
    /// <param name="disabled">Whether the rating is disabled (reactive).</param>
    /// <param name="readOnly">Whether the rating is read-only (reactive).</param>
    /// <param name="name">The hidden input's <c>name</c> for form submission, as given to the root.</param>
    public RatingState(
        Controllable<double> value,
        Action<double>? onValueChange,
        int max,
        double step,
        Prop<bool> disabled,
        Prop<bool> readOnly,
        string? name)
    {
        ValueState = value;
        OnValueChange = onValueChange;
        Max = max;
        Step = step;
        Disabled = disabled;
        ReadOnly = readOnly;
        Name = name;
    }

    /// <summary>The ownable rating value (controlled signal or one seeded from the default).</summary>
    public Controllable<double> ValueState { get; }

    /// <summary>The value-change callback, fired only for user selections.</summary>
    public Action<double>? OnValueChange { get; }

    /// <summary>The maximum rating (at least 1).</summary>
    public int Max { get; }

    /// <summary>The step between ratings (positive; 0.5 gives half ratings).</summary>
    public double Step { get; }

    /// <summary>Whether the rating is disabled. Read inside reactive lambdas to follow the root's prop.</summary>
    public Prop<bool> Disabled { get; }

    /// <summary>Whether the rating is read-only. Read inside reactive lambdas to follow the root's prop.</summary>
    public Prop<bool> ReadOnly { get; }

    /// <summary>The hidden input's <c>name</c> for form submission, as given to the root.</summary>
    public string? Name { get; }

    /// <summary>
    /// Snaps <paramref name="value"/> to the <see cref="Step"/> grid (rounded to four decimal
    /// places, so binary floating-point noise from the multiplication does not leak into the
    /// published value) and clamps it to <c>[0, Max]</c>. NaN becomes 0.
    /// </summary>
    /// <param name="value">The value to normalize.</param>
    public double Snap(double value)
    {
        if (double.IsNaN(value)) return 0;
        var snapped = Math.Round(value / Step) * Step;
        snapped = Math.Round(snapped * 10000) / 10000;
        if (snapped < 0) return 0;
        if (snapped > Max) return Max;
        return snapped;
    }

    /// <summary>The current rating value, snapped and clamped (tracked). Read inside reactive lambdas.</summary>
    public double CurrentValue() => Snap(ValueState.Value);

    /// <summary>The current rating value, snapped and clamped, without tracking (for event handlers).</summary>
    public double CurrentPeek() => Snap(ValueState.Signal.Peek());

    /// <summary>The hover preview, or <see langword="null"/> while the pointer is away (tracked).</summary>
    public double? PreviewValue() => preview.Value;

    /// <summary>The hover preview without tracking (for event handlers).</summary>
    public double? PreviewPeek() => preview.Peek();

    /// <summary>The value the items display: the hover preview while hovering, otherwise the rating (tracked).</summary>
    public double EffectiveValue() => preview.Value ?? CurrentValue();

    /// <summary>Sets or clears the hover preview (the value is snapped).</summary>
    /// <param name="value">The hovered value, or <see langword="null"/> to clear the preview.</param>
    public void SetPreview(double? value) => preview.Value = value.HasValue ? Snap(value.Value) : null;

    /// <summary>
    /// The user-selection path: ignored while disabled or read-only, otherwise writes the
    /// uncontrolled signal (snapped) and fires <see cref="OnValueChange"/> through
    /// <see cref="Internal.Controllable{T}.Set(T, Action{T})"/> (re-selecting the current
    /// value fires nothing).
    /// </summary>
    /// <param name="value">The newly selected value.</param>
    public void Select(double value)
    {
        if (Disabled.Value || ReadOnly.Value) return;
        ValueState.Set(Snap(value), OnValueChange);
    }

    /// <summary>
    /// The 1-based item the checked state and the tab stop sit on (tracked): the ceiling of
    /// the rating (a half rating checks the item above it, as in Kobalte), or the first item
    /// while the rating is 0 — an intentional improvement over Kobalte, which has no tab stop
    /// at 0 (see <see cref="Rating"/>).
    /// </summary>
    public int TabStopItem()
    {
        var current = CurrentValue();
        if (current <= 0) return 1;
        var item = (int)Math.Ceiling(current);
        if (item < 1) return 1;
        return item > Max ? Max : item;
    }

    /// <summary>Whether <paramref name="item"/> (1-based) is the checked/tabbable item (tracked).</summary>
    /// <param name="item">The item index, 1-based.</param>
    public bool IsCheckedItem(int item)
    {
        var current = CurrentValue();
        return current > 0 && item == (int)Math.Ceiling(current);
    }

    /// <summary>Whether <paramref name="item"/> (1-based) is the tab stop (tracked). See <see cref="TabStopItem"/>.</summary>
    /// <param name="item">The item index, 1-based.</param>
    public bool IsTabStopItem(int item) => item == TabStopItem();

    /// <summary>
    /// Whether <paramref name="item"/> (1-based) is filled by the preview or the rating
    /// (tracked): every item up to the ceiling of the effective value (so a half rating fills
    /// the item above it halfway — see <see cref="IsHalfItem"/>).
    /// </summary>
    /// <param name="item">The item index, 1-based.</param>
    public bool IsHighlightedItem(int item)
    {
        var effective = EffectiveValue();
        return effective > 0 && item <= (int)Math.Ceiling(effective);
    }

    /// <summary>Whether <paramref name="item"/> (1-based) is the half-filled item: the effective value sits halfway into it (tracked).</summary>
    /// <param name="item">The item index, 1-based.</param>
    public bool IsHalfItem(int item)
    {
        var effective = EffectiveValue();
        return effective != Math.Floor(effective) && item == (int)Math.Ceiling(effective);
    }

    /// <summary>The preview formatted for the root's <c>data-preview</c> attribute (tracked); null while not hovering.</summary>
    public string? PreviewDisplay()
    {
        var value = preview.Value;
        return value.HasValue ? Format(value.Value) : null;
    }

    /// <summary>
    /// Formats a (snapped) rating with an ASCII digit loop — no culture tables, no
    /// non-string interpolation: <c>"3"</c>, <c>"2.5"</c>, <c>"0.25"</c>. Internal values are
    /// bounded by <see cref="Max"/>, so the integer part fits an <see cref="int"/>.
    /// </summary>
    /// <param name="value">The value to format.</param>
    public static string Format(double value)
    {
        if (double.IsNaN(value)) value = 0;
        if (double.IsInfinity(value)) value = value > 0 ? 10000 : 0;
        var scaled = (long)Math.Round(value * 10000);
        if (scaled == 0) return "0";
        var negative = scaled < 0;
        if (negative) scaled = -scaled;
        var integer = TextFieldState.FormatInt((int)(scaled / 10000));
        var prefix = negative ? "-" + integer : integer;
        var fraction = (int)(scaled % 10000);
        if (fraction == 0) return prefix;
        var digits = new char[4];
        for (var i = 3; i >= 0; i--)
        {
            digits[i] = (char)('0' + fraction % 10);
            fraction /= 10;
        }

        var end = 4;
        while (end > 0 && digits[end - 1] == '0') end--;
        return prefix + "." + new string(digits, 0, end);
    }
}

/// <summary>
/// A rating control (modeled on Kobalte's <c>Rating.Root</c>, following its radiogroup ARIA —
/// not a slider): a <c>&lt;div role="radiogroup"&gt;</c> rendering <see cref="Max"/> item
/// buttons of <c>role="radio"</c> in a row plus a hidden text input that carries the value in
/// a form. The rating is an ownable triple
/// (<see cref="Value"/>/<see cref="DefaultValue"/>/<see cref="OnValueChange"/>); values are
/// clamped to <c>[0, Max]</c> and snapped to <see cref="Step"/> (0.5 gives half ratings).
/// </summary>
/// <remarks>
/// <para>
/// Every item publishes <c>data-slot="rating-item"</c>, <c>data-value</c> (its integer value),
/// <c>data-slot-value</c>, <c>aria-checked</c> and <c>data-checked</c> on the item the rating
/// checks (the ceiling for a half rating, as in Kobalte), and — from the hover preview while
/// the pointer is over the control, else from the rating — <c>data-filled</c> and its alias
/// <c>data-highlighted</c> on the filled items and <c>data-half</c> on a half-filled one. The
/// root publishes the preview as <c>data-preview</c> (absent while not hovering) plus
/// <c>data-disabled</c>/<c>data-readonly</c>. Pointer-enter on an item previews that item's
/// value; pointer-leave on the root restores the rating's display. Clicking an item selects
/// the previewed (or its own) value. Keyboard: ArrowRight/ArrowUp increase by
/// <see cref="Step"/>, ArrowLeft/ArrowDown decrease (clamped at 0), Home selects the minimum
/// rating (<see cref="Step"/>) and End selects <see cref="Max"/>; each keypress also moves
/// focus to the item the new value checks (the first item at 0). One item is tabbable (roving
/// tabindex): the checked item, or the first item at 0. Space/Enter activate the focused
/// native button, which selects its item. Every item carries an
/// <c>aria-label</c> resolved through the nearest <see cref="I18nProvider"/>
/// (<c>"1 star"</c>, <c>"2 stars"</c>, … by default; see <see cref="I18nKeys.RatingStar"/>),
/// and a visually hidden
/// <c>data-slot="rating-hidden-input"</c> text input always carries the formatted value with
/// the root's <see cref="Name"/> for form submission. The <c>role="radiogroup"</c> root carries
/// a default accessible name resolved through the nearest <see cref="I18nProvider"/> under
/// <see cref="I18nKeys.RatingLabel"/> (English <c>"Rating"</c> by default); a caller
/// <c>aria-label</c> attribute (or an <c>aria-labelledby</c> at a caller-rendered label) splatted
/// on the root wins over it.
/// </para>
/// <para>
/// Deviations from Kobalte: the items are generated from <see cref="Max"/> (Kobalte composes
/// <c>Rating.Item</c>/<c>Control</c>/<c>ItemControl</c> parts by hand and counts them); item
/// content comes from the <see cref="Item"/> slot (receiving the item's integer value) or a
/// default <c>★</c>. There are no label/description/error/item sub-parts and no
/// <c>allowHalf</c> flag (<see cref="Step"/> covers it) or orientation prop (horizontal only).
/// Hovering previews whole items on pointer-enter (Kobalte previews to the half by pointer
/// position within the item on pointer-move; NetWasm.UI events carry no pointer position this
/// library can use, so half ratings come from the keyboard). At value 0 the first item is the
/// tab stop (see <see cref="RatingState.TabStopItem"/>): an intentional improvement over
/// Kobalte, which has no tab stop at 0 — there the rating is unreachable by keyboard until a
/// value exists, whereas here the first item is always tabbable so the keyboard can reach it
/// and rate with the arrow keys. Home selects <see cref="Step"/>
/// (the minimum rating; Kobalte selects 1, which is the same at the default step). While
/// read-only or disabled the arrow keys do nothing at all (Kobalte still moves focus while
/// read-only). The hidden input is always rendered rather than an explicit part (it submits
/// only when <see cref="Name"/> is set, as in Kobalte). There is no <c>required</c>/
/// <c>validationState</c> and no <c>as</c> polymorphism (library-wide v1 decision): the items
/// are always native <c>&lt;button&gt;</c>s (Kobalte's are <c>&lt;div role="radio"&gt;</c>s),
/// and the value-change callback follows the library convention (<see cref="OnValueChange"/>,
/// not Kobalte's <c>onChange</c>). A form reset does not restore <see cref="DefaultValue"/>.
/// </para>
/// </remarks>
public sealed class Rating : Component
{
    /// <summary>The controlled rating value. When given, the caller owns the signal and writes it back (typically from <see cref="OnValueChange"/>); the component never writes it. Displayed clamped to [0, <see cref="Max"/>] and snapped to <see cref="Step"/>.</summary>
    public Signal<double>? Value { get; set; }

    /// <summary>The initial rating when uncontrolled (<see cref="Value"/> is null). Defaults to 0 (no rating).</summary>
    public double DefaultValue { get; set; }

    /// <summary>Called with the new rating on user selections only — never when the caller writes <see cref="Value"/>.</summary>
    /// <remarks>
    /// Deviation from Kobalte's naming: Kobalte calls this <c>onChange</c>; this library's
    /// convention is <c>OnValueChange</c> (see <c>AGENTS.md</c>).
    /// </remarks>
    public Action<double>? OnValueChange { get; set; }

    /// <summary>The number of items (stars). Defaults to 5; values below 1 count as 1.</summary>
    public int Max { get; set; } = 5;

    /// <summary>The step between ratings. 1 (the default) gives whole ratings; 0.5 gives half ratings (keyboard-selectable; pointer preview is whole-item). Values that are not positive count as 1.</summary>
    public double Step { get; set; } = 1;

    /// <summary>Whether the rating is disabled. Publishes <c>data-disabled</c> on the root, every item and the hidden input, disables the item buttons, and blocks hover preview and selections.</summary>
    public Prop<bool> Disabled { get; set; } = false;

    /// <summary>Whether the rating is read-only. Publishes <c>data-readonly</c> on the root, every item and the hidden input (<c>aria-readonly</c> on the root and items), and blocks hover preview and selections; the items stay focusable.</summary>
    public Prop<bool> ReadOnly { get; set; } = false;

    /// <summary>The hidden input's <c>name</c>, used when submitting an HTML form (the formatted rating is its value). Null submits nothing.</summary>
    public string? Name { get; set; }

    /// <summary>
    /// The item content, receiving the item's integer value (1..Max). Rendered inside each item
    /// button; without it the item shows a default <c>★</c>.
    /// </summary>
    public Slot<double>? Item { get; set; }

    protected override Node Build()
    {
        var max = Max < 1 ? 1 : Max;
        var step = Step <= 0 || double.IsNaN(Step) ? 1 : Step;
        var state = new RatingState(
            new Controllable<double>(Value, DefaultValue),
            OnValueChange,
            max,
            step,
            Disabled,
            ReadOnly,
            Name);
        Provide(RatingState.Context, state);
        var hiddenId = UseId("rating");
        var itemSlot = Item;
        var disabledProp = Disabled;
        var readOnlyProp = ReadOnly;
        var elements = new List<Element>();
        var items = new Content[max];

        void HandleKey(string? key)
        {
            if (disabledProp.Value || readOnlyProp.Value) return;
            var current = state.CurrentPeek();
            double? requested = null;
            if (key == "ArrowRight" || key == "ArrowUp") requested = current + step;
            else if (key == "ArrowLeft" || key == "ArrowDown") requested = current - step;
            else if (key == "Home") requested = step;
            else if (key == "End") requested = max;
            if (requested is null) return;

            state.Select(requested.Value);
            var snapped = state.Snap(requested.Value);
            var index = (int)Math.Ceiling(snapped);
            if (index < 1) index = 1;
            if (index > max) index = max;
            elements[index - 1].Focus();
        }

        for (var i = 1; i <= max; i++)
        {
            var itemIndex = i;
            var itemValue = (double)i;
            Element button = null!;
            Content itemContent = itemSlot is null ? (Content)Text("★") : itemSlot.With(itemValue);
            button = Html.Button(
                Attr("type", "button"),
                Attr("role", "radio"),
                Part.Slot("rating-item", TextFieldState.FormatInt(itemIndex)),
                Attr("data-value", RatingState.Format(itemValue)),
                Attr("aria-label", itemIndex == 1
                    ? I18n.Translate(I18nKeys.RatingStar, "{0} star", RatingState.Format(itemValue))
                    : I18n.Translate(I18nKeys.RatingStars, "{0} stars", RatingState.Format(itemValue))),
                Attr("aria-checked", () => state.IsCheckedItem(itemIndex) ? "true" : "false"),
                Attr("tabindex", () => state.IsTabStopItem(itemIndex) ? "0" : "-1"),
                Attr("disabled", () => disabledProp.Value ? "" : null),
                Attr("aria-disabled", () => disabledProp.Value ? "true" : null),
                Attr("aria-readonly", () => readOnlyProp.Value ? "true" : null),
                DataState.Disabled(() => disabledProp.Value),
                Attr("data-readonly", () => readOnlyProp.Value ? "" : null),
                Attr("data-checked", () => state.IsCheckedItem(itemIndex) ? "" : null),
                Attr("data-filled", () => state.IsHighlightedItem(itemIndex) ? "" : null),
                Attr("data-highlighted", () => state.IsHighlightedItem(itemIndex) ? "" : null),
                Attr("data-half", () => state.IsHalfItem(itemIndex) ? "" : null),
                On("pointerenter", e =>
                {
                    if (e.PointerType == "touch") return;
                    if (disabledProp.Value || readOnlyProp.Value) return;
                    state.SetPreview(itemValue);
                }),
                OnClick(() =>
                {
                    if (disabledProp.Value || readOnlyProp.Value) return;
                    var selected = state.PreviewPeek() ?? itemValue;
                    state.Select(selected);
                    state.SetPreview(null);
                    button.Focus();
                }),
                OnKeyDown(e => HandleKey(e.Key)),
                itemContent);
            elements.Add(button);
            items[i - 1] = button;
        }

        var hidden = Input(
            Id(hiddenId),
            Attr("type", "text"),
            Part.Slot("rating-hidden-input"),
            Attr("tabindex", "-1"),
            Attr("aria-hidden", "true"),
            Style(SwitchState.VisuallyHiddenStyle),
            Attr("name", () => state.Name),
            Value(() => RatingState.Format(state.CurrentValue())),
            Attr("disabled", () => disabledProp.Value ? "" : null),
            Attr("readonly", () => readOnlyProp.Value ? "" : null),
            DataState.Disabled(() => disabledProp.Value),
            Attr("data-readonly", () => readOnlyProp.Value ? "" : null));

        return Div(
            Part.Slot("rating"),
            Attr("role", "radiogroup"),
            Attr("aria-label", I18n.Translate(I18nKeys.RatingLabel, "Rating")),
            Attr("aria-orientation", "horizontal"),
            DataState.Orientation("horizontal"),
            Attr("aria-disabled", () => disabledProp.Value ? "true" : null),
            Attr("aria-readonly", () => readOnlyProp.Value ? "true" : null),
            Attr("data-preview", () => state.PreviewDisplay()),
            DataState.Disabled(() => disabledProp.Value),
            Attr("data-readonly", () => readOnlyProp.Value ? "" : null),
            Splat(Attributes),
            On("pointerleave", e =>
            {
                if (e.PointerType == "touch") return;
                state.SetPreview(null);
            }),
            Spread(items),
            hidden);
    }
}
