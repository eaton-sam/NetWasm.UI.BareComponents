using System;
using NetWasm.UI;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents.Internal;

/// <summary>
/// The <c>data-*</c> attribute vocabulary shared by every part (see "Data attribute vocabulary"
/// in <c>PLAN.md</c>). State is part of the contract a design system styles against, so it is
/// published here, once: expansion as <c>data-state="open"|"closed"</c> plus Kobalte's
/// <c>data-expanded</c>/<c>data-closed</c> pair, check state as exactly one of
/// <c>data-checked</c>/<c>data-indeterminate</c>/<c>data-unchecked</c>, and boolean flags
/// (<c>data-disabled</c>, <c>data-highlighted</c>) present as an empty attribute or absent
/// (never <c>"false"</c>). Every helper has a reactive <c>Func&lt;T&gt;</c> overload and a plain
/// value overload that delegates to it with a constant.
/// </summary>
internal static class DataState
{
    /// <summary><c>data-state="open"</c> while <paramref name="open"/> is true, else <c>"closed"</c> (reactive).</summary>
    /// <param name="open">Reads whether the part is open.</param>
    public static Content State(Func<bool> open) =>
        Attr("data-state", () => open() ? "open" : "closed");

    /// <summary><c>data-state="open"</c> while <paramref name="open"/> is true, else <c>"closed"</c>.</summary>
    /// <param name="open">Whether the part is open.</param>
    public static Content State(bool open) => State(() => open);

    /// <summary>
    /// Kobalte's expansion pair (reactive): <c>data-expanded=""</c> while <paramref name="expanded"/>
    /// is true, <c>data-closed=""</c> while it is false; the other attribute is absent.
    /// </summary>
    /// <param name="expanded">Reads whether the part is expanded.</param>
    public static Content Expanded(Func<bool> expanded) =>
        Spread(
            Attr("data-expanded", () => expanded() ? "" : null),
            Attr("data-closed", () => expanded() ? null : ""));

    /// <summary>
    /// Kobalte's expansion pair: <c>data-expanded=""</c> while <paramref name="expanded"/> is true,
    /// <c>data-closed=""</c> while it is false; the other attribute is absent.
    /// </summary>
    /// <param name="expanded">Whether the part is expanded.</param>
    public static Content Expanded(bool expanded) => Expanded(() => expanded);

    /// <summary>
    /// The check-state triple (reactive): exactly one of <c>data-checked=""</c> (true),
    /// <c>data-indeterminate=""</c> (null) or <c>data-unchecked=""</c> (false) is present.
    /// </summary>
    /// <param name="checkedState">Reads the check state: true, false, or null for indeterminate.</param>
    public static Content Checked(Func<bool?> checkedState) =>
        Spread(
            Attr("data-checked", () => checkedState() == true ? "" : null),
            Attr("data-indeterminate", () => checkedState() is null ? "" : null),
            Attr("data-unchecked", () => checkedState() == false ? "" : null));

    /// <summary>
    /// The check-state triple for a definite value: <c>data-checked=""</c> when
    /// <paramref name="isChecked"/> is true, <c>data-unchecked=""</c> when it is false
    /// (never indeterminate).
    /// </summary>
    /// <param name="isChecked">Whether the part is checked.</param>
    public static Content Checked(bool isChecked) => Checked(() => isChecked);

    /// <summary><c>data-disabled=""</c> while <paramref name="disabled"/> is true, absent while false (reactive).</summary>
    /// <param name="disabled">Reads whether the part is disabled.</param>
    public static Content Disabled(Func<bool> disabled) =>
        Attr("data-disabled", () => disabled() ? "" : null);

    /// <summary><c>data-disabled=""</c> while <paramref name="disabled"/> is true, absent while false.</summary>
    /// <param name="disabled">Whether the part is disabled.</param>
    public static Content Disabled(bool disabled) => Disabled(() => disabled);

    /// <summary><c>data-highlighted=""</c> while <paramref name="highlighted"/> is true, absent while false (reactive).</summary>
    /// <param name="highlighted">Reads whether the part is highlighted.</param>
    public static Content Highlighted(Func<bool> highlighted) =>
        Attr("data-highlighted", () => highlighted() ? "" : null);

    /// <summary><c>data-highlighted=""</c> while <paramref name="highlighted"/> is true, absent while false.</summary>
    /// <param name="highlighted">Whether the part is highlighted.</param>
    public static Content Highlighted(bool highlighted) => Highlighted(() => highlighted);

    /// <summary><c>data-orientation="horizontal"|"vertical"</c>, as read (reactive).</summary>
    /// <param name="orientation">Reads the orientation to publish.</param>
    public static Content Orientation(Func<string> orientation) =>
        Attr("data-orientation", () => orientation());

    /// <summary><c>data-orientation="horizontal"|"vertical"</c>, as passed (e.g. <c>"horizontal"</c>).</summary>
    /// <param name="orientation">The orientation to publish.</param>
    public static Content Orientation(string orientation) => Orientation(() => orientation);
}
