using System;
using System.Collections.Generic;
using NetWasm.UI;
using NetWasm.UI.BareComponents.Internal;
using NetWasm.UI.Dom;
using NetWasm.UI.Reactive;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents;

/// <summary>
/// One panel registered inside a <see cref="Resizable"/>: its ownable percent size, constraints,
/// collapsed flag inputs, element and build-order sequence. Internal: created by
/// <see cref="ResizablePanel"/> in build order.
/// </summary>
internal sealed class ResizablePanelEntry
{
    /// <summary>
    /// Creates one registered panel.
    /// </summary>
    /// <param name="id">The panel element's id.</param>
    /// <param name="size">The ownable size percent (controlled signal or one seeded from the default).</param>
    /// <param name="autoSized">Whether the size is the equal share of the unspecified panels (no explicit default or controlled signal).</param>
    /// <param name="minSize">The minimum size percent, or null for 0.</param>
    /// <param name="maxSize">The maximum size percent, or null for 100.</param>
    /// <param name="collapsible">Whether the panel may collapse to its collapsed size.</param>
    /// <param name="collapsedSize">The collapsed size percent, or null for 0.</param>
    /// <param name="onSizeChange">Called with the new size on user resizes only.</param>
    /// <param name="sequence">The build-order sequence shared with handles (for neighbour lookups).</param>
    public ResizablePanelEntry(
        string id,
        Controllable<double> size,
        bool autoSized,
        double? minSize,
        double? maxSize,
        bool collapsible,
        double? collapsedSize,
        Action<double>? onSizeChange,
        int sequence)
    {
        Id = id;
        SizeState = size;
        AutoSized = autoSized;
        MinSize = minSize;
        MaxSize = maxSize;
        Collapsible = collapsible;
        CollapsedSize = collapsedSize;
        OnSizeChange = onSizeChange;
        Sequence = sequence;
    }

    /// <summary>The panel element's id.</summary>
    public string Id { get; }

    /// <summary>The ownable size percent (controlled signal or one seeded from the default).</summary>
    public Controllable<double> SizeState { get; }

    /// <summary>Whether the panel takes the equal share of the unspecified remainder (until a user resize materializes an explicit size).</summary>
    public bool AutoSized { get; set; }

    /// <summary>The minimum size percent as given (null counts as 0).</summary>
    public double? MinSize { get; }

    /// <summary>The maximum size percent as given (null counts as 100).</summary>
    public double? MaxSize { get; }

    /// <summary>Whether the panel may collapse.</summary>
    public bool Collapsible { get; }

    /// <summary>The collapsed size percent as given (null counts as 0).</summary>
    public double? CollapsedSize { get; }

    /// <summary>The size-change callback, fired only for user resizes.</summary>
    public Action<double>? OnSizeChange { get; }

    /// <summary>The build-order sequence shared with handles.</summary>
    public int Sequence { get; }

    /// <summary>The rendered panel element (assigned by <see cref="ResizablePanel"/> while it builds).</summary>
    public Element? Element { get; set; }
}

/// <summary>One handle registered inside a <see cref="Resizable"/>. Internal: created by <see cref="ResizableHandle"/> in build order.</summary>
internal sealed class ResizableHandleEntry
{
    private readonly Signal<bool> dragging = new(false);

    /// <summary>Creates one registered handle.</summary>
    /// <param name="sequence">The build-order sequence shared with panels (for neighbour lookups).</param>
    public ResizableHandleEntry(int sequence) => Sequence = sequence;

    /// <summary>The build-order sequence shared with panels.</summary>
    public int Sequence { get; }

    /// <summary>Whether this handle is being dragged (tracked).</summary>
    public bool IsDragging() => dragging.Value;

    /// <summary>Sets the dragging flag.</summary>
    /// <param name="value">Whether the handle is being dragged.</param>
    public void SetDragging(bool value) => dragging.Value = value;

    /// <summary>The rendered handle element (assigned by <see cref="ResizableHandle"/> while it builds).</summary>
    public Element? Element { get; set; }
}

/// <summary>
/// What the parts of a <see cref="Resizable"/> share: the normalized direction, the panel/handle
/// registries in build order (for neighbour lookups), each panel's ownable percent size and
/// constraints, and the drag gesture against the root's rect. Internal: callers talk to the parts
/// only, and a part used outside its root throws when it reads this context. Modeled on Kobalte's
/// <c>resizable-context</c> + <c>resizable-lib</c>, simplified to adjacent-pair resizing in percent
/// units (see <see cref="Resizable"/>).
/// </summary>
internal sealed class ResizableState
{
    /// <summary>The context the <see cref="Resizable"/> root provides and its parts read.</summary>
    public static readonly Context<ResizableState> Context = new("NetWasm.UI.BareComponents.Resizable");

    /// <summary>The keyboard arrow step, in percent (Kobalte's <c>keyboardDelta</c> default of 0.1 as a fraction).</summary>
    public const double KeyboardStep = 10;

    /// <summary>The overdrag (percent past a collapsible panel's minimum) a drag needs to collapse it, and the expansion jump needs to expand it (Kobalte's <c>collapseThreshold</c> default of 0.05 as a fraction).</summary>
    public const double CollapseThreshold = 5;

    private readonly List<ResizablePanelEntry> panels = new();
    private readonly List<ResizableHandleEntry> handles = new();
    private readonly Signal<int> registrations = new(0);
    private readonly Signal<bool> anyDragging = new(false);
    private int nextSequence;

    private ResizableHandleEntry? dragHandle;
    private ResizablePanelEntry? dragLeft;
    private ResizablePanelEntry? dragRight;
    private int dragStartX;
    private int dragStartY;
    private double dragRootSize;
    private double dragStartLeft;
    private double dragStartRight;

    /// <summary>Creates the shared state for one resizable group.</summary>
    /// <param name="orientation">The normalized direction: <c>"horizontal"</c> or <c>"vertical"</c>.</param>
    public ResizableState(string orientation) => Orientation = orientation;

    /// <summary>The normalized direction (<c>"horizontal"</c> or <c>"vertical"</c>).</summary>
    public string Orientation { get; }

    /// <summary>Whether the layout is vertical (panels stack; drags and arrows run on Y). Direction is fixed at build, so this reads untracked.</summary>
    public bool Vertical => Orientation == "vertical";

    /// <summary>The root element, recorded by <see cref="Resizable"/> while it builds; the drag's pixel-percent mapping source.</summary>
    public Element? RootElement { get; set; }

    /// <summary>Whether any handle is being dragged (tracked).</summary>
    public bool IsAnyDragging() => anyDragging.Value;

    /// <summary>The next build-order sequence number.</summary>
    public int NextSequence() => nextSequence++;

    /// <summary>Records a built panel (in build order). Called by <see cref="ResizablePanel"/> while it builds; paired with <see cref="UnregisterPanel"/> on cleanup.</summary>
    /// <param name="entry">The panel to record.</param>
    public void RegisterPanel(ResizablePanelEntry entry)
    {
        panels.Add(entry);
        registrations.Value = registrations.Peek() + 1;
    }

    /// <summary>Removes a panel's registration (on cleanup). Sizes are not renormalized (see <see cref="Resizable"/>).</summary>
    /// <param name="entry">The panel to remove.</param>
    public void UnregisterPanel(ResizablePanelEntry entry)
    {
        if (panels.Remove(entry)) registrations.Value = registrations.Peek() + 1;
    }

    /// <summary>Records a built handle (in build order). Called by <see cref="ResizableHandle"/> while it builds; paired with <see cref="UnregisterHandle"/> on cleanup.</summary>
    /// <param name="entry">The handle to record.</param>
    public void RegisterHandle(ResizableHandleEntry entry)
    {
        handles.Add(entry);
        registrations.Value = registrations.Peek() + 1;
    }

    /// <summary>Removes a handle's registration (on cleanup).</summary>
    /// <param name="entry">The handle to remove.</param>
    public void UnregisterHandle(ResizableHandleEntry entry)
    {
        if (handles.Remove(entry)) registrations.Value = registrations.Peek() + 1;
    }

    /// <summary>The minimum size percent of <paramref name="entry"/> (0 when unset).</summary>
    /// <param name="entry">The panel.</param>
    public static double MinOf(ResizablePanelEntry entry) => entry.MinSize ?? 0;

    /// <summary>The maximum size percent of <paramref name="entry"/> (100 when unset).</summary>
    /// <param name="entry">The panel.</param>
    public static double MaxOf(ResizablePanelEntry entry) => entry.MaxSize ?? 100;

    /// <summary>The collapsed size percent of <paramref name="entry"/> (0 when unset).</summary>
    /// <param name="entry">The panel.</param>
    public static double CollapsedOf(ResizablePanelEntry entry) => entry.CollapsedSize ?? 0;

    /// <summary>
    /// The size a panel displays (tracked): its explicit size (controlled signal or default), or the
    /// equal share of what the explicit panels leave when auto-sized, clamped to its constraints
    /// (a collapsible panel clamps at its collapsed size, others at their minimum). Read inside
    /// reactive lambdas.
    /// </summary>
    /// <param name="entry">The panel.</param>
    public double EffectiveSize(ResizablePanelEntry entry)
    {
        _ = registrations.Value;
        var raw = entry.AutoSized ? AutoShareTracked(entry) : entry.SizeState.Value;
        return ClampDisplay(entry, raw);
    }

    /// <summary>The size a panel displays, without tracking (for event handlers).</summary>
    /// <param name="entry">The panel.</param>
    public double EffectiveSizePeek(ResizablePanelEntry entry)
    {
        var raw = entry.AutoSized ? AutoSharePeek(entry) : entry.SizeState.Signal.Peek();
        return ClampDisplay(entry, raw);
    }

    /// <summary>Whether <paramref name="entry"/> is collapsed (tracked): collapsible and displaying its collapsed size.</summary>
    /// <param name="entry">The panel.</param>
    public bool IsCollapsed(ResizablePanelEntry entry) =>
        entry.Collapsible && EffectiveSize(entry) == Round4(ClampPercent(CollapsedOf(entry)));

    /// <summary>Whether <paramref name="entry"/> is collapsed, without tracking.</summary>
    /// <param name="entry">The panel.</param>
    public bool IsCollapsedPeek(ResizablePanelEntry entry) =>
        entry.Collapsible && EffectiveSizePeek(entry) == Round4(ClampPercent(CollapsedOf(entry)));

    private double AutoShareTracked(ResizablePanelEntry self)
    {
        var explicitSum = 0.0;
        var autoCount = 0;
        for (var i = 0; i < panels.Count; i++)
        {
            var panel = panels[i];
            if (panel.AutoSized) autoCount++;
            else explicitSum += panel.SizeState.Value;
        }

        return autoCount <= 0 ? 0 : (100 - explicitSum) / autoCount;
    }

    private double AutoSharePeek(ResizablePanelEntry self)
    {
        var explicitSum = 0.0;
        var autoCount = 0;
        for (var i = 0; i < panels.Count; i++)
        {
            var panel = panels[i];
            if (panel.AutoSized) autoCount++;
            else explicitSum += panel.SizeState.Signal.Peek();
        }

        return autoCount <= 0 ? 0 : (100 - explicitSum) / autoCount;
    }

    private static double ClampDisplay(ResizablePanelEntry entry, double value)
    {
        if (double.IsNaN(value)) value = 0;
        var low = entry.Collapsible ? CollapsedOf(entry) : MinOf(entry);
        var high = MaxOf(entry);
        var clamped = ClampPercent(value);
        if (clamped < low) clamped = low;
        if (clamped > high) clamped = high;
        return Round4(ClampPercent(clamped));
    }

    /// <summary>Clamps a percent to [0, 100].</summary>
    /// <param name="value">The percent.</param>
    public static double ClampPercent(double value) => value < 0 ? 0 : value > 100 ? 100 : value;

    /// <summary>Rounds to four decimal places so floating-point noise does not leak into published sizes.</summary>
    /// <param name="value">The value.</param>
    public static double Round4(double value) => Math.Round(value * 10000) / 10000;

    /// <summary>Formats a percent number invariantly with <see cref="ProgressState.FormatNumber"/> (no culture tables, no trailing unit).</summary>
    /// <param name="value">The percent.</param>
    public static string Format(double value) => ProgressState.FormatNumber(value);

    /// <summary>The panel immediately before <paramref name="handle"/> in build order, or null.</summary>
    /// <param name="handle">The handle.</param>
    public ResizablePanelEntry? PrecedingPanel(ResizableHandleEntry handle)
    {
        ResizablePanelEntry? best = null;
        for (var i = 0; i < panels.Count; i++)
        {
            var panel = panels[i];
            if (panel.Sequence < handle.Sequence && (best is null || panel.Sequence > best.Sequence)) best = panel;
        }

        return best;
    }

    /// <summary>The panel immediately after <paramref name="handle"/> in build order, or null.</summary>
    /// <param name="handle">The handle.</param>
    public ResizablePanelEntry? FollowingPanel(ResizableHandleEntry handle)
    {
        ResizablePanelEntry? best = null;
        for (var i = 0; i < panels.Count; i++)
        {
            var panel = panels[i];
            if (panel.Sequence > handle.Sequence && (best is null || panel.Sequence < best.Sequence)) best = panel;
        }

        return best;
    }

    /// <summary>
    /// The user-resize path for one panel: an auto-sized panel first materializes its current share
    /// silently (no callback), then the new size goes through
    /// <see cref="Internal.Controllable{T}.Set(T, Action{T})"/> — so a controlled panel is never
    /// written by the library (only <see cref="ResizablePanelEntry.OnSizeChange"/> fires), while an
    /// uncontrolled panel updates and reports. Unchanged sizes fire nothing.
    /// </summary>
    /// <param name="entry">The panel.</param>
    /// <param name="size">The requested size percent.</param>
    public void SetPanelSizeByUser(ResizablePanelEntry entry, double size)
    {
        if (entry.AutoSized)
        {
            entry.SizeState.Value = EffectiveSizePeek(entry);
            entry.AutoSized = false;
            registrations.Value = registrations.Peek() + 1;
        }

        entry.SizeState.Set(Round4(ClampPercent(size)), entry.OnSizeChange);
    }

    /// <summary>
    /// Resizes the adjacent pair (<paramref name="left"/>, <paramref name="right"/>) toward
    /// <paramref name="desiredLeft"/> (the left panel's wanted size), keeping their combined size:
    /// the target is clamped by both panels' min/max (the neighbours' constraints bound the delta),
    /// a desired size past a collapsible panel's minimum by at least <see cref="CollapseThreshold"/>
    /// collapses it to its collapsed size, and pulling a collapsed panel back by at least the
    /// threshold expands it straight to its minimum. <paramref name="baseLeft"/>/<paramref name="baseRight"/>
    /// are the sizes the delta is measured from (the drag snapshot while dragging; the current sizes
    /// for keyboard resizes). When the pair's minima exceed their combined size the resize is a no-op.
    /// </summary>
    /// <param name="left">The preceding panel.</param>
    /// <param name="right">The following panel.</param>
    /// <param name="desiredLeft">The left panel's wanted size percent.</param>
    /// <param name="baseLeft">The left panel's base size percent.</param>
    /// <param name="baseRight">The right panel's base size percent.</param>
    public void ResizePair(ResizablePanelEntry left, ResizablePanelEntry right, double desiredLeft, double baseLeft, double baseRight)
    {
        var total = baseLeft + baseRight;
        var leftMin = MinOf(left);
        var rightMin = MinOf(right);
        var leftMax = MaxOf(left);
        var rightMax = MaxOf(right);
        var floorLeft = FloorForBase(left, baseLeft);
        var floorRight = FloorForBase(right, baseRight);
        var low = Math.Max(floorLeft, total - rightMax);
        var high = Math.Min(leftMax, total - floorRight);
        if (low > high) return;

        var desiredRight = total - desiredLeft;
        double newLeft;
        if (left.Collapsible && desiredLeft < leftMin && baseLeft != Round4(ClampPercent(CollapsedOf(left))))
        {
            if (leftMin - desiredLeft >= CollapseThreshold)
            {
                newLeft = CollapsedOf(left);
                var newRight = total - newLeft;
                if (newRight > rightMax)
                {
                    newRight = rightMax;
                    newLeft = total - newRight;
                }

                ApplyPair(left, right, newLeft, total);
                return;
            }
        }
        else if (right.Collapsible && desiredRight < rightMin && baseRight != Round4(ClampPercent(CollapsedOf(right))))
        {
            if (rightMin - desiredRight >= CollapseThreshold)
            {
                var newRight = CollapsedOf(right);
                newLeft = total - newRight;
                if (newLeft > leftMax)
                {
                    newLeft = leftMax;
                    newRight = total - newLeft;
                }

                ApplyPair(left, right, newLeft, total);
                return;
            }
        }

        newLeft = desiredLeft < low ? low : desiredLeft > high ? high : desiredLeft;

        // Expansion jump: pulling a collapsed panel toward its minimum by at least the threshold
        // lands on the minimum instead of an in-between size.
        if (left.Collapsible && baseLeft == Round4(ClampPercent(CollapsedOf(left))) && newLeft > CollapsedOf(left) && newLeft < leftMin)
        {
            if (newLeft - CollapsedOf(left) >= CollapseThreshold)
            {
                newLeft = leftMin < low ? low : leftMin > high ? high : leftMin;
            }
            else
            {
                newLeft = CollapsedOf(left);
            }
        }
        else if (right.Collapsible && baseRight == Round4(ClampPercent(CollapsedOf(right))))
        {
            var newRight = total - newLeft;
            if (newRight > CollapsedOf(right) && newRight < rightMin)
            {
                if (newRight - CollapsedOf(right) >= CollapseThreshold)
                {
                    var jumped = rightMin;
                    newLeft = total - jumped;
                    if (newLeft < low) newLeft = low;
                    if (newLeft > high) newLeft = high;
                }
                else
                {
                    newLeft = total - CollapsedOf(right);
                }
            }
        }

        if (newLeft < low) newLeft = low;
        if (newLeft > high) newLeft = high;
        ApplyPair(left, right, newLeft, total);
    }

    private static double FloorForBase(ResizablePanelEntry entry, double baseSize)
    {
        if (entry.Collapsible && baseSize == Round4(ClampPercent(CollapsedOf(entry))))
        {
            return CollapsedOf(entry);
        }

        return MinOf(entry);
    }

    private void ApplyPair(ResizablePanelEntry left, ResizablePanelEntry right, double newLeft, double total)
    {
        SetPanelSizeByUser(left, newLeft);
        SetPanelSizeByUser(right, total - newLeft);
    }

    /// <summary>
    /// Toggles collapse on the handle's collapsible neighbour (the preceding panel when collapsible,
    /// else the following — Kobalte's Enter rule): a collapsed panel expands to its minimum, an
    /// expanded one collapses to its collapsed size, the neighbour absorbing the difference
    /// (clamped by its maximum). No-op without a collapsible neighbour or a pair.
    /// </summary>
    /// <param name="handle">The handle.</param>
    public void ToggleCollapse(ResizableHandleEntry handle)
    {
        var left = PrecedingPanel(handle);
        var right = FollowingPanel(handle);
        if (left is null || right is null) return;
        var target = left.Collapsible ? left : right.Collapsible ? right : null;
        if (target is null) return;
        var total = EffectiveSizePeek(left) + EffectiveSizePeek(right);
        if (ReferenceEquals(target, left))
        {
            var newLeft = IsCollapsedPeek(left) ? MinOf(left) : CollapsedOf(left);
            var newRight = total - newLeft;
            if (newRight > MaxOf(right))
            {
                newRight = MaxOf(right);
                newLeft = total - newRight;
            }

            ApplyPair(left, right, newLeft, total);
        }
        else
        {
            var newRight = IsCollapsedPeek(right) ? MinOf(right) : CollapsedOf(right);
            var newLeft = total - newRight;
            if (newLeft > MaxOf(left))
            {
                newLeft = MaxOf(left);
                newRight = total - newLeft;
            }

            ApplyPair(left, right, newLeft, total);
        }
    }

    /// <summary>
    /// A pointerdown on <paramref name="handle"/>: ignored for a non-primary button or without a
    /// measurable root; otherwise starts the drag (the pair's current sizes and the root rect are
    /// snapshotted) and marks the handle — and the root, through <see cref="IsAnyDragging"/> —
    /// dragging.
    /// </summary>
    /// <param name="handle">The handle.</param>
    /// <param name="e">The pointerdown event.</param>
    public void HandlePointerDown(ResizableHandleEntry handle, DomEvent e)
    {
        if (e.Button != 0 || dragHandle is not null) return;
        var left = PrecedingPanel(handle);
        var right = FollowingPanel(handle);
        if (left is null || right is null) return;
        var rect = TryGetRect(RootElement);
        if (rect is null) return;
        var size = Vertical ? rect.Value.Height : rect.Value.Width;
        if (size <= 0) return;
        dragHandle = handle;
        dragLeft = left;
        dragRight = right;
        dragStartX = e.ClientX;
        dragStartY = e.ClientY;
        dragRootSize = size;
        dragStartLeft = EffectiveSizePeek(left);
        dragStartRight = EffectiveSizePeek(right);
        handle.SetDragging(true);
        anyDragging.Value = true;
    }

    /// <summary>A window <c>pointermove</c> while dragging: resizes the pair by the pointer's travel from the drag start, as a percent of the root's captured size.</summary>
    /// <param name="e">The pointermove event.</param>
    public void WindowPointerMove(DomEvent e)
    {
        if (dragHandle is null || dragLeft is null || dragRight is null) return;
        var travel = Vertical ? e.ClientY - dragStartY : e.ClientX - dragStartX;
        var delta = travel / dragRootSize * 100;
        ResizePair(dragLeft, dragRight, dragStartLeft + delta, dragStartLeft, dragStartRight);
    }

    /// <summary>A window <c>pointerup</c>/<c>pointercancel</c>: ends the drag. Applied sizes stay (a cancel does not roll back — see <see cref="Resizable"/>).</summary>
    public void WindowPointerUp()
    {
        if (dragHandle is null) return;
        dragHandle.SetDragging(false);
        dragHandle = null;
        dragLeft = null;
        dragRight = null;
        anyDragging.Value = false;
    }

    /// <summary>
    /// A keydown on <paramref name="handle"/>: the orientation's arrows resize by
    /// <see cref="KeyboardStep"/> percent (ArrowRight/ArrowDown grow the preceding panel), Shift+arrows
    /// and Home/End go to the constraint extremes, and Enter/Space toggles the collapsible neighbour
    /// (see <see cref="ToggleCollapse"/>). Other keys do nothing.
    /// </summary>
    /// <param name="handle">The handle.</param>
    /// <param name="e">The keydown event.</param>
    public void HandleKey(ResizableHandleEntry handle, DomEvent e)
    {
        if (e.Key is null) return;
        switch (e.Key)
        {
            case "Enter":
            case " ":
                ToggleCollapse(handle);
                return;
        }

        var left = PrecedingPanel(handle);
        var right = FollowingPanel(handle);
        if (left is null || right is null) return;
        double? delta = null;
        if (e.Key == "Home") delta = -100;
        else if (e.Key == "End") delta = 100;
        else if (!Vertical && e.Key == "ArrowLeft") delta = e.Shift ? -100 : -KeyboardStep;
        else if (!Vertical && e.Key == "ArrowRight") delta = e.Shift ? 100 : KeyboardStep;
        else if (Vertical && e.Key == "ArrowUp") delta = e.Shift ? -100 : -KeyboardStep;
        else if (Vertical && e.Key == "ArrowDown") delta = e.Shift ? 100 : KeyboardStep;
        if (delta is null) return;
        var baseLeft = EffectiveSizePeek(left);
        var baseRight = EffectiveSizePeek(right);
        ResizePair(left, right, baseLeft + delta.Value, baseLeft, baseRight);
    }

    /// <summary>The handle's <c>aria-controls</c> (tracked): the preceding panel's id, or null without one.</summary>
    /// <param name="handle">The handle.</param>
    public string? HandleAriaControls(ResizableHandleEntry handle)
    {
        _ = registrations.Value;
        return PrecedingPanel(handle)?.Id;
    }

    /// <summary>The handle's <c>aria-valuenow</c> percent (tracked): the summed sizes of the preceding panels; null without a preceding panel.</summary>
    /// <param name="handle">The handle.</param>
    public double? HandleValueNow(ResizableHandleEntry handle)
    {
        _ = registrations.Value;
        ResizablePanelEntry? preceding = null;
        var sum = 0.0;
        for (var i = 0; i < panels.Count; i++)
        {
            var panel = panels[i];
            if (panel.Sequence < handle.Sequence)
            {
                preceding = panel;
                sum += EffectiveSize(panel);
            }
        }

        return preceding is null ? null : Round4(sum);
    }

    /// <summary>The handle's <c>aria-valuemin</c> percent (tracked): the summed floors of the preceding panels (collapsed size for a collapsible panel, else its minimum); null without a preceding panel.</summary>
    /// <param name="handle">The handle.</param>
    public double? HandleValueMin(ResizableHandleEntry handle)
    {
        _ = registrations.Value;
        var hasPreceding = false;
        var sum = 0.0;
        for (var i = 0; i < panels.Count; i++)
        {
            var panel = panels[i];
            if (panel.Sequence < handle.Sequence)
            {
                hasPreceding = true;
                sum += panel.Collapsible ? CollapsedOf(panel) : MinOf(panel);
            }
        }

        return hasPreceding ? Round4(sum) : null;
    }

    /// <summary>The handle's <c>aria-valuemax</c> percent (tracked): 100 minus the summed floors of the following panels; null without a following panel.</summary>
    /// <param name="handle">The handle.</param>
    public double? HandleValueMax(ResizableHandleEntry handle)
    {
        _ = registrations.Value;
        var hasFollowing = false;
        var sum = 0.0;
        for (var i = 0; i < panels.Count; i++)
        {
            var panel = panels[i];
            if (panel.Sequence > handle.Sequence)
            {
                hasFollowing = true;
                sum += panel.Collapsible ? CollapsedOf(panel) : MinOf(panel);
            }
        }

        return hasFollowing ? Round4(100 - sum) : null;
    }

    private static Rect? TryGetRect(Element? element)
    {
        if (element is null) return null;
        try
        {
            return element.GetRect();
        }
        catch (NotSupportedException)
        {
            return null;
        }
    }
}

/// <summary>
/// The root of a resizable split layout (modeled on Kobalte's <c>Resizable.Root</c>): a
/// <c>&lt;div&gt;</c> providing the state its parts share — the direction, the panel/handle
/// registries and the drag gesture — and rendering <see cref="ResizablePanel"/>s separated by
/// <see cref="ResizableHandle"/>s around it. Each panel publishes its percent size as the
/// <c>--nwui-panel-size</c> CSS custom property (plus <c>data-size</c>), so consumer CSS sets the
/// layout itself (for example <c>flex: 0 0 var(--nwui-panel-size)</c> in a flex row/column); the
/// library ships no layout styles.
/// </summary>
/// <remarks>
/// <para>
/// Sizes are percents (0–100) of the group's size along <see cref="Direction"/> — Kobalte uses
/// fractions (0–1) or pixel strings; the percent units are this port's documented deviation, and
/// pixel sizes are not ported. A panel with neither a controlled <see cref="ResizablePanel.Size"/>
/// nor a <see cref="ResizablePanel.DefaultSize"/> takes an equal share of what the explicit panels
/// leave (recomputed as panels register/unregister); a user resize materializes that share into an
/// explicit size. Layout is the consumer's: the root publishes <c>data-direction</c> (and its alias
/// <c>data-orientation</c>) and no <c>display:flex</c> — Kobalte inlines flex styles on the root
/// and <c>flex-basis</c> on panels; the library is unstyled, so consumer CSS (as in the demo) makes
/// the flex container and reads <c>var(--nwui-panel-size)</c>.
/// </para>
/// <para>
/// Dragging a handle resizes its two adjacent panels (the delta measured against the root's rect
/// at drag start, applied absolutely from the drag-start sizes with window move/up listeners — no
/// pointer capture in NwUi 0.21) with the total kept and both neighbours' min/max/collapse
/// constraints clamping it; the root and handle publish <c>data-dragging</c> while dragging.
/// Keyboard on a handle: arrows step by 10%, Shift+arrows and Home/End go to the extremes, and
/// Enter/Space toggles the collapsible neighbour. Deviations beyond the units/layout above:
/// Kobalte (via corvu) distributes a resize across <em>all</em> preceding/following panels, with
/// Alt-key symmetric resizing, intersecting perpendicular handles, global cursor management and the
/// imperative panel/root resize-collapse-expand APIs and render-prop children — none ported here;
/// only the adjacent pair resizes (the task's model), and removing a panel does not renormalize the
/// survivors' sizes (Kobalte redistributes). A <c>pointercancel</c> ends the drag keeping the
/// applied sizes. There is no <c>as</c> polymorphism (library-wide v1 decision). A part used
/// outside a <see cref="Resizable"/> throws the context error (<c>No value provided for context
/// 'NetWasm.UI.BareComponents.Resizable'</c>).
/// </para>
/// </remarks>
public sealed class Resizable : Component
{
    /// <summary>The layout direction: <c>"horizontal"</c> (the default; panels side by side, drags and arrows on X) or <c>"vertical"</c> (panels stacked, drags and arrows on Y), published as <c>data-direction</c> and <c>data-orientation</c>. Any value other than <c>"vertical"</c> counts as horizontal. (Kobalte calls this <c>orientation</c>.)</summary>
    public string Direction { get; set; } = "horizontal";

    /// <summary>The group's panels and handles, alternating panel/handle/panel.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var orientation = Direction == "vertical" ? "vertical" : "horizontal";
        var state = new ResizableState(orientation);
        Provide(ResizableState.Context, state);
        _ = OnWindow("pointermove", e => state.WindowPointerMove(e));
        _ = OnWindow("pointerup", e => state.WindowPointerUp());
        _ = OnWindow("pointercancel", e => state.WindowPointerUp());
        Element root = null!;
        root = Div(
            Part.Slot("resizable"),
            Attr("data-direction", orientation),
            DataState.Orientation(orientation),
            Attr("data-dragging", () => state.IsAnyDragging() ? "" : null),
            Splat(Attributes),
            ChildContent is null ? Spread() : ChildContent);
        state.RootElement = root;
        OnCleanup(() =>
        {
            if (ReferenceEquals(state.RootElement, root)) state.RootElement = null;
        });
        return root;
    }
}

/// <summary>
/// One pane of a <see cref="Resizable"/> (Kobalte's <c>Resizable.Panel</c>): a <c>&lt;div&gt;</c>
/// publishing its percent size as <c>--nwui-panel-size: X%</c> through a functional style (for the
/// consumer's layout CSS — see <see cref="Resizable"/>) plus <c>data-size</c>, <c>data-collapsed</c>
/// while collapsed and <c>data-expanded</c> while collapsible and expanded. Its size is an ownable
/// triple — <see cref="Size"/>/<see cref="DefaultSize"/>/<see cref="OnSizeChange"/> — in percent;
/// with neither given it takes the equal share of the unspecified panels. Must be used inside a
/// <see cref="Resizable"/> (using it outside throws the context error).
/// </summary>
/// <remarks>
/// Deviations from Kobalte: sizes are percents here, fractions or pixel strings there (see
/// <see cref="Resizable"/>); Kobalte's <c>initialSize</c> is <see cref="DefaultSize"/> and there is
/// no root-level <c>sizes</c>/<c>initialSizes</c> list, no <c>onResize</c>/<c>onCollapse</c>/
/// <c>onExpand</c> callbacks (the size callback and the published collapsed state cover them), no
/// <c>collapseThreshold</c> prop (the threshold is fixed — see <see cref="ResizableState.CollapseThreshold"/>),
/// no render-prop children or imperative resize/collapse/expand methods, and no inline
/// <c>flex-basis</c>/<c>overflow</c> styles (consumer CSS). A caller <c>style</c> attribute joins
/// the published custom property through the splat.
/// </remarks>
public sealed class ResizablePanel : Component
{
    /// <summary>The panel element's id. Null (the default) generates one with <c>UseId("resizable-panel")</c>; the preceding handle's <c>aria-controls</c> points at it. A caller <c>id</c> attribute splatted on the panel wins over it (and then no longer matches).</summary>
    public string? Id { get; set; }

    /// <summary>The controlled size percent, owned by the caller. When given, the caller writes it back (typically from <see cref="OnSizeChange"/>); the component never writes it, and user resizes only report through the callback. Leave null (the default) with <see cref="DefaultSize"/> for uncontrolled use.</summary>
    public Signal<double>? Size { get; set; }

    /// <summary>
    /// The initial size percent when uncontrolled. Null (the default) — with no <see cref="Size"/>
    /// either — makes the panel auto-sized: it takes an equal share of what the explicit panels leave.
    /// </summary>
    public double? DefaultSize { get; set; }

    /// <summary>The minimum size percent (default 0). A collapsible panel may still collapse below it to <see cref="CollapsedSize"/> through the threshold rule (see <see cref="Resizable"/>).</summary>
    public double? MinSize { get; set; }

    /// <summary>The maximum size percent (default 100).</summary>
    public double? MaxSize { get; set; }

    /// <summary>Whether the panel can collapse to <see cref="CollapsedSize"/> (by overdragging its handle past the minimum, or Enter/Space on the handle). Defaults to false.</summary>
    public bool Collapsible { get; set; }

    /// <summary>The size percent the panel collapses to (default 0). Only meaningful with <see cref="Collapsible"/>.</summary>
    public double? CollapsedSize { get; set; }

    /// <summary>Called with the new size percent on user resizes only — never when the caller writes <see cref="Size"/>, and not for the silent materialization of an auto-sized panel's share.</summary>
    public Action<double>? OnSizeChange { get; set; }

    /// <summary>The panel's content.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var state = Use(ResizableState.Context);
        var explicitId = Id;
        var panelId = string.IsNullOrEmpty(explicitId) ? UseId("resizable-panel") : explicitId!;
        var autoSized = Size is null && DefaultSize is null;
        var seed = DefaultSize ?? 0;
        var entry = new ResizablePanelEntry(
            panelId,
            new Controllable<double>(Size, seed),
            autoSized,
            MinSize,
            MaxSize,
            Collapsible,
            CollapsedSize,
            OnSizeChange,
            state.NextSequence());
        state.RegisterPanel(entry);
        OnCleanup(() => state.UnregisterPanel(entry));
        Element panel = null!;
        panel = Div(
            Id(panelId),
            Part.Slot("resizable-panel"),
            Attr("data-size", () => ResizableState.Format(state.EffectiveSize(entry))),
            Attr("data-collapsed", () => state.IsCollapsed(entry) ? "" : null),
            Attr("data-expanded", () => Collapsible && !state.IsCollapsed(entry) ? "" : null),
            DataState.Orientation(state.Orientation),
            Splat(new Content[]
            {
                Style(() => "--nwui-panel-size:" + ResizableState.Format(state.EffectiveSize(entry)) + "%"),
                Splat(Attributes),
            }),
            ChildContent is null ? Spread() : ChildContent);
        entry.Element = panel;
        OnCleanup(() =>
        {
            if (ReferenceEquals(entry.Element, panel)) entry.Element = null;
        });
        return panel;
    }
}

/// <summary>
/// The drag handle between two panels (Kobalte's <c>Resizable.Handle</c>): a
/// <c>&lt;div role="separator" tabindex="0"&gt;</c> publishing <c>aria-orientation</c> (the group's
/// direction, as in Kobalte), <c>aria-controls</c> at the preceding panel, <c>aria-valuemin</c>/
/// <c>aria-valuemax</c>/<c>aria-valuenow</c> (the summed preceding-panel percents, bounded by the
/// neighbours' floors) and <c>aria-valuetext</c> (the current percent) for the WAI-ARIA window
/// splitter pattern, plus <c>data-state="dragging"|"idle"</c> and <c>data-dragging</c> while
/// dragging. The handle carries a default accessible name resolved through the nearest
/// <see cref="I18nProvider"/> under <see cref="I18nKeys.ResizableResize"/> (English
/// <c>"Resize panels"</c> by default), as the APG window splitter pattern expects; a caller
/// <c>aria-label</c> attribute splatted here wins over it. Dragging or arrow/Home/End keys resize the adjacent pair (see <see cref="Resizable"/>);
/// Enter/Space toggles the collapsible neighbour. Must be used inside a <see cref="Resizable"/>
/// (using it outside throws the context error).
/// </summary>
/// <remarks>
/// Deviations from Kobalte: the handle is a <c>&lt;div&gt;</c> here, a <c>&lt;button&gt;</c> there
/// (the library fixes semantic elements per part; a div splitter matches the APG pattern Kobalte's
/// ARIA follows); there is no <c>disabled</c>, <c>startIntersection</c>/<c>endIntersection</c>,
/// <c>altKey</c> handling or <c>onHandleDrag*</c> callbacks, and no global cursor styling while
/// dragging (consumer CSS owns the cursor, for example via <c>data-dragging</c>).
/// </remarks>
public sealed class ResizableHandle : Component
{
    /// <summary>The handle's content (usually none).</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var state = Use(ResizableState.Context);
        var entry = new ResizableHandleEntry(state.NextSequence());
        state.RegisterHandle(entry);
        OnCleanup(() => state.UnregisterHandle(entry));
        Element handle = null!;
        handle = Div(
            Part.Slot("resizable-handle"),
            Attr("role", "separator"),
            Attr("aria-label", I18n.Translate(I18nKeys.ResizableResize, "Resize panels")),
            Attr("tabindex", "0"),
            Attr("aria-orientation", state.Orientation),
            Attr("aria-controls", () => state.HandleAriaControls(entry)),
            Attr("aria-valuemin", () => state.HandleValueMin(entry) is { } min ? ResizableState.Format(min) : null),
            Attr("aria-valuemax", () => state.HandleValueMax(entry) is { } max ? ResizableState.Format(max) : null),
            Attr("aria-valuenow", () => state.HandleValueNow(entry) is { } now ? ResizableState.Format(now) : null),
            Attr("aria-valuetext", () => state.HandleValueNow(entry) is { } now ? ResizableState.Format(now) + "%" : null),
            Attr("data-state", () => entry.IsDragging() ? "dragging" : "idle"),
            Attr("data-dragging", () => entry.IsDragging() ? "" : null),
            DataState.Orientation(state.Orientation),
            Splat(Attributes),
            On("pointerdown", e => state.HandlePointerDown(entry, e)),
            OnKeyDown(e => state.HandleKey(entry, e)),
            ChildContent is null ? Spread() : ChildContent);
        entry.Element = handle;
        OnCleanup(() =>
        {
            if (ReferenceEquals(entry.Element, handle)) entry.Element = null;
        });
        return handle;
    }
}
