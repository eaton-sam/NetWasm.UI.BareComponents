using System;
using NetWasm.UI;
using NetWasm.UI.BareComponents.Internal;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents;

/// <summary>
/// An unstyled button. It renders a native <c>&lt;button&gt;</c> with Kobalte's state attributes
/// (<c>data-disabled</c>) and leaves every visual decision to the consumer.
/// </summary>
public sealed class Button : Component
{
    /// <summary>Disables the button. A <see cref="Prop{T}"/> so it can be a constant or follow a signal.</summary>
    public Prop<bool> Disabled { get; set; } = false;

    /// <summary>The HTML <c>type</c> attribute; <c>button</c> by default.</summary>
    public string ButtonType { get; set; } = "button";

    /// <summary>Called when the button is clicked.</summary>
    public Action? OnClick { get; set; }

    /// <summary>The button's content.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build() =>
        Html.Button(
            Attr("type", ButtonType),
            Part.Slot("button"),
            Attr("disabled", () => Disabled.Value ? "" : null),
            DataState.Disabled(() => Disabled.Value),
            Splat(Attributes),
            Html.OnClick(() => OnClick?.Invoke()),
            ChildContent is null ? Spread() : ChildContent);
}
