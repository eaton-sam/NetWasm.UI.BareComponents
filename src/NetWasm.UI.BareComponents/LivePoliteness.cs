namespace NetWasm.UI.BareComponents;

/// <summary>
/// How urgently a <see cref="LiveAnnouncer"/> announcement interrupts the screen reader: the
/// politeness of the live region it is routed to. Mirrors Kobalte's assertiveness argument to
/// its <c>announce</c> function.
/// </summary>
public enum LivePoliteness
{
    /// <summary>Announced politely (<c>aria-live="polite"</c>, <c>role="status"</c>): waits for a pause in speech.</summary>
    Polite,

    /// <summary>Announced assertively (<c>aria-live="assertive"</c>, <c>role="alert"</c>): interrupts current speech.</summary>
    Assertive,
}
