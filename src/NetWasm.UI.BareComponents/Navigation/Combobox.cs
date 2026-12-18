using System;
using NetWasm.UI;
using NetWasm.UI.BareComponents.Internal;
using NetWasm.UI.Reactive;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents;

/// <summary>
/// Guards the <see cref="Combobox"/> parts whose primitive counterparts read no context of
/// their own (<see cref="ComboboxGroupLabel"/>), so they too throw when used outside a
/// <see cref="Combobox"/>. The context is named after the primitive so the error reads the
/// same as the parts the primitive guards itself (<c>No value provided for context
/// 'NetWasm.UI.Primitives.Combobox'</c>). Internal: callers talk to the components only.
/// </summary>
internal static class ComboboxPartGuard
{
    /// <summary>The context the <see cref="Combobox"/> root provides and its unguarded parts read.</summary>
    public static readonly Context<bool> Context = new("NetWasm.UI.Primitives.Combobox");
}

/// <summary>
/// The root of a compound combobox (modeled on Kobalte's <c>Combobox.Root</c>, the WAI-ARIA
/// editable combobox with list autocomplete pattern): it wraps the
/// <c>NwUi.Primitives.Combobox</c> root, so the caller's wrapper parts are built inside the
/// primitive's context subtree, wires the value, the query text and the open state through
/// it and renders a <see cref="ComboboxLabel"/>, a <see cref="ComboboxInput"/> and a
/// <see cref="ComboboxContent"/> of <see cref="ComboboxItem"/>s around it. The focus stays in
/// the input; the highlighted option is pointed at with <c>aria-activedescendant</c> and
/// <c>data-highlighted</c>. Typing opens the list and highlights the first option, ArrowDown
/// and ArrowUp open the list (on the selected option, or the last one with ArrowUp when
/// nothing is selected) and move, Alt+ArrowDown opens without highlighting and Alt+ArrowUp
/// closes, Home/End/PageUp/PageDown move while open, Enter picks the highlighted option,
/// Escape closes the list and a second Escape clears the input and the value, and a click on
/// the input opens the list.
/// </summary>
/// <remarks>
/// <para>
/// <b>The caller filters.</b> <see cref="Query"/> is the text in the input, and the caller
/// renders the <see cref="ComboboxItem"/>s that match it, synchronously, in a reactive list
/// keyed by the query (so each new query builds the options in order; see
/// <see cref="ComboboxItem"/>), or after fetching them. The primitive does not hide options
/// itself: typing only updates <see cref="Query"/> and opens the list. Filter the registered
/// item text (each item's <see cref="ComboboxItem.TextValue"/>) with <see cref="TextMatch"/>
/// (<see cref="TextMatch.Contains"/> by default, or <see cref="TextMatch.StartsWith"/> /
/// <see cref="TextMatch.Equals"/>): it folds ASCII letters only, so no Unicode tables are
/// pulled into the Wasm.
/// </para>
/// <para>
/// Controlled and uncontrolled follow the library's ownable-state convention for both pieces
/// of state: <see cref="Value"/> is the caller's signal when given one, otherwise the
/// combobox keeps its own seeded from <see cref="DefaultValue"/> (null or empty means nothing
/// is selected); <see cref="Open"/> likewise against <see cref="DefaultOpen"/>;
/// <see cref="Query"/> is the caller's signal when given one (in a template,
/// <c>@bind-Query</c>), otherwise the combobox keeps the input text itself; pass it whenever
/// the caller filters, as it must in order to know the text. <see cref="OnValueChange"/> and
/// <see cref="OnOpenChange"/> report only changes the user made (picking an option,
/// committing with <see cref="AllowCustomValue"/>, clearing the input), never one the caller
/// made by writing a signal. On a user change the primitive also writes the caller's signal,
/// so <c>@bind-Value</c>, <c>@bind-Query</c> and <c>@bind-Open</c> track both directions.
/// Picking an option sets the query to the option's text. The primitive's own props are
/// forwarded with their exact types: <see cref="Disabled"/> (a <c>Prop&lt;bool&gt;</c> that
/// disables the input and the hidden form input), <see cref="AllowCustomValue"/>
/// (<see langword="true"/>: text that matches no option becomes the value when the input
/// loses focus or on Enter with no option highlighted; <see langword="false"/> (the default):
/// the input goes back to the selected option's text), <see cref="Required"/> and
/// <see cref="Name"/> (with <see cref="Name"/> a visually hidden input carries the value,
/// not the text, in a native form submit, and a form reset puts the initial value back,
/// reported through <see cref="OnValueChange"/>).
/// </para>
/// <para>
/// Deviations from Kobalte: Kobalte carries single and multiple selection in one
/// <c>Combobox</c> behind a <c>multiple</c> flag; here the primitive splits that into this
/// single-select <see cref="Combobox"/> and the separate <see cref="MultiCombobox"/> (with
/// its chips), so an app with single-select comboboxes only does not pay for values and
/// chips. There is no automatic filtering (Kobalte filters through its own collection; here
/// the caller renders the matching items, as above) and values are plain strings, not a
/// generic option type: the text put in the input when an option is picked is its
/// <see cref="ComboboxItem.TextValue"/> (defaulting to its <see cref="ComboboxItem.Value"/>)
/// because the primitive cannot read the text of rich item content. There are no
/// <c>Portal</c>, <c>Arrow</c>, <c>Icon</c>, <c>Control</c>, <c>Trigger</c>,
/// <c>ItemIndicator</c>, <c>ItemLabel</c>, <c>ItemDescription</c>, <c>HiddenSelect</c>,
/// <c>Listbox</c> or <c>Section</c> parts (the content is already a top-layer popover placed
/// by the primitive; the input is the trigger and the anchor; item text and indicators are
/// plain content inside the item, styled from <c>aria-selected</c>/<c>data-state</c>; the
/// hidden form input is rendered by the primitive from <see cref="Name"/>; groups are
/// <see cref="ComboboxGroup"/>s with a <see cref="ComboboxGroupLabel"/>). There are no
/// form-control <c>Description</c> / <c>ErrorMessage</c> parts tied to this root (wrap it in
/// the library's form-control parts when needed), no placement forced on the root (the
/// placement props live on <see cref="ComboboxContent"/>, as on the primitive), no <c>id</c>
/// prop (ids are generated by the primitive), no default localized strings until the planned
/// <c>I18nProvider</c> (Phase 8), so the empty text is the caller's content inside
/// <see cref="ComboboxEmpty"/>, and no <c>as</c> polymorphism (library-wide v1 decision).
/// Values are reported as strings, with the empty string for "no value" (Kobalte reports
/// <c>null</c>). State is published as the primitive's <c>data-state="open"|"closed"</c> on
/// the root, input and content and <c>"checked"|"unchecked"</c> on each item, plus
/// <c>aria-selected</c> and <c>data-highlighted</c> (not Kobalte's
/// <c>data-expanded</c>/<c>data-closed</c>/<c>data-selected</c> pair). A part used outside a
/// <see cref="Combobox"/> throws the primitive's context error (<c>No value provided for
/// context 'NetWasm.UI.Primitives.Combobox'</c>).
/// </para>
/// </remarks>
public sealed class Combobox : Component
{
    /// <summary>The selected value, owned by the caller. Leave it null (the default) to let the combobox keep its own.</summary>
    public Signal<string?>? Value { get; set; }

    /// <summary>The initial value when <see cref="Value"/> is not set. Null or empty means nothing is selected.</summary>
    public string? DefaultValue { get; set; }

    /// <summary>Called with the new value when the user picks an option, commits a custom value or clears the input (empty string), or when a form reset puts the initial value back; never when the caller writes <see cref="Value"/>.</summary>
    public Action<string>? OnValueChange { get; set; }

    /// <summary>
    /// The text in the input, owned by the caller: pass it to filter the options by it (the
    /// caller renders the matching <see cref="ComboboxItem"/>s). Leave it null (the default)
    /// to let the combobox keep its own. Picking an option sets it to the option's text.
    /// </summary>
    public Signal<string>? Query { get; set; }

    /// <summary>The open state of the list, owned by the caller. Leave it null (the default) to let the combobox keep its own.</summary>
    public Signal<bool>? Open { get; set; }

    /// <summary>The initial open state when <see cref="Open"/> is not set.</summary>
    public bool DefaultOpen { get; set; }

    /// <summary>Called with the new state when the user opens or closes the list; never when the caller writes <see cref="Open"/>.</summary>
    public Action<bool>? OnOpenChange { get; set; }

    /// <summary>Disables the input (and the hidden form input): the list cannot be opened, the value cannot change and is not submitted. Follows a signal reactively when given a <c>Prop&lt;bool&gt;</c> signal.</summary>
    public Prop<bool> Disabled { get; set; } = false;

    /// <summary>
    /// Text that matches no option becomes the value when the input loses the focus (or on
    /// Enter with no option highlighted). Off (the default), the input goes back to the
    /// selected option's text.
    /// </summary>
    public bool AllowCustomValue { get; set; }

    /// <summary>A value is required: <c>aria-required</c> on the input and <c>required</c> on the form input.</summary>
    public bool Required { get; set; }

    /// <summary>The form field name. When set, a hidden input carries the value in a native form submit, and a reset of the form resets the value.</summary>
    public string? Name { get; set; }

    /// <summary>The combobox's parts: a <see cref="ComboboxLabel"/>, a <see cref="ComboboxInput"/> and a <see cref="ComboboxContent"/>.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        Provide(ComboboxPartGuard.Context, true);
        return new NetWasm.UI.Primitives.Combobox
        {
            Value = Value,
            DefaultValue = DefaultValue,
            OnValueChange = OnValueChange,
            Query = Query,
            Open = Open,
            DefaultOpen = DefaultOpen,
            OnOpenChange = OnOpenChange,
            Disabled = Disabled,
            AllowCustomValue = AllowCustomValue,
            Required = Required,
            Name = Name,
            Attributes = Part.WithSlot("combobox", Attributes),
            ChildContent = ChildContent,
        }.Render();
    }
}

/// <summary>
/// A <c>&lt;label&gt;</c> for the <see cref="ComboboxInput"/>: the primitive's label, whose
/// <c>for</c> points at the input and whose generated <c>id</c> the list's
/// <c>aria-labelledby</c> points at, so it names both the input and the list. Without one,
/// give the input and the <see cref="ComboboxContent"/> an <c>aria-label</c>. Must be used
/// inside a <see cref="Combobox"/> (using it outside throws the context error).
/// </summary>
public sealed class ComboboxLabel : Component
{
    /// <summary>The label's text/content.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build() =>
        new NetWasm.UI.Primitives.ComboboxLabel
        {
            Attributes = Part.WithSlot("combobox-label", Attributes),
            ChildContent = ChildContent,
        }.Render();
}

/// <summary>
/// The text input (<c>role="combobox"</c>, <c>aria-autocomplete="list"</c>) and the anchor the
/// <see cref="ComboboxContent"/> is placed next to: its value is the combobox's
/// <see cref="Combobox.Query"/>. It has <c>aria-expanded</c>, <c>aria-controls</c>,
/// <c>aria-activedescendant</c> (the highlighted option while the list is open),
/// <c>data-state="open"|"closed"</c> and <c>data-disabled</c>; <c>autocomplete="off"</c> keeps
/// the browser's own suggestions away, and its <c>id</c> is generated (the
/// <see cref="ComboboxLabel"/> points at it). Caller attributes such as <c>placeholder</c>
/// land on the input. Typing updates the query (the caller filters and renders the matching
/// items: the primitive hides nothing itself) and opens the list. Must be used inside a
/// <see cref="Combobox"/> (using it outside throws the context error).
/// </summary>
/// <remarks>
/// Its keydown default actions are not cancelled, so typing and editing work; the arrow keys
/// and Home/End also move the caret in the input, as some browsers do in a single-line field,
/// and Enter in a <c>&lt;form&gt;</c> also submits it (from the primitive).
/// </remarks>
public sealed class ComboboxInput : Component
{
    protected override Node Build() =>
        new NetWasm.UI.Primitives.ComboboxInput
        {
            Attributes = Part.WithSlot("combobox-input", Attributes),
        }.Render();
}

/// <summary>
/// The list (<c>role="listbox"</c>) in the top layer, placed under the
/// <see cref="ComboboxInput"/>: the primitive's manual popover panel, at least as wide as the
/// input and no taller than the room on its side by default, publishing <c>data-state</c>,
/// <c>data-side</c> and <c>data-align</c> (where it ended up) plus the positioning CSS
/// variables for consumer styles. It is labelled by the <see cref="ComboboxLabel"/> when one
/// is rendered (otherwise give it an <c>aria-label</c>), its <c>id</c> is generated so the
/// input can point at it, and a press on it does not take the focus from the input. Must be
/// used inside a <see cref="Combobox"/> (using it outside throws the context error).
/// </summary>
public sealed class ComboboxContent : Component
{
    /// <summary>The side of the input to place the list on: <c>bottom</c> (default), <c>top</c>, <c>right</c> or <c>left</c>.</summary>
    public string Side { get; set; } = "bottom";

    /// <summary>How to line the list up with the input: <c>start</c> (default), <c>center</c> or <c>end</c>.</summary>
    public string Align { get; set; } = "start";

    /// <summary>The gap between the input and the list, in pixels.</summary>
    public double SideOffset { get; set; }

    /// <summary>Moves the list along the side, in pixels, away from the aligned edge.</summary>
    public double AlignOffset { get; set; }

    /// <summary>The distance to keep from the viewport edges when avoiding collisions, in pixels.</summary>
    public double CollisionPadding { get; set; }

    /// <summary>Flips the list to the other side and shifts it to stay in the viewport. On by default.</summary>
    public bool AvoidCollisions { get; set; } = true;

    /// <summary>The list's content: the caller's filtered <see cref="ComboboxItem"/>s (in <see cref="ComboboxGroup"/>s when grouped) and a <see cref="ComboboxEmpty"/>.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build() =>
        new NetWasm.UI.Primitives.ComboboxContent
        {
            Side = Side,
            Align = Align,
            SideOffset = SideOffset,
            AlignOffset = AlignOffset,
            CollisionPadding = CollisionPadding,
            AvoidCollisions = AvoidCollisions,
            Attributes = Part.WithSlot("combobox-content", Attributes),
            ChildContent = ChildContent,
        }.Render();
}

/// <summary>
/// An option (<c>role="option"</c>) in the <see cref="ComboboxContent"/>: the primitive's
/// element with <c>aria-selected</c> and <c>data-state="checked"|"unchecked"</c> for the
/// selected value, <c>data-highlighted</c> while it is the input's active descendant, and
/// <c>data-disabled</c> (its generated <c>id</c> is what the input's
/// <c>aria-activedescendant</c> points at). Clicking it picks it (when enabled): the value is
/// set, its text goes into the input and the list closes, with focus staying in the input.
/// The caller renders only the options matching <see cref="Combobox.Query"/>: the primitive
/// hides nothing itself. Must be used inside a <see cref="Combobox"/> (using it outside
/// throws the context error).
/// </summary>
/// <remarks>
/// <para>
/// Its text, which goes into the input when it is picked, is <see cref="TextValue"/>, or
/// <see cref="Value"/> when that is not set: the primitive cannot read the text of rich item
/// content. The item's <see cref="Value"/> is also published as <c>data-slot-value</c> (when
/// set) so consumer CSS can target a specific option.
/// </para>
/// <para>
/// The keys move through the options in the order they were built, not their DOM order.
/// Options that a keyed list keeps while others come back after a filter change stay ahead
/// of them, so when the caller filters, key the rows by the query too
/// (<c>@key="(query, item.Value)"</c>), so each new query builds them in order (from the
/// primitive).
/// </para>
/// </remarks>
public sealed class ComboboxItem : Component
{
    /// <summary>The value the option selects. Unique within the combobox.</summary>
    public string Value { get; set; } = "";

    /// <summary>The option's text, put in the input when it is picked. Defaults to <see cref="Value"/>.</summary>
    public string? TextValue { get; set; }

    /// <summary>Disables the option: it cannot be picked, and the keys skip it.</summary>
    public Prop<bool> Disabled { get; set; } = false;

    /// <summary>The option's content (its label). With no content the primitive shows <see cref="TextValue"/> (or the value).</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build() =>
        new NetWasm.UI.Primitives.ComboboxItem
        {
            Value = Value,
            TextValue = TextValue,
            Disabled = Disabled,
            Attributes = string.IsNullOrEmpty(Value)
                ? Part.WithSlot("combobox-item", Attributes)
                : Part.WithSlot("combobox-item", Attr("data-slot-value", Value), Attributes),
            ChildContent = ChildContent,
        }.Render();
}

/// <summary>
/// Shown in the <see cref="ComboboxContent"/> while it has no options ("No results" is
/// the caller's text, since the library ships no localized default strings). It is the
/// primitive's element, <c>hidden</c> while there are options. It is not an option, so the keys skip
/// it. Must be used inside a <see cref="Combobox"/> (using it outside throws the context
/// error).
/// </summary>
public sealed class ComboboxEmpty : Component
{
    /// <summary>The empty message's content.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build() =>
        new NetWasm.UI.Primitives.ComboboxEmpty
        {
            Attributes = Part.WithSlot("combobox-empty", Attributes),
            ChildContent = ChildContent,
        }.Render();
}

/// <summary>
/// A group of options (<c>role="group"</c>) in the <see cref="ComboboxContent"/>, labelled by
/// the <see cref="ComboboxGroupLabel"/> in it. It is <c>hidden</c> while none of its options
/// are built, so a group the query filters out does not leave its heading behind. Must be
/// used inside a <see cref="Combobox"/> (using it outside throws the context error).
/// </summary>
/// <remarks>
/// The keys move through the options in the order they were built, across the groups. When
/// the caller filters, key the groups by the query too (<c>@key="(query, group)"</c>), so
/// each new query builds them, and their options, in order (from the primitive).
/// </remarks>
public sealed class ComboboxGroup : Component
{
    /// <summary>The group's content: a <see cref="ComboboxGroupLabel"/> and its <see cref="ComboboxItem"/>s.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build() =>
        new NetWasm.UI.Primitives.ComboboxGroup
        {
            Attributes = Part.WithSlot("combobox-group", Attributes),
            ChildContent = ChildContent,
        }.Render();
}

/// <summary>
/// The heading of a <see cref="ComboboxGroup"/>: the group's <c>aria-labelledby</c> points at
/// it while it is rendered inside a group. It is not an option, so the keys skip it.
/// (<see cref="ComboboxLabel"/> names the input.) Must be used inside a <see cref="Combobox"/>
/// (using it outside throws the context error).
/// </summary>
public sealed class ComboboxGroupLabel : Component
{
    /// <summary>The heading's text/content.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        _ = Use(ComboboxPartGuard.Context);
        return new NetWasm.UI.Primitives.ComboboxGroupLabel
        {
            Attributes = Part.WithSlot("combobox-group-label", Attributes),
            ChildContent = ChildContent,
        }.Render();
    }
}
