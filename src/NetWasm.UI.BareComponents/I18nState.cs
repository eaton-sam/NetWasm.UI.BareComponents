using System;
using System.Collections.Generic;
using System.Text;
using NetWasm.UI.Reactive;

namespace NetWasm.UI.BareComponents;

/// <summary>
/// What an <see cref="I18nProvider"/> shares with its descendants: the locale tag and the
/// override dictionary every <c>I18n.Translate(...)</c> resolves against. Internal:
/// library components translate through <see cref="I18n"/>, and app code does the same
/// from inside a descendant (while building, as with <c>Use</c>).
/// </summary>
internal sealed class I18nState
{
    /// <summary>The context the <see cref="I18nProvider"/> provides and its descendants read.</summary>
    public static readonly Context<I18nState> Context = new("NetWasm.UI.BareComponents.I18n");

    /// <summary>Creates the shared state for one provider.</summary>
    /// <param name="locale">The locale tag; null or empty counts as <c>"en"</c>.</param>
    /// <param name="messages">The override dictionary, or <see langword="null"/> for the built-in English defaults only.</param>
    public I18nState(string locale, IReadOnlyDictionary<string, string>? messages)
    {
        Locale = string.IsNullOrEmpty(locale) ? "en" : locale;
        Messages = messages;
    }

    /// <summary>The provider's locale tag (<c>"en"</c> when none was given).</summary>
    public string Locale { get; }

    /// <summary>The override dictionary, or <see langword="null"/> (built-in English defaults only).</summary>
    public IReadOnlyDictionary<string, string>? Messages { get; }

    /// <summary>Resolves <paramref name="key"/> against the dictionary, or <paramref name="fallback"/> when the key has no (non-null) entry.</summary>
    /// <param name="key">The <see cref="I18nKeys"/> key.</param>
    /// <param name="fallback">The built-in English text used when the key is untranslated.</param>
    /// <returns>The translated template, or the fallback.</returns>
    public string Resolve(string key, string fallback)
    {
        var messages = Messages;
        if (messages is not null && messages.TryGetValue(key, out var value) && value is not null)
        {
            return value;
        }

        return fallback;
    }

    /// <summary><see cref="Resolve(string, string)"/> with no placeholder substitution.</summary>
    /// <param name="key">The <see cref="I18nKeys"/> key.</param>
    /// <param name="fallback">The built-in English text used when the key is untranslated.</param>
    /// <returns>The translated text, or the fallback.</returns>
    public string Translate(string key, string fallback) => Resolve(key, fallback);

    /// <summary>
    /// Resolves <paramref name="key"/> (or <paramref name="fallback"/>) and substitutes
    /// <c>{0}</c> with <paramref name="arg0"/> by a plain ASCII scan, with no culture
    /// tables or number formatting, so argument text is never reinterpreted.
    /// </summary>
    /// <param name="key">The <see cref="I18nKeys"/> key.</param>
    /// <param name="fallback">The built-in English template used when the key is untranslated.</param>
    /// <param name="arg0">The <c>{0}</c> argument (null counts as empty).</param>
    /// <returns>The resolved, substituted text.</returns>
    public string Translate(string key, string fallback, string arg0) =>
        Substitute(Resolve(key, fallback), arg0);

    /// <summary>
    /// Resolves <paramref name="key"/> (or <paramref name="fallback"/>) and substitutes
    /// <c>{0}</c>/<c>{1}</c> with <paramref name="arg0"/>/<paramref name="arg1"/> by a single
    /// plain ASCII scan, with no culture tables or number formatting, so argument text is
    /// never reinterpreted (an argument containing <c>{1}</c> stays literal).
    /// </summary>
    /// <param name="key">The <see cref="I18nKeys"/> key.</param>
    /// <param name="fallback">The built-in English template used when the key is untranslated.</param>
    /// <param name="arg0">The <c>{0}</c> argument (null counts as empty).</param>
    /// <param name="arg1">The <c>{1}</c> argument (null counts as empty).</param>
    /// <returns>The resolved, substituted text.</returns>
    public string Translate(string key, string fallback, string arg0, string arg1) =>
        Substitute(Resolve(key, fallback), arg0, arg1);

    /// <summary>
    /// Single-pass <c>{0}</c>/<c>{1}</c>/… substitution: scans <paramref name="template"/>
    /// once, replacing each <c>{n}</c> whose index <paramref name="args"/> covers with that
    /// argument; unknown placeholders (and every other character) pass through literally.
    /// </summary>
    /// <param name="template">The resolved template.</param>
    /// <param name="args">The placeholder arguments by index; nulls count as empty.</param>
    /// <returns>The substituted text (the template itself when it has no placeholder).</returns>
    internal static string Substitute(string template, params string?[] args)
    {
        if (args.Length == 0 || template.IndexOf('{') < 0) return template;
        var builder = new StringBuilder(template.Length);
        for (var i = 0; i < template.Length; i++)
        {
            var c = template[i];
            if (c == '{' && i + 2 < template.Length && template[i + 2] == '}')
            {
                var digit = template[i + 1];
                if (digit >= '0' && digit <= '9' && digit - '0' < args.Length)
                {
                    builder.Append(args[digit - '0'] ?? "");
                    i += 2;
                    continue;
                }
            }

            builder.Append(c);
        }

        return builder.ToString();
    }
}
