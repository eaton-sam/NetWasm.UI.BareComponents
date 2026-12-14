using System;
using System.Collections.Generic;
using NetWasm.UI.Reactive;

namespace NetWasm.UI.BareComponents.Internal;

/// <summary>
/// The controlled/uncontrolled pair every ownable piece of state in this library uses:
/// <c>Open</c> (a <c>Signal&lt;T&gt;?</c>), <c>DefaultOpen</c> (a plain value) and
/// <c>OnOpenChange</c> (an <c>Action&lt;T&gt;?</c>) collapse into one object. In controlled mode
/// the caller's signal is used as-is and the default is ignored, and <see cref="Set"/>
/// never writes it (the caller owns it and typically writes it back from the change
/// callback); otherwise a new signal is seeded with the default and <see cref="Set"/>
/// writes it. See the component API conventions in <c>AGENTS.md</c>.
/// </summary>
/// <typeparam name="T">The type of the controlled value.</typeparam>
internal sealed class Controllable<T>
{
    /// <summary>
    /// Creates the pair from a component's props: the caller's <paramref name="controlled"/>
    /// signal when given one, otherwise a new signal seeded with <paramref name="defaultValue"/>.
    /// </summary>
    /// <param name="controlled">The caller's signal (controlled mode), or <see langword="null"/> (uncontrolled).</param>
    /// <param name="defaultValue">The initial value used in uncontrolled mode.</param>
    public Controllable(Signal<T>? controlled, T defaultValue)
    {
        IsControlled = controlled is not null;
        Signal = controlled ?? new Signal<T>(defaultValue);
    }

    /// <summary>Whether the caller supplied the signal (controlled mode).</summary>
    public bool IsControlled { get; }

    /// <summary>The signal that holds the value: the caller's own, or one created from the default.</summary>
    public Signal<T> Signal { get; }

    /// <summary>
    /// The current value, read from and written to <see cref="Signal"/>. Writing here is a plain
    /// signal write: it never fires the change callback. Use <see cref="Set"/> for user changes.
    /// </summary>
    public T Value
    {
        get => Signal.Value;
        set => Signal.Value = value;
    }

    /// <summary>
    /// The user-change path. When <paramref name="value"/> equals the current value
    /// nothing happens (no write, no callback). Otherwise, in uncontrolled mode it writes
    /// <paramref name="value"/> to the signal first and then invokes
    /// <paramref name="onChange"/> with it, so a handler that reads <see cref="Value"/>
    /// already sees the new value; in controlled mode (<see cref="IsControlled"/>) it
    /// never writes the caller's signal — the caller owns it — and only invokes the
    /// callback. When the caller writes the signal directly, no callback fires.
    /// </summary>
    /// <param name="value">The new value, chosen by the user.</param>
    /// <param name="onChange">The component's change callback, or <see langword="null"/>.</param>
    public void Set(T value, Action<T>? onChange)
    {
        if (EqualityComparer<T>.Default.Equals(Signal.Peek(), value)) return;
        if (!IsControlled) Signal.Value = value;
        onChange?.Invoke(value);
    }
}
