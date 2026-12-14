using System;
using System.Collections.Generic;
using NetWasm.UI;
using NetWasm.UI.BareComponents.Internal;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents;

/// <summary>
/// Translates message keys through the nearest enclosing <see cref="I18nProvider"/>.
/// Call while building a descendant of a provider — or from an effect, reactive lambda
/// or event handler created while building, like <c>Use</c>: each call looks up the
/// nearest provided <see cref="I18nState"/> at call time. When no provider exists, or
/// the provider's dictionary has no entry for the key, the English
/// <paramref name="fallback"/> the caller passes is used (so components work with no
/// provider at all, in English). Placeholders <c>{0}</c>/<c>{1}</c> in the resolved
/// template are substituted by the single-pass ASCII scan in
/// the internal substitution scan — no culture tables
/// and no ICU number/date formatting: arguments are already-formatted strings.
/// </summary>
/// <remarks>
/// Deviation from Kobalte: Kobalte exposes locale and Intl-driven formatters
/// (<c>useLocale</c>, <c>createDateFormatter</c>, per-component <c>translations</c> props
/// over <c>@solid-primitives/i18n</c> templates). Here there is one plain
/// <see cref="IReadOnlyDictionary{TKey, TValue}"/> of override strings (see
/// <see cref="I18nKeys"/>) and the English fallback travels with each call site; there
/// are no formatters, collators, plurals or locale-derived direction/week-start — the
/// dictionary is the whole mechanism, which keeps the Wasm small and behavior
/// predictable. Components resolve their labels while building and capture them, so a
/// provider value is read once per build (changing <see cref="I18nProvider.Messages"/>
/// later requires a rebuild to take effect).
/// </remarks>
public static class I18n
{
    /// <summary>
    /// The nearest enclosing <see cref="I18nProvider"/>'s state, if any. Call while
    /// building (like <c>Use</c>); library parts that publish labels from reactive
    /// lambdas capture this at build time instead of re-reading the context later.
    /// </summary>
    /// <returns>The provider state, or <see langword="null"/> outside any provider.</returns>
    internal static I18nState? CurrentState() =>
        TryUse(I18nState.Context, out var state) ? state : null;

    /// <summary>Translates <paramref name="key"/> through the nearest provider, or returns <paramref name="fallback"/>.</summary>
    /// <param name="key">The <see cref="I18nKeys"/> key.</param>
    /// <param name="fallback">The built-in English text used with no provider or no dictionary entry.</param>
    /// <returns>The translated text, or the fallback.</returns>
    public static string Translate(string key, string fallback) =>
        CurrentState()?.Translate(key, fallback) ?? fallback;

    /// <summary>
    /// Translates <paramref name="key"/> and substitutes <c>{0}</c> with
    /// <paramref name="arg0"/>; with no provider (or no entry) the substituted
    /// <paramref name="fallback"/> is returned.
    /// </summary>
    /// <param name="key">The <see cref="I18nKeys"/> key.</param>
    /// <param name="fallback">The built-in English template.</param>
    /// <param name="arg0">The <c>{0}</c> argument (null counts as empty).</param>
    /// <returns>The translated, substituted text.</returns>
    public static string Translate(string key, string fallback, string arg0) =>
        CurrentState()?.Translate(key, fallback, arg0)
        ?? I18nState.Substitute(fallback, arg0);

    /// <summary>
    /// Translates <paramref name="key"/> and substitutes <c>{0}</c>/<c>{1}</c> with
    /// <paramref name="arg0"/>/<paramref name="arg1"/>; with no provider (or no entry)
    /// the substituted <paramref name="fallback"/> is returned.
    /// </summary>
    /// <param name="key">The <see cref="I18nKeys"/> key.</param>
    /// <param name="fallback">The built-in English template.</param>
    /// <param name="arg0">The <c>{0}</c> argument (null counts as empty).</param>
    /// <param name="arg1">The <c>{1}</c> argument (null counts as empty).</param>
    /// <returns>The translated, substituted text.</returns>
    public static string Translate(string key, string fallback, string arg0, string arg1) =>
        CurrentState()?.Translate(key, fallback, arg0, arg1)
        ?? I18nState.Substitute(fallback, arg0, arg1);

    /// <summary><see cref="Translate(string, string)"/> against an explicitly captured <paramref name="state"/> (the reactive-lambda seam).</summary>
    /// <param name="state">The state captured while building, or <see langword="null"/>.</param>
    /// <param name="key">The <see cref="I18nKeys"/> key.</param>
    /// <param name="fallback">The built-in English text.</param>
    /// <returns>The translated text, or the fallback.</returns>
    internal static string Translate(I18nState? state, string key, string fallback) =>
        state?.Translate(key, fallback) ?? fallback;

    /// <summary><see cref="Translate(string, string, string)"/> against an explicitly captured <paramref name="state"/> (the reactive-lambda seam).</summary>
    /// <param name="state">The state captured while building, or <see langword="null"/>.</param>
    /// <param name="key">The <see cref="I18nKeys"/> key.</param>
    /// <param name="fallback">The built-in English template.</param>
    /// <param name="arg0">The <c>{0}</c> argument (null counts as empty).</param>
    /// <returns>The translated, substituted text.</returns>
    internal static string Translate(I18nState? state, string key, string fallback, string arg0) =>
        state?.Translate(key, fallback, arg0) ?? I18nState.Substitute(fallback, arg0);

    /// <summary><see cref="Translate(string, string, string, string)"/> against an explicitly captured <paramref name="state"/> (the reactive-lambda seam).</summary>
    /// <param name="state">The state captured while building, or <see langword="null"/>.</param>
    /// <param name="key">The <see cref="I18nKeys"/> key.</param>
    /// <param name="fallback">The built-in English template.</param>
    /// <param name="arg0">The <c>{0}</c> argument (null counts as empty).</param>
    /// <param name="arg1">The <c>{1}</c> argument (null counts as empty).</param>
    /// <returns>The translated, substituted text.</returns>
    internal static string Translate(I18nState? state, string key, string fallback, string arg0, string arg1) =>
        state?.Translate(key, fallback, arg0, arg1) ?? I18nState.Substitute(fallback, arg0, arg1);
}

/// <summary>
/// Provides a locale tag and a plain string dictionary to every descendant component:
/// the library's own default labels (month and weekday names, button accessible names,
/// and the like — see <see cref="I18nKeys"/>) resolve through it via
/// <see cref="I18n.Translate(string, string)"/>, falling back to built-in English per
/// key. Place one around the content it localizes (an app typically places exactly one
/// near its root); a nested provider overrides the outer one for its subtree (the
/// nearest provider wins — dictionaries are not merged). Modeled on Kobalte's
/// <c>I18nProvider</c>, reduced to a dictionary (see <see cref="I18n"/>).
/// </summary>
/// <remarks>
/// <para>
/// The provider renders a single <c>&lt;div data-slot="i18n-provider" data-locale="…"&gt;</c>
/// whose inline style is <c>display:contents</c>, splatted with the caller's attributes
/// (a caller <c>style</c> joins it) and wrapping <see cref="ChildContent"/>. That style
/// is functional, not decorative — exactly the documented exception
/// <see cref="LiveAnnouncer"/> uses for its visually-hidden regions, and the same
/// pattern <c>NwUi.Primitives</c> uses for its context-only roots
/// (<c>TooltipProvider</c>, <c>FocusScope</c>, <c>Portal</c>): a NetWasm.UI component's
/// <c>Build</c> must return exactly one <see cref="Node"/> and the framework's
/// fragment types (<c>Slot</c>/<c>Show</c>/<c>For</c>) are content, not component roots,
/// so a context provider cannot literally return its children; <c>display:contents</c>
/// removes the wrapper's box entirely, so the provider adds no layout. Deviations from
/// Kobalte: no Intl formatters, collators or direction derivation (see
/// <see cref="I18n"/>), and the dictionary is an override map over English fallbacks
/// rather than a full locale catalog — untranslated keys stay English.
/// </para>
/// <para>
/// Default English messages (the fallback text each key resolves to; override any of
/// them in <see cref="Messages"/>):
/// </para>
/// <list type="bullet">
/// <item><c>calendar.previousMonth</c> "Previous month"; <c>calendar.nextMonth</c> "Next month";
/// <c>calendar.previous</c> "Previous"; <c>calendar.next</c> "Next"</item>
/// <item><c>calendar.month.1</c>..<c>calendar.month.12</c> "January".."December"</item>
/// <item><c>calendar.weekday.0</c>..<c>calendar.weekday.6</c> "Sun".."Sat" (grid header, short)</item>
/// <item><c>calendar.weekdayLong.0</c>..<c>calendar.weekdayLong.6</c> "Sunday".."Saturday" (day labels, full)</item>
/// <item><c>calendar.monthYear</c> "{0} {1}"; <c>calendar.dateRange</c> "{0} to {1}";
/// <c>calendar.dayLabel</c> "{0}, {1} {2}, {3}"; <c>calendar.today</c> "Today, {0}";
/// <c>calendar.selected</c> "{0} selected"; <c>calendar.firstAvailableDate</c> "{0}, First available date";
/// <c>calendar.lastAvailableDate</c> "{0}, Last available date"</item>
/// <item><c>password.show</c> "Show password"; <c>password.hide</c> "Hide password";
/// <c>search.clear</c> "Clear search"; <c>rating.star</c> "{0} star"; <c>rating.stars</c> "{0} stars";
/// <c>otp.digit</c> "Digit {0} of {1}"; <c>numberField.increase</c> "Increase";
/// <c>numberField.decrease</c> "Decrease"</item>
/// <item><c>toast.close</c> "Close"; <c>toast.notifications</c> "Notifications";
/// <c>pagination.label</c> "Pagination"; <c>pagination.morePages</c> "More pages";
/// <c>pagination.previous</c>/<c>pagination.next</c>/<c>pagination.first</c>/<c>pagination.last</c>
/// "Previous"/"Next"/"First"/"Last"; <c>breadcrumbs.label</c> "Breadcrumbs"</item>
/// <item><c>fileField.chooseFiles</c> "Choose files"; <c>fileField.dropFiles</c> "Drop files here";
/// <c>fileField.clearFiles</c> "Clear files"; <c>fileField.clear</c> "Clear";
/// <c>steps.previous</c>/<c>steps.next</c> "Previous"/"Next"</item>
/// <item><c>datePicker.chooseDate</c> "Choose date"; <c>datePicker.pickDate</c> "Pick a date";
/// <c>colorPicker.chooseColor</c> "Choose color"; <c>colorWheel.hue</c> "Hue";
/// <c>navigationMenu.label</c> "Main"</item>
/// <item><c>statistic.increasedBy</c> "increased by {0}"; <c>statistic.decreasedBy</c> "decreased by {0}";
/// <c>statistic.noChange</c> "no change"</item>
/// </list>
/// <para>
/// Caller-overridable label props on individual parts (for example
/// <c>PasswordInputToggle.ShowPasswordLabel</c>) still win over the dictionary: the
/// dictionary supplies only the default each such prop falls back to when left unset
/// (<see langword="null"/>).
/// </para>
/// </remarks>
public sealed class I18nProvider : Component
{
    /// <summary>
    /// The locale tag descendants see and the root publishes as <c>data-locale</c>.
    /// Defaults to <c>"en"</c>; null or empty counts as <c>"en"</c>. The tag is carried,
    /// not interpreted — no culture data is consulted (see <see cref="I18n"/>).
    /// </summary>
    public string Locale { get; set; } = "en";

    /// <summary>
    /// The message overrides: <see cref="I18nKeys"/> keys mapped to translations
    /// (templates may use <c>{0}</c>/<c>{1}</c>). Null (the default) means every key
    /// resolves to its built-in English fallback; a partial dictionary is fine — missing
    /// keys (and null values) fall back per key.
    /// </summary>
    public IReadOnlyDictionary<string, string>? Messages { get; set; }

    /// <summary>The content living under this provider (the localized subtree).</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var state = new I18nState(Locale, Messages);
        Provide(I18nState.Context, state);
        return Div(
            Part.Slot("i18n-provider"),
            Attr("data-locale", state.Locale),
            // Functional, not decorative: the wrapper has no box of its own (see the
            // class remarks) — the framework's context-only-root pattern.
            Splat(Attributes, baseStyle: "display:contents"),
            ChildContent is null ? Spread() : ChildContent);
    }
}
