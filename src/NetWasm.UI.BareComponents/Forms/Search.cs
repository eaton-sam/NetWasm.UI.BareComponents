using System;
using NetWasm.UI;
using NetWasm.UI.BareComponents.Internal;
using NetWasm.UI.Reactive;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents.Forms;

/// <summary>
/// A search box: a <see cref="TextField"/>-state field whose input is <c>type="search"</c>, with a
/// clear button (<see cref="SearchClear"/>), an <see cref="OnSearch"/> callback on Enter and
/// Escape-to-clear on the input (modeled on the simple search box of Kobalte's docs and on the
/// native <c>type="search"</c> behavior). The root is a <c>&lt;div role="group"
/// data-slot="search"&gt;</c> providing the same text-field state as <see cref="TextField"/>;
/// compose it with <see cref="TextFieldLabel"/>, <see cref="SearchInput"/>, <see cref="SearchClear"/>,
/// <see cref="TextFieldDescription"/> and <see cref="TextFieldError"/>.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="Id"/> is the <em>input's</em> id, as on <see cref="TextField"/> (with the same
/// deviation from Kobalte's wrapper-owned id). A native <c>type="search"</c> input carries an
/// implicit searchbox role, so no <c>role="search"</c> landmark is added.
/// </para>
/// <para>
/// Deviation from Kobalte (deliberate, matching this project's plan): Kobalte's <c>Search</c> is a
/// combobox with externally handled filtering (options, listbox, debounce, loading/no-result
/// indicators). That behavior belongs to the Combobox family; this component is the plain
/// clearable search text field, for a suggestions listbox, point a Combobox at the same value.
/// There is also no <c>as</c> polymorphism (library-wide v1 decision), and the value callback
/// follows the library convention (<see cref="OnValueChange"/>, not Kobalte's <c>onChange</c>).
/// A part used outside a <see cref="Search"/> throws.
/// </para>
/// </remarks>
public sealed class Search : Component
{
    /// <summary>
    /// The input's id. Null (the default) generates one with <c>UseId("text-field")</c>; the
    /// label, description and error ids derive from it as <c>&lt;id&gt;-label</c>,
    /// <c>&lt;id&gt;-description</c> and <c>&lt;id&gt;-error</c>.
    /// </summary>
    public string? Id { get; set; }

    /// <summary>The controlled text value. When given, the caller owns the signal and writes it back (typically from <see cref="OnValueChange"/>); the component never writes it.</summary>
    public Signal<string>? Value { get; set; }

    /// <summary>The initial text when uncontrolled (<see cref="Value"/> is null). Defaults to empty.</summary>
    public string DefaultValue { get; set; } = "";

    /// <summary>Called with the new text on user edits only; never when the caller writes <see cref="Value"/>.</summary>
    public Action<string>? OnValueChange { get; set; }

    /// <summary>Whether the field is disabled. Publishes <c>data-disabled</c> on the root and every part and disables the input and the clear button.</summary>
    public Prop<bool> Disabled { get; set; } = false;

    /// <summary>Whether the field is required. Publishes <c>data-required</c> on the root and every part and marks the input required.</summary>
    public Prop<bool> Required { get; set; } = false;

    /// <summary>Whether the field is read-only. Publishes <c>data-readonly</c> on the root and every part and marks the input read-only.</summary>
    public Prop<bool> ReadOnly { get; set; } = false;

    /// <summary>Whether the field is invalid. Publishes <c>data-invalid</c> on the root and every part; the caller renders <see cref="TextFieldError"/> while invalid.</summary>
    public Prop<bool> Invalid { get; set; } = false;

    /// <summary>The input's <c>name</c>, used when submitting an HTML form. Null publishes no <c>name</c>.</summary>
    public string? Name { get; set; }

    /// <summary>
    /// Called with the current text when the user presses Enter in the input (a search
    /// submission). Not called for edits, clearing or Escape.
    /// </summary>
    public Action<string>? OnSearch { get; set; }

    /// <summary>The field's parts: label, input, clear button, description and error, in any order.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var explicitId = Id;
        var inputId = string.IsNullOrEmpty(explicitId) ? UseId("text-field") : explicitId!;
        var form = new FormControlState(inputId, Required, Disabled, Invalid);
        var state = new TextFieldState(
            TextFieldState.KindSearch,
            form,
            new Controllable<string>(Value, DefaultValue ?? ""),
            OnValueChange,
            ReadOnly,
            Name,
            onSearch: OnSearch);
        Provide(FormControlState.Context, form);
        Provide(TextFieldState.Context, state);
        return Div(
            Part.Slot("search"),
            Attr("role", "group"),
            TextFieldData.Dataset(state),
            Splat(Attributes),
            ChildContent is null ? Spread() : ChildContent);
    }
}

/// <summary>
/// The native <c>&lt;input type="search"&gt;</c> of a <see cref="Search"/>, with the same
/// id/<c>name</c>/value/disabled/required/readonly and ARIA wiring as
/// <see cref="TextFieldInput"/>, plus keyboard handling: Enter fires the root's
/// <see cref="Search.OnSearch"/> with the current
/// text, Escape clears the text (through the user-edit path, so <c>OnValueChange</c> fires when
/// it was non-empty). Must be used inside a <see cref="Search"/>.
/// </summary>
/// <remarks>
/// A native search input may show its own clear control in some browsers; <see cref="SearchClear"/>
/// is the styled, focus-managing equivalent this library guarantees.
/// </remarks>
public sealed class SearchInput : Component
{
    protected override Node Build()
    {
        var state = Use(TextFieldState.Context);
        state.RequireKind(TextFieldState.KindSearch, "SearchInput");
        var form = state.Form;
        var element = Input(
            Id(form.InputId),
            Attr("type", "search"),
            Part.Slot("search-input"),
            Attr("name", () => state.Name),
            Value(() => state.DisplayValue()),
            Attr("disabled", () => form.Disabled.Value ? "" : null),
            Attr("required", () => form.Required.Value ? "" : null),
            Attr("readonly", () => state.ReadOnly.Value ? "" : null),
            Attr("aria-invalid", () => form.AriaInvalid()),
            Attr("aria-required", () => form.AriaRequired()),
            Attr("aria-disabled", () => form.Disabled.Value ? "true" : null),
            Attr("aria-readonly", () => state.ReadOnly.Value ? "true" : null),
            Attr("aria-describedby", () => form.DescribedBy()),
            TextFieldData.Dataset(state),
            Splat(Attributes),
            OnInput(e => state.HandleInput(e.Value)),
            OnKeyDown(e =>
            {
                if (e.Key == "Enter")
                {
                    state.OnSearch?.Invoke(state.CurrentText());
                }
                else if (e.Key == "Escape")
                {
                    state.ClearValue();
                }
            }));
        state.InputElement = element;
        OnCleanup(() =>
        {
            if (ReferenceEquals(state.InputElement, element)) state.InputElement = null;
        });
        return element;
    }
}

/// <summary>
/// The clear button of a <see cref="Search"/>: a native <c>&lt;button type="button"&gt;</c>
/// rendered only while the value is non-empty. Clicking clears the text (through the user-edit
/// path, so <c>OnValueChange</c> fires) and returns focus to the input: the button itself is
/// about to leave the tree, so focus must not be lost with it. Must be used inside a
/// <see cref="Search"/>.
/// </summary>
/// <remarks>
/// A component builds exactly one root node, so the button sits in a bare wrapper
/// <c>&lt;span&gt;</c> (no slot, no attributes of its own) that is always present; the button
/// (the part consumers style) appears and leaves with the value. The caller's attributes land on
/// the button. While the field is disabled the button is disabled (and unreachable in practice:
/// clearing is also guarded by the disabled check on the edit path).
/// </remarks>
public sealed class SearchClear : Component
{
    /// <summary>The button's accessible name. Null (the default) resolves through the nearest <see cref="I18nProvider"/> under <see cref="I18nKeys.SearchClear"/> (English <c>"Clear search"</c>); a caller <c>aria-label</c> attribute wins over it.</summary>
    public string? ClearLabel { get; set; }

    /// <summary>The button's content (for example a × glyph or icon).</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var state = Use(TextFieldState.Context);
        state.RequireKind(TextFieldState.KindSearch, "SearchClear");
        var form = state.Form;
        var label = ClearLabel ?? I18n.Translate(I18nKeys.SearchClear, "Clear search");
        return Span(
            When(
                () => (state.ValueState.Signal.Value ?? "").Length > 0,
                () => Html.Button(
                    Attr("type", "button"),
                    Part.Slot("search-clear"),
                    Attr("aria-label", label),
                    Attr("disabled", () => form.Disabled.Value ? "" : null),
                    TextFieldData.Dataset(state),
                    Splat(Attributes),
                    OnClick(() =>
                    {
                        state.ClearValue();
                        state.InputElement?.Focus();
                    }),
                    ChildContent is null ? Spread() : ChildContent)));
    }
}
