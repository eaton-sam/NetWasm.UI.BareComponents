using System;
using System.Collections.Generic;
using NetWasm.UI;
using NetWasm.UI.BareComponents.Forms;
using NetWasm.UI.BareComponents.Internal;
using NetWasm.UI.Dom;
using NetWasm.UI.Reactive;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents;

/// <summary>
/// One place a <see cref="Drawer"/> can settle when a swipe ends (Kobalte's <c>DrawerSize</c>):
/// either a fraction of the drawer's measured size (<see cref="Fraction"/>, 0 = fully closed,
/// 1 = fully open) or an absolute pixel size (<see cref="Pixels"/>). Resolving a snap point
/// against the measured size gives a <i>size</i> (how much of the drawer shows) and an
/// <i>offset</i> (how far the panel is translated from its fully open position:
/// <c>size - offset</c> shows). Values are clamped on construction (fractions to 0–1, pixels
/// to 0 and up), so a snap point is always meaningful.
/// </summary>
public readonly struct DrawerSnapPoint : IEquatable<DrawerSnapPoint>
{
    private DrawerSnapPoint(double value, bool isFraction)
    {
        Value = value;
        IsFraction = isFraction;
    }

    /// <summary>
    /// A snap point as a fraction of the drawer's measured size: 0 is fully closed, 1 is fully
    /// open. Out-of-range values (and NaN) are clamped to 0–1.
    /// </summary>
    /// <param name="fraction">The fraction open, 0–1.</param>
    /// <returns>The snap point.</returns>
    public static DrawerSnapPoint Fraction(double fraction)
    {
        if (double.IsNaN(fraction) || fraction < 0) fraction = 0;
        if (fraction > 1) fraction = 1;
        return new DrawerSnapPoint(fraction, isFraction: true);
    }

    /// <summary>
    /// A snap point as an absolute pixel size: the drawer shows exactly this many pixels along
    /// its placement axis. Negative values (and NaN) clamp to 0. Resolved against a measured
    /// drawer smaller than <paramref name="pixels"/> it behaves as fully open.
    /// </summary>
    /// <param name="pixels">The size in pixels.</param>
    /// <returns>The snap point.</returns>
    public static DrawerSnapPoint Pixels(double pixels)
    {
        if (double.IsNaN(pixels) || pixels < 0) pixels = 0;
        return new DrawerSnapPoint(pixels, isFraction: false);
    }

    /// <summary>
    /// A plain double is a fraction (the fraction overload of Kobalte's <c>DrawerSize</c>):
    /// <c>0.5</c> means half open. Use <see cref="Pixels"/> for pixel sizes.
    /// </summary>
    /// <param name="fraction">The fraction open, 0–1 (clamped like <see cref="Fraction"/>).</param>
    /// <returns>The snap point.</returns>
    public static implicit operator DrawerSnapPoint(double fraction) => Fraction(fraction);

    /// <summary>The fraction (0–1) or pixel size this snap point was created with, per <see cref="IsFraction"/>.</summary>
    public double Value { get; }

    /// <summary>True when <see cref="Value"/> is a fraction of the drawer size; false when it is pixels.</summary>
    public bool IsFraction { get; }

    /// <summary>The visible size in pixels when the drawer measures <paramref name="drawerSize"/> along its axis (clamped to that size).</summary>
    /// <param name="drawerSize">The drawer's measured size in pixels (0 while unknown).</param>
    /// <returns>The resolved size in pixels.</returns>
    internal double ResolveSize(double drawerSize)
    {
        var size = IsFraction ? Value * drawerSize : Value;
        if (size < 0) return 0;
        if (drawerSize > 0 && size > drawerSize) return drawerSize;
        return size;
    }

    /// <summary>The translate offset in pixels (0 = fully open) when the drawer measures <paramref name="drawerSize"/>.</summary>
    /// <param name="drawerSize">The drawer's measured size in pixels (0 while unknown).</param>
    /// <returns>The resolved offset in pixels.</returns>
    internal double ResolveOffset(double drawerSize) => drawerSize - ResolveSize(drawerSize);

    /// <summary>
    /// The published form used by <c>data-snap-point</c>: the fraction (<c>"0.5"</c>, <c>"1"</c>)
    /// or the pixel size with its unit (<c>"200px"</c>, mirroring Kobalte's <c>DrawerSize</c>).
    /// Formatted with ASCII digit loops (no culture tables).
    /// </summary>
    /// <returns>The attribute value.</returns>
    internal string Format()
    {
        if (!IsFraction)
        {
            return TextFieldState.FormatInt((int)Math.Round(Value)) + "px";
        }

        // Four decimal digits are far more precision than a snap fraction needs; trailing
        // zeros are trimmed, so 1 publishes as "1" and 0.5 as "0.5".
        var scaled = (long)Math.Round(Value * 10000);
        var whole = TextFieldState.FormatInt((int)(scaled / 10000));
        var fraction = (int)(scaled % 10000);
        if (fraction == 0) return whole;
        var digits = new char[4]
        {
            (char)('0' + fraction / 1000),
            (char)('0' + fraction / 100 % 10),
            (char)('0' + fraction / 10 % 10),
            (char)('0' + fraction % 10),
        };
        var length = 4;
        while (length > 0 && digits[length - 1] == '0') length--;
        return whole + "." + new string(digits, 0, length);
    }

    /// <summary>The published form (<see cref="Format"/>): the fraction (<c>"0.5"</c>) or the pixel size (<c>"200px"</c>).</summary>
    /// <returns>The snap point as text.</returns>
    public override string ToString() => Format();

    /// <summary>Two snap points are equal when both the kind and the value match exactly.</summary>
    /// <param name="other">The snap point to compare with.</param>
    /// <returns>True when equal.</returns>
    public bool Equals(DrawerSnapPoint other) => IsFraction == other.IsFraction && Value.Equals(other.Value);

    /// <summary>Two snap points are equal when both the kind and the value match exactly.</summary>
    /// <param name="obj">The snap point to compare with.</param>
    /// <returns>True when equal.</returns>
    public override bool Equals(object? obj) => obj is DrawerSnapPoint other && Equals(other);

    /// <summary>A hash of the kind and value, for use in dictionaries and sets.</summary>
    /// <returns>The hash code.</returns>
    public override int GetHashCode() => (Value.GetHashCode() * 31) + (IsFraction ? 1 : 0);

    /// <summary>Two snap points are equal when both the kind and the value match exactly.</summary>
    /// <param name="left">The first snap point.</param>
    /// <param name="right">The second snap point.</param>
    /// <returns>True when equal.</returns>
    public static bool operator ==(DrawerSnapPoint left, DrawerSnapPoint right) => left.Equals(right);

    /// <summary>Two snap points differ when the kind or the value differs.</summary>
    /// <param name="left">The first snap point.</param>
    /// <param name="right">The second snap point.</param>
    /// <returns>True when different.</returns>
    public static bool operator !=(DrawerSnapPoint left, DrawerSnapPoint right) => !left.Equals(right);
}

/// <summary>
/// What the parts of a <see cref="Drawer"/> share: the placement, the open signal the root owns
/// (so a swipe can close the drawer exactly like the primitive's own close paths do), the
/// dismissible flag, the snap points and the active snap point, the drawer's measured size and
/// the swipe gesture's signals. Internal: callers talk to the parts only, and a drawer part used
/// outside a <see cref="Drawer"/> throws when it reads this context.
/// </summary>
internal sealed class DrawerState
{
    /// <summary>The context the <see cref="Drawer"/> root provides and its parts read.</summary>
    public static readonly Context<DrawerState> Context = new("NetWasm.UI.BareComponents.Drawer");

    private static readonly DrawerSnapPoint[] DefaultSnapPoints =
        { DrawerSnapPoint.Fraction(0), DrawerSnapPoint.Fraction(1) };

    private readonly Action<bool>? onOpenChange;
    private readonly Action<DrawerSnapPoint>? onActiveSnapPointChange;
    private readonly DrawerSnapPoint[] snapPoints;
    private readonly List<Element> guards = new();

    private bool tracking;
    private bool started;
    private int startX;
    private int startY;
    private double dragStartTranslate;
    private double dragMinTranslate;
    private double dragSize;
    private double dragTranslate;

    /// <summary>Creates the shared drawer state.</summary>
    /// <param name="placement">The placement to publish on the content (reactive).</param>
    /// <param name="open">The effective open signal (the caller's when controlled, else the root's own).</param>
    /// <param name="onOpenChange">Reports user open/close changes (the root's <see cref="Drawer.OnOpenChange"/>).</param>
    /// <param name="dismissible">Whether swiping may dismiss the drawer (reactive).</param>
    /// <param name="snapPoints">The caller's snap points, or null/empty for the default closed/open pair. Copied: later mutation of the caller's list is not seen.</param>
    /// <param name="activeSnapPoint">The effective active snap point signal (the caller's when controlled, else the root's own).</param>
    /// <param name="onActiveSnapPointChange">Reports user snap changes from a released swipe.</param>
    /// <param name="defaultSnapPoint">The snap point a settle starts from each time the drawer opens (uncontrolled only).</param>
    /// <param name="activeSnapPointControlled">Whether <paramref name="activeSnapPoint"/> is the caller's own signal.</param>
    public DrawerState(
        Prop<string> placement,
        Signal<bool> open,
        Action<bool>? onOpenChange,
        Prop<bool> dismissible,
        IReadOnlyList<DrawerSnapPoint>? snapPoints,
        Signal<DrawerSnapPoint> activeSnapPoint,
        Action<DrawerSnapPoint>? onActiveSnapPointChange,
        DrawerSnapPoint defaultSnapPoint,
        bool activeSnapPointControlled)
    {
        Placement = placement;
        Open = open;
        this.onOpenChange = onOpenChange;
        Dismissible = dismissible;
        this.snapPoints = snapPoints is { Count: > 0 } ? Copy(snapPoints) : DefaultSnapPoints;
        ActiveSnapPoint = activeSnapPoint;
        this.onActiveSnapPointChange = onActiveSnapPointChange;
        DefaultSnapPoint = defaultSnapPoint;
        ActiveSnapPointControlled = activeSnapPointControlled;
    }

    /// <summary>The placement (<c>"top"</c>, <c>"right"</c>, <c>"bottom"</c> or <c>"left"</c> by convention). Read inside a reactive lambda to follow the root's prop.</summary>
    public Prop<string> Placement { get; }

    /// <summary>The effective open signal shared with the dialog primitive.</summary>
    public Signal<bool> Open { get; }

    /// <summary>Whether a swipe may start at all (and therefore dismiss). Read reactively for <c>data-dismissible</c>, untracked in handlers.</summary>
    public Prop<bool> Dismissible { get; }

    /// <summary>The effective active snap point signal. Caller writes never fire <see cref="Drawer.OnActiveSnapPointChange"/>; writes from a released swipe do.</summary>
    public Signal<DrawerSnapPoint> ActiveSnapPoint { get; }

    /// <summary>The snap point the drawer settles at on open (uncontrolled mode only; a controlled signal is the caller's to reset).</summary>
    public DrawerSnapPoint DefaultSnapPoint { get; }

    /// <summary>Whether <see cref="ActiveSnapPoint"/> is the caller's signal.</summary>
    public bool ActiveSnapPointControlled { get; }

    /// <summary>The drawer's measured size along its placement axis in pixels (0 while unknown, e.g. before the first layout).</summary>
    public Signal<double> DrawerSizeSignal { get; } = new(0);

    /// <summary>The swipe phase published as <c>data-swipe</c>: <c>"start"</c>, <c>"move"</c>, <c>"end"</c> (dismissed) or <c>"cancel"</c> (settled back / cancelled); null while no gesture has run.</summary>
    public Signal<string?> SwipeStateSignal { get; } = new(null);

    /// <summary>The panel's translate offset while a swipe follows the pointer (meaningful only at <c>"start"</c>/<c>"move"</c>).</summary>
    public Signal<double> DragTranslateSignal { get; } = new(0);

    /// <summary>
    /// Whether a valid pointer press is being tracked (from the pointerdown that may start a
    /// swipe until its pointerup/pointercancel, including before the first move). Read by
    /// <see cref="StyleText"/> to suppress text selection (<c>user-select: none</c>) during the
    /// gesture.
    /// </summary>
    public Signal<bool> TrackingSignal { get; } = new(false);

    /// <summary>The rendered content element (recorded by <see cref="DrawerContent"/> while it is built; the rect-read and backdrop-guard target).</summary>
    public Element? ContentElement { get; set; }

    private static DrawerSnapPoint[] Copy(IReadOnlyList<DrawerSnapPoint> points)
    {
        var copy = new DrawerSnapPoint[points.Count];
        for (var i = 0; i < points.Count; i++) copy[i] = points[i];
        return copy;
    }

    /// <summary>Registers an interactive element a swipe must never start on (the close button: its click must not be eaten by a drag).</summary>
    /// <param name="element">The element to guard.</param>
    public void RegisterGuard(Element element) => guards.Add(element);

    /// <summary>Removes a previously registered guard element (when its part leaves the tree).</summary>
    /// <param name="element">The element to unguard.</param>
    public void UnregisterGuard(Element element) => guards.Remove(element);

    /// <summary>
    /// Records the drawer's measured size from a rect (a resize observation or a pointerdown
    /// read): the width for horizontal placements (<c>"right"</c>/<c>"left"</c> and, by fallback,
    /// anything else), the height for vertical ones (<c>"top"</c>/<c>"bottom"</c>). Zero sizes are
    /// ignored so a hidden dialog never erases a good measurement.
    /// </summary>
    /// <param name="rect">The content's rect.</param>
    public void Measure(Rect rect)
    {
        var size = AxisSize(rect, Placement.Value);
        if (size > 0) DrawerSizeSignal.Value = size;
    }

    private static double AxisSize(Rect rect, string placement) =>
        placement == "top" || placement == "bottom" ? rect.Height : rect.Width;

    /// <summary>The translate offset of the active snap point at the currently measured size (0 while unmeasured).</summary>
    /// <returns>The active offset in pixels.</returns>
    public double ActiveOffset() => ActiveSnapPoint.Peek().ResolveOffset(DrawerSizeSignal.Peek());

    /// <summary>
    /// Settles the drawer for a fresh open: back to the default snap point (silently either way:
    /// no callback) and the swipe phase cleared. Called from the root's open effect. An
    /// uncontrolled drawer always resets; a controlled <see cref="ActiveSnapPoint"/> is the
    /// caller's to move, except that a signal left at the closed value (0) by a dismissing
    /// swipe is re-seated at <see cref="DefaultSnapPoint"/> so an open drawer is never
    /// translated fully offscreen.
    /// </summary>
    public void ResetForOpen()
    {
        if (!ActiveSnapPointControlled || ActiveSnapPoint.Peek().Value <= 0)
        {
            ActiveSnapPoint.Value = DefaultSnapPoint;
        }

        SwipeStateSignal.Value = null;
        tracking = false;
        started = false;
        dragTranslate = 0;
        TrackingSignal.Value = false;
    }

    /// <summary>Closes the drawer as a user change: writes the shared open signal and reports it, exactly like the primitive's close paths. A no-op while already closed.</summary>
    public void CloseByUser()
    {
        if (!Open.Peek()) return;
        tracking = false;
        started = false;
        TrackingSignal.Value = false;
        Open.Value = false;
        onOpenChange?.Invoke(false);
    }

    /// <summary>Moves the active snap point as a user change (a released swipe): writes the signal and reports it. A no-op when already there.</summary>
    /// <param name="snapPoint">The snap point settled at.</param>
    public void SetActiveSnapPointByUser(DrawerSnapPoint snapPoint)
    {
        if (ActiveSnapPoint.Peek().Equals(snapPoint)) return;
        ActiveSnapPoint.Value = snapPoint;
        onActiveSnapPointChange?.Invoke(snapPoint);
    }

    /// <summary>
    /// Starts tracking a possible swipe from a <c>pointerdown</c> on the content. Ignored unless
    /// the drawer is open and dismissible, the button is primary, the press is inside the
    /// content's box (a backdrop press belongs to the primitive's backdrop close), the press did
    /// not land on a registered interactive element (see <see cref="RegisterGuard"/>), and the
    /// drawer has a measured size to drag against. Nothing is published until the first move.
    /// </summary>
    /// <param name="e">The pointerdown event.</param>
    public void PointerDown(DomEvent e)
    {
        if (tracking || e.Button != 0 || !Open.Peek() || !Dismissible.Value) return;
        for (var i = 0; i < guards.Count; i++)
        {
            if (e.IsTarget(guards[i])) return;
        }

        var rect = default(Rect);
        var measured = false;
        if (ContentElement is { } element)
        {
            try
            {
                rect = element.GetRect();
                measured = true;
            }
            catch (NotSupportedException)
            {
                // No DOM reads in this host: fall back to the last measured size.
            }
        }

        if (measured)
        {
            var size = AxisSize(rect, Placement.Value);
            if (size > 0)
            {
                DrawerSizeSignal.Value = size;
                if (e.ClientX < rect.Left || e.ClientX > rect.Right || e.ClientY < rect.Top || e.ClientY > rect.Bottom)
                {
                    return;
                }
            }
        }

        var drawerSize = DrawerSizeSignal.Peek();
        if (drawerSize <= 0) return;

        tracking = true;
        TrackingSignal.Value = true;
        started = false;
        startX = e.ClientX;
        startY = e.ClientY;
        dragSize = drawerSize;
        dragStartTranslate = ActiveOffset();
        dragTranslate = dragStartTranslate;
        dragMinTranslate = Math.Min(dragStartTranslate, MinSnapOffset(dragSize));
    }

    /// <summary>
    /// Advances the swipe on a <c>pointermove</c>: the offset is the travel along the placement
    /// axis toward closed (right: +x, left: −x, bottom: +y, top: −y; any other placement follows
    /// right), hard-clamped between the most-open snap point's offset and the fully-closed
    /// offset (no past-the-edge rubber band: a documented deviation from Kobalte's damping).
    /// The first move publishes <c>data-swipe="start"</c>, later moves <c>"move"</c>; the panel's
    /// translate rides in <c>--nwui-drawer-swipe</c> (see <see cref="StyleText"/>).
    /// </summary>
    /// <param name="e">The pointermove event.</param>
    public void PointerMove(DomEvent e)
    {
        if (!tracking || !Open.Peek())
        {
            tracking = false;
            started = false;
            TrackingSignal.Value = false;
            return;
        }

        var delta = DeltaTowardClosed(e);
        var translate = dragStartTranslate + delta;
        if (translate < dragMinTranslate) translate = dragMinTranslate;
        if (translate > dragSize) translate = dragSize;
        dragTranslate = translate;
        DragTranslateSignal.Value = translate;
        if (!started)
        {
            started = true;
            SwipeStateSignal.Value = "start";
        }
        else if (SwipeStateSignal.Peek() != "move")
        {
            SwipeStateSignal.Value = "move";
        }
    }

    /// <summary>
    /// Ends the swipe on <c>pointerup</c> (or <c>pointercancel</c> when <paramref name="cancelled"/>).
    /// A started swipe settles at the nearest snap point (ties go to the more-open point); the
    /// implicit closed point (offset = drawer size) always competes, so releasing closer to
    /// fully closed than to the first snap point dismisses even when the caller's list has no
    /// closed point. Dismissing publishes <c>data-swipe="end"</c>, moves the active snap point to
    /// closed and closes the drawer; settling anywhere else (or a cancel) publishes
    /// <c>"cancel"</c> and leaves the drawer open at the settled snap point (a cancel settles back
    /// at the pre-drag snap point and never fires the snap callback). A press that never moved is
    /// a plain click and ends silently.
    /// </summary>
    /// <param name="e">The pointerup/pointercancel event (only its presence matters).</param>
    /// <param name="cancelled">True for <c>pointercancel</c>, which can never dismiss or change the snap point.</param>
    public void PointerUp(DomEvent e, bool cancelled)
    {
        if (!tracking) return;
        tracking = false;
        TrackingSignal.Value = false;
        if (!started || !Open.Peek())
        {
            started = false;
            return;
        }

        started = false;
        if (cancelled)
        {
            SwipeStateSignal.Value = "cancel";
            return;
        }

        var winner = ClosestSnapPoint(dragTranslate);
        if (winner.ResolveOffset(dragSize) >= dragSize)
        {
            SwipeStateSignal.Value = "end";
            SetActiveSnapPointByUser(winner);
            CloseByUser();
        }
        else
        {
            SwipeStateSignal.Value = "cancel";
            SetActiveSnapPointByUser(winner);
        }
    }

    private int DeltaTowardClosed(DomEvent e)
    {
        switch (Placement.Value)
        {
            case "left": return startX - e.ClientX;
            case "top": return startY - e.ClientY;
            case "bottom": return e.ClientY - startY;
            default: return e.ClientX - startX;
        }
    }

    private double MinSnapOffset(double drawerSize)
    {
        var min = drawerSize;
        for (var i = 0; i < snapPoints.Length; i++)
        {
            var offset = snapPoints[i].ResolveOffset(drawerSize);
            if (offset < min) min = offset;
        }

        return min;
    }

    private DrawerSnapPoint ClosestSnapPoint(double translate)
    {
        var best = snapPoints[0];
        var bestOffset = best.ResolveOffset(dragSize);
        var bestDistance = Math.Abs(bestOffset - translate);
        var hasClosed = bestOffset >= dragSize;
        for (var i = 1; i < snapPoints.Length; i++)
        {
            var candidate = snapPoints[i];
            var offset = candidate.ResolveOffset(dragSize);
            if (offset >= dragSize) hasClosed = true;
            var distance = Math.Abs(offset - translate);
            if (distance < bestDistance || (distance == bestDistance && offset < bestOffset))
            {
                best = candidate;
                bestOffset = offset;
                bestDistance = distance;
            }
        }

        if (!hasClosed)
        {
            // The implicit closed point: releasing nearer the closed position than any snap
            // point dismisses, even when the caller's list has no closed point.
            var closedDistance = Math.Abs(dragSize - translate);
            if (closedDistance < bestDistance)
            {
                return DrawerSnapPoint.Fraction(0);
            }
        }

        return best;
    }

    /// <summary>
    /// The content's reactive swipe style (tracked): the snap/swipe CSS custom properties:
    /// <c>--nwui-drawer-swipe</c> (the panel's current translate offset: the drag offset while
    /// swiping, the active snap point's offset otherwise), <c>--nwui-drawer-snap-offset</c> (the
    /// active snap point's offset) and <c>--nwui-drawer-snap-size</c> (the active snap point's
    /// visible size). Empty while closed or before the first measurement; consumer CSS moves and
    /// sizes the panel from these (e.g. <c>transform: translateX(var(--nwui-drawer-swipe))</c> on
    /// a right drawer, <c>translateY(...)</c> on a bottom one, negated on left/top). While a
    /// pointer press is tracked for a swipe (from its pointerdown until its pointerup or
    /// pointercancel) the style also sets <c>user-select: none</c> (and the WebKit-prefixed form)
    /// so dragging the panel never starts a text selection; this is gesture behavior, not visual
    /// styling, and clears again when the gesture ends.
    /// </summary>
    /// <returns>The style text, or empty.</returns>
    public string StyleText()
    {
        if (!Open.Value) return "";
        var size = DrawerSizeSignal.Value;
        if (size <= 0) return "";
        var active = ActiveSnapPoint.Value;
        var activeOffset = active.ResolveOffset(size);
        var swiping = SwipeStateSignal.Value is "start" or "move";
        var translate = swiping ? DragTranslateSignal.Value : activeOffset;
        return "--nwui-drawer-swipe:" + TextFieldState.FormatInt((int)Math.Round(translate)) + "px"
            + ";--nwui-drawer-snap-offset:" + TextFieldState.FormatInt((int)Math.Round(activeOffset)) + "px"
            + ";--nwui-drawer-snap-size:" + TextFieldState.FormatInt((int)Math.Round(active.ResolveSize(size))) + "px"
            + (TrackingSignal.Value ? ";user-select:none;-webkit-user-select:none" : "");
    }
}

/// <summary>
/// The root of a drawer (modeled on Kobalte's <c>Drawer.Root</c>): a side sheet built on the
/// dialog primitive; it wraps the <c>NwUi.Primitives.Dialog</c> root, provides the placement,
/// open state and snap state its parts share through an internal context, and renders the trigger
/// and content around it. While open, the content is a native <c>&lt;dialog&gt;</c> shown with
/// <c>showModal()</c>: the browser puts it in the top layer, makes the rest of the page inert,
/// traps focus, renders <c>::backdrop</c> and returns focus to the trigger on close. Escape, a
/// backdrop click (see <see cref="DrawerContent"/>), a <see cref="DrawerClose"/>, or swiping the
/// panel shut close it.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="Placement"/> is a styling hook only: <see cref="DrawerContent"/> publishes it as
/// <c>data-placement</c> and the consumer's CSS positions the sheet from the edge it names. The
/// library ships no CSS. Controlled and uncontrolled follow the library's ownable-state
/// convention: <see cref="Open"/> is the caller's signal when given one, otherwise the drawer
/// keeps its own state seeded from <see cref="DefaultOpen"/>; <see cref="OnOpenChange"/> reports
/// only changes the user made (trigger, close button, Escape, backdrop, swipe), never one the
/// caller made by writing the signal. On a user change the primitive also writes the caller's
/// signal, so <c>@bind-Open</c> tracks both directions. Because the content is a native
/// <c>&lt;dialog&gt;</c>, consumer CSS that pins the sheet to an edge must also override the
/// element's built-in centering styles: reset the opposite inset to <c>auto</c> (the UA sets
/// all four insets to 0, and the start inset wins when the box is over-constrained: a right
/// sheet with only <c>right: 0</c> sticks to the left edge), give the sheet an explicit size
/// along the inset axis (beating the UA <c>fit-content</c> width/height), and lift the UA
/// <c>max-width</c>/<c>max-height</c> caps (just under 100%) when the sheet should reach the
/// viewport edge: the demo's classes show the pattern per placement. The active snap point is
/// ownable the same way (<see cref="ActiveSnapPoint"/>/<see cref="DefaultActiveSnapPoint"/>/
/// <see cref="OnActiveSnapPointChange"/>): a released swipe that settles elsewhere writes the
/// caller's signal and fires the callback; a caller write never fires it; (re)opening settles
/// an uncontrolled drawer at the default snap point without firing it, and re-seats a
/// controlled signal left at the closed value (0) by a dismissing swipe at the default (so
/// reopening never opens at an offscreen snap point) without firing it.
/// </para>
/// <para>
/// Swipe-to-dismiss and snap points (Kobalte's <c>snapPoints</c>/<c>activeSnapPoint</c> machine,
/// adapted from corvu): dragging the panel along its placement axis publishes the translate
/// offset as <c>--nwui-drawer-swipe</c> (plus <c>--nwui-drawer-snap-offset</c> /
/// <c>--nwui-drawer-snap-size</c> for the active snap point) and the phase as
/// <c>data-swipe="start"|"move"|"end"|"cancel"</c> with <c>data-swiping</c> present while
/// following the pointer, so consumer CSS can track the finger 1:1 (e.g.
/// <c>[data-placement="right"] { transform: translateX(var(--nwui-drawer-swipe, 0px)); }</c>).
/// Releasing settles at the nearest snap point; releasing at (or past the midpoint toward) the
/// closed position dismisses, including when <see cref="SnapPoints"/> has no closed point.
/// <see cref="Dismissible"/> false disables the gesture entirely. The published values appear
/// once the drawer has been measured (a resize observation, or the first pointerdown read) and
/// <c>data-snap-point</c> is published only while open.
/// </para>
/// <para>
/// Deviations from Kobalte's <c>Drawer</c>: the panel is moved by consumer CSS from the published
/// custom properties, not by an inline <c>transform</c> the component sets (the library is
/// unstyled; Kobalte also publishes <c>data-side</c>/<c>data-opening</c>/<c>data-closing</c>/
/// <c>data-snapping</c> transition states this port does not; there is no component-driven
/// open/close transition to report, consumer CSS transitions on <c>data-state</c> instead); the
/// placement prop is named <see cref="Placement"/> here (Kobalte's is <c>side</c>, defaulting to
/// <c>"bottom"</c>; this one defaults to <c>"right"</c>, and any string is published verbatim as
/// <c>data-placement</c>: an unrecognized placement swipes along the right axis); there are no
/// <c>Portal</c> or <c>Overlay</c> parts (the native <c>&lt;dialog&gt;</c>'s <c>::backdrop</c> is
/// the overlay); the close part is named <see cref="DrawerClose"/> (Kobalte's <c>CloseButton</c>);
/// the drawer is always modal (no <c>modal={false}</c> or <c>forceMount</c>); the content stays
/// in the DOM while closed with <c>data-state="closed"</c> instead of unmounting, and there is
/// no <c>as</c> polymorphism (library-wide v1 decision). Swipe details that are not ported:
/// velocity/breakpoint snap selection (release settles at the nearest snap point by distance,
/// ties to the more-open point), the rubber-band damping past the most-open point (the drag is
/// hard-clamped at both ends), scrollable-child handoff and text-selection detection, the
/// <c>dampFunction</c>/<c>velocityFunction</c>/<c>breakPoints</c> props, and touch-specific
/// handlers (<c>pointer</c> events cover touch in browsers). The interactive-element guard is
/// partial: NwUi 0.21's <c>DomEvent</c> carries only the target's node id; there is no tag,
/// attribute or ancestor query, so Kobalte's <c>locationIsDraggable</c> ancestor walk cannot
/// be ported for arbitrary caller markup; the guard covers non-primary buttons, backdrop presses
/// and the library's own interactive part (<see cref="DrawerClose"/>), not arbitrary
/// buttons/inputs/links or a <c>data-no-swipe</c> marker in caller markup. A drawer part used
/// outside a <see cref="Drawer"/> throws the context error (<c>No value provided for context
/// 'NetWasm.UI.BareComponents.Drawer'</c>).
/// </para>
/// </remarks>
public sealed class Drawer : Component
{
    /// <summary>The controlled open state, owned by the caller. Leave it null (the default) to let the drawer keep its own.</summary>
    public Signal<bool>? Open { get; set; }

    /// <summary>The initial open state when <see cref="Open"/> is not set.</summary>
    public bool DefaultOpen { get; set; }

    /// <summary>Called with the new state when the user opens or closes the drawer; never when the caller writes <see cref="Open"/>.</summary>
    public Action<bool>? OnOpenChange { get; set; }

    /// <summary>
    /// Whether the panel can be swiped away (and, with it, whether a swipe can start at all):
    /// false ignores drags entirely; no <c>data-swipe</c> is published and the translate vars
    /// never move; while Escape, backdrop and the close button still work. True (the default)
    /// allows swipe dismissal. Kobalte has no such prop (its drawer always dismisses at the
    /// closed snap point); this mirrors vaul's <c>dismissible</c>. Follows a signal reactively.
    /// </summary>
    public Prop<bool> Dismissible { get; set; } = true;

    /// <summary>
    /// The snap points a released swipe can settle at, in any order (Kobalte's <c>snapPoints</c>):
    /// fractions (<see cref="DrawerSnapPoint.Fraction"/>) or pixel sizes
    /// (<see cref="DrawerSnapPoint.Pixels"/>). Null or empty (the default) is the pair
    /// <c>[0, 1]</c> (closed or fully open). The list is copied when the drawer builds; later
    /// mutation is not seen. With <see cref="Dismissible"/> true the closed position always
    /// competes on release, so a list without a closed point still dismisses when dragged past
    /// the midpoint below the first point.
    /// </summary>
    public IReadOnlyList<DrawerSnapPoint>? SnapPoints { get; set; }

    /// <summary>The controlled active snap point, owned by the caller. Leave it null (the default) to let the drawer keep its own, seeded from <see cref="DefaultActiveSnapPoint"/>. A released swipe that settles elsewhere writes this signal (like the primitive writes a controlled <see cref="Open"/>).</summary>
    public Signal<DrawerSnapPoint>? ActiveSnapPoint { get; set; }

    /// <summary>The snap point an uncontrolled drawer starts at and re-settles at on each open. Null (the default) is fully open (<see cref="DrawerSnapPoint.Fraction"/>(1), Kobalte's <c>defaultSnapPoint</c> default). Ignored while <see cref="ActiveSnapPoint"/> is set, except that a controlled signal left at the closed value (0) by a dismissing swipe is re-seated at this default when the drawer next opens (an open drawer at 0 would be translated fully offscreen); a controlled value set to any other snap point is kept.</summary>
    public DrawerSnapPoint? DefaultActiveSnapPoint { get; set; }

    /// <summary>Called with the new snap point when a released swipe settles at a different one (including the closed point, just before <see cref="OnOpenChange"/> reports the close); never when the caller writes <see cref="ActiveSnapPoint"/>, and not for the silent re-settle on open.</summary>
    public Action<DrawerSnapPoint>? OnActiveSnapPointChange { get; set; }

    /// <summary>
    /// The edge the sheet sits at, published by <see cref="DrawerContent"/> as
    /// <c>data-placement</c>: <c>"right"</c> by default; <c>"top"</c>, <c>"bottom"</c> and
    /// <c>"left"</c> are the other conventions. A styling hook only: the library ships no CSS
    /// and positions nothing; any string is published verbatim. Follows a signal reactively.
    /// </summary>
    public Prop<string> Placement { get; set; } = "right";

    /// <summary>The drawer's parts: a <see cref="DrawerTrigger"/> and a <see cref="DrawerContent"/>.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        // The root owns the effective signals and hands the very same open signal to the
        // primitive, so the swipe path and the primitive's paths (trigger, Escape, backdrop)
        // close the drawer through one state with one callback convention.
        var open = Open ?? new Signal<bool>(DefaultOpen);
        var defaultSnapPoint = DefaultActiveSnapPoint ?? DrawerSnapPoint.Fraction(1);
        var activeControlled = ActiveSnapPoint is not null;
        var activeSnapPoint = ActiveSnapPoint ?? new Signal<DrawerSnapPoint>(defaultSnapPoint);
        var state = new DrawerState(
            Placement, open, OnOpenChange, Dismissible, SnapPoints,
            activeSnapPoint, OnActiveSnapPointChange, defaultSnapPoint, activeControlled);
        Provide(DrawerState.Context, state);
        // Each (re)open settles at the default snap point and clears any stale swipe phase;
        // closing leaves the published state alone so the dismissing release stays readable
        // (data-swipe="end") until the next open.
        _ = new Effect(() =>
        {
            if (open.Value) state.ResetForOpen();
        });
        return new NetWasm.UI.Primitives.Dialog
        {
            Open = open,
            DefaultOpen = DefaultOpen,
            OnOpenChange = OnOpenChange,
            Attributes = Part.WithSlot("drawer", Attributes),
            ChildContent = ChildContent,
        }.Render();
    }
}

/// <summary>
/// The button that opens the <see cref="Drawer"/>: a native <c>&lt;button&gt;</c> from the
/// dialog primitive, with <c>aria-haspopup="dialog"</c>, a reactive <c>aria-expanded</c> and
/// <c>aria-controls</c> pointing at the content, plus <c>data-state</c>. Clicking it opens the
/// drawer and it takes focus back when the drawer closes. Must be used inside a
/// <see cref="Drawer"/> (using it outside throws the context error).
/// </summary>
public sealed class DrawerTrigger : Component
{
    /// <summary>The trigger's content (its label).</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        // Throws the drawer context error outside a Drawer, as every drawer part does.
        _ = Use(DrawerState.Context);
        return new NetWasm.UI.Primitives.DialogTrigger
        {
            Attributes = Part.WithSlot("drawer-trigger", Attributes),
            ChildContent = ChildContent,
        }.Render();
    }
}

/// <summary>
/// The drawer's window: the dialog primitive's native <c>&lt;dialog&gt;</c>, shown with
/// <c>showModal()</c> while the <see cref="Drawer"/> is open, labelled by the
/// <see cref="DrawerTitle"/> and described by the <see cref="DrawerDescription"/> when they
/// exist (<c>aria-labelledby</c>/<c>aria-describedby</c> follow the parts actually rendered),
/// publishing <c>data-state="open"|"closed"</c> and <c>data-placement</c> from the
/// <see cref="Drawer"/>'s <see cref="Drawer.Placement"/> (reactively), plus the swipe/snap state:
/// <c>data-dismissible</c> (<c>"true"|"false"</c>), <c>data-snap-point</c> (the active snap point
/// while open), <c>data-swipe</c> (<c>"start"|"move"|"end"|"cancel"</c> across a gesture) with
/// <c>data-swiping</c> present while following the pointer, and the
/// <c>--nwui-drawer-swipe</c> / <c>--nwui-drawer-snap-offset</c> / <c>--nwui-drawer-snap-size</c>
/// custom properties in <c>style</c> (joined with any caller style) so consumer CSS can
/// translate and size the panel; see <see cref="Drawer"/>. A press on the panel starts a swipe
/// (unless <see cref="Drawer.Dismissible"/> is false, the press is on the backdrop or the close
/// button, or the button is not primary); the press must also have started there for the
/// primitive's backdrop close to fire. Consumer CSS that wants touch drags to reach the swipe
/// should set <c>touch-action: none</c> on the content (the demo does); without it the browser
/// claims the gesture for scrolling and fires <c>pointercancel</c>, which settles the drawer
/// back. It stays in the DOM while closed (the browser hides a closed dialog). Must be used
/// inside a <see cref="Drawer"/> (using it outside throws the context error).
/// </summary>
/// <remarks>
/// Deviations from Kobalte: no <c>onEscapeKeyDown</c> or outside-interaction handler props (the
/// primitive does not expose them), no <c>id</c> prop (the primitive generates it; a caller
/// <c>id</c> attribute still wins through the splat), and the swipe/snap deviations listed on
/// <see cref="Drawer"/> (consumer-CSS transform instead of a component-set inline transform, no
/// velocity/breakpoints/damping/scrollable handoff, partial interactive-element guard). While a
/// pointer press is tracked for a swipe the content's inline style also carries
/// <c>user-select: none</c> (and <c>-webkit-user-select: none</c>) so the drag never selects the
/// drawer's text; it clears when the gesture ends.
/// </remarks>
public sealed class DrawerContent : Component
{
    /// <summary>Close when the user clicks the backdrop (outside the sheet's box; the press must also have started there). Default true.</summary>
    public Prop<bool> CloseOnBackdrop { get; set; } = true;

    /// <summary>
    /// Let the browser focus the first focusable element on open (the default, or the element
    /// with <c>autofocus</c>). False focuses the sheet itself instead (it gets
    /// <c>tabindex="-1"</c>).
    /// </summary>
    public bool AutoFocus { get; set; } = true;

    /// <summary>The drawer's content: typically a <see cref="DrawerTitle"/>, a <see cref="DrawerDescription"/>, body markup and a <see cref="DrawerClose"/>.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var state = Use(DrawerState.Context);
        var placement = state.Placement;

        // The content's own attributes go in front of the caller's (the splat joins class/style
        // and lets later attributes win), including the pointerdown that starts a swipe: the
        // primitive applies this splat before its own backdrop handlers, and both listeners fire.
        var attrs = new List<Content>
        {
            Part.Slot("drawer-content"),
            Attr("data-placement", () => placement.Value),
            Attr("data-dismissible", () => state.Dismissible.Value ? "true" : "false"),
            Attr("data-snap-point", () => state.Open.Value ? state.ActiveSnapPoint.Value.Format() : null),
            Attr("data-swipe", () => state.SwipeStateSignal.Value),
            Attr("data-swiping", () => state.SwipeStateSignal.Value is "start" or "move" ? "" : null),
            Attr("style", () => state.StyleText()),
            On("pointerdown", e => state.PointerDown(e)),
        };
        attrs.AddRange(Attributes);

        var node = new NetWasm.UI.Primitives.DialogContent
        {
            CloseOnBackdrop = CloseOnBackdrop,
            AutoFocus = AutoFocus,
            Attributes = attrs.ToArray(),
            ChildContent = ChildContent,
        }.Render();

        if (node is Element element)
        {
            // The primitive built the <dialog>; its Render() hands the element back, which is
            // what the swipe measures (resize observations keep the size current as the sheet
            // is shown and laid out).
            state.ContentElement = element;
            OnCleanup(() =>
            {
                if (ReferenceEquals(state.ContentElement, element)) state.ContentElement = null;
            });
            _ = OnResize(element, rect => state.Measure(rect));
        }

        // Moves and ups are tracked on window rather than the panel (no pointer capture to be
        // had in 0.21: DomEvent carries no pointer id, and window sees every move past the
        // panel's edge too). Each handler no-ops unless this drawer is tracking a press.
        _ = OnWindow("pointermove", e => state.PointerMove(e));
        _ = OnWindow("pointerup", e => state.PointerUp(e, cancelled: false));
        _ = OnWindow("pointercancel", e => state.PointerUp(e, cancelled: true));

        return node;
    }
}

/// <summary>
/// The drawer's heading (an <c>&lt;h2&gt;</c>); the content's <c>aria-labelledby</c> points at
/// it while it is rendered. Must be used inside a <see cref="Drawer"/> (using it outside
/// throws the context error).
/// </summary>
public sealed class DrawerTitle : Component
{
    /// <summary>The heading's text/content.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        _ = Use(DrawerState.Context);
        return new NetWasm.UI.Primitives.DialogTitle
        {
            Attributes = Part.WithSlot("drawer-title", Attributes),
            ChildContent = ChildContent,
        }.Render();
    }
}

/// <summary>
/// The drawer's description (a <c>&lt;p&gt;</c>); the content's <c>aria-describedby</c> points
/// at it while it is rendered. Must be used inside a <see cref="Drawer"/> (using it outside
/// throws the context error).
/// </summary>
public sealed class DrawerDescription : Component
{
    /// <summary>The description's text/content.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        _ = Use(DrawerState.Context);
        return new NetWasm.UI.Primitives.DialogDescription
        {
            Attributes = Part.WithSlot("drawer-description", Attributes),
            ChildContent = ChildContent,
        }.Render();
    }
}

/// <summary>
/// A button that closes the <see cref="Drawer"/> (Kobalte's <c>CloseButton</c>, named
/// <c>DrawerClose</c> here). The button registers itself as swipe-guarded: a drag never starts
/// on it, so its click is not eaten by the gesture (see <see cref="Drawer"/> for the limits of
/// the guard). Must be used inside a <see cref="Drawer"/> (using it outside throws the context
/// error).
/// </summary>
public sealed class DrawerClose : Component
{
    /// <summary>The button's content (its label).</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var state = Use(DrawerState.Context);
        var node = new NetWasm.UI.Primitives.DialogClose
        {
            Attributes = Part.WithSlot("drawer-close", Attributes),
            ChildContent = ChildContent,
        }.Render();
        if (node is Element element)
        {
            state.RegisterGuard(element);
            OnCleanup(() => state.UnregisterGuard(element));
        }

        return node;
    }
}
