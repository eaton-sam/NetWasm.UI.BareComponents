using System;
using NetWasm.UI;
using NetWasm.UI.BareComponents.Internal;
using NetWasm.UI.BareComponents.Date;
using NetWasm.UI.Reactive;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents.Forms;

/// <summary>
/// What the parts of a <see cref="DatePicker"/> share: the <see cref="DateFieldState"/> for
/// its segmented input (value, segment texts, bounds, invalid sync), the popover's ownable
/// open state, the disabled/read-only flags and the calendar knobs the default calendar
/// reads. Internal: callers talk to the parts only, and a part used outside its root throws
/// when it reads this context.
/// </summary>
/// <remarks>
/// Modeled on Kobalte's <c>date-picker-context</c>: the calendar inside the popover is wired
/// to the picker's value, and a selection commits through the field (re-seeding its segments
/// and reporting <see cref="DateField.OnValueChange"/>) and, in this library's single
/// selection, Kobalte's default <c>closeOnSelect</c> for <c>"single"</c> mode, closes the
/// popover through the user-change path. The open state is handed to the primitive popover
/// as its owned signal, so trigger toggles, Escape and light dismiss report exactly like
/// <see cref="Popover"/>'s.
/// </remarks>
internal sealed class DatePickerState
{
    /// <summary>The context the <see cref="DatePicker"/> root provides and its parts read.</summary>
    public static readonly Context<DatePickerState> Context = new("NetWasm.UI.BareComponents.DatePicker");

    /// <summary>
    /// Creates the shared state for one date picker.
    /// </summary>
    /// <param name="form">The shared form-control wiring (also held by <paramref name="field"/>).</param>
    /// <param name="field">The segmented field's state (value/segments shared with the calendar).</param>
    /// <param name="open">The popover's ownable open state.</param>
    /// <param name="onOpenChange">Called when the user opens/closes the popover, or <see langword="null"/>.</param>
    /// <param name="disabled">Whether the picker is disabled (reactive).</param>
    /// <param name="readOnly">Whether the picker is read-only (reactive).</param>
    /// <param name="minValue">The minimum selectable date, or <see langword="null"/>.</param>
    /// <param name="maxValue">The maximum selectable date, or <see langword="null"/>.</param>
    /// <param name="isDateDisabled">Reports dates unavailable beyond the bounds, or <see langword="null"/>.</param>
    /// <param name="numberOfMonths">Months the default calendar shows per page (at least 1).</param>
    /// <param name="firstDayOfWeek">The default calendar's first day of the week, <c>0..6</c>.</param>
    /// <param name="closeOnSelect">Whether a calendar selection closes the popover.</param>
    public DatePickerState(
        FormControlState form,
        DateFieldState field,
        Controllable<bool> open,
        Action<bool>? onOpenChange,
        Prop<bool> disabled,
        Prop<bool> readOnly,
        DateValue? minValue,
        DateValue? maxValue,
        Func<DateValue, bool>? isDateDisabled,
        int numberOfMonths,
        int firstDayOfWeek,
        bool closeOnSelect)
    {
        Form = form;
        Field = field;
        OpenState = open;
        OnOpenChange = onOpenChange;
        Disabled = disabled;
        ReadOnly = readOnly;
        MinValue = minValue;
        MaxValue = maxValue;
        IsDateDisabled = isDateDisabled;
        NumberOfMonths = numberOfMonths;
        FirstDayOfWeek = firstDayOfWeek;
        CloseOnSelect = closeOnSelect;
    }

    /// <summary>The shared form-control wiring: input id, flags and description/error registrations.</summary>
    public FormControlState Form { get; }

    /// <summary>The segmented field's state: the ownable value and segment texts the calendar commits into.</summary>
    public DateFieldState Field { get; }

    /// <summary>The popover's ownable open state (controlled signal or one seeded from the default).</summary>
    public Controllable<bool> OpenState { get; }

    /// <summary>The open-change callback, fired only for user changes (the primitive writes the signal first, as <see cref="Popover"/> documents).</summary>
    public Action<bool>? OnOpenChange { get; }

    /// <summary>Whether the picker is disabled. Read inside reactive lambdas to follow the root's prop.</summary>
    public Prop<bool> Disabled { get; }

    /// <summary>Whether the picker is read-only. Read inside reactive lambdas to follow the root's prop.</summary>
    public Prop<bool> ReadOnly { get; }

    /// <summary>The minimum selectable date, or <see langword="null"/> (unbounded).</summary>
    public DateValue? MinValue { get; }

    /// <summary>The maximum selectable date, or <see langword="null"/> (unbounded).</summary>
    public DateValue? MaxValue { get; }

    /// <summary>Reports dates unavailable beyond the bounds for the default calendar, or <see langword="null"/>.</summary>
    public Func<DateValue, bool>? IsDateDisabled { get; }

    /// <summary>Months the default calendar shows per page (at least 1).</summary>
    public int NumberOfMonths { get; }

    /// <summary>The default calendar's first day of the week, <c>0..6</c> (0 = Sunday).</summary>
    public int FirstDayOfWeek { get; }

    /// <summary>Whether a calendar selection closes the popover (Kobalte's <c>closeOnSelect</c>, default true in single-selection mode).</summary>
    public bool CloseOnSelect { get; }

    /// <summary>The rendered trigger button (assigned by <see cref="DatePickerTrigger"/> while it builds, cleared on its cleanup), so a selection-close can return focus to it. Null when no trigger is rendered.</summary>
    public Element? TriggerElement { get; set; }

    /// <summary>
    /// Forwards a primitive-popover open change to the caller's callback. The primitive has
    /// already written the (possibly caller's) signal, as is the <see cref="Popover"/> convention,
    /// so this only reports. One exception: an <em>opening</em> requested while the picker is
    /// disabled or read-only is reverted without reporting; the trigger carries the native
    /// <c>disabled</c> attribute (which blocks the click in a browser), and the primitive's
    /// toggle handler itself is unconditional, so the revert keeps the guarantee anywhere a
    /// click can still be dispatched.
    /// </summary>
    /// <param name="open">The new open state the user chose.</param>
    public void HandlePrimitiveOpenChange(bool open)
    {
        if (open && (Disabled.Value || ReadOnly.Value))
        {
            OpenState.Signal.Value = false;
            return;
        }

        OnOpenChange?.Invoke(open);
    }

    /// <summary>
    /// The calendar's commit path (its <c>OnValueChange</c>): re-seeds the field's segments
    /// from the picked date, writes it through the field's controllable (the calendar treats
    /// the shared signal as caller-owned and never writes it, so the field must, in
    /// uncontrolled mode that writes the signal, in controlled mode it only reports through
    /// <see cref="DateField.OnValueChange"/>), then closes the popover when
    /// <see cref="CloseOnSelect"/> is set.
    /// </summary>
    /// <param name="picked">The date the user picked, or <see langword="null"/> (the calendar never selects null; ignored).</param>
    public void HandleCalendarSelect(DateValue? picked)
    {
        if (!picked.HasValue) return;
        Field.SetValueFromCalendar(picked.Value);
        Field.ValueState.Set(picked, Field.OnValueChange);
        if (CloseOnSelect) ClosePopover();
    }

    /// <summary>
    /// Closes the popover through the user-change path: writes the open signal and reports
    /// <see langword="false"/>, once, then returns focus to the trigger on the next tick. The
    /// deferral matters mid-selection: the calendar's click/key path refocuses the picked day
    /// button right after this callback returns (the panel's focus restore only runs for a
    /// browser dismissal, not for this programmatic close), so the trigger focus must land
    /// after it: the <c>After(0, …)</c> pattern <see cref="MenuSubmenu"/> uses. The focus is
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
}

/// <summary>
/// A date picker (modeled on Kobalte's <c>DatePicker.Root</c>): a calendar popover anchored
/// to a trigger button, composed from <see cref="DateField"/> (the segmented input and its
/// state), the <see cref="Popover"/> primitive and <see cref="Calendar"/>. The root is a
/// <c>&lt;div role="group"&gt;</c> providing the state its parts share (a
/// <see cref="FormControlState"/>, the <see cref="DateFieldState"/> so the date-field parts
/// work inside it, and the picker state), publishing <c>data-state="open"|"closed"</c> for
/// the popover plus the field dataset. Its parts are <see cref="DatePickerLabel"/>,
/// <see cref="DatePickerTrigger"/> (usually wrapping a <see cref="DatePickerValue"/> or the
/// default glyph), optionally the date-field segments, <see cref="DatePickerContent"/>
/// (containing the wired <see cref="DatePickerCalendar"/> by default, or the caller's own
/// content), <see cref="DatePickerDescription"/> and <see cref="DatePickerError"/>. While
/// <see cref="Name"/> is set the root also renders the hidden form input itself
/// (<c>data-slot="date-picker-hidden-input"</c>) carrying the ISO date.
/// </summary>
/// <remarks>
/// <para>
/// The value is an ownable triple
/// (<see cref="Value"/>/<see cref="DefaultValue"/>/<see cref="OnValueChange"/>) shared by the
/// segmented input and the calendar: typing a complete date or picking a day commits it
/// (callbacks fire only for user changes). The popover is its own ownable triple
/// (<see cref="Open"/>/<see cref="DefaultOpen"/>/<see cref="OnOpenChange"/>): the trigger
/// toggles it, Escape and an outside click dismiss it, and selecting a date closes it
/// (<see cref="CloseOnSelect"/>, on by default and matching Kobalte's single-selection
/// behavior).
/// <see cref="Id"/> is the first segment input's id, as on <see cref="DateField"/> (null
/// generates one with <c>UseId("date-picker")</c>).
/// </para>
/// <para>
/// Deviations from Kobalte: single selection only (upstream also offers <c>multiple</c> and
/// <c>range</c> modes, which stay open/on second-pick, not ported); there is no ICU/locale;
/// <see cref="DatePickerValue"/> shows the ISO date, month/weekday names are the calendar's
/// fixed English, and <see cref="NumberOfMonths"/>/<see cref="FirstDayOfWeek"/> replace its
/// <c>visibleDuration { months }</c>/locale week start. There are no <c>Portal</c>/<c>Anchor</c>/
/// <c>Arrow</c> parts (the native popover is already in the top layer, and the trigger is the
/// anchor; see <see cref="Popover"/>); the segmented input reuses the
/// <see cref="DateFieldInput"/> parts inside the picker rather than picker-specific input
/// parts, since upstream's picker has no segmented input at all (its trigger shows the
/// value). There is no <c>validationState</c> enum or <c>Form</c> error distribution yet
/// (<see cref="Invalid"/> is a <see cref="Prop{T}"/> bool, so no <c>data-valid</c> is
/// published; see <see cref="FormControlState"/>), the error part is named
/// <see cref="DatePickerError"/> (Kobalte's <c>ErrorMessage</c>), the value/open callbacks
/// follow the library convention (<see cref="OnValueChange"/>/<see cref="OnOpenChange"/>, not
/// Kobalte's <c>onChange</c>/<c>onOpenChange</c> props on the calendar/popover options), the
/// hidden input is rendered by the root when <see cref="Name"/> is set (as
/// <see cref="NumberField"/> does), <see cref="IsDateDisabled"/> is this library's name for
/// upstream's <c>isDateUnavailable</c>, and there is no <c>as</c> polymorphism (library-wide
/// v1 decision). A part used outside a <see cref="DatePicker"/> throws the context error
/// (<c>No value provided for context 'NetWasm.UI.BareComponents.DatePicker'</c>).
/// </para>
/// </remarks>
public sealed class DatePicker : Component
{
    /// <summary>
    /// The first segment input's id. Null (the default) generates one with
    /// <c>UseId("date-picker")</c>; the label, description and error ids derive from it as
    /// <c>&lt;id&gt;-label</c>, <c>&lt;id&gt;-description</c> and <c>&lt;id&gt;-error</c>.
    /// </summary>
    public string? Id { get; set; }

    /// <summary>The controlled date value, shared by the segmented input and the calendar. When given, the caller owns the signal and writes it back (typically from <see cref="OnValueChange"/>); the component never writes it.</summary>
    public Signal<DateValue?>? Value { get; set; }

    /// <summary>The initial date when uncontrolled (<see cref="Value"/> is null). Defaults to none.</summary>
    public DateValue? DefaultValue { get; set; }

    /// <summary>Called with the new date on user edits and calendar selections only; never when the caller writes <see cref="Value"/>. An incomplete segmented edit reports <see langword="null"/>.</summary>
    /// <remarks>
    /// Deviation from Kobalte's naming: Kobalte calls this <c>onChange</c>; this library's
    /// convention is <c>OnValueChange</c> (see <c>AGENTS.md</c>).
    /// </remarks>
    public Action<DateValue?>? OnValueChange { get; set; }

    /// <summary>The controlled popover open state, owned by the caller. Leave it null (the default) to let the picker keep its own, seeded from <see cref="DefaultOpen"/>.</summary>
    public Signal<bool>? Open { get; set; }

    /// <summary>The initial popover open state when <see cref="Open"/> is not set.</summary>
    public bool DefaultOpen { get; set; }

    /// <summary>Called with the new state when the user opens or closes the popover (trigger toggle, calendar selection, Escape, light dismiss); never when the caller writes <see cref="Open"/>.</summary>
    public Action<bool>? OnOpenChange { get; set; }

    /// <summary>The minimum selectable date (inclusive), for both the segments and the calendar. Read once at build time.</summary>
    public DateValue? MinValue { get; set; }

    /// <summary>The maximum selectable date (inclusive), for both the segments and the calendar. Read once at build time.</summary>
    public DateValue? MaxValue { get; set; }

    /// <summary>Reports dates unavailable beyond <see cref="MinValue"/>/<see cref="MaxValue"/> in the default calendar (Kobalte's <c>isDateUnavailable</c>). Null means every in-bounds date is available. Read once at build time.</summary>
    public Func<DateValue, bool>? IsDateDisabled { get; set; }

    /// <summary>How many months the default calendar shows per page (Kobalte's <c>visibleDuration</c> in months). Defaults to 1; values below 1 count as 1. Read once at build time.</summary>
    public int NumberOfMonths { get; set; } = 1;

    /// <summary>The first day of the week for the default calendar, <c>0</c> = Sunday … <c>6</c> = Saturday. Defaults to 0; normalized modulo 7. Read once at build time.</summary>
    public int FirstDayOfWeek { get; set; }

    /// <summary>The date an untouched segment materializes on ArrowUp/ArrowDown, and the default calendar's starting month when no date is selected is still today (the calendar has no placeholder prop; this affects only the segments). Null uses today for the segments.</summary>
    public DateValue? PlaceholderValue { get; set; }

    /// <summary>Whether selecting a date in the calendar closes the popover. On by default (Kobalte's single-selection behavior).</summary>
    public bool CloseOnSelect { get; set; } = true;

    /// <summary>Whether the picker is disabled. Publishes <c>data-disabled</c> on the root and every part, disables the trigger and the calendar, and blocks edits.</summary>
    public Prop<bool> Disabled { get; set; } = false;

    /// <summary>Whether the picker is required. Publishes <c>data-required</c> on the root and every part and marks the segment inputs required.</summary>
    public Prop<bool> Required { get; set; } = false;

    /// <summary>Whether the picker is read-only. Publishes <c>data-readonly</c> on the root and every part, disables the trigger (Kobalte's trigger is disabled while read-only), and blocks edits and calendar selection.</summary>
    public Prop<bool> ReadOnly { get; set; } = false;

    /// <summary>Whether the picker is invalid. Publishes <c>data-invalid</c> on the root and every part and <c>aria-invalid</c> on the segments; OR-ed with the segment-invalid state.</summary>
    public Prop<bool> Invalid { get; set; } = false;

    /// <summary>
    /// The hidden form input's <c>name</c>, used when submitting an HTML form (its value is
    /// the committed date in ISO form, empty while there is none). When set, the root renders
    /// the hidden input (<c>data-slot="date-picker-hidden-input"</c>); when null it renders
    /// none.
    /// </summary>
    public string? Name { get; set; }

    /// <summary>The picker's parts: label, segmented input and/or trigger, content, description and error, in any order.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var explicitId = Id;
        var inputId = string.IsNullOrEmpty(explicitId) ? UseId("date-picker") : explicitId!;
        var effectiveInvalid = new Signal<bool>(false);
        var form = new FormControlState(inputId, Required, Disabled, new Prop<bool>(() => effectiveInvalid.Value));
        var openState = new Controllable<bool>(Open, DefaultOpen);
        var field = new DateFieldState(
            form,
            effectiveInvalid,
            Invalid,
            new Controllable<DateValue?>(Value, DefaultValue),
            OnValueChange,
            ReadOnly,
            MinValue,
            MaxValue,
            Name,
            PlaceholderValue ?? DateValue.Today);
        var state = new DatePickerState(
            form,
            field,
            openState,
            OnOpenChange,
            Disabled,
            ReadOnly,
            MinValue,
            MaxValue,
            IsDateDisabled,
            NumberOfMonths < 1 ? 1 : NumberOfMonths,
            DateMath.NormalizeDayOfWeek(FirstDayOfWeek),
            CloseOnSelect);
        Provide(FormControlState.Context, form);
        Provide(DateFieldState.Context, field);
        Provide(DatePickerState.Context, state);
        _ = new Effect(() => field.SyncExternalValue());
        _ = new Effect(() => field.SyncInvalid());

        Content hidden = string.IsNullOrEmpty(Name)
            ? Spread()
            : Input(
                Attr("type", "hidden"),
                Part.Slot("date-picker-hidden-input"),
                Attr("name", () => state.Field.Name),
                Attr("aria-hidden", "true"),
                Value(() =>
                {
                    var current = DateFieldState.ValidOrNull(state.Field.ValueState.Value);
                    return current.HasValue ? current.Value.ToString() : "";
                }),
                DateFieldData.Dataset(field));

        var custom = ChildContent;
        var group = new Slot(() => Div(
            Part.Slot("date-picker"),
            Attr("role", "group"),
            DataState.State(() => openState.Value),
            DateFieldData.Dataset(field),
            Attr("aria-invalid", () => effectiveInvalid.Value ? "true" : null),
            Splat(Attributes),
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
/// The label that names the picker: the shared <see cref="FormControlLabel"/> (native
/// <c>&lt;label&gt;</c>, <c>for</c> at the first segment input, own id <c>&lt;id&gt;-label</c>,
/// required indicator) re-marked as <c>data-slot="date-picker-label"</c>. Must be used inside
/// a <see cref="DatePicker"/> (using it outside throws the context error).
/// </summary>
public sealed class DatePickerLabel : Component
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
        var state = Use(DatePickerState.Context);
        return new FormControlLabel
        {
            ChildContent = ChildContent,
            RequiredIndicator = RequiredIndicator,
            Attributes = DateFieldData.LabelAttributes(state.Field, "date-picker-label", Attributes),
        }.Render();
    }
}

/// <summary>
/// The description that gives the user more information on the picker: the shared
/// <see cref="FormControlDescription"/> (id <c>&lt;id&gt;-description</c>) re-marked as
/// <c>data-slot="date-picker-description"</c>. While rendered it registers itself, so the
/// segments' <c>aria-describedby</c> references it. Must be used inside a
/// <see cref="DatePicker"/> (using it outside throws the context error).
/// </summary>
public sealed class DatePickerDescription : Component
{
    /// <summary>The description's text/content.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var state = Use(DatePickerState.Context);
        return new FormControlDescription
        {
            ChildContent = ChildContent,
            Attributes = DateFieldData.LabelAttributes(state.Field, "date-picker-description", Attributes),
        }.Render();
    }
}

/// <summary>
/// The error message that tells the user how to fix the picker: the shared
/// <see cref="FormControlError"/> (id <c>&lt;id&gt;-error</c>, <c>role="alert"</c>) re-marked as
/// <c>data-slot="date-picker-error"</c>. While rendered it registers itself, so the segments'
/// <c>aria-describedby</c> references it; the caller controls its presence (typically while
/// the picker is invalid). Must be used inside a <see cref="DatePicker"/> (using it outside
/// throws the context error).
/// </summary>
/// <remarks>
/// Deviation from Kobalte's naming: Kobalte calls this part <c>ErrorMessage</c>; this library
/// uses <see cref="DatePickerError"/> to match <see cref="FormControlError"/>.
/// </remarks>
public sealed class DatePickerError : Component
{
    /// <summary>The error message's text/content.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var state = Use(DatePickerState.Context);
        return new FormControlError
        {
            ChildContent = ChildContent,
            Attributes = DateFieldData.LabelAttributes(state.Field, "date-picker-error", Attributes),
        }.Render();
    }
}

/// <summary>
/// The button that opens and closes the picker's calendar popover (Kobalte's
/// <c>DatePicker.Trigger</c>: the popover's trigger, which is also its anchor): a native
/// <c>&lt;button&gt;</c> with <c>aria-haspopup="dialog"</c>, a reactive
/// <c>aria-expanded</c>/<c>aria-controls</c> and <c>data-state</c> from the popover, disabled
/// (with <c>data-disabled</c>) while the picker is disabled or read-only. Its accessible name
/// defaults to <c>"Choose date"</c> (English until an <c>I18nProvider</c> exists); a caller's
/// <c>aria-label</c> attribute wins. Without content it shows a calendar glyph; with content
/// (typically a <see cref="DatePickerValue"/>) it shows that. When a calendar selection
/// closes the popover (<see cref="DatePicker.CloseOnSelect"/>), focus returns to this button.
/// Must be used inside a <see cref="DatePicker"/> (using it outside throws the context error).
/// </summary>
public sealed class DatePickerTrigger : Component
{
    /// <summary>The trigger's content (for example a <see cref="DatePickerValue"/>). Null shows a calendar glyph.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var state = Use(DatePickerState.Context);
        var merged = new Content[4 + Attributes.Length];
        merged[0] = Part.Slot("date-picker-trigger");
        merged[1] = Attr("aria-label", I18n.Translate(I18nKeys.DatePickerChooseDate, "Choose date"));
        merged[2] = Attr("disabled", () => state.Disabled.Value || state.ReadOnly.Value ? "" : null);
        merged[3] = Attr("data-disabled", () => state.Disabled.Value ? "" : null);
        Array.Copy(Attributes, 0, merged, 4, Attributes.Length);
        var node = new PopoverTrigger
        {
            Attributes = merged,
            ChildContent = ChildContent is null ? new Slot(() => Text("🗓")) : ChildContent,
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
/// The selected-date display of a <see cref="DatePicker"/> (Kobalte's
/// <c>DatePicker.Value</c>): a <c>&lt;span&gt;</c> showing the committed date in ISO form
/// (<c>yyyy-MM-dd</c>), or <see cref="ChildContent"/> as the placeholder while no date is
/// selected (publishing <c>data-placeholder-shown</c> then). Without content the placeholder
/// is <c>"Pick a date"</c>. Typically placed inside <see cref="DatePickerTrigger"/>. Must be
/// used inside a <see cref="DatePicker"/> (using it outside throws the context error).
/// </summary>
/// <remarks>
/// Deviation from Kobalte: the formatted value is ISO, not locale-formatted (there is no
/// ICU/locale here).
/// </remarks>
public sealed class DatePickerValue : Component
{
    /// <summary>The placeholder content shown while no date is selected. Null shows <c>"Pick a date"</c>.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var state = Use(DatePickerState.Context);
        var fallback = ChildContent;
        var pickDate = I18n.Translate(I18nKeys.DatePickerPickDate, "Pick a date");
        DateValue? Current() => DateFieldState.ValidOrNull(state.Field.ValueState.Value);
        return Span(
            Part.Slot("date-picker-value"),
            Attr("data-placeholder-shown", () => Current().HasValue ? null : ""),
            DateFieldData.Dataset(state.Field),
            Splat(Attributes),
            When(
                () => Current().HasValue,
                () => Span(Text(() => Current()!.Value.ToString())),
                () => fallback is null ? Span(Text(pickDate)) : Span(fallback)));
    }
}

/// <summary>
/// The popover panel of a <see cref="DatePicker"/> (Kobalte's <c>DatePicker.Content</c>, the
/// popover content part): the primitive popover panel (`role="dialog"`, placement props
/// below) re-marked as <c>data-slot="date-picker-content"</c>. Without content it contains
/// the wired <see cref="DatePickerCalendar"/> (header and one grid per
/// <see cref="DatePicker.NumberOfMonths"/> month); with content it contains the caller's
/// content, typically a <see cref="DatePickerCalendar"/> with custom parts. Selecting a date there
/// commits the value and closes the panel (<see cref="DatePicker.CloseOnSelect"/>). Must be
/// used inside a <see cref="DatePicker"/> (using it outside throws the context error, through
/// the popover).
/// </summary>
/// <remarks>
/// Deviations from Kobalte: there are no <c>Portal</c>/<c>Anchor</c>/<c>Arrow</c> parts (the
/// native popover is already in the top layer), and the placement props are separate
/// <c>Side</c>/<c>Align</c> strings from the <see cref="PopoverContent"/> primitive rather than
/// a composite <c>placement</c> on the root. See <see cref="DatePicker"/>.
/// </remarks>
public sealed class DatePickerContent : Component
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

    /// <summary>The panel's content. Null renders the default wired <see cref="DatePickerCalendar"/>.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var state = Use(DatePickerState.Context);
        _ = state;
        var custom = ChildContent;
        Content content = custom is null ? new DatePickerCalendar().Render() : custom;
        return new PopoverContent
        {
            Side = Side,
            Align = Align,
            SideOffset = SideOffset,
            AlignOffset = AlignOffset,
            CollisionPadding = CollisionPadding,
            AvoidCollisions = AvoidCollisions,
            AutoFocus = AutoFocus,
            Attributes = Part.WithSlot("date-picker-content", Attributes),
            ChildContent = new Slot(() => content),
        }.Render();
    }
}

/// <summary>
/// The wired calendar of a <see cref="DatePicker"/> (Kobalte's <c>DatePicker.Calendar</c>):
/// a <see cref="Calendar"/> bound to the picker's value (shared signal), bounds, disabled
/// flags and calendar knobs, whose selections commit and (by default) close the popover.
/// Without content it renders the default header (prev/title/next) and one
/// <see cref="CalendarGrid"/> per visible month; with content the caller supplies the
/// calendar parts itself. Its caller attributes land on the calendar root. Must be used
/// inside a <see cref="DatePickerContent"/> (using it outside a picker throws the context
/// error).
/// </summary>
public sealed class DatePickerCalendar : Component
{
    /// <summary>The custom calendar parts (header/grid). Null renders the default header and month grid(s).</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var state = Use(DatePickerState.Context);
        var custom = ChildContent;
        Content[] Parts()
        {
            if (custom is not null)
            {
                Content only = custom;
                return new[] { only };
            }
            var parts = new Content[state.NumberOfMonths + 1];
            parts[0] = new CalendarHeader
            {
                ChildContent = new Slot(() => new Content[]
                {
                    new CalendarPrev(),
                    new CalendarTitle(),
                    new CalendarNext(),
                }),
            };
            for (var i = 0; i < state.NumberOfMonths; i++)
            {
                parts[i + 1] = new CalendarGrid { Offset = i };
            }

            return parts;
        }

        return new Calendar
        {
            Value = state.Field.ValueState.Signal,
            OnValueChange = state.HandleCalendarSelect,
            MinValue = state.MinValue,
            MaxValue = state.MaxValue,
            IsDateDisabled = state.IsDateDisabled,
            NumberOfMonths = state.NumberOfMonths,
            FirstDayOfWeek = state.FirstDayOfWeek,
            Disabled = state.Disabled,
            ReadOnly = state.ReadOnly,
            Attributes = Attributes,
            ChildContent = new Slot(Parts),
        }.Render();
    }
}
