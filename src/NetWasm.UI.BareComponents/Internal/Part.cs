using System;
using NetWasm.UI;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents.Internal;

/// <summary>
/// The part marker: every part of every compound component carries
/// <c>data-slot="&lt;part&gt;"</c> (for example <c>data-slot="dialog-content"</c>) so a design
/// system can target parts without depending on the component's own element or attributes.
/// </summary>
internal static class Part
{
    /// <summary><c>data-slot="&lt;name&gt;"</c>: marks the element as the <paramref name="name"/> part.</summary>
    /// <param name="name">The part name, for example <c>"dialog-content"</c>.</param>
    public static Content Slot(string name) =>
        Attr("data-slot", name);

    /// <summary>
    /// <c>data-slot="&lt;name&gt;"</c> plus <c>data-slot-value="&lt;value&gt;"</c>, for parts that
    /// carry a value of their own (a tab trigger's value, a menu item's value).
    /// </summary>
    /// <param name="name">The part name, for example <c>"tabs-trigger"</c>.</param>
    /// <param name="value">The part's value, for example the tab's value.</param>
    public static Content Slot(string name, string value) =>
        Spread(
            Attr("data-slot", name),
            Attr("data-slot-value", value));

    /// <summary>
    /// The part marker plus the caller's attributes, for a wrapper part that forwards
    /// everything to a primitive part: the marker comes first, so a caller attribute of the
    /// same name wins when the primitive splats the array onto its element.
    /// </summary>
    /// <param name="name">The part name, for example <c>"dialog-content"</c>.</param>
    /// <param name="attributes">The wrapper part's own attributes (the caller's).</param>
    public static Content[] WithSlot(string name, Content[] attributes)
    {
        var merged = new Content[attributes.Length + 1];
        merged[0] = Slot(name);
        Array.Copy(attributes, 0, merged, 1, attributes.Length);
        return merged;
    }

    /// <summary>
    /// The part marker, one extra own attribute, then the caller's attributes — for a wrapper
    /// part that publishes state of its own in front of the caller's (the drawer's
    /// <c>data-placement</c>).
    /// </summary>
    /// <param name="name">The part name, for example <c>"drawer-content"</c>.</param>
    /// <param name="extra">The part's own attribute, placed after the marker and before the caller's.</param>
    /// <param name="attributes">The wrapper part's own attributes (the caller's).</param>
    public static Content[] WithSlot(string name, Content extra, Content[] attributes)
    {
        var merged = new Content[attributes.Length + 2];
        merged[0] = Slot(name);
        merged[1] = extra;
        Array.Copy(attributes, 0, merged, 2, attributes.Length);
        return merged;
    }
}
