using NetWasm.UI.BareComponents;

namespace NetWasm.UI.BareComponents.Tests;

/// <summary>
/// Covers <see cref="TextMatch"/>, the ASCII-fold filter helper for <see cref="Combobox"/>,
/// <see cref="MultiCombobox"/> and <see cref="Select"/> callers: case-insensitive contains,
/// prefix and equality, non-ASCII characters left untouched, empty queries matching
/// everything, and null handling.
/// </summary>
public class TextMatchTests
{
    [Theory]
    [InlineData("TypeScript", "script", true)]
    [InlineData("TypeScript", "SCRIPT", true)]
    [InlineData("TypeScript", "Type", true)]
    [InlineData("TypeScript", "c#", false)]
    [InlineData("C#", "#", true)]
    public void Contains_ignores_ascii_case(string text, string query, bool expected)
    {
        Assert.Equal(expected, TextMatch.Contains(text, query));
    }

    [Fact]
    public void Contains_folds_ascii_letters_in_both_the_text_and_the_query()
    {
        Assert.True(TextMatch.Contains("Rust", "UST"));
        Assert.True(TextMatch.Contains("rust", "UST"));
        Assert.True(TextMatch.Contains("RUST", "ust"));
        Assert.True(TextMatch.Contains("RUST", "UsT"));
    }

    [Theory]
    [InlineData("TypeScript", "type", true)]
    [InlineData("TypeScript", "TYPE", true)]
    [InlineData("TypeScript", "script", false)]
    [InlineData("TypeScript", "t", true)]
    [InlineData("TypeScript", "", true)]
    [InlineData("", "t", false)]
    public void StartsWith_ignores_ascii_case_and_matches_only_the_prefix(string text, string query, bool expected)
    {
        Assert.Equal(expected, TextMatch.StartsWith(text, query));
    }

    [Theory]
    [InlineData("Go", "go", true)]
    [InlineData("Go", "GO", true)]
    [InlineData("Go", "Go", true)]
    [InlineData("Go", "Gos", false)]
    [InlineData("Go", "g", false)]
    [InlineData("", "", true)]
    public void Equals_ignores_ascii_case_and_requires_the_whole_text(string text, string query, bool expected)
    {
        Assert.Equal(expected, TextMatch.Equals(text, query));
    }

    [Fact]
    public void Non_ascii_characters_are_left_untouched()
    {
        // An ASCII fold does not lower 'Ä' to 'ä' (or fold 'ß' to "ss").
        Assert.False(TextMatch.Equals("Ärger", "ärger"));
        Assert.False(TextMatch.Contains("Ärger", "ärger"));
        Assert.False(TextMatch.StartsWith("Ärger", "ärger"));
        Assert.False(TextMatch.Equals("ÉCOLE", "école"));
        Assert.False(TextMatch.Equals("Straße", "STRASSE"));

        // Exact non-ASCII matches still work, and ASCII around them still folds.
        Assert.True(TextMatch.Equals("Ärger", "Ärger"));
        Assert.True(TextMatch.Contains("Café au lait", "café"));
        Assert.True(TextMatch.StartsWith("ÉCOLE", "ÉCOLE"));
        Assert.True(TextMatch.Contains("Café", "Fé"));
        Assert.False(TextMatch.Contains("Café", "FÉ"));
    }

    [Fact]
    public void Empty_query_matches_any_text_including_null()
    {
        Assert.True(TextMatch.Contains("Go", ""));
        Assert.True(TextMatch.Contains("", ""));
        Assert.True(TextMatch.Contains(null, ""));
        Assert.True(TextMatch.StartsWith("Go", ""));
        Assert.True(TextMatch.StartsWith(null, ""));
        Assert.True(TextMatch.Equals("", ""));
        Assert.True(TextMatch.Equals(null, ""));
        Assert.True(TextMatch.Equals("", null));
        Assert.True(TextMatch.Equals(null, null));
    }

    [Fact]
    public void Null_text_is_treated_as_empty()
    {
        Assert.False(TextMatch.Contains(null, "a"));
        Assert.False(TextMatch.Contains(null, "A"));
        Assert.False(TextMatch.StartsWith(null, "a"));
        Assert.False(TextMatch.Equals(null, "a"));
    }

    [Fact]
    public void Null_query_is_treated_as_empty()
    {
        Assert.True(TextMatch.Contains("Go", null));
        Assert.True(TextMatch.StartsWith("Go", null));
        Assert.False(TextMatch.Equals("Go", null));
    }

    [Fact]
    public void Contains_matches_at_the_end_and_with_repeated_prefixes()
    {
        Assert.True(TextMatch.Contains("aaab", "aab"));
        Assert.True(TextMatch.Contains("ababab", "BAB"));
        Assert.False(TextMatch.Contains("abcab", "abd"));
        Assert.False(TextMatch.Contains("abc", "abcd"));
    }
}
