using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using NetWasm.UI;
using NetWasm.UI.BareComponents.Forms;
using NetWasm.UI.BareComponents.Internal;
using NetWasm.UI.Reactive;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents;

/// <summary>
/// What a toast shows: the options <see cref="ToastProvider.Show(ToastOptions)"/> turns into a
/// <see cref="ToastRecord"/>. A plain bag of values created by the caller (typically in an event
/// handler inside a <see cref="ToastProvider"/>).
/// </summary>
public sealed class ToastOptions
{
    /// <summary>The toast's title, rendered by the default <see cref="ToastTitle"/> part (and announced through the toast's <c>aria-labelledby</c>). Empty for none.</summary>
    public string Title { get; set; } = "";

    /// <summary>The toast's description, rendered by the default <see cref="ToastDescription"/> part. Empty for none.</summary>
    public string Description { get; set; } = "";

    /// <summary>The action button's label. The default rendering shows a <see cref="ToastAction"/> only while this is set (non-null).</summary>
    public string? ActionLabel { get; set; }

    /// <summary>
    /// Called when the user activates the toast's action button, just before the toast dismisses
    /// (the button still dismisses when this is null). Named <c>Action</c>, not <c>OnAction</c>,
    /// because it rides along as data in the options rather than being an event of a component
    /// (a small, deliberate deviation from the library's <c>On&lt;Event&gt;</c> naming).
    /// </summary>
    public System.Action? Action { get; set; }

    /// <summary>
    /// How long the toast stays before auto-dismissing, in milliseconds, overriding the
    /// provider's <see cref="ToastProvider.Duration"/>. Null (the default) uses the provider's.
    /// Zero or negative means persistent: the toast stays until dismissed.
    /// </summary>
    public int? Duration { get; set; }

    /// <summary>How urgently the toast is announced: the polite status region by default, or the assertive alert region.</summary>
    public LivePoliteness Politeness { get; set; } = LivePoliteness.Polite;

    /// <summary>
    /// Rich content replacing the default title/description rendering (the action and close
    /// buttons still render after it). Null (the default) renders title and description. Built
    /// where the toast renders it, under the provider.
    /// </summary>
    public Slot? Content { get; set; }

    /// <summary>
    /// Called when a swipe passes the move-start buffer (Kobalte's <c>onSwipeStart</c>) and the
    /// toast starts following the pointer, with the clamped drag offset so far. The offset is
    /// also published as the <c>--nwui-toast-swipe-x/y</c> CSS custom properties and
    /// <c>data-swipe="start"</c> for consumer CSS; this callback is the programmatic counterpart.
    /// Null (the default) does nothing.
    /// </summary>
    public Action<ToastSwipeDelta>? OnSwipeStart { get; set; }

    /// <summary>
    /// Called on each pointer move while a swipe is in progress (Kobalte's <c>onSwipeMove</c>),
    /// with the current clamped drag offset. Null (the default) does nothing.
    /// </summary>
    public Action<ToastSwipeDelta>? OnSwipeMove { get; set; }

    /// <summary>
    /// Called when a started swipe is released short of the threshold, or cancelled
    /// (<c>pointercancel</c>), and the toast snaps back (Kobalte's <c>onSwipeCancel</c>), with
    /// the final clamped drag offset. Null (the default) does nothing.
    /// </summary>
    public Action<ToastSwipeDelta>? OnSwipeCancel { get; set; }

    /// <summary>
    /// Called when a swipe ends past the threshold and the toast dismisses (Kobalte's
    /// <c>onSwipeEnd</c>), just before the closing phase begins, with the final clamped drag
    /// offset. Null (the default) does nothing.
    /// </summary>
    public Action<ToastSwipeDelta>? OnSwipeEnd { get; set; }
}

/// <summary>
/// The direction a toast swipe must travel to dismiss it (Kobalte's <c>ToastSwipeDirection</c>,
/// the provider's <see cref="ToastProvider.SwipeDirection"/>): dragging the other way never
/// starts a swipe, and the published offset is clamped to the allowed direction.
/// </summary>
public enum ToastSwipeDirection
{
    /// <summary>Dismiss by dragging right (Kobalte's default).</summary>
    Right,

    /// <summary>Dismiss by dragging left.</summary>
    Left,

    /// <summary>Dismiss by dragging up.</summary>
    Up,

    /// <summary>Dismiss by dragging down.</summary>
    Down,
}

/// <summary>
/// One swipe gesture's drag offset in pixels, clamped to the provider's allowed direction (the
/// off-axis component is 0, and the allowed-axis component never goes against the direction):
/// the value the <c>OnSwipe*</c> callbacks of <see cref="ToastOptions"/> receive, and the same
/// offset the toast publishes as <c>--nwui-toast-swipe-x/y</c> (during the gesture) and
/// <c>--nwui-toast-swipe-end-x/y</c> (after a dismissing release) in its inline style.
/// </summary>
public readonly struct ToastSwipeDelta
{
    /// <summary>Creates one offset.</summary>
    /// <param name="x">The horizontal offset in pixels (negative is leftwards).</param>
    /// <param name="y">The vertical offset in pixels (negative is upwards).</param>
    public ToastSwipeDelta(int x, int y)
    {
        X = x;
        Y = y;
    }

    /// <summary>The horizontal offset in pixels (negative is leftwards); 0 for a vertical swipe.</summary>
    public int X { get; }

    /// <summary>The vertical offset in pixels (negative is upwards); 0 for a horizontal swipe.</summary>
    public int Y { get; }
}

/// <summary>
/// One toast in a <see cref="ToastProvider"/>'s queue: its id, the text and action it was shown
/// with, its resolved duration and politeness. Handed to a caller's
/// <see cref="ToastList.ToastContent"/> slot and read by the toast parts. The closing state and
/// the lifetime progress are live signals internally; read them through the parts'
/// <c>data-state</c> / progress fill rather than a snapshot: <see cref="IsClosing"/> is the value
/// now, in an event handler.
/// </summary>
public sealed class ToastRecord
{
    internal readonly Signal<bool> ClosingSignal = new(false);
    internal readonly Signal<int> ProgressSignal = new(100);
    internal readonly Signal<int> SwipeXSignal = new(0);
    internal readonly Signal<int> SwipeYSignal = new(0);
    internal readonly Signal<string?> SwipeStateSignal = new(null);
    internal IDisposable? Timer;
    internal IDisposable? ProgressTimer;
    internal IDisposable? ExitTimer;
    internal int ElapsedMs;
    internal bool PointerPaused;
    internal bool FocusPaused;
    internal bool SwipePaused;
    internal bool Paused;
    internal bool FocusInside;
    internal Element? Element;
    internal bool SwipeTracking;
    internal bool SwipeStarted;
    internal int SwipeStartX;
    internal int SwipeStartY;

    /// <summary>Creates one record for a shown toast. Called by the provider; callers receive records, they do not make them.</summary>
    /// <param name="id">The toast's unique id (also returned by <see cref="ToastProvider.Show(ToastOptions)"/>).</param>
    /// <param name="options">The options the toast was shown with.</param>
    /// <param name="duration">The resolved duration in milliseconds (options or provider default; &lt;= 0 is persistent).</param>
    internal ToastRecord(string id, ToastOptions options, int duration)
    {
        Id = id;
        Title = options.Title ?? "";
        Description = options.Description ?? "";
        ActionLabel = options.ActionLabel;
        Politeness = options.Politeness;
        Content = options.Content;
        Duration = duration;
        ActionCallback = options.Action;
        SwipeStartCallback = options.OnSwipeStart;
        SwipeMoveCallback = options.OnSwipeMove;
        SwipeCancelCallback = options.OnSwipeCancel;
        SwipeEndCallback = options.OnSwipeEnd;
    }

    /// <summary>The toast's id, returned by <see cref="ToastProvider.Show(ToastOptions)"/> and passed to <see cref="ToastProvider.Dismiss(string)"/>.</summary>
    public string Id { get; }

    /// <summary>The toast's title text.</summary>
    public string Title { get; }

    /// <summary>The toast's description text.</summary>
    public string Description { get; }

    /// <summary>The action button's label, or null when the toast has no action.</summary>
    public string? ActionLabel { get; }

    /// <summary>The resolved auto-dismiss duration in milliseconds; &lt;= 0 is persistent.</summary>
    public int Duration { get; }

    /// <summary>How urgently the toast is announced.</summary>
    public LivePoliteness Politeness { get; }

    /// <summary>The rich content replacing the title/description rendering, or null for the text parts.</summary>
    public Slot? Content { get; }

    /// <summary>Whether the toast is in its closing phase now (an untracked snapshot; the <see cref="Toast"/> part publishes it reactively as <c>data-state</c>).</summary>
    public bool IsClosing => ClosingSignal.Peek();

    /// <summary>The action callback from the options, invoked by <see cref="ToastAction"/> before dismissing.</summary>
    internal System.Action? ActionCallback { get; }

    /// <summary>The swipe-start callback from the options.</summary>
    internal Action<ToastSwipeDelta>? SwipeStartCallback { get; }

    /// <summary>The swipe-move callback from the options.</summary>
    internal Action<ToastSwipeDelta>? SwipeMoveCallback { get; }

    /// <summary>The swipe-cancel callback from the options.</summary>
    internal Action<ToastSwipeDelta>? SwipeCancelCallback { get; }

    /// <summary>The swipe-end (dismissing) callback from the options.</summary>
    internal Action<ToastSwipeDelta>? SwipeEndCallback { get; }
}

/// <summary>
/// What the parts of one toast share: the provider's state and the toast's own record, plus the
/// title/description ids the rendered parts register (so the toast's <c>&lt;li&gt;</c> can point
/// <c>aria-labelledby</c>/<c>aria-describedby</c> at exactly the parts that exist, like
/// Kobalte's register-id). Provided by <see cref="ToastList"/> around each toast it renders
/// (including around a caller's custom <see cref="ToastList.ToastContent"/>). Internal: a toast
/// part used outside that loop throws when it reads this context.
/// </summary>
internal sealed class ToastItemState
{
    /// <summary>The context <see cref="ToastList"/> provides around each toast and its parts read.</summary>
    public static readonly Context<ToastItemState> Context = new("NetWasm.UI.BareComponents.ToastItem");

    /// <summary>Creates the per-toast state.</summary>
    /// <param name="state">The provider's shared state.</param>
    /// <param name="record">The toast's record.</param>
    public ToastItemState(ToastState state, ToastRecord record)
    {
        State = state;
        Record = record;
    }

    /// <summary>The provider's shared state.</summary>
    public ToastState State { get; }

    /// <summary>The toast's record.</summary>
    public ToastRecord Record { get; }

    /// <summary>The rendered <see cref="ToastTitle"/>'s id, or null while none is rendered (tracked).</summary>
    public Signal<string?> TitleId { get; } = new(null);

    /// <summary>The rendered <see cref="ToastDescription"/>'s id, or null while none is rendered (tracked).</summary>
    public Signal<string?> DescriptionId { get; } = new(null);

    /// <summary>The rendered <see cref="ToastAction"/> button's element, or null while none is rendered: a swipe never starts on it, so its click is not eaten.</summary>
    public Element? ActionElement { get; set; }

    /// <summary>The rendered <see cref="ToastClose"/> button's element, or null while none is rendered: a swipe never starts on it, so its click is not eaten.</summary>
    public Element? CloseElement { get; set; }
}

/// <summary>
/// What a <see cref="ToastProvider"/> shares with its descendants: the toast queue (a
/// <c>Signal&lt;IReadOnlyList&lt;ToastRecord&gt;&gt;</c> snapshot the list renders, in show
/// order), the default duration, the visible limit and the focus hotkey, plus every record's
/// timers. Showing appends a record and starts its auto-dismiss timer (<c>Html.After</c>);
/// dismissing moves the record into its closing phase (<c>data-state="closing"</c> for
/// <see cref="ExitDurationMs"/> ms, so consumer CSS can animate it out) and then removes it.
/// Pausing (pointer hover or focus inside the toast) cancels the timer; resuming restarts the
/// full duration: a documented deviation from Kobalte, which tracks the remaining time, chosen
/// because the framework's fake clock (and this library's tests) measure timers, not wall time.
/// Internal: callers use <see cref="ToastProvider.Show(ToastOptions)"/> /
/// <see cref="ToastProvider.Dismiss(string)"/> and the parts.
/// </summary>
internal sealed class ToastState
{
    /// <summary>The context the <see cref="ToastProvider"/> provides and its descendants read.</summary>
    public static readonly Context<ToastState> Context = new("NetWasm.UI.BareComponents.Toast");

    /// <summary>How long a dismissing toast stays rendered with <c>data-state="closing"</c> before removal (the exit-animation window for consumer CSS).</summary>
    public const int ExitDurationMs = 150;

    private const int ProgressTickMs = 100;

    private readonly Signal<IReadOnlyList<ToastRecord>> toasts = new(Array.Empty<ToastRecord>());
    private readonly List<ToastRecord> queue = new();
    private readonly int defaultDuration;
    private readonly int maxVisible;
    private readonly string? hotkey;
    private int counter;

    /// <summary>Creates the shared toast state.</summary>
    /// <param name="defaultDuration">The default auto-dismiss duration in milliseconds (&lt;= 0: persistent).</param>
    /// <param name="maxVisible">How many non-closing toasts stay visible; &lt;= 0 means no limit. Showing beyond it begins closing the oldest.</param>
    /// <param name="hotkey">The focus hotkey text (see <see cref="HotkeyMatches"/>), or null/empty for none.</param>
    /// <param name="swipeDirection">The direction a swipe must travel to dismiss a toast.</param>
    /// <param name="swipeThreshold">The travel in pixels (strictly more than) a swipe needs to dismiss.</param>
    public ToastState(int defaultDuration, int maxVisible, string? hotkey, ToastSwipeDirection swipeDirection, int swipeThreshold)
    {
        this.defaultDuration = defaultDuration;
        this.maxVisible = maxVisible;
        this.hotkey = hotkey;
        SwipeDirection = swipeDirection;
        SwipeThreshold = swipeThreshold;
    }

    /// <summary>The direction a swipe must travel to dismiss a toast.</summary>
    public ToastSwipeDirection SwipeDirection { get; }

    /// <summary>The travel in pixels (strictly more than) a swipe needs to dismiss.</summary>
    public int SwipeThreshold { get; }

    /// <summary>The <see cref="ToastSwipeDirection"/> as published in <c>data-swipe-direction</c> (<c>"right"</c>, <c>"left"</c>, <c>"up"</c> or <c>"down"</c>).</summary>
    /// <param name="direction">The direction to name.</param>
    /// <returns>The lowercase direction name, by an ASCII switch (no culture tables).</returns>
    internal static string DirectionName(ToastSwipeDirection direction) => direction switch
    {
        ToastSwipeDirection.Left => "left",
        ToastSwipeDirection.Up => "up",
        ToastSwipeDirection.Down => "down",
        _ => "right",
    };

    /// <summary>The provider's focus hotkey text as given to <see cref="ToastProvider"/> (for example <c>"F6"</c>), or null/empty for none. The region folds it into its default accessible name.</summary>
    public string? HotkeyText => hotkey;

    /// <summary>The toast region's element, recorded by <see cref="ToastRegion"/> while it is built (the hotkey and focus-restore target); null while none is rendered.</summary>
    public Element? RegionElement { get; set; }

    /// <summary>The queued records in show order (tracked read, for the list's keyed rendering).</summary>
    public IReadOnlyList<ToastRecord> Toasts() => toasts.Value;

    /// <summary>
    /// Shows a toast: appends its record, starts its auto-dismiss and progress timers, trims the
    /// visible set to the newest <see cref="ToastProvider.MaxVisible"/> (beginning the close of
    /// the oldest beyond it) and returns the new toast's id.
    /// </summary>
    /// <param name="options">The toast's title, description, action, duration and politeness.</param>
    /// <returns>The new toast's id.</returns>
    public string Show(ToastOptions options)
    {
        if (options is null) throw new ArgumentNullException(nameof(options));
        var duration = options.Duration ?? defaultDuration;
        var record = new ToastRecord("toast-" + TextFieldState.FormatInt(++counter), options, duration);
        queue.Add(record);
        Publish();
        StartTimer(record);
        // The progress interval is started by Toast.Build: Html.SetInterval (unlike Html.After)
        // refuses to start from an event handler, and Show is typically called from one.
        Trim();
        return record.Id;
    }

    /// <summary>Dismisses the toast with <paramref name="id"/> (a no-op when there is none, or it is already closing).</summary>
    /// <param name="id">The toast's id, as returned by <see cref="Show"/>.</param>
    public void Dismiss(string id)
    {
        var record = Find(id);
        if (record is not null) BeginClose(record);
    }

    /// <summary>
    /// Replaces the toast with <paramref name="id"/>'s content in place: the record at its
    /// queue position is swapped for a new one built from <paramref name="options"/> under the
    /// same id (the keyed list then rebuilds that one row where it stands, like Kobalte's
    /// <c>toaster.update</c>, which likewise swaps the rendered component), its timers are
    /// disposed and restarted from the new resolved duration, and its progress resets. An
    /// unknown id, or one already closing, is a no-op.
    /// </summary>
    /// <param name="id">The toast's id, as returned by <see cref="Show"/>.</param>
    /// <param name="options">The replacement title, description, action, duration and politeness.</param>
    /// <returns>True when a toast was updated.</returns>
    public bool Update(string id, ToastOptions options)
    {
        if (options is null) throw new ArgumentNullException(nameof(options));
        for (var i = 0; i < queue.Count; i++)
        {
            if (queue[i].Id != id) continue;
            if (queue[i].ClosingSignal.Peek()) return false;
            DisposeTimers(queue[i]);
            queue[i] = new ToastRecord(id, options, options.Duration ?? defaultDuration);
            Publish();
            StartTimer(queue[i]);
            return true;
        }

        return false;
    }

    /// <summary>Whether <paramref name="e"/> is the provider's focus hotkey: the last <c>+</c>-separated token matches <c>e.Key</c> (ASCII case-insensitively, so <c>Alt+T</c> matches the browser's <c>t</c>) and every earlier token names a held modifier (<c>Alt</c>, <c>Control</c>/<c>Ctrl</c>, <c>Shift</c>, <c>Meta</c>/<c>Cmd</c>). A bare key such as the default <c>F6</c> needs no modifier.</summary>
    /// <param name="e">The keydown event to test.</param>
    public bool HotkeyMatches(DomEvent e)
    {
        if (string.IsNullOrEmpty(hotkey)) return false;
        var text = hotkey!;
        var lastPlus = -1;
        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] == '+') lastPlus = i;
        }

        var keyToken = lastPlus < 0 ? text : text.Substring(lastPlus + 1);
        if (keyToken.Length == 0) return false;

        var required = EventModifiers.None;
        var start = 0;
        while (start <= lastPlus)
        {
            var end = start;
            while (end < text.Length && text[end] != '+') end++;
            var token = text.Substring(start, end - start);
            if (EqualFold(token, "alt")) required |= EventModifiers.Alt;
            else if (EqualFold(token, "control") || EqualFold(token, "ctrl")) required |= EventModifiers.Ctrl;
            else if (EqualFold(token, "shift")) required |= EventModifiers.Shift;
            else if (EqualFold(token, "meta") || EqualFold(token, "cmd") || EqualFold(token, "command")) required |= EventModifiers.Meta;
            start = end + 1;
        }

        if ((e.Modifiers & required) != required) return false;
        return EqualFold(keyToken, e.Key);
    }

    /// <summary>Moves focus to the toast region (the hotkey's job); a no-op while no region is rendered.</summary>
    public void FocusRegion() => RegionElement?.Focus();

    /// <summary>The pointer entered <paramref name="record"/>'s toast: pause its timer.</summary>
    /// <param name="record">The toast entered.</param>
    public void PausePointer(ToastRecord record)
    {
        record.PointerPaused = true;
        SyncPause(record);
    }

    /// <summary>The pointer left <paramref name="record"/>'s toast: resume (full duration) once no pause source remains.</summary>
    /// <param name="record">The toast left.</param>
    public void ResumePointer(ToastRecord record)
    {
        record.PointerPaused = false;
        SyncPause(record);
    }

    /// <summary>Focus entered <paramref name="record"/>'s toast: pause its timer.</summary>
    /// <param name="record">The toast focused into.</param>
    public void PauseFocus(ToastRecord record)
    {
        record.FocusPaused = true;
        SyncPause(record);
    }

    /// <summary>Focus left <paramref name="record"/>'s toast: resume (full duration) once no pause source remains.</summary>
    /// <param name="record">The toast focused out of.</param>
    public void ResumeFocus(ToastRecord record)
    {
        record.FocusPaused = false;
        SyncPause(record);
    }

    /// <summary>
    /// Begins tracking a possible swipe on <paramref name="record"/> from a primary-button
    /// <c>pointerdown</c> (the caller has already excluded secondary buttons and drags starting
    /// on the action/close buttons). Nothing is published yet: the gesture starts only once it
    /// passes the move-start buffer in the allowed direction (see <see cref="SwipePointerMove"/>).
    /// </summary>
    /// <param name="record">The toast pressed.</param>
    /// <param name="e">The pointerdown event; only its position is read.</param>
    public void SwipePointerDown(ToastRecord record, DomEvent e)
    {
        if (record.ClosingSignal.Peek()) return;
        record.SwipeTracking = true;
        record.SwipeStarted = false;
        record.SwipeStartX = e.ClientX;
        record.SwipeStartY = e.ClientY;
    }

    /// <summary>
    /// Advances <paramref name="record"/>'s swipe on a <c>pointermove</c>, porting Kobalte's
    /// <c>onPointerMove</c>: the raw travel from the press is clamped to the allowed direction;
    /// crossing the move-start buffer (2&nbsp;px, 10&nbsp;px for touch) in that direction starts
    /// the gesture (<c>data-swipe="start"</c>, the timer pauses, <c>OnSwipeStart</c> fires),
    /// further moves publish the offset (<c>data-swipe="move"</c>, the
    /// <c>--nwui-toast-swipe-x/y</c> custom properties, <c>OnSwipeMove</c>), and crossing the
    /// buffer against the direction disables the gesture for this press entirely.
    /// </summary>
    /// <param name="record">The toast being swiped.</param>
    /// <param name="e">The pointermove event.</param>
    public void SwipePointerMove(ToastRecord record, DomEvent e)
    {
        if (!record.SwipeTracking || record.ClosingSignal.Peek()) return;
        var dx = e.ClientX - record.SwipeStartX;
        var dy = e.ClientY - record.SwipeStartY;
        int cx;
        int cy;
        switch (SwipeDirection)
        {
            case ToastSwipeDirection.Left:
                cx = Math.Min(0, dx);
                cy = 0;
                break;
            case ToastSwipeDirection.Up:
                cx = 0;
                cy = Math.Min(0, dy);
                break;
            case ToastSwipeDirection.Down:
                cx = 0;
                cy = Math.Max(0, dy);
                break;
            default:
                cx = Math.Max(0, dx);
                cy = 0;
                break;
        }

        // Kobalte's move-start buffer: touch gets a larger one so a tap that drifts a little
        // does not become a swipe.
        var buffer = e.PointerType == "touch" ? 10 : 2;
        if (!record.SwipeStarted)
        {
            if (IsDeltaInDirection(cx, cy, buffer))
            {
                record.SwipeStarted = true;
                record.SwipePaused = true;
                SyncPause(record);
                record.SwipeXSignal.Value = cx;
                record.SwipeYSignal.Value = cy;
                record.SwipeStateSignal.Value = "start";
                record.SwipeStartCallback?.Invoke(new ToastSwipeDelta(cx, cy));
            }
            else if (Math.Abs(dx) > buffer || Math.Abs(dy) > buffer)
            {
                // Swiping against the allowed direction: no gesture for this press.
                record.SwipeTracking = false;
            }

            return;
        }

        record.SwipeXSignal.Value = cx;
        record.SwipeYSignal.Value = cy;
        if (record.SwipeStateSignal.Peek() != "move") record.SwipeStateSignal.Value = "move";
        record.SwipeMoveCallback?.Invoke(new ToastSwipeDelta(cx, cy));
    }

    /// <summary>
    /// Ends <paramref name="record"/>'s swipe on <c>pointerup</c> (or <c>pointercancel</c> when
    /// <paramref name="cancelled"/>), porting Kobalte's <c>onPointerUp</c>: a started swipe
    /// released past the threshold in the allowed direction publishes
    /// <c>data-swipe="end"</c> plus the <c>--nwui-toast-swipe-end-x/y</c> custom properties,
    /// fires <c>OnSwipeEnd</c> and dismisses; anything else publishes
    /// <c>data-swipe="cancel"</c>, fires <c>OnSwipeCancel</c>, resets the offset to 0 and
    /// resumes the timer (full duration, like every resume here). A press that never started a
    /// swipe is a plain click and ends silently.
    /// </summary>
    /// <param name="record">The toast whose swipe ended.</param>
    /// <param name="cancelled">True for <c>pointercancel</c>, which can never dismiss.</param>
    public void SwipePointerEnd(ToastRecord record, bool cancelled)
    {
        if (!record.SwipeTracking) return;
        record.SwipeTracking = false;
        if (!record.SwipeStarted) return;
        record.SwipeStarted = false;
        var delta = new ToastSwipeDelta(record.SwipeXSignal.Peek(), record.SwipeYSignal.Peek());
        record.SwipePaused = false;
        if (!cancelled && IsDeltaInDirection(delta.X, delta.Y, SwipeThreshold))
        {
            record.SwipeStateSignal.Value = "end";
            record.SwipeEndCallback?.Invoke(delta);
            Dismiss(record.Id);
        }
        else
        {
            record.SwipeCancelCallback?.Invoke(delta);
            record.SwipeStateSignal.Value = "cancel";
            record.SwipeXSignal.Value = 0;
            record.SwipeYSignal.Value = 0;
            SyncPause(record);
        }
    }

    /// <summary>
    /// Kobalte's <c>isDeltaInDirection</c>: a horizontal direction needs the horizontal travel
    /// to dominate and exceed <paramref name="threshold"/>; a vertical one the same vertically.
    /// The deltas passed here are already clamped to the direction, so dominance is decided by
    /// the allowed axis. Comparison is strict, as in Kobalte.
    /// </summary>
    /// <param name="x">The (clamped) horizontal offset.</param>
    /// <param name="y">The (clamped) vertical offset.</param>
    /// <param name="threshold">The travel that must be exceeded, in pixels.</param>
    /// <returns>True when the offset is a dismissing (or, with the buffer, a starting) swipe.</returns>
    private bool IsDeltaInDirection(int x, int y, int threshold)
    {
        var adx = Math.Abs(x);
        var ady = Math.Abs(y);
        if (SwipeDirection is ToastSwipeDirection.Right or ToastSwipeDirection.Left)
        {
            return adx > ady && adx > threshold;
        }

        return ady >= adx && ady > threshold;
    }

    /// <summary>Disposes every record's timers (when the provider leaves the tree).</summary>
    public void DisposeAll()
    {
        for (var i = 0; i < queue.Count; i++)
        {
            DisposeTimers(queue[i]);
        }
    }

    private static bool EqualFold(string a, string b)
    {
        if (a.Length != b.Length) return false;
        for (var i = 0; i < a.Length; i++)
        {
            var ca = a[i];
            var cb = b[i];
            if (ca >= 'A' && ca <= 'Z') ca = (char)(ca + 32);
            if (cb >= 'A' && cb <= 'Z') cb = (char)(cb + 32);
            if (ca != cb) return false;
        }

        return true;
    }

    private ToastRecord? Find(string id)
    {
        for (var i = 0; i < queue.Count; i++)
        {
            if (queue[i].Id == id) return queue[i];
        }

        return null;
    }

    private void Publish() => toasts.Value = queue.ToArray();

    private void Trim()
    {
        if (maxVisible <= 0) return;
        while (true)
        {
            var visible = 0;
            ToastRecord? oldest = null;
            for (var i = 0; i < queue.Count; i++)
            {
                if (!queue[i].ClosingSignal.Peek())
                {
                    visible++;
                    if (oldest is null) oldest = queue[i];
                }
            }

            if (visible <= maxVisible || oldest is null) return;
            BeginClose(oldest);
        }
    }

    private void BeginClose(ToastRecord record)
    {
        if (record.ClosingSignal.Peek()) return;
        DisposeTimers(record);
        record.PointerPaused = false;
        record.FocusPaused = false;
        record.SwipePaused = false;
        record.SwipeTracking = false;
        record.SwipeStarted = false;
        record.Paused = false;
        record.ClosingSignal.Value = true;

        // A toast dismissed with focus inside it hands focus back to the region (the hotkey's
        // landing place) instead of dropping it on the body when the element leaves.
        if (record.FocusInside)
        {
            record.FocusInside = false;
            RegionElement?.Focus();
        }

        record.ExitTimer = After(ExitDurationMs, () => Remove(record));
    }

    private void Remove(ToastRecord record)
    {
        record.ExitTimer = null;
        DisposeTimers(record);
        if (queue.Remove(record)) Publish();
    }

    private void SyncPause(ToastRecord record)
    {
        if (record.ClosingSignal.Peek()) return;
        var paused = record.PointerPaused || record.FocusPaused || record.SwipePaused;
        if (paused == record.Paused) return;
        record.Paused = paused;
        if (paused)
        {
            record.Timer?.Dispose();
            record.Timer = null;
        }
        else
        {
            // Restart the full duration (documented on the state): the remaining time is not
            // tracked against a wall clock the test renderer does not advance.
            record.ElapsedMs = 0;
            record.ProgressSignal.Value = 100;
            StartTimer(record);
        }
    }

    private void StartTimer(ToastRecord record)
    {
        if (record.Duration <= 0 || record.Paused || record.ClosingSignal.Peek()) return;
        record.Timer = After(record.Duration, () => BeginClose(record));
    }

    /// <summary>One progress tick for <paramref name="record"/> (called by the interval <see cref="Toast"/> starts while building). Advances the remaining percent unless paused or closing.</summary>
    /// <param name="record">The toast to advance.</param>
    internal void TickProgress(ToastRecord record)
    {
        if (record.Paused || record.ClosingSignal.Peek()) return;
        record.ElapsedMs += ProgressTickMs;
        var remaining = 100 - record.ElapsedMs * 100 / record.Duration;
        if (remaining < 0) remaining = 0;
        if (remaining > 100) remaining = 100;
        if (remaining != record.ProgressSignal.Peek()) record.ProgressSignal.Value = remaining;
    }

    private static void DisposeTimers(ToastRecord record)
    {
        record.Timer?.Dispose();
        record.Timer = null;
        record.ProgressTimer?.Dispose();
        record.ProgressTimer = null;
        record.ExitTimer?.Dispose();
        record.ExitTimer = null;
    }
}

/// <summary>
/// Provides the toast queue to its descendants and shows toasts into it (modeled on Kobalte's
/// <c>Toast.Region</c> options plus its <c>toaster</c> API, merged into one component): a plain
/// <c>&lt;div&gt;</c> wrapper carrying the context. Call <see cref="Show(ToastOptions)"/> and
/// <see cref="Dismiss(string)"/> from inside the provider (while building a descendant, or in an
/// event handler created while building, like <c>Use</c>) and render a <see cref="ToastRegion"/>
/// with a <see cref="ToastList"/> under it to display the queue.
/// </summary>
/// <remarks>
/// <para>
/// A <see cref="Signal{T}"/>-backed queue (chosen over an <c>EventChannel</c>: the queue is
/// state the list renders reactively, with newest-<see cref="MaxVisible"/> trimming, so a signal
/// of immutable snapshots fits better than publishing events and reducing them elsewhere; the
/// plan suggested <c>EventChannel</c>, this is the documented deviation). Each toast
/// auto-dismisses after its duration (<see cref="ToastOptions.Duration"/> or
/// <see cref="Duration"/>; &lt;= 0 is persistent), pauses while the pointer hovers it or focus is
/// inside it, and on resume restarts the full duration. Dismissing (close button, action, Escape
/// in the toast, auto-dismiss, <see cref="Dismiss(string)"/>, or trimming) starts the closing
/// phase: <c>data-state="closing"</c> for 150&nbsp;ms, then removal: the exit window consumer
/// CSS animates (Kobalte waits for the actual CSS animation via presence; here the window is
/// fixed because the library ships no CSS to measure). Only the newest
/// <see cref="MaxVisible"/> non-closing toasts stay open: showing beyond it begins closing the
/// oldest (Kobalte instead shows the oldest N and queues the rest, a deviation as specified for
/// this port). A toast dismissed with focus inside it returns focus to the
/// <see cref="ToastRegion"/>.
/// </para>
/// <para>
/// Swipe-to-dismiss (Kobalte's region <c>swipeDirection</c>/<c>swipeThreshold</c>, here on the
/// provider like the other region options): dragging a toast in <see cref="SwipeDirection"/>
/// publishes the clamped offset as the <c>--nwui-toast-swipe-x/y</c> custom properties (the
/// <c>--nwui-toast-swipe-end-x/y</c> pair after a dismissing release) plus
/// <c>data-swipe</c>/<c>data-swiping</c> state, pauses its timer for the gesture, and dismisses
/// it past <see cref="SwipeThreshold"/> px; releasing short, or a <c>pointercancel</c>, snaps
/// back and resumes (full duration, like every resume here). Drags starting on the toast's
/// action/close buttons never start, so their clicks are not eaten. There is no velocity
/// shortcut (Kobalte has none either) and no pointer capture (the 0.21 <c>DomEvent</c> carries
/// no pointer id): moves are tracked on <c>window</c> instead, which also keeps a mouse drag
/// working outside the toast; Kobalte's capture-plus-suppress-the-next-click is replaced by
/// the interactive-element guard above. The <c>&lt;li&gt;</c> carries a functional
/// <c>touch-action:none</c> style (Kobalte sets that and <c>user-select:none</c>; only
/// touch-action is functional here), without which the browser would claim a touch drag as a
/// scroll and cancel the gesture.
/// </para>
/// <para>
/// <see cref="Update(string, ToastOptions)"/> replaces a toast's content in place under the
/// same id and queue position (Kobalte's <c>toaster.update</c>): the keyed list rebuilds that
/// one row from a new record, so the toast's timers restart from the replacement's resolved
/// duration and its progress resets, and any focus inside the old toast is lost with its
/// element (Kobalte keeps the root mounted across an update, a deviation). An unknown or
/// already-closing id is a no-op (<see cref="Update(string, ToastOptions)"/> returns false).
/// <see cref="Promise{T}(Task{T}, ToastOptions, Func{T, ToastOptions}, Func{Exception, ToastOptions})"/>
/// shows a loading toast and updates that same toast when the task settles; if the toast was
/// dismissed or removed meanwhile, the completion update is a no-op. There is no duration
/// reset beyond the replacement options' own <see cref="ToastOptions.Duration"/>, so make a
/// loading toast persistent (or long-lived) and give the settled toast its real duration.
/// </para>
/// <para>
/// Deviations from Kobalte: the imperative API lives here as static methods resolving the nearest
/// provider context (there is no instance API: the state is internal, and a provider instance
/// held by the caller has none before it builds; inside the subtree, the statics are the way;
/// <see cref="TryShow"/>/<see cref="TryDismiss"/> mirror <c>LiveAnnouncer.TryAnnounce</c>).
/// Duration/limit/hotkey/swipe direction and threshold live on this provider rather than on the
/// region. The hotkey is one
/// string of <c>KeyboardEvent.key</c> tokens (<c>"F6"</c> by default, as in Kobalte's
/// <c>F6</c> region hotkey, or <c>"Alt+T"</c>), not Kobalte's array
/// of <c>event.code</c> values plus modifier flags. There is no <c>Portal</c>/<c>topLayer</c>,
/// no translations prop of its own (the close button's label and the region's
/// <c>"Notifications"</c> base label resolve through the nearest <see cref="I18nProvider"/>
/// (<c>"Close"</c> by default for the close button), with the region's hotkey folded into
/// its name unless the caller overrides it), no pause-on-page-idle, and no <c>as</c>
/// polymorphism (library-wide v1
/// decision). <see cref="Show(ToastOptions)"/> outside a provider throws (<c>No value provided
/// for context 'NetWasm.UI.BareComponents.Toast'</c>); the Try forms return false instead.
/// </para>
/// </remarks>
public sealed class ToastProvider : Component
{
    /// <summary>
    /// Shows a toast in the nearest enclosing <see cref="ToastProvider"/> and returns its id.
    /// Call while building a descendant, or from an event handler created while building, like
    /// <c>Use</c>.
    /// </summary>
    /// <param name="options">The toast's title, description, action, duration and politeness.</param>
    /// <returns>The new toast's id (for <see cref="Dismiss(string)"/>).</returns>
    /// <exception cref="InvalidOperationException">No <see cref="ToastProvider"/> ancestor provides a context.</exception>
    public static string Show(ToastOptions options) => Use(ToastState.Context).Show(options);

    /// <summary>Like <see cref="Show(ToastOptions)"/>, but returns whether an enclosing <see cref="ToastProvider"/> took the toast instead of throwing. When none exists nothing is shown.</summary>
    /// <param name="options">The toast's title, description, action, duration and politeness.</param>
    /// <param name="id">The new toast's id, or null when no provider exists.</param>
    /// <returns>True when a provider exists and the toast was shown.</returns>
    public static bool TryShow(ToastOptions options, out string? id)
    {
        if (!TryUse(ToastState.Context, out var state))
        {
            id = null;
            return false;
        }

        id = state.Show(options);
        return true;
    }

    /// <summary>Dismisses the toast with <paramref name="id"/> in the nearest enclosing <see cref="ToastProvider"/> (a no-op for an unknown id).</summary>
    /// <param name="id">The toast's id, as returned by <see cref="Show(ToastOptions)"/>.</param>
    /// <exception cref="InvalidOperationException">No <see cref="ToastProvider"/> ancestor provides a context.</exception>
    public static void Dismiss(string id) => Use(ToastState.Context).Dismiss(id);

    /// <summary>Like <see cref="Dismiss(string)"/>, but returns false instead of throwing when no enclosing <see cref="ToastProvider"/> exists.</summary>
    /// <param name="id">The toast's id.</param>
    /// <returns>True when a provider exists (whether or not the id was found).</returns>
    public static bool TryDismiss(string id)
    {
        if (!TryUse(ToastState.Context, out var state)) return false;
        state.Dismiss(id);
        return true;
    }

    /// <summary>
    /// Replaces the toast with <paramref name="id"/>'s content in place in the nearest enclosing
    /// <see cref="ToastProvider"/> (Kobalte's <c>toaster.update</c>): same id, same queue
    /// position, new title/description/action/duration from <paramref name="options"/>, timers
    /// restarted. Call while building a descendant, or from an event handler created while
    /// building, like <c>Use</c>.
    /// </summary>
    /// <param name="id">The toast's id, as returned by <see cref="Show(ToastOptions)"/>.</param>
    /// <param name="options">The replacement content; a null <see cref="ToastOptions.Duration"/> uses the provider's.</param>
    /// <returns>True when the toast was updated; false for an unknown or already-closing id.</returns>
    /// <exception cref="InvalidOperationException">No <see cref="ToastProvider"/> ancestor provides a context.</exception>
    public static bool Update(string id, ToastOptions options) => Use(ToastState.Context).Update(id, options);

    /// <summary>Like <see cref="Update(string, ToastOptions)"/>, but returns false instead of throwing when no enclosing <see cref="ToastProvider"/> exists (an unknown or closing id also returns false).</summary>
    /// <param name="id">The toast's id.</param>
    /// <param name="options">The replacement content.</param>
    /// <returns>True when a provider exists and the toast was updated.</returns>
    public static bool TryUpdate(string id, ToastOptions options)
    {
        if (!TryUse(ToastState.Context, out var state)) return false;
        return state.Update(id, options);
    }

    /// <summary>
    /// Shows <paramref name="loading"/> in the nearest enclosing <see cref="ToastProvider"/>,
    /// then updates that same toast (same id) to <paramref name="success"/> on
    /// <paramref name="task"/>'s result, or to <paramref name="error"/> on its failure,
    /// following Kobalte's <c>toaster.promise</c>, adapted to <see cref="ToastOptions"/>
    /// factories instead of a component switch. The completion runs as an <c>await</c>
    /// continuation batched through
    /// <see cref="Scheduler.Batch(Action)"/>, like <c>Resource</c>'s settlement, so it is safe from
    /// wherever the task completes. A <see cref="ToastOptions"/> the factories return replaces
    /// the toast wholesale (duration included: there is no reset beyond it); a successful factory
    /// that throws is routed to <paramref name="error"/> with the factory's exception, and if
    /// <paramref name="error"/> itself throws the toast is dismissed. A factory returning null
    /// leaves the toast as it is. Cancellation reaches
    /// <paramref name="error"/> like any other failure. If the toast was dismissed or removed
    /// before completion, the update is a no-op. Call while building a descendant, or from an
    /// event handler created while building, like <c>Use</c>.
    /// </summary>
    /// <typeparam name="T">The task's result type.</typeparam>
    /// <param name="task">The operation to watch.</param>
    /// <param name="loading">The toast shown while <paramref name="task"/> is pending (give it a zero or long duration).</param>
    /// <param name="success">Builds the settled toast's options from the result.</param>
    /// <param name="error">Builds the settled toast's options from the failure.</param>
    /// <returns>The loading toast's id, the same id the settled toast keeps.</returns>
    /// <exception cref="InvalidOperationException">No <see cref="ToastProvider"/> ancestor provides a context.</exception>
    public static string Promise<T>(Task<T> task, ToastOptions loading, Func<T, ToastOptions> success, Func<Exception, ToastOptions> error)
    {
        if (task is null) throw new ArgumentNullException(nameof(task));
        if (success is null) throw new ArgumentNullException(nameof(success));
        if (error is null) throw new ArgumentNullException(nameof(error));
        return PromiseCore(Use(ToastState.Context), () => task, loading, success, error);
    }

    /// <summary>
    /// Like <see cref="Promise{T}(Task{T}, ToastOptions, Func{T, ToastOptions}, Func{Exception, ToastOptions})"/>,
    /// but takes a factory invoked after the loading toast shows (Kobalte's
    /// <c>toaster.promise</c> accepts either form), so the operation does not start until the
    /// toast is up. A factory that throws synchronously, or returns null, is treated as a
    /// faulted task and routed to <paramref name="error"/>.
    /// </summary>
    /// <typeparam name="T">The task's result type.</typeparam>
    /// <param name="taskFactory">Starts the operation to watch.</param>
    /// <param name="loading">The toast shown while the operation is pending (give it a zero or long duration).</param>
    /// <param name="success">Builds the settled toast's options from the result.</param>
    /// <param name="error">Builds the settled toast's options from the failure.</param>
    /// <returns>The loading toast's id, the same id the settled toast keeps.</returns>
    /// <exception cref="InvalidOperationException">No <see cref="ToastProvider"/> ancestor provides a context.</exception>
    public static string Promise<T>(Func<Task<T>> taskFactory, ToastOptions loading, Func<T, ToastOptions> success, Func<Exception, ToastOptions> error)
    {
        if (taskFactory is null) throw new ArgumentNullException(nameof(taskFactory));
        if (success is null) throw new ArgumentNullException(nameof(success));
        if (error is null) throw new ArgumentNullException(nameof(error));
        return PromiseCore(Use(ToastState.Context), taskFactory, loading, success, error);
    }

    private static string PromiseCore<T>(ToastState state, Func<Task<T>> start, ToastOptions loading, Func<T, ToastOptions> success, Func<Exception, ToastOptions> error)
    {
        var id = state.Show(loading);
        Task<T> task;
        try
        {
            task = start();
        }
        catch (Exception ex)
        {
            task = Task.FromException<T>(ex);
        }

        if (task is null)
        {
            task = Task.FromException<T>(new InvalidOperationException("The toast promise factory returned null."));
        }

        _ = WatchPromise(state, id, task, success, error);
        return id;
    }

    private static async Task WatchPromise<T>(ToastState state, string id, Task<T> task, Func<T, ToastOptions> success, Func<Exception, ToastOptions> error)
    {
        ToastOptions? options;
        try
        {
            var result = await task;
            options = success(result);
        }
        catch (Exception ex)
        {
            // Also catches a throwing success factory. If the error factory throws too there
            // is nothing sensible left to show, so the toast dismisses instead of hanging.
            try
            {
                options = error(ex);
            }
            catch (Exception)
            {
                Scheduler.Batch(() => state.Dismiss(id));
                return;
            }
        }

        if (options is null) return;
        Scheduler.Batch(() => state.Update(id, options));
    }

    /// <summary>The default auto-dismiss duration for toasts shown without one, in milliseconds. 5000 by default; &lt;= 0 makes them persistent.</summary>
    public int Duration { get; set; } = 5000;

    /// <summary>The maximum number of non-closing toasts shown at once. 3 by default; showing beyond it begins closing the oldest. &lt;= 0 means no limit.</summary>
    public int MaxVisible { get; set; } = 3;

    /// <summary>The direction a swipe must travel to dismiss a toast (Kobalte's region <c>swipeDirection</c>). <see cref="ToastSwipeDirection.Right"/> by default.</summary>
    public ToastSwipeDirection SwipeDirection { get; set; } = ToastSwipeDirection.Right;

    /// <summary>How far, in pixels, a swipe must travel in <see cref="SwipeDirection"/> to dismiss (strictly more than; Kobalte's region <c>swipeThreshold</c>). 50 by default.</summary>
    public int SwipeThreshold { get; set; } = 50;

    /// <summary>
    /// The document-level keydown that moves focus to the <see cref="ToastRegion"/>: a
    /// <c>KeyboardEvent.key</c> value, optionally chords with <c>+</c> and modifier names
    /// (<c>Alt</c>, <c>Control</c>, <c>Shift</c>, <c>Meta</c>), e.g. <c>"F6"</c> (the default,
    /// as in Kobalte) or <c>"Alt+T"</c>. Null or empty disables it. It only applies while a
    /// region is rendered, and the region folds it into its default accessible name
    /// (<c>"Notifications (F6)"</c>) unless the caller overrides that name.
    /// </summary>
    public string? Hotkey { get; set; } = "F6";

    /// <summary>The content living under this provider: the triggers that show toasts, plus a <see cref="ToastRegion"/>.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var state = new ToastState(Duration, MaxVisible, Hotkey, SwipeDirection, SwipeThreshold);
        Provide(ToastState.Context, state);
        OnCleanup(state.DisposeAll);
        return Div(
            Part.Slot("toast-provider"),
            Splat(Attributes),
            ChildContent is null ? Spread() : ChildContent);
    }
}

/// <summary>
/// The fixed area where toasts appear (Kobalte's <c>Toast.Region</c>): a
/// <c>&lt;section role="region" tabindex="-1"&gt;</c> that the provider's
/// <see cref="ToastProvider.Hotkey"/> focuses (a document-level keydown registered while the
/// region is built); render a <see cref="ToastList"/> inside it. Its default accessible name
/// folds the hotkey in, as Kobalte's does: <c>"Notifications (F6)"</c> with the default
/// hotkey, plain <c>"Notifications"</c> with none, so keyboard users can discover the key
/// from the region's name. Give it a different accessible name with an <c>aria-label</c>
/// caller attribute (splatted after the default, so it wins). Must be used inside a
/// <see cref="ToastProvider"/> (using it outside throws the context error).
/// </summary>
public sealed class ToastRegion : Component
{
    /// <summary>The region's content: a <see cref="ToastList"/>.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var state = Use(ToastState.Context);
        var regionLabel = I18n.Translate(I18nKeys.ToastNotifications, "Notifications");
        if (!string.IsNullOrEmpty(state.HotkeyText))
        {
            regionLabel += " (" + state.HotkeyText + ")";
        }

        Element section = null!;
        section = Section(
            Attr("aria-label", regionLabel),
            Attr("role", "region"),
            Attr("tabindex", "-1"),
            Part.Slot("toast-region"),
            Splat(Attributes),
            ChildContent is null ? Spread() : ChildContent);
        state.RegionElement = section;
        OnCleanup(() =>
        {
            if (ReferenceEquals(state.RegionElement, section)) state.RegionElement = null;
        });
        _ = OnDocument("keydown", e =>
        {
            if (state.HotkeyMatches(e)) section.Focus();
        });
        return section;
    }
}

/// <summary>
/// The list containing the visible toasts (Kobalte's <c>Toast.List</c>): an <c>&lt;ol&gt;</c>
/// rendering the provider's queue in show order (oldest first; reverse with consumer CSS if
/// newest-first is wanted). Each toast renders through <see cref="ToastContent"/> when given
/// (receiving its <see cref="ToastRecord"/>), or through the default <see cref="Toast"/> part
/// otherwise; either way the per-toast context its parts read is provided around it. Must be
/// used inside a <see cref="ToastProvider"/> (using it outside throws the context error).
/// </summary>
public sealed class ToastList : Component
{
    /// <summary>
    /// The custom toast rendering, receiving each visible <see cref="ToastRecord"/> and rendered
    /// inside that toast's <see cref="Toast"/> <c>&lt;li&gt;</c> (the list owns the
    /// <c>&lt;li&gt;</c>, its role/state and its hover/focus pausing): typically the
    /// <see cref="ToastTitle"/>, <see cref="ToastDescription"/>, <see cref="ToastAction"/> and
    /// <see cref="ToastClose"/> parts, or plain markup reading the record. Without it each toast
    /// uses the default rendering from its record.
    /// </summary>
    public Slot<ToastRecord>? ToastContent { get; set; }

    protected override Node Build()
    {
        var state = Use(ToastState.Context);
        var custom = ToastContent;
        return Ol(
            Part.Slot("toast-list"),
            Splat(Attributes),
            Each(
                () => state.Toasts(),
                record => record.Id,
                record => (Node)Provide(
                    ToastItemState.Context,
                    new ToastItemState(state, record),
                    () => new Toast
                    {
                        ChildContent = custom is null ? null : new Slot(() => (Content)custom.With(record)),
                    }.Render())));
    }
}

/// <summary>
/// One toast (Kobalte's <c>Toast.Root</c>): an <c>&lt;li role="status"&gt;</c> for a polite toast
/// (<c>role="alert"</c>-live assertive region for an assertive one: the element keeps
/// <c>role="status"</c> and switches <c>aria-live</c>, so the politeness is the only difference),
/// <c>aria-atomic="true"</c>, labelled by its rendered title/description parts while they exist,
/// publishing <c>data-state="open"|"closing"</c>. Without content it renders the default parts
/// from its record: the rich <see cref="ToastOptions.Content"/> when given, else title and
/// description, the action button when the record has an action label, the close button, and the
/// lifetime progress when the toast is not persistent. With content it renders that (typically
/// the title/description/action/close parts). Hovering or focusing the toast pauses its timer
/// (resuming restarts the full duration); Escape in the toast dismisses it; dismissing it with
/// focus inside returns focus to the <see cref="ToastRegion"/>. Dragging it in the provider's
/// <see cref="ToastProvider.SwipeDirection"/> swipes to dismiss (see <see cref="ToastProvider"/>):
/// the <c>&lt;li&gt;</c> publishes <c>data-swipe-direction</c> always and, across a gesture,
/// <c>data-swiping</c> (present while following the pointer) plus <c>data-swipe</c>
/// (<c>"start"</c>/<c>"move"</c>/<c>"end"</c>/<c>"cancel"</c>) and the
/// <c>--nwui-toast-swipe-x/y</c> / <c>--nwui-toast-swipe-end-x/y</c> custom properties, pausing
/// the timer for the gesture. Drags starting on the action/close buttons never start. Normally
/// rendered by <see cref="ToastList"/> (the per-toast context it reads is provided there,
/// including around a custom <see cref="ToastList.ToastContent"/>); using it outside throws the
/// context error.
/// </summary>
/// <remarks>
/// Deviations from Kobalte: there is no <c>toastId</c> prop (the record comes from the list's
/// context), no priority/duration/persistent props (they belong to the record), and the swipe
/// events are the record options' <c>OnSwipeStart/Move/Cancel/End</c> callbacks carrying the
/// clamped <see cref="ToastSwipeDelta"/> rather than DOM custom events (library-wide
/// <c>On&lt;Event&gt;</c>-with-values convention); no entrance/exit presence animations beyond
/// the closing window, and the <c>&lt;li&gt;</c> is not itself focusable (Kobalte's
/// <c>tabindex="0"</c> would add every toast to the tab order; tab reaches the toast's buttons
/// from the region instead).
/// </remarks>
public sealed class Toast : Component
{
    /// <summary>The toast's content. Without it the default parts render from the record (rich content, else title/description, action when present, close, and progress when not persistent).</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var item = Use(ToastItemState.Context);
        var state = item.State;
        var record = item.Record;
        Content body;
        if (ChildContent is not null)
        {
            body = ChildContent;
        }
        else
        {
            var parts = new List<Content>();
            if (record.Content is not null)
            {
                parts.Add(record.Content);
            }
            else
            {
                if (record.Title.Length > 0) parts.Add(new ToastTitle().Render());
                if (record.Description.Length > 0) parts.Add(new ToastDescription().Render());
            }

            if (record.ActionLabel is not null) parts.Add(new ToastAction().Render());
            parts.Add(new ToastClose().Render());
            if (record.Duration > 0) parts.Add(new ToastProgress().Render());
            body = Spread(parts.ToArray());
        }

        // The swipe offset rides inside the splat items so the framework joins it with any
        // caller style instead of replacing it (a plain style attribute before the splat
        // would be overwritten by the splat's merge); baseStyle adds the functional
        // touch-action that keeps a touch drag from being claimed as a scroll.
        var splatItems = new Content[Attributes.Length + 1];
        splatItems[0] = Attr("style", () => SwipeStyle(record));
        Array.Copy(Attributes, 0, splatItems, 1, Attributes.Length);

        Element li = null!;
        li = Li(
            Part.Slot("toast"),
            Attr("role", "status"),
            Attr("aria-live", record.Politeness == LivePoliteness.Assertive ? "assertive" : "polite"),
            Attr("aria-atomic", "true"),
            Attr("aria-labelledby", () => item.TitleId.Value),
            Attr("aria-describedby", () => item.DescriptionId.Value),
            Attr("data-state", () => record.ClosingSignal.Value ? "closing" : "open"),
            Attr("data-swipe-direction", ToastState.DirectionName(state.SwipeDirection)),
            Attr("data-swipe", () => record.SwipeStateSignal.Value),
            Attr("data-swiping", () => record.SwipeStateSignal.Value is "start" or "move" ? "" : null),
            On("pointerenter", e =>
            {
                if (e.PointerType == "touch") return;
                state.PausePointer(record);
            }),
            On("pointerleave", e =>
            {
                if (e.PointerType == "touch") return;
                state.ResumePointer(record);
            }),
            On("pointerdown", e =>
            {
                if (e.Button != 0) return;
                // A drag starting on the action/close button is a click in progress, not a
                // swipe (Kobalte instead captures the pointer and suppresses the click).
                if (item.ActionElement is { } action && e.IsTarget(action)) return;
                if (item.CloseElement is { } close && e.IsTarget(close)) return;
                state.SwipePointerDown(record, e);
            }),
            On("focusin", () =>
            {
                record.FocusInside = true;
                state.PauseFocus(record);
            }),
            On("focusout", e =>
            {
                if (!e.RelatedInside)
                {
                    record.FocusInside = false;
                    state.ResumeFocus(record);
                }
            }),
            OnKeyDown(e =>
            {
                if (e.Key == "Escape") state.Dismiss(record.Id);
            }),
            Splat(splatItems, baseStyle: "touch-action:none"),
            body);
        record.Element = li;
        OnCleanup(() =>
        {
            if (ReferenceEquals(record.Element, li)) record.Element = null;
        });
        // Moves and ups are tracked on window rather than the <li>: there is no pointer
        // capture to be had in 0.21 (DomEvent carries no pointer id), and window sees every
        // move past the toast's edge too. Each handler no-ops unless this toast is tracking.
        _ = OnWindow("pointermove", e => state.SwipePointerMove(record, e));
        _ = OnWindow("pointerup", e => state.SwipePointerEnd(record, cancelled: false));
        _ = OnWindow("pointercancel", e => state.SwipePointerEnd(record, cancelled: true));
        if (record.Duration > 0)
        {
            record.ProgressTimer = SetInterval(() => state.TickProgress(record), 100);
        }

        return li;
    }

    /// <summary>
    /// The toast's functional swipe style for the current gesture phase (tracked): the
    /// <c>--nwui-toast-swipe-x/y</c> custom properties while following the pointer, the
    /// <c>--nwui-toast-swipe-end-x/y</c> pair after a dismissing release (Kobalte removes the
    /// move pair and sets the end pair), and empty otherwise: the splat's join then leaves
    /// only the base <c>touch-action</c> and any caller style.
    /// </summary>
    /// <param name="record">The toast whose swipe offset to publish.</param>
    private static string SwipeStyle(ToastRecord record)
    {
        var swipe = record.SwipeStateSignal.Value;
        if (swipe is "start" or "move")
        {
            return "--nwui-toast-swipe-x:" + TextFieldState.FormatInt(record.SwipeXSignal.Value)
                + "px;--nwui-toast-swipe-y:" + TextFieldState.FormatInt(record.SwipeYSignal.Value) + "px";
        }

        if (swipe == "end")
        {
            return "--nwui-toast-swipe-end-x:" + TextFieldState.FormatInt(record.SwipeXSignal.Value)
                + "px;--nwui-toast-swipe-end-y:" + TextFieldState.FormatInt(record.SwipeYSignal.Value) + "px";
        }

        return "";
    }
}

/// <summary>
/// A toast's title (Kobalte's <c>Toast.Title</c>): a <c>&lt;div&gt;</c> with a generated id the
/// toast's <c>aria-labelledby</c> points at while it is rendered, rendering the record's title
/// unless given content of its own. Must be used inside a toast (using it outside throws the
/// context error).
/// </summary>
public sealed class ToastTitle : Component
{
    /// <summary>The title's content. Without it the record's title renders.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var item = Use(ToastItemState.Context);
        var id = item.Record.Id + "-title";
        item.TitleId.Value = id;
        OnCleanup(() =>
        {
            if (item.TitleId.Peek() == id) item.TitleId.Value = null;
        });
        return Div(
            Id(id),
            Part.Slot("toast-title"),
            Splat(Attributes),
            ChildContent is null ? (Content)Text(item.Record.Title) : ChildContent);
    }
}

/// <summary>
/// A toast's description (Kobalte's <c>Toast.Description</c>): a <c>&lt;div&gt;</c> with a
/// generated id the toast's <c>aria-describedby</c> points at while it is rendered, rendering
/// the record's description unless given content of its own. Must be used inside a toast (using
/// it outside throws the context error).
/// </summary>
public sealed class ToastDescription : Component
{
    /// <summary>The description's content. Without it the record's description renders.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var item = Use(ToastItemState.Context);
        var id = item.Record.Id + "-description";
        item.DescriptionId.Value = id;
        OnCleanup(() =>
        {
            if (item.DescriptionId.Peek() == id) item.DescriptionId.Value = null;
        });
        return Div(
            Id(id),
            Part.Slot("toast-description"),
            Splat(Attributes),
            ChildContent is null ? (Content)Text(item.Record.Description) : ChildContent);
    }
}

/// <summary>
/// The toast's action button: a native <c>&lt;button type="button"&gt;</c> labelled by the
/// record's action label (or its own content), invoking the record's action callback and then
/// dismissing the toast. The default rendering includes it only while the record has an action
/// label; in a custom rendering, render it under the same condition. Must be used inside a toast
/// (using it outside throws the context error).
/// </summary>
public sealed class ToastAction : Component
{
    /// <summary>The button's content. Without it the record's action label renders.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var item = Use(ToastItemState.Context);
        var state = item.State;
        var record = item.Record;
        Element button = null!;
        button = Html.Button(
            Attr("type", "button"),
            Part.Slot("toast-action"),
            Splat(Attributes),
            OnClick(() =>
            {
                record.ActionCallback?.Invoke();
                state.Dismiss(record.Id);
            }),
            ChildContent is null ? (Content)Text(record.ActionLabel ?? "") : ChildContent);
        // Registered so a swipe never starts on the button (its click must not be eaten).
        item.ActionElement = button;
        OnCleanup(() =>
        {
            if (ReferenceEquals(item.ActionElement, button)) item.ActionElement = null;
        });
        return button;
    }
}

/// <summary>
/// The button that closes the toast (Kobalte's <c>CloseButton</c>, named <see cref="ToastClose"/>
/// here): a native <c>&lt;button type="button"&gt;</c> with <c>aria-label="Close"</c> (a caller
/// <c>aria-label</c> attribute wins through the splat), showing <c>×</c> by default. Clicking
/// dismisses the toast. Must be used inside a toast (using it outside throws the context error).
/// </summary>
public sealed class ToastClose : Component
{
    /// <summary>The button's content (its visible glyph). Without it <c>×</c> renders; the accessible name is the <c>aria-label</c>.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var item = Use(ToastItemState.Context);
        var state = item.State;
        var record = item.Record;
        Element button = null!;
        button = Html.Button(
            Attr("type", "button"),
            Attr("aria-label", I18n.Translate(I18nKeys.ToastClose, "Close")),
            Part.Slot("toast-close"),
            Splat(Attributes),
            OnClick(() => state.Dismiss(record.Id)),
            ChildContent is null ? (Content)Text("×") : ChildContent);
        // Registered so a swipe never starts on the button (its click must not be eaten).
        item.CloseElement = button;
        OnCleanup(() =>
        {
            if (ReferenceEquals(item.CloseElement, button)) item.CloseElement = null;
        });
        return button;
    }
}

/// <summary>
/// The toast's remaining-lifetime indicator (Kobalte's <c>ProgressTrack</c>/<c>ProgressFill</c>
/// merged into one part): a decorative <c>&lt;div aria-hidden="true"&gt;</c> track holding a fill
/// whose <c>--toast-progress-fill-width</c> CSS custom property (in its inline <c>style</c>, the
/// functional state consumers size from, e.g. <c>width: var(--toast-progress-fill-width)</c> in
/// their CSS) and <c>data-percentage</c> track the percent remaining, updated on a 100&nbsp;ms
/// tick, frozen while the toast is paused and reset when its timer restarts. The default
/// rendering includes it only for a non-persistent toast. Must be used inside a toast (using it
/// outside throws the context error).
/// </summary>
public sealed class ToastProgress : Component
{
    /// <summary>The track's content. Without it the default fill renders.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var item = Use(ToastItemState.Context);
        var record = item.Record;
        Content fill;
        if (ChildContent is not null)
        {
            fill = ChildContent;
        }
        else
        {
            fill = Div(
                Part.Slot("toast-progress-fill"),
                Attr("style", () => "--toast-progress-fill-width:" + TextFieldState.FormatInt(record.ProgressSignal.Value) + "%"),
                Attr("data-percentage", () => TextFieldState.FormatInt(record.ProgressSignal.Value) + "%"));
        }

        return Div(
            Part.Slot("toast-progress"),
            Attr("aria-hidden", "true"),
            Splat(Attributes),
            fill);
    }
}
