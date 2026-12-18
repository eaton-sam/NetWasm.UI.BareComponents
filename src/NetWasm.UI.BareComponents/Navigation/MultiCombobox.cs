using System;
using System.Collections.Generic;
using NetWasm.UI;
using NetWasm.UI.BareComponents.Internal;
using NetWasm.UI.Reactive;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents;

/// <summary>
/// Guards the <see cref="MultiCombobox"/> parts whose primitive counterparts read no context
/// of their own (<see cref="MultiComboboxGroupLabel"/>), so they too throw when used outside a
/// <see cref="MultiCombobox"/>. The context is named after the primitive so the error reads
/// the same as the parts the primitive guards itself (<c>No value provided for context
/// 'NetWasm.UI.Primitives.MultiCombobox'</c>). Internal: callers talk to the components only.
/// </summary>
internal static class MultiComboboxPartGuard
{
    /// <summary>The context the <see cref="MultiCombobox"/> root provides and its unguarded parts read.</summary>
    public static readonly Context<bool> Context = new("NetWasm.UI.Primitives.MultiCombobox");
}

/// <summary>
/// The root of a compound multi-select combobox (modeled on Kobalte's <c>Combobox.Root</c>
/// with <c>multiple</c>, the WAI-ARIA editable combobox with list autocomplete pattern): it
/// wraps the <c>NwUi.Primitives.MultiCombobox</c> root, so the caller's wrapper parts are
/// built inside the primitive's context subtree, wires the values, the query text and the
/// open state through it and renders a <see cref="MultiComboboxLabel"/>, a
/// <see cref="MultiComboboxChips"/> container (one <see cref="MultiComboboxChip"/> per value,
/// rendered by the caller, plus the <see cref="MultiComboboxInput"/>) and a
/// <see cref="MultiComboboxContent"/> of <see cref="MultiComboboxItem"/>s around it. Picking
/// an option toggles its value (kept unique, in the order picked), empties the input and
/// keeps the list open with the picked option highlighted; Backspace in an empty input
/// removes the last value and a chip's <see cref="MultiComboboxChipRemove"/> removes its
/// value. The focus stays in the input, the highlighted option is its
/// <c>aria-activedescendant</c>; typing opens the list and highlights the first option, the
/// arrow keys and Home/End/PageUp/PageDown move (Alt+ArrowDown opens without highlighting,
/// Alt+ArrowUp closes), Escape closes the list and a second Escape empties the input, and
/// when the input loses focus the list closes and the input is emptied.
/// </summary>
/// <remarks>
/// <para>
/// <b>The caller filters and renders the chips.</b> <see cref="Query"/> is the text in the
/// input, and the caller renders the <see cref="MultiComboboxItem"/>s that match it,
/// synchronously, in a reactive list keyed by the query (so each new query builds the
/// options in order; see <see cref="MultiComboboxItem"/>), or after fetching them. The
/// primitive does not hide options itself: typing only updates <see cref="Query"/> and opens
/// the list. The caller also renders one <see cref="MultiComboboxChip"/> per value of
/// <see cref="Values"/> (keyed by the value), so it decides how a value is shown. Filter
/// the registered item text (each item's
/// <see cref="MultiComboboxItem.TextValue"/>) with <see cref="TextMatch"/>
/// (<see cref="TextMatch.Contains"/> by default, or <see cref="TextMatch.StartsWith"/> /
/// <see cref="TextMatch.Equals"/>): it folds ASCII letters only, so no Unicode tables are
/// pulled into the Wasm.
/// </para>
/// <para>
/// Controlled and uncontrolled follow the library's ownable-state convention for both pieces
/// of state: <see cref="Values"/> is the caller's signal when given one, otherwise the
/// combobox keeps its own seeded from <see cref="DefaultValues"/>;
/// <see cref="Open"/> likewise against <see cref="DefaultOpen"/>; <see cref="Query"/> is the
/// caller's signal when given one (in a template, <c>@bind-Query</c>), otherwise the combobox
/// keeps the input text itself; pass it whenever the caller filters, as it must in order to
/// know the text. <see cref="OnValuesChange"/> and <see cref="OnOpenChange"/> report only
/// changes the user made (picking or removing a value), never one the caller made by writing
/// a signal. On a user change the primitive also writes the caller's signal, so
/// <c>@bind-Values</c>, <c>@bind-Query</c> and <c>@bind-Open</c> track both directions. The
/// primitive's own props are forwarded with their exact types: <see cref="Disabled"/> (a
/// <c>Prop&lt;bool&gt;</c> that disables the input, the chips' remove buttons and the hidden
/// form inputs), <see cref="Required"/> (at least one value: <c>aria-required</c> on the
/// input, and with <see cref="Name"/> an empty list blocks a form submit) and
/// <see cref="Name"/> (with <see cref="Name"/> one hidden input per value, all with that
/// name, carries the values in a native form submit, and a form reset puts the initial
/// values back, reported through <see cref="OnValuesChange"/>).
/// </para>
/// <para>
/// Deviations from Kobalte: Kobalte carries single and multiple selection in one
/// <c>Combobox</c> behind a <c>multiple</c> flag; here the primitive splits that into this
/// <see cref="MultiCombobox"/> and the separate single-select <see cref="Combobox"/>, so an
/// app with single-select comboboxes only does not pay for values and chips. There is no
/// automatic filtering (the caller renders the matching items and the chips, as above) and
/// values are plain strings, not a generic option type: an item's text shown when it has no
/// content is its <see cref="MultiComboboxItem.TextValue"/> (defaulting to its
/// <see cref="MultiComboboxItem.Value"/>) because the primitive cannot read the text of rich
/// item content. Moving between the chips with the arrow keys is not supported (it needs the
/// caret position in the input, which a component cannot read yet: the chips' remove
/// buttons are in the tab order instead, and Backspace removes the last value). There are no
/// <c>Portal</c>, <c>Arrow</c>, <c>Icon</c>, <c>Control</c>, <c>Trigger</c>,
/// <c>ItemIndicator</c>, <c>ItemLabel</c>, <c>ItemDescription</c>, <c>HiddenSelect</c>,
/// <c>Listbox</c> or <c>Section</c> parts (the content is already a top-layer popover placed
/// by the primitive; the input is the trigger and the anchor; item text and indicators are
/// plain content inside the item, styled from <c>aria-selected</c>/<c>data-state</c>; the
/// hidden form inputs are rendered by the primitive from <see cref="Name"/>; groups are
/// <see cref="MultiComboboxGroup"/>s with a <see cref="MultiComboboxGroupLabel"/>). There are
/// no form-control <c>Description</c> / <c>ErrorMessage</c> parts tied to this root (wrap it
/// in the library's form-control parts when needed), no placement forced on the root (the
/// placement props live on <see cref="MultiComboboxContent"/>, as on the primitive), no
/// <c>id</c> prop (ids are generated by the primitive), no default strings of its own
/// (the empty text is the caller's content inside <see cref="MultiComboboxEmpty"/>) and
/// no <c>as</c> polymorphism (library-wide v1
/// decision). State is published as the primitive's <c>data-state="open"|"closed"</c> on the
/// root, input and content and <c>"checked"|"unchecked"</c> on each item, plus
/// <c>aria-selected</c> and <c>data-highlighted</c> (not Kobalte's
/// <c>data-expanded</c>/<c>data-closed</c>/<c>data-selected</c> pair). A part used outside a
/// <see cref="MultiCombobox"/> throws the primitive's context error (<c>No value provided for
/// context 'NetWasm.UI.Primitives.MultiCombobox'</c>).
/// </para>
/// </remarks>
public sealed class MultiCombobox : Component
{
    /// <summary>The selected values, owned by the caller. Leave it null (the default) to let the combobox keep its own.</summary>
    public Signal<IReadOnlyList<string>>? Values { get; set; }

    /// <summary>The initial values when <see cref="Values"/> is not set.</summary>
    public IReadOnlyList<string>? DefaultValues { get; set; }

    /// <summary>Called with the new values when the user picks or removes one, or when a form reset puts the initial values back; never when the caller writes <see cref="Values"/>.</summary>
    public Action<IReadOnlyList<string>>? OnValuesChange { get; set; }

    /// <summary>
    /// The text in the input, owned by the caller: pass it to filter the options by it (the
    /// caller renders the matching <see cref="MultiComboboxItem"/>s). Leave it null (the
    /// default) to let the combobox keep its own. Picking an option empties it.
    /// </summary>
    public Signal<string>? Query { get; set; }

    /// <summary>The open state of the list, owned by the caller. Leave it null (the default) to let the combobox keep its own.</summary>
    public Signal<bool>? Open { get; set; }

    /// <summary>The initial open state when <see cref="Open"/> is not set.</summary>
    public bool DefaultOpen { get; set; }

    /// <summary>Called with the new state when the user opens or closes the list; never when the caller writes <see cref="Open"/>.</summary>
    public Action<bool>? OnOpenChange { get; set; }

    /// <summary>Disables the input, the chips' remove buttons and the form inputs: the values cannot change and are not submitted. Follows a signal reactively when given a <c>Prop&lt;bool&gt;</c> signal.</summary>
    public Prop<bool> Disabled { get; set; } = false;

    /// <summary>At least one value is required: <c>aria-required</c> on the input, and with <see cref="Name"/> an empty list blocks a form submit.</summary>
    public bool Required { get; set; }

    /// <summary>The form field name. When set, a hidden input per value carries the values in a native form submit, and a reset of the form resets them.</summary>
    public string? Name { get; set; }

    /// <summary>The combobox's parts: a <see cref="MultiComboboxLabel"/>, a <see cref="MultiComboboxChips"/> container around the chips and the <see cref="MultiComboboxInput"/>, and a <see cref="MultiComboboxItem"/>s list in a <see cref="MultiComboboxContent"/>.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        Provide(MultiComboboxPartGuard.Context, true);
        return new NetWasm.UI.Primitives.MultiCombobox
        {
            Values = Values,
            DefaultValues = DefaultValues,
            OnValuesChange = OnValuesChange,
            Query = Query,
            Open = Open,
            DefaultOpen = DefaultOpen,
            OnOpenChange = OnOpenChange,
            Disabled = Disabled,
            Required = Required,
            Name = Name,
            Attributes = Part.WithSlot("multi-combobox", Attributes),
            ChildContent = ChildContent,
        }.Render();
    }
}

/// <summary>
/// A <c>&lt;label&gt;</c> for the <see cref="MultiComboboxInput"/>: the primitive's label,
/// whose <c>for</c> points at the input and whose generated <c>id</c> the list's
/// <c>aria-labelledby</c> points at, so it names both the input and the list. Without one,
/// give the input and the <see cref="MultiComboboxContent"/> an <c>aria-label</c>. Must be
/// used inside a <see cref="MultiCombobox"/> (using it outside throws the context error).
/// </summary>
public sealed class MultiComboboxLabel : Component
{
    /// <summary>The label's text/content.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build() =>
        new NetWasm.UI.Primitives.MultiComboboxLabel
        {
            Attributes = Part.WithSlot("multi-combobox-label", Attributes),
            ChildContent = ChildContent,
        }.Render();
}

/// <summary>
/// A container for the <see cref="MultiComboboxChip"/>s and, typically, the
/// <see cref="MultiComboboxInput"/> after them, styled as one field: the primitive's element,
/// with <c>data-disabled</c>. A press on it does not take the focus from the input, and a
/// click puts the focus in the input. Must be used inside a <see cref="MultiCombobox"/>
/// (using it outside throws the context error).
/// </summary>
public sealed class MultiComboboxChips : Component
{
    /// <summary>The container's content: one <see cref="MultiComboboxChip"/> per value of <see cref="MultiCombobox.Values"/>, then the <see cref="MultiComboboxInput"/>.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build() =>
        new NetWasm.UI.Primitives.MultiComboboxChips
        {
            Attributes = Part.WithSlot("multi-combobox-chips", Attributes),
            ChildContent = ChildContent,
        }.Render();
}

/// <summary>
/// A chip for one of the values: render one per value of <see cref="MultiCombobox.Values"/>,
/// keyed by the value, with the value's text and a <see cref="MultiComboboxChipRemove"/> in
/// it. The primitive's element has <c>data-value</c> and <c>data-disabled</c>. Must be used
/// inside a <see cref="MultiCombobox"/> (using it outside throws the context error).
/// </summary>
/// <remarks>
/// The chip's <see cref="Value"/> is also published as <c>data-slot-value</c> (when set) so
/// consumer CSS can target a specific chip.
/// </remarks>
public sealed class MultiComboboxChip : Component
{
    /// <summary>The value the chip shows; its <see cref="MultiComboboxChipRemove"/> removes it.</summary>
    public string Value { get; set; } = "";

    /// <summary>The chip's content: the value's text and a <see cref="MultiComboboxChipRemove"/>.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build() =>
        new NetWasm.UI.Primitives.MultiComboboxChip
        {
            Value = Value,
            Attributes = string.IsNullOrEmpty(Value)
                ? Part.WithSlot("multi-combobox-chip", Attributes)
                : Part.WithSlot("multi-combobox-chip", Attr("data-slot-value", Value), Attributes),
            ChildContent = ChildContent,
        }.Render();
}

/// <summary>
/// A <c>&lt;button type="button"&gt;</c> in a <see cref="MultiComboboxChip"/> that removes the
/// chip's value: the primitive's button. Give it an <c>aria-label</c> such as "Remove Rust"
/// and its content (the glyph). A press on it does not take the focus from the input, and
/// after a removal the focus goes to the input. Must be used inside a
/// <see cref="MultiCombobox"/> (using it outside throws the context error).
/// </summary>
public sealed class MultiComboboxChipRemove : Component
{
    /// <summary>The button's content (its glyph).</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build() =>
        new NetWasm.UI.Primitives.MultiComboboxChipRemove
        {
            Attributes = Part.WithSlot("multi-combobox-chip-remove", Attributes),
            ChildContent = ChildContent,
        }.Render();
}

/// <summary>
/// The text input (<c>role="combobox"</c>, <c>aria-autocomplete="list"</c>) and the anchor the
/// <see cref="MultiComboboxContent"/> is placed next to: its value is the combobox's
/// <see cref="MultiCombobox.Query"/>. It has <c>aria-expanded</c>, <c>aria-controls</c>,
/// <c>aria-activedescendant</c> (the highlighted option while the list is open),
/// <c>data-state="open"|"closed"</c> and <c>data-disabled</c>; <c>autocomplete="off"</c> keeps
/// the browser's own suggestions away, and its <c>id</c> is generated. Caller attributes such
/// as <c>placeholder</c> land on the input. Typing updates the query (the caller filters and
/// renders the matching items: the primitive hides nothing itself) and opens the list;
/// Backspace in an empty input removes the last value. Must be used inside a
/// <see cref="MultiCombobox"/> (using it outside throws the context error).
/// </summary>
/// <remarks>
/// As for <see cref="ComboboxInput"/>, its keydown default actions are not cancelled, so
/// typing and editing work, the arrow keys also move the caret in the input, and Enter in a
/// <c>&lt;form&gt;</c> also submits it (from the primitive).
/// </remarks>
public sealed class MultiComboboxInput : Component
{
    protected override Node Build() =>
        new NetWasm.UI.Primitives.MultiComboboxInput
        {
            Attributes = Part.WithSlot("multi-combobox-input", Attributes),
        }.Render();
}

/// <summary>
/// The list (<c>role="listbox"</c>, <c>aria-multiselectable="true"</c>) in the top layer,
/// placed under the <see cref="MultiComboboxInput"/>: the primitive's manual popover panel,
/// at least as wide as the input and no taller than the room on its side by default,
/// publishing <c>data-state</c>, <c>data-side</c> and <c>data-align</c> (where it ended up)
/// plus the positioning CSS variables for consumer styles. It is labelled by the
/// <see cref="MultiComboboxLabel"/> when one is rendered (otherwise give it an
/// <c>aria-label</c>), its <c>id</c> is generated so the input can point at it, and a press on
/// it does not take the focus from the input. Must be used inside a
/// <see cref="MultiCombobox"/> (using it outside throws the context error).
/// </summary>
public sealed class MultiComboboxContent : Component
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

    /// <summary>The list's content: the caller's filtered <see cref="MultiComboboxItem"/>s (in <see cref="MultiComboboxGroup"/>s when grouped) and a <see cref="MultiComboboxEmpty"/>.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build() =>
        new NetWasm.UI.Primitives.MultiComboboxContent
        {
            Side = Side,
            Align = Align,
            SideOffset = SideOffset,
            AlignOffset = AlignOffset,
            CollisionPadding = CollisionPadding,
            AvoidCollisions = AvoidCollisions,
            Attributes = Part.WithSlot("multi-combobox-content", Attributes),
            ChildContent = ChildContent,
        }.Render();
}

/// <summary>
/// An option (<c>role="option"</c>) in the <see cref="MultiComboboxContent"/>: the
/// primitive's element with <c>aria-selected</c> and <c>data-state="checked"|"unchecked"</c>
/// for whether its value is one of the values, <c>data-highlighted</c> while it is the
/// input's active descendant, and <c>data-disabled</c> (its generated <c>id</c> is what the
/// input's <c>aria-activedescendant</c> points at). Picking it (Enter or a click, when
/// enabled) toggles its value, empties the input and keeps the list open, with focus staying
/// in the input. The caller renders only the options matching
/// <see cref="MultiCombobox.Query"/>: the primitive hides nothing itself. Must be used
/// inside a <see cref="MultiCombobox"/> (using it outside throws the context error).
/// </summary>
/// <remarks>
/// <para>
/// Its text, shown when it has no content, is <see cref="TextValue"/>, or <see cref="Value"/>
/// when that is not set: the primitive cannot read the text of rich item content. The item's
/// <see cref="Value"/> is also published as <c>data-slot-value</c> (when set) so consumer CSS
/// can target a specific option. Any indicator (for example a check mark shown while
/// selected) is plain content the caller renders inside the item, styled from
/// <c>aria-selected</c>/<c>data-state</c>; there is no separate indicator part.
/// </para>
/// <para>
/// The keys move through the options in the order they were built, not their DOM order, so
/// when the caller filters, key the rows by the query too (<c>@key="(query, item.Value)"</c>),
/// so each new query builds them in order (from the primitive).
/// </para>
/// </remarks>
public sealed class MultiComboboxItem : Component
{
    /// <summary>The value the option toggles. Unique within the combobox.</summary>
    public string Value { get; set; } = "";

    /// <summary>The option's text, shown when there is no content. Defaults to <see cref="Value"/>.</summary>
    public string? TextValue { get; set; }

    /// <summary>Disables the option: it cannot be picked, and the keys skip it.</summary>
    public Prop<bool> Disabled { get; set; } = false;

    /// <summary>The option's content (its label). With no content the primitive shows <see cref="TextValue"/> (or the value).</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build() =>
        new NetWasm.UI.Primitives.MultiComboboxItem
        {
            Value = Value,
            TextValue = TextValue,
            Disabled = Disabled,
            Attributes = string.IsNullOrEmpty(Value)
                ? Part.WithSlot("multi-combobox-item", Attributes)
                : Part.WithSlot("multi-combobox-item", Attr("data-slot-value", Value), Attributes),
            ChildContent = ChildContent,
        }.Render();
}

/// <summary>
/// Shown in the <see cref="MultiComboboxContent"/> while it has no options ("No results"
/// is the caller's text, since the library ships no localized default strings). It is the
/// primitive's element, <c>hidden</c> while there are options. It is not an option, so the
/// keys skip it. Must be used inside a <see cref="MultiCombobox"/> (using it outside throws
/// the context error).
/// </summary>
public sealed class MultiComboboxEmpty : Component
{
    /// <summary>The empty message's content.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build() =>
        new NetWasm.UI.Primitives.MultiComboboxEmpty
        {
            Attributes = Part.WithSlot("multi-combobox-empty", Attributes),
            ChildContent = ChildContent,
        }.Render();
}

/// <summary>
/// A group of options (<c>role="group"</c>) in the <see cref="MultiComboboxContent"/>,
/// labelled by the <see cref="MultiComboboxGroupLabel"/> in it, and <c>hidden</c> while none
/// of its options are built, so a group the query filters out does not leave its heading
/// behind. Must be used inside a <see cref="MultiCombobox"/> (using it outside throws the
/// context error).
/// </summary>
/// <remarks>
/// The keys move through the options in the order they were built, across the groups. When
/// the caller filters, key the groups by the query too (<c>@key="(query, group)"</c>), so
/// each new query builds them, and their options, in order (from the primitive).
/// </remarks>
public sealed class MultiComboboxGroup : Component
{
    /// <summary>The group's content: a <see cref="MultiComboboxGroupLabel"/> and its <see cref="MultiComboboxItem"/>s.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build() =>
        new NetWasm.UI.Primitives.MultiComboboxGroup
        {
            Attributes = Part.WithSlot("multi-combobox-group", Attributes),
            ChildContent = ChildContent,
        }.Render();
}

/// <summary>
/// The heading of a <see cref="MultiComboboxGroup"/>: the group's <c>aria-labelledby</c>
/// points at it while it is rendered inside a group. It is not an option, so the keys skip
/// it. (<see cref="MultiComboboxLabel"/> names the input.) Must be used inside a
/// <see cref="MultiCombobox"/> (using it outside throws the context error).
/// </summary>
public sealed class MultiComboboxGroupLabel : Component
{
    /// <summary>The heading's text/content.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        _ = Use(MultiComboboxPartGuard.Context);
        return new NetWasm.UI.Primitives.MultiComboboxGroupLabel
        {
            Attributes = Part.WithSlot("multi-combobox-group-label", Attributes),
            ChildContent = ChildContent,
        }.Render();
    }
}
