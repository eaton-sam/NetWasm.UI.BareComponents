using System;
using NetWasm.UI;
using NetWasm.UI.BareComponents.Internal;
using NetWasm.UI.BareComponents.Color;
using NetWasm.UI.Reactive;

namespace NetWasm.UI.BareComponents;

/// <summary>
/// The color value and disabled flag shared by the color picker parts
/// (<see cref="ColorArea"/>, <see cref="ColorSlider"/>, <see cref="ColorWheel"/>,
/// <see cref="ColorField"/>, <see cref="ColorChannelField"/>,
/// <see cref="ColorSwatchPicker"/> and the <see cref="ColorPicker"/>): the ownable <see cref="ColorValue"/> (see
/// <see cref="Internal.Controllable{T}"/>) plus the owning root's change callback and
/// disabled flag. Internal: callers talk to the parts only.
/// </summary>
/// <remarks>
/// <para>
/// Binding rule (modeled on Kobalte's color-picker binding): a color root first looks
/// for the nearest ancestor <see cref="ColorState"/> with
/// <see cref="Context{T}.TryUse(out T)"/>. When one exists and the root was given no
/// <c>Value</c> signal of its own, the root is <em>bound</em>: it reads and writes the
/// ancestor's color (its <c>DefaultValue</c> is ignored), user changes fire the
/// ancestor's callback <em>and</em> the root's own <c>OnValueChange</c>, and it is
/// disabled when either the ancestor or the root itself is disabled. A root with its
/// own <c>Value</c> signal opts out and owns its state, as does every root used
/// standalone: it creates a fresh <see cref="ColorState"/> from its
/// <c>Value</c>/<c>DefaultValue</c>/<c>OnValueChange</c>/<c>Disabled</c> props and
/// provides it to its parts. The <see cref="ColorPicker"/> root provides one
/// <see cref="ColorState"/> so an area, sliders, fields and a swatch picker composed
/// inside it all edit the same color; parts resolve their widget's specific state (which wraps the
/// nearest <see cref="ColorState"/>) and throw when used outside their root.
/// </para>
/// <para>
/// Modeled on Kobalte's <c>create-color-picker-binding</c> plus the per-widget states
/// (<c>create-color-area-state</c>, <c>create-color-wheel-state</c>, the slider state
/// behind <c>ColorSlider</c>), reduced to one shared holder of the value/disabled pair
/// that Kobalte spreads across those states.
/// </para>
/// </remarks>
internal sealed class ColorState
{
    /// <summary>The context a color root provides and nested color roots resolve with <c>TryUse</c>.</summary>
    public static readonly Context<ColorState> Context = new("NetWasm.UI.BareComponents.Color");

    /// <summary>Kobalte's color-widget default color: <c>hsl(0, 100%, 50%)</c> (red).</summary>
    public static readonly ColorValue DefaultColor = new(255, 0, 0, 1.0);

    /// <summary>
    /// Creates the shared state for one color owner (a standalone root or the future picker).
    /// </summary>
    /// <param name="valueState">The ownable color value (controlled signal or one seeded from the default).</param>
    /// <param name="onValueChange">Called with the new color on user changes only, or <see langword="null"/>.</param>
    /// <param name="disabled">Whether the owner is disabled (reactive). Bound child roots OR their own flag in.</param>
    public ColorState(Controllable<ColorValue> valueState, Action<ColorValue>? onValueChange, Prop<bool> disabled)
    {
        ValueState = valueState;
        OnValueChange = onValueChange;
        Disabled = disabled;
    }

    /// <summary>The ownable color value (controlled signal or one seeded from the default).</summary>
    public Controllable<ColorValue> ValueState { get; }

    /// <summary>The owner's value-change callback, fired only for user changes.</summary>
    public Action<ColorValue>? OnValueChange { get; }

    /// <summary>The owner's disabled flag. Read inside reactive lambdas to follow the root's prop.</summary>
    public Prop<bool> Disabled { get; }

    /// <summary>The current color (tracked).</summary>
    public ColorValue Current() => ValueState.Value;

    /// <summary>The current color, without tracking (for event handlers).</summary>
    public ColorValue Peek() => ValueState.Signal.Peek();

    /// <summary>
    /// The user-change path: writes <paramref name="next"/> to an uncontrolled signal
    /// (a controlled signal stays the caller's to write), then fires the owner's
    /// callback and, when bound to an ancestor, the bound root's own callback.
    /// Committing the current color fires nothing.
    /// </summary>
    /// <param name="next">The new color, chosen by the user.</param>
    /// <param name="boundCallback">The bound root's own callback, or <see langword="null"/> standalone (must not be <see cref="OnValueChange"/>).</param>
    /// <returns>Whether the color actually changed.</returns>
    public bool SetByUser(ColorValue next, Action<ColorValue>? boundCallback = null)
    {
        if (ValueState.Signal.Peek().Equals(next)) return false;
        if (!ValueState.IsControlled) ValueState.Signal.Value = next;
        OnValueChange?.Invoke(next);
        boundCallback?.Invoke(next);
        return true;
    }
}

/// <summary>
/// Small display helpers shared by the color picker parts: channel display names
/// (<c>"Saturation"</c>, …), the <c>data-color</c> hex form, and invariant number
/// formatting through <see cref="ProgressState.FormatNumber"/> (no culture tables).
/// Internal: the pure core's <c>ColorChannelInfo</c> keeps the channel domains; this
/// only names them for people.
/// </summary>
internal static class ColorChannelDisplay
{
    /// <summary>The capitalized display name of <paramref name="channel"/>, for aria labels (<c>"Red"</c>, <c>"Hue"</c>, …).</summary>
    /// <param name="channel">The channel.</param>
    public static string DisplayName(ColorChannel channel)
    {
        switch (channel)
        {
            case ColorChannel.Red: return "Red";
            case ColorChannel.Green: return "Green";
            case ColorChannel.Blue: return "Blue";
            case ColorChannel.Hue: return "Hue";
            case ColorChannel.Saturation: return "Saturation";
            case ColorChannel.Lightness: return "Lightness";
            default: return "Alpha";
        }
    }

    /// <summary>The <c>data-color</c> value for a color: hex with the alpha byte while translucent, without it while opaque.</summary>
    /// <param name="color">The color.</param>
    public static string Hex(ColorValue color) =>
        color.Alpha < 1.0 ? color.ToHex(includeAlpha: true) : color.ToHex();

    /// <summary>Formats a number invariantly with <see cref="ProgressState.FormatNumber"/> (no culture tables).</summary>
    /// <param name="value">The value to format.</param>
    public static string FormatNumber(double value) => ProgressState.FormatNumber(value);

    /// <summary>Clamps a fraction into <c>0..1</c> (NaN counts as 0).</summary>
    /// <param name="value">The fraction to clamp.</param>
    public static double Clamp01(double value)
    {
        if (double.IsNaN(value) || value < 0) return 0;
        if (value > 1) return 1;
        return value;
    }
}
