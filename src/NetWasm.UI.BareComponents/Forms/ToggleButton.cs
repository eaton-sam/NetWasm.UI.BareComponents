using System;
using NetWasm.UI;
using NetWasm.UI.BareComponents.Internal;
using NetWasm.UI.Reactive;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents.Forms;

/// <summary>
/// A two-state button that stays pressed or releases on activation (modeled on Kobalte's
/// <c>ToggleButton.Root</c>, following the WAI-ARIA button pattern): a native
/// <c>&lt;button type="button"&gt;</c> with <c>aria-pressed</c>, publishing
/// <c>data-pressed</c> while pressed and <c>data-disabled</c> while disabled. Click, Space
/// and Enter activate it natively; the pressed state is an ownable triple
/// (<see cref="Pressed"/>/<see cref="DefaultPressed"/>/<see cref="OnPressedChange"/>).
/// </summary>
/// <remarks>
/// <para>
/// Inside a <see cref="ToggleGroup"/> the group owns the state instead: the button reads
/// whether <see cref="Value"/> is in the group's values, reports toggles through the group's
/// <c>OnValueChange</c>, joins the roving tabindex (arrow keys/Home/End move focus and the
/// tab stop), publishes <c>data-orientation</c>, and is disabled by the group's
/// <see cref="ToggleGroup.Disabled"/> as well as its own — its own pressed props are then
/// ignored. <see cref="ToggleGroupItem"/> is the same button under the item's slot name;
/// see its remarks for why both part names exist.
/// </para>
/// <para>
/// Deviations from Kobalte: the value-toggle path is the native button click (Kobalte's
/// group items toggle on pointerdown through its selectable collection; here arrows move
/// focus only and never select), there is no <c>as</c> polymorphism (library-wide v1
/// decision) — the element is always a <c>&lt;button&gt;</c> — and the pressed callback
/// follows the library convention (<see cref="OnPressedChange"/>, not Kobalte's
/// <c>onChange</c>). A <see cref="Value"/> is published as <c>data-slot-value</c> whenever it
/// is set, in and out of a group.
/// </para>
/// </remarks>
public sealed class ToggleButton : Component
{
    /// <summary>The controlled pressed state, for a standalone button. When given, the caller owns the signal and writes it back (typically from <see cref="OnPressedChange"/>); the component never writes it. Ignored inside a <see cref="ToggleGroup"/>, which owns the state.</summary>
    public Signal<bool>? Pressed { get; set; }

    /// <summary>The initial pressed state when uncontrolled (<see cref="Pressed"/> is null) outside a group. Defaults to not pressed.</summary>
    public bool DefaultPressed { get; set; }

    /// <summary>Called with the new pressed state on user activation only — never when the caller writes <see cref="Pressed"/>. Inside a <see cref="ToggleGroup"/> this is not called; the group's <c>OnValueChange</c> is.</summary>
    public Action<bool>? OnPressedChange { get; set; }

    /// <summary>Whether the button is disabled. Publishes <c>data-disabled</c> and disables the button; activation is ignored while disabled. Inside a group the group's disabled state disables it too.</summary>
    public Prop<bool> Disabled { get; set; } = false;

    /// <summary>The button's value in a parent <see cref="ToggleGroup"/>'s value list (every item in a group should use a unique value), published as <c>data-slot-value</c> whenever set. Outside a group it is only a marker.</summary>
    public string? Value { get; set; }

    /// <summary>The button's content (its label/icon).</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var inGroup = TryUse(ToggleGroupState.Context, out var group);
        if (!inGroup) group = null;
        var value = Value ?? "";
        var ownPressed = inGroup ? null : new Controllable<bool>(Pressed, DefaultPressed);
        var disabled = Disabled;

        bool EffectiveDisabled() => disabled.Value || (inGroup && group!.Disabled.Value);
        bool IsPressed() => inGroup ? group!.IsPressed(value) : ownPressed!.Value;

        Element button = null!;
        button = Html.Button(
            Attr("type", "button"),
            string.IsNullOrEmpty(value) ? Part.Slot("toggle-button") : Part.Slot("toggle-button", value),
            Attr("aria-pressed", () => IsPressed() ? "true" : "false"),
            Attr("data-pressed", () => IsPressed() ? "" : null),
            DataState.Disabled(() => EffectiveDisabled()),
            Attr("disabled", () => EffectiveDisabled() ? "" : null),
            inGroup ? (Content)Attr("data-orientation", group!.Orientation) : Spread(),
            inGroup ? (Content)Attr("tabindex", () => group!.IsTabStop(button) ? "0" : "-1") : Spread(),
            Splat(Attributes),
            OnClick(() =>
            {
                if (EffectiveDisabled()) return;
                if (inGroup)
                {
                    group!.NoteFocused(button);
                    group.Toggle(value);
                }
                else
                {
                    ownPressed!.Set(!ownPressed.Signal.Peek(), OnPressedChange);
                }
            }),
            inGroup ? On("focusin", () => group!.NoteFocused(button)) : Spread(),
            inGroup ? OnKeyDown(e => group!.MoveFocus(e.Key, button)) : Spread(),
            ChildContent is null ? Spread() : ChildContent);

        if (inGroup)
        {
            var entry = new ToggleGroupEntry(value, button, () => EffectiveDisabled());
            group!.Register(entry);
            OnCleanup(() => group.Unregister(entry));
        }

        return button;
    }
}
