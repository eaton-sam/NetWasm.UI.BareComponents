namespace NetWasm.UI.BareComponents;

/// <summary>
/// Case-insensitive text matching for the callers of <see cref="Combobox"/>,
/// <see cref="MultiCombobox"/> and <see cref="Select"/> that filter their items against
/// <see cref="Combobox.Query"/> (or any other query text): pass an item's <c>TextValue</c>
/// (the same text the item displays and the primitive matches by typeahead) and the query to
/// <see cref="Contains"/>, <see cref="StartsWith"/> or <see cref="Equals"/>.
/// </summary>
/// <remarks>
/// <para>
/// Matching folds ASCII letters (<c>'A'</c>–<c>'Z'</c>) to lower case only and leaves every
/// other character untouched, by an ASCII loop rather than culture-aware APIs
/// (<c>StringComparison.OrdinalIgnoreCase</c>, <c>ToLowerInvariant</c>), whose Unicode tables
/// would be pulled into the Wasm. It mirrors Kobalte's default combobox filter
/// (<c>contains</c> with base sensitivity) and its <c>startsWith</c> filter as far as an ASCII
/// fold can, plus an exact <see cref="Equals"/>: only ASCII case is ignored (<c>"ä"</c> and
/// <c>"Ä"</c> are different).
/// </para>
/// <para>
/// Both arguments may be null and are treated as the empty string. An empty (or null) query
/// matches any text: <see cref="Contains"/>, <see cref="StartsWith"/> and <see cref="Equals"/>
/// all return <see langword="true"/>.
/// </para>
/// </remarks>
public static class TextMatch
{
    /// <summary>
    /// Whether <paramref name="text"/> contains <paramref name="query"/>, ignoring ASCII case.
    /// The default filter for a combobox's options against <see cref="Combobox.Query"/>.
    /// </summary>
    /// <param name="text">The item's text (its <c>TextValue</c>); null is treated as empty.</param>
    /// <param name="query">The text to look for; null or empty matches everything.</param>
    /// <returns><see langword="true"/> when <paramref name="query"/> occurs in <paramref name="text"/> under the ASCII fold.</returns>
    public static bool Contains(string? text, string? query)
    {
        var q = query ?? string.Empty;
        if (q.Length == 0) return true;
        var t = text ?? string.Empty;
        if (t.Length < q.Length) return false;
        var last = t.Length - q.Length;
        for (var start = 0; start <= last; start++)
        {
            if (EqualsAt(t, start, q)) return true;
        }

        return false;
    }

    /// <summary>
    /// Whether <paramref name="text"/> starts with <paramref name="query"/>, ignoring ASCII
    /// case (Kobalte's <c>startsWith</c> combobox filter).
    /// </summary>
    /// <param name="text">The item's text (its <c>TextValue</c>); null is treated as empty.</param>
    /// <param name="query">The prefix to look for; null or empty matches everything.</param>
    /// <returns><see langword="true"/> when <paramref name="text"/> begins with <paramref name="query"/> under the ASCII fold.</returns>
    public static bool StartsWith(string? text, string? query)
    {
        var q = query ?? string.Empty;
        if (q.Length == 0) return true;
        var t = text ?? string.Empty;
        if (t.Length < q.Length) return false;
        return EqualsAt(t, 0, q);
    }

    /// <summary>
    /// Whether <paramref name="text"/> equals <paramref name="query"/>, ignoring ASCII case
    /// (an exact match, for example when a filter accepts only a whole label).
    /// </summary>
    /// <param name="text">The item's text (its <c>TextValue</c>); null is treated as empty.</param>
    /// <param name="query">The text to compare; null or empty matches only empty text.</param>
    /// <returns><see langword="true"/> when the two strings are the same length and equal under the ASCII fold.</returns>
    public static bool Equals(string? text, string? query)
    {
        var t = text ?? string.Empty;
        var q = query ?? string.Empty;
        if (t.Length != q.Length) return false;
        return EqualsAt(t, 0, q);
    }

    private static bool EqualsAt(string text, int start, string query)
    {
        for (var i = 0; i < query.Length; i++)
        {
            if (Fold(text[start + i]) != Fold(query[i])) return false;
        }

        return true;
    }

    private static char Fold(char c) => c >= 'A' && c <= 'Z' ? (char)(c + ('a' - 'A')) : c;
}
