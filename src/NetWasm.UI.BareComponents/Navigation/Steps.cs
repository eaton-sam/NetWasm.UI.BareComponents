using System;
using System.Collections.Generic;
using NetWasm.UI;
using NetWasm.UI.BareComponents.Internal;
using NetWasm.UI.Primitives;
using NetWasm.UI.Reactive;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents;

/// <summary>
/// One registered step trigger of a <see cref="Steps"/>: its button element (for focus
/// moves) and whether it is currently disabled (its item's flag). Internal: created by
/// <see cref="StepsTrigger"/> while it builds, in build order.
/// </summary>
internal sealed class StepsTriggerEntry
{
    /// <summary>Creates one registered trigger.</summary>
    /// <param name="element">The trigger's button element.</param>
    /// <param name="value">The trigger's step (1-indexed).</param>
    /// <param name="isDisabled">Reads whether the trigger is currently disabled.</param>
    public StepsTriggerEntry(Element element, int value, Func<bool> isDisabled)
    {
        Element = element;
        Value = value;
        IsDisabled = isDisabled;
    }

    /// <summary>The trigger's button element, for focus moves.</summary>
    public Element Element { get; }

    /// <summary>The trigger's step (1-indexed).</summary>
    public int Value { get; }

    /// <summary>Whether the trigger is currently disabled. Read inside reactive lambdas and by the roving-focus skip check.</summary>
    public Func<bool> IsDisabled { get; }
}

/// <summary>
/// What the parts of a <see cref="Steps"/> share: the ownable current step (see
/// <see cref="Internal.Controllable{T}"/>), the total count, the orientation, the linear-mode
/// gating (<see cref="Linear"/>, <see cref="IsStepValid"/>, <see cref="IsStepSkippable"/> and
/// the invalid-navigation callback), the root id part ids derive from, and the roving-tabindex
/// registry of triggers — in build order. Internal: callers talk to the parts only, and a
/// part used outside its root throws when it reads this context. Modeled on Kobalte's
/// <c>steps-context</c>.
/// </summary>
/// <remarks>
/// Steps are 1-indexed here (step numbers run <c>1..Count</c>, the way a wizard labels them),
/// where Kobalte's <c>value</c> is a 0-indexed index that may also equal <c>count</c> for the
/// completed state. The current step is presented clamped to <c>[1, Count]</c> and user
/// navigation targets are clamped the same way. See <see cref="Steps"/> for the full list of
/// deviations.
/// </remarks>
internal sealed class StepsState
{
    /// <summary>The context the <see cref="Steps"/> root provides and its parts read.</summary>
    public static readonly Context<StepsState> Context = new("NetWasm.UI.BareComponents.Steps");

    private readonly List<StepsTriggerEntry> entries = new();

    // Bumped when a trigger registers or leaves, so a tab stop chosen before all triggers
    // were built is chosen again (the same pattern as SegmentedControlState).
    private readonly Signal<int> registrations = new(0);

    // The remembered tab stop: an index into entries, -1 for "none yet" (the current
    // step's trigger is the tab stop then). Set when a trigger is focused, clicked or
    // moved to — manual activation keeps the tab stop with the focus, as in Kobalte's
    // Tabs-based steps.
    private readonly Signal<int> activeIndex = new(-1);

    /// <summary>
    /// Creates the shared state for one steps widget.
    /// </summary>
    /// <param name="step">The ownable current step (1-indexed).</param>
    /// <param name="onStepChange">Called with the new step on user navigation only, or <see langword="null"/>.</param>
    /// <param name="count">The total number of steps (values below 1 count as 1 for clamping).</param>
    /// <param name="orientation">The normalized orientation: <c>"horizontal"</c> or <c>"vertical"</c>.</param>
    /// <param name="linear">Whether forward jumps past the next step are gated (see <see cref="CanChangeStep(int)"/>).</param>
    /// <param name="isStepValid">Returns whether a step (1-indexed) may be left forwards in linear mode, or <see langword="null"/> (every step valid).</param>
    /// <param name="isStepSkippable">Returns whether a step (1-indexed) is skipped over by next/previous navigation, or <see langword="null"/> (no step skipped).</param>
    /// <param name="onStepInvalid">Called with the current step when linear gating blocks a navigation attempt, or <see langword="null"/>.</param>
    /// <param name="rootId">The root element's id; trigger and content ids derive from it.</param>
    public StepsState(
        Controllable<int> step,
        Action<int>? onStepChange,
        int count,
        string orientation,
        bool linear,
        Func<int, bool>? isStepValid,
        Func<int, bool>? isStepSkippable,
        Action<int>? onStepInvalid,
        string rootId)
    {
        StepState = step;
        OnStepChange = onStepChange;
        Count = count;
        Orientation = orientation;
        Linear = linear;
        IsStepValid = isStepValid;
        IsStepSkippable = isStepSkippable;
        OnStepInvalid = onStepInvalid;
        RootId = rootId;
    }

    /// <summary>The ownable current step (controlled signal or one seeded from the default), 1-indexed.</summary>
    public Controllable<int> StepState { get; }

    /// <summary>The step-change callback, fired only for user navigation.</summary>
    public Action<int>? OnStepChange { get; }

    /// <summary>The total number of steps, as given to the root.</summary>
    public int Count { get; }

    /// <summary>The normalized orientation (<c>"horizontal"</c> or <c>"vertical"</c>).</summary>
    public string Orientation { get; }

    /// <summary>Whether arrow keys are up/down (the orientation is vertical).</summary>
    public bool Vertical => Orientation == "vertical";

    /// <summary>Whether forward jumps past the next step are gated by <see cref="IsStepValid"/>.</summary>
    public bool Linear { get; }

    /// <summary>Whether the step at <paramref name="step"/> (1-indexed) is valid to leave forwards; every step is valid when no callback was given.</summary>
    /// <param name="step">The 1-indexed step to test.</param>
    public bool StepValid(int step) => IsStepValid?.Invoke(step) ?? true;

    /// <summary>Whether the step at <paramref name="step"/> (1-indexed) is skipped over by next/previous navigation; no step is skipped when no callback was given.</summary>
    /// <param name="step">The 1-indexed step to test.</param>
    public bool StepSkippable(int step) => IsStepSkippable?.Invoke(step) ?? false;

    /// <summary>Returns whether a step (1-indexed) may be left forwards in linear mode, or <see langword="null"/> (every step valid).</summary>
    public Func<int, bool>? IsStepValid { get; }

    /// <summary>Returns whether a step (1-indexed) is skipped over by next/previous navigation, or <see langword="null"/> (no step skipped).</summary>
    public Func<int, bool>? IsStepSkippable { get; }

    /// <summary>Called with the current step (1-indexed) when linear gating blocks a navigation attempt.</summary>
    public Action<int>? OnStepInvalid { get; }

    /// <summary>The root element's id; trigger ids are <c>&lt;id&gt;-trigger-&lt;step&gt;</c> and content ids <c>&lt;id&gt;-content-&lt;step&gt;</c>.</summary>
    public string RootId { get; }

    /// <summary>The trigger id for <paramref name="value"/>.</summary>
    /// <param name="value">The 1-indexed step.</param>
    public string TriggerId(int value) => RootId + "-trigger-" + Forms.TextFieldState.FormatInt(value);

    /// <summary>The content id for <paramref name="value"/>.</summary>
    /// <param name="value">The 1-indexed step.</param>
    public string ContentId(int value) => RootId + "-content-" + Forms.TextFieldState.FormatInt(value);

    /// <summary>Clamps <paramref name="step"/> to <c>[1, Count]</c> (to 1 when the count is below 1).</summary>
    /// <param name="step">The step to clamp.</param>
    public int ClampStep(int step)
    {
        if (Count < 1) return 1;
        if (step < 1) return 1;
        return step > Count ? Count : step;
    }

    /// <summary>The current step, clamped to <c>[1, Count]</c> (tracked). See the class remarks on indexing.</summary>
    public int CurrentStep() => ClampStep(StepState.Value);

    /// <summary>The state of the step at <paramref name="value"/> against the current step (tracked): <c>"complete"</c> before it, <c>"current"</c> at it, <c>"upcoming"</c> after it.</summary>
    /// <param name="value">The 1-indexed step to classify.</param>
    public string StateFor(int value)
    {
        var current = CurrentStep();
        if (value < current) return "complete";
        if (value == current) return "current";
        return "upcoming";
    }

    /// <summary>Whether <paramref name="value"/> is the current step (tracked).</summary>
    /// <param name="value">The 1-indexed step to test.</param>
    public bool IsCurrent(int value) => CurrentStep() == value;

    /// <summary>Whether there is a step after the current one (tracked).</summary>
    public bool HasNextStep() => CurrentStep() < Count;

    /// <summary>Whether there is a step before the current one (tracked).</summary>
    public bool HasPrevStep() => CurrentStep() > 1;

    /// <summary>
    /// Whether a trigger may navigate directly to <paramref name="value"/> (1-indexed,
    /// clamped) right now: never to the current step itself; in linear mode only backwards,
    /// or exactly one step forwards while the current step is valid; without linear mode,
    /// always.
    /// </summary>
    /// <param name="value">The requested step (clamped before the check).</param>
    public bool CanChangeStep(int value)
    {
        var target = ClampStep(value);
        var current = CurrentStep();
        if (target == current) return false;
        if (!Linear) return true;
        if (target < current) return true;
        return target == current + 1 && StepValid(current);
    }

    /// <summary>
    /// The direct-set path (not subject to linear gating, as in Kobalte's <c>setStep</c>):
    /// clamps and writes through the user-change path, so <see cref="OnStepChange"/> fires
    /// only when the step actually changes.
    /// </summary>
    /// <param name="value">The step to set (1-indexed, clamped).</param>
    public void SetStep(int value)
    {
        var target = ClampStep(value);
        if (target == CurrentStep()) return;
        StepState.Set(target, OnStepChange);
    }

    /// <summary>
    /// Attempts to navigate directly to <paramref name="value"/> (as from clicking a
    /// <see cref="StepsTrigger"/>): a no-op for the current step, navigates when
    /// <see cref="CanChangeStep(int)"/> allows it, otherwise fires
    /// <see cref="OnStepInvalid"/> with the current step.
    /// </summary>
    /// <param name="value">The requested step (1-indexed, clamped).</param>
    public void ChangeStep(int value)
    {
        var target = ClampStep(value);
        var current = CurrentStep();
        if (target == current) return;
        if (CanChangeStep(target)) SetStep(target);
        else OnStepInvalid?.Invoke(current);
    }

    /// <summary>
    /// Advances to the next (non-skipped) step, subject to linear validation of the current
    /// step (a blocked advance fires <see cref="OnStepInvalid"/> with the current step). A
    /// no-op at (or past) the last step.
    /// </summary>
    public void GoToNextStep()
    {
        var current = CurrentStep();
        if (current >= Count) return;
        if (Linear && !StepValid(current))
        {
            OnStepInvalid?.Invoke(current);
            return;
        }

        var next = current + 1;
        while (next < Count && StepSkippable(next)) next++;
        SetStep(next);
    }

    /// <summary>Returns to the previous (non-skipped) step. A no-op at the first step.</summary>
    public void GoToPrevStep()
    {
        var prev = CurrentStep() - 1;
        while (prev > 1 && StepSkippable(prev)) prev--;
        if (prev < 1) return;
        SetStep(prev);
    }

    /// <summary>The number of registered triggers.</summary>
    public int TriggerCount => entries.Count;

    /// <summary>Whether the trigger at <paramref name="index"/> is disabled, for <see cref="RovingFocus.Move(string?, int, int, bool, bool, Func{int, bool}?, bool)"/>.</summary>
    /// <param name="index">The trigger index in build order.</param>
    public bool IsDisabledAt(int index) => index < 0 || index >= entries.Count || entries[index].IsDisabled();

    /// <summary>Records a built trigger (in build order). Called by the trigger while it builds; paired with <see cref="Unregister"/> on cleanup.</summary>
    /// <param name="entry">The trigger to record.</param>
    public void Register(StepsTriggerEntry entry)
    {
        entries.Add(entry);
        registrations.Value = registrations.Peek() + 1;
    }

    /// <summary>Removes a trigger's registration (on cleanup) and forgets it as the tab stop.</summary>
    /// <param name="entry">The trigger to remove.</param>
    public void Unregister(StepsTriggerEntry entry)
    {
        var index = IndexOf(entry.Element);
        if (index < 0) return;
        entries.RemoveAt(index);
        var active = activeIndex.Peek();
        if (active == index) activeIndex.Value = -1;
        else if (active > index) activeIndex.Value = active - 1;
        registrations.Value = registrations.Peek() + 1;
    }

    /// <summary>The build-order index of <paramref name="element"/>, or -1 when it is not registered.</summary>
    /// <param name="element">The trigger's element.</param>
    public int IndexOf(Element element)
    {
        for (var i = 0; i < entries.Count; i++)
        {
            if (ReferenceEquals(entries[i].Element, element)) return i;
        }

        return -1;
    }

    /// <summary>
    /// Whether <paramref name="element"/> is the one tab stop (tracked): the remembered
    /// (focused or arrowed-to) trigger while it is enabled — manual activation keeps the
    /// tab stop with the focus — otherwise the current step's trigger while it is enabled,
    /// otherwise the first enabled trigger, otherwise none. Read inside the trigger's
    /// reactive <c>tabindex</c> binding.
    /// </summary>
    /// <param name="element">The trigger asking.</param>
    public bool IsTabStop(Element element)
    {
        _ = registrations.Value;
        var active = activeIndex.Value;
        var current = CurrentStep();
        StepsTriggerEntry? tabStop = null;
        if (active >= 0 && active < entries.Count && !entries[active].IsDisabled())
        {
            tabStop = entries[active];
        }

        if (tabStop is null)
        {
            for (var i = 0; i < entries.Count; i++)
            {
                if (entries[i].Value == current && !entries[i].IsDisabled())
                {
                    tabStop = entries[i];
                    break;
                }
            }
        }

        if (tabStop is null)
        {
            for (var i = 0; i < entries.Count; i++)
            {
                if (!entries[i].IsDisabled())
                {
                    tabStop = entries[i];
                    break;
                }
            }
        }

        return tabStop is not null && ReferenceEquals(tabStop.Element, element);
    }

    /// <summary>Remembers <paramref name="element"/> as the tab stop (it was focused or clicked).</summary>
    /// <param name="element">The trigger's element.</param>
    public void NoteFocused(Element element)
    {
        var index = IndexOf(element);
        if (index >= 0) activeIndex.Value = index;
    }

    /// <summary>
    /// The roving-key path: moves focus (and the tab stop) from <paramref name="from"/> for
    /// <paramref name="key"/> — ArrowLeft/ArrowRight in a horizontal steps widget,
    /// ArrowUp/ArrowDown in a vertical one, Home/End in both — wrapping around and skipping
    /// disabled triggers, <em>without</em> changing the step (activation is click, Enter or
    /// Space on the native button), as in Kobalte's manual-activation steps.
    /// </summary>
    /// <param name="key">The <c>keydown</c> key.</param>
    /// <param name="from">The trigger the key was pressed on.</param>
    public void MoveFocus(string? key, Element from)
    {
        var to = RovingFocus.Move(key, IndexOf(from), TriggerCount, Vertical, false, IsDisabledAt);
        if (to >= 0)
        {
            activeIndex.Value = to;
            entries[to].Element.Focus();
        }
    }
}

/// <summary>
/// What the parts inside one <see cref="StepsItem"/> share: the steps state, the item's step
/// value and its disabled flag. Internal: callers talk to the parts only, and a part used
/// outside its item throws when it reads this context (modeled on Kobalte's
/// <c>steps-item-context</c>).
/// </summary>
internal sealed class StepsItemState
{
    /// <summary>The context the <see cref="StepsItem"/> provides and its parts read.</summary>
    public static readonly Context<StepsItemState> Context = new("NetWasm.UI.BareComponents.StepsItem");

    /// <summary>Creates the shared state for one step item.</summary>
    /// <param name="group">The enclosing steps' shared state.</param>
    /// <param name="value">The item's step (1-indexed).</param>
    /// <param name="disabled">Whether this item is disabled on its own (reactive).</param>
    public StepsItemState(StepsState group, int value, Prop<bool> disabled)
    {
        Group = group;
        Value = value;
        Disabled = disabled;
    }

    /// <summary>The enclosing steps' shared state.</summary>
    public StepsState Group { get; }

    /// <summary>The item's step (1-indexed).</summary>
    public int Value { get; }

    /// <summary>Whether this item is disabled on its own. Read inside reactive lambdas to follow the item's prop.</summary>
    public Prop<bool> Disabled { get; }
}

/// <summary>
/// The <c>data-*</c> state every step item part publishes: <c>data-state="complete"|"current"|"upcoming"</c>
/// (the item's step against the current step) and <c>data-orientation</c>, plus Kobalte's
/// boolean trio <c>data-complete</c>/<c>data-current</c>/<c>data-incomplete</c> (the last
/// naming Kobalte's "incomplete" for steps after the current one — here "upcoming") and
/// <c>data-disabled</c> while the item is disabled. Placed before the caller's splat, so a
/// caller attribute of the same name wins.
/// </summary>
internal static class StepsData
{
    /// <summary>The item part's state attributes (reactive).</summary>
    /// <param name="item">The enclosing item's shared state.</param>
    public static Content Dataset(StepsItemState item) =>
        Spread(
            Attr("data-state", () => item.Group.StateFor(item.Value)),
            Attr("data-complete", () => item.Group.StateFor(item.Value) == "complete" ? "" : null),
            Attr("data-current", () => item.Group.StateFor(item.Value) == "current" ? "" : null),
            Attr("data-incomplete", () => item.Group.StateFor(item.Value) == "upcoming" ? "" : null),
            DataState.Orientation(() => item.Group.Orientation),
            DataState.Disabled(() => item.Disabled.Value));
}

/// <summary>
/// A sequence of steps a user progresses through (a wizard): a <c>&lt;div&gt;</c> providing the
/// ownable current-step state its parts share (see <see cref="StepsState"/>) and rendering a
/// <see cref="StepsList"/> of <see cref="StepsItem"/>s, one <see cref="StepsContent"/> panel
/// per step, and <see cref="StepsPrev"/>/<see cref="StepsNext"/> navigation around it.
/// Modeled on Kobalte's <c>Steps.Root</c>.
/// </summary>
/// <remarks>
/// <para>
/// Controlled and uncontrolled follow the library's ownable-state convention: <see cref="Step"/>
/// is the caller's signal when given one, otherwise the steps keep their own state seeded
/// from <see cref="DefaultStep"/>; <see cref="OnStepChange"/> reports only changes the user
/// made (trigger clicks, prev/next buttons), never one the caller made by writing the
/// signal, and in controlled mode the caller's signal is never written. Steps are
/// 1-indexed: the current step is presented clamped to <c>[1, <see cref="Count"/>]</c> and
/// navigation is clamped the same way. The triggers keep one tab stop (roving tabindex):
/// the current step's trigger, else the last focused one, else the first enabled; arrow
/// keys (left/right, or up/down when <see cref="Orientation"/> is vertical), Home and End
/// move focus only — activation is click, Enter or Space — matching Kobalte's
/// manual-activation steps.
/// </para>
/// <para>
/// Deviations from Kobalte: the step value is 1-indexed (<see cref="Step"/> here against
/// Kobalte's 0-indexed <c>value</c>) and there is no completed overflow state
/// (<c>value == count</c> in Kobalte, with its <c>CompletedContent</c>,
/// <c>onStepComplete</c> and the root <c>--percent</c> variable) — reaching the last step is
/// the end, and <see cref="StepsNext"/> disables there — so there is no
/// <c>Steps.CompletedContent</c> or <c>Steps.Progress</c> part. <see cref="OnStepInvalid"/>
/// receives the current step number instead of Kobalte's <c>{ step }</c> details object (the
/// library's callbacks carry values), and <see cref="IsStepValid"/>/<see cref="IsStepSkippable"/>
/// receive 1-indexed step numbers. The trigger/content ids derive from <see cref="Id"/> (or a
/// generated id) as <c>&lt;id&gt;-trigger-&lt;step&gt;</c> / <c>&lt;id&gt;-content-&lt;step&gt;</c>;
/// a caller <c>id</c> attribute splatted on the root wins over <see cref="Id"/> (and then no
/// longer matches the derived ids). The list is a native <c>&lt;ol&gt;</c> of plain buttons —
/// Kobalte composes its <c>Tabs</c> (<c>role="tablist"</c>/<c>"tab"</c>, manual activation)
/// for the roving focus, which is implemented here directly instead, since this library's
/// tabs wrapper has no manual activation mode. <see cref="StepsTitle"/> and
/// <see cref="StepsDescription"/> are extensions beyond Kobalte (upstream items carry only
/// trigger/indicator/separator), and <see cref="StepsPrev"/>/<see cref="StepsNext"/> are
/// Kobalte's <c>PrevTrigger</c>/<c>NextTrigger</c> under this library's shorter part names
/// (the Kobalte spellings are kept as alias parts). Item state is published as
/// <c>data-state="complete"|"current"|"upcoming"</c> (and Kobalte's
/// <c>data-complete</c>/<c>data-current</c>/<c>data-incomplete</c> trio alongside). There is
/// no <c>as</c> polymorphism (library-wide v1 decision). A part used outside a
/// <see cref="Steps"/> throws the context error (<c>No value provided for context
/// 'NetWasm.UI.BareComponents.Steps'</c>).
/// </para>
/// </remarks>
public sealed class Steps : Component
{
    /// <summary>
    /// The steps element's id, from which trigger (<c>&lt;id&gt;-trigger-&lt;step&gt;</c>) and
    /// content (<c>&lt;id&gt;-content-&lt;step&gt;</c>) ids derive. Null (the default) generates
    /// one with <c>UseId("steps")</c>; a caller <c>id</c> attribute splatted on the root wins
    /// over it (and then no longer matches the derived ids).
    /// </summary>
    public string? Id { get; set; }

    /// <summary>The controlled current step (1-indexed). When given, the caller owns the signal and writes it back (typically from <see cref="OnStepChange"/>); the component never writes it. Values outside <c>[1, <see cref="Count"/>]</c> present as their nearest bound.</summary>
    public Signal<int>? Step { get; set; }

    /// <summary>The initial step when uncontrolled (<see cref="Step"/> is null). Defaults to step 1; clamped to <c>[1, <see cref="Count"/>]</c> for display.</summary>
    public int DefaultStep { get; set; } = 1;

    /// <summary>Called with the new step (1-indexed, clamped) on user navigation only — never when the caller writes <see cref="Step"/>, and never for a navigation to the current step.</summary>
    /// <remarks>
    /// Deviation from Kobalte's naming: Kobalte calls this <c>onChange</c>; this library's
    /// convention is <c>OnStepChange</c> (see <c>AGENTS.md</c>).
    /// </remarks>
    public Action<int>? OnStepChange { get; set; }

    /// <summary>The total number of steps (the step values run <c>1..Count</c>). Read once at build time (like Kobalte's prop, but not reactive — rebuild the steps to change it).</summary>
    public int Count { get; set; }

    /// <summary>The axis the steps align with: <c>"horizontal"</c> (the default) or <c>"vertical"</c>, published as <c>data-orientation</c> on the root, list, items and triggers and selecting the arrow keys. Any value other than <c>"vertical"</c> counts as horizontal.</summary>
    public string Orientation { get; set; } = "horizontal";

    /// <summary>
    /// Whether the user must complete the steps in order: in linear mode a trigger may only
    /// navigate backwards, or exactly one step forwards while the current step is valid
    /// (see <see cref="IsStepValid"/>); a blocked attempt fires <see cref="OnStepInvalid"/>
    /// and <see cref="StepsNext"/> refuses to advance past an invalid step. Defaults to
    /// false (every step is directly reachable). Read once at build time.
    /// </summary>
    public bool Linear { get; set; }

    /// <summary>Returns whether the step at the given 1-indexed position is valid, used to gate forward navigation when <see cref="Linear"/> is true. Null (the default) means every step is valid.</summary>
    public Func<int, bool>? IsStepValid { get; set; }

    /// <summary>Returns whether the step at the given 1-indexed position should be skipped over by <see cref="StepsNext"/>/<see cref="StepsPrev"/> navigation. Null (the default) means no step is skipped.</summary>
    public Func<int, bool>? IsStepSkippable { get; set; }

    /// <summary>Called with the current step (1-indexed) when navigation is blocked by an invalid step in <see cref="Linear"/> mode — Kobalte passes a <c>{ step }</c> details object; this library's callbacks carry the value itself.</summary>
    public Action<int>? OnStepInvalid { get; set; }

    /// <summary>The steps' parts: a <see cref="StepsList"/> of items, the <see cref="StepsContent"/> panels and the prev/next buttons, in any order.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var orientation = Orientation == "vertical" ? "vertical" : "horizontal";
        var explicitId = Id;
        var rootId = string.IsNullOrEmpty(explicitId) ? UseId("steps") : explicitId!;
        var state = new StepsState(
            new Controllable<int>(Step, DefaultStep),
            OnStepChange,
            Count,
            orientation,
            Linear,
            IsStepValid,
            IsStepSkippable,
            OnStepInvalid,
            rootId);
        Provide(StepsState.Context, state);
        return Div(
            Id(rootId),
            Part.Slot("steps"),
            DataState.Orientation(orientation),
            Splat(Attributes),
            ChildContent is null ? Spread() : ChildContent);
    }
}

/// <summary>
/// The ordered list of steps (Kobalte's <c>Steps.List</c>): a native <c>&lt;ol&gt;</c>
/// publishing <c>data-orientation</c>. Must be used inside a <see cref="Steps"/> (using it
/// outside throws the context error).
/// </summary>
/// <remarks>
/// Deviation from Kobalte: upstream's list wraps <c>Tabs.List</c> (a
/// <c>role="tablist"</c> element with <c>aria-orientation</c>); here it is a plain
/// <c>&lt;ol&gt;</c> and the triggers are plain buttons (see <see cref="Steps"/>), so no
/// tablist role is published — the roving focus the tabs plumbing provided is implemented by
/// the triggers directly.
/// </remarks>
public sealed class StepsList : Component
{
    /// <summary>The list's step items.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var state = Use(StepsState.Context);
        return Ol(
            Part.Slot("steps-list"),
            DataState.Orientation(() => state.Orientation),
            Splat(Attributes),
            ChildContent is null ? Spread() : ChildContent);
    }
}

/// <summary>
/// The container for a single step (Kobalte's <c>Steps.Item</c>): an <c>&lt;li&gt;</c> with the
/// step's <see cref="Value"/> published as <c>data-slot-value</c>, the step state
/// (<c>data-state="complete"|"current"|"upcoming"</c> plus Kobalte's
/// <c>data-complete</c>/<c>data-current</c>/<c>data-incomplete</c> trio),
/// <c>data-orientation</c> and <c>data-disabled</c> while disabled, providing the item
/// context its parts read. Must be used inside a <see cref="Steps"/> (using it outside
/// throws the context error).
/// </summary>
/// <remarks>
/// Deviation from Kobalte: the step is <see cref="Value"/>, 1-indexed, where upstream's
/// <c>index</c> is 0-indexed.
/// </remarks>
public sealed class StepsItem : Component
{
    /// <summary>The item's step (1-indexed). Defaults to 1, so every item should set it explicitly.</summary>
    public int Value { get; set; } = 1;

    /// <summary>Whether this step is disabled (in addition to any gating from the root's linear mode). Publishes <c>data-disabled</c> on the item and its parts, disables its trigger, removes it from the tab stop and the arrow-key movement, and blocks its trigger's navigation.</summary>
    public Prop<bool> Disabled { get; set; } = false;

    /// <summary>The item's parts: typically a <see cref="StepsTrigger"/> (with indicator/title/description) and a <see cref="StepsSeparator"/>.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var group = Use(StepsState.Context);
        var value = Value;
        var state = new StepsItemState(group, value, Disabled);
        Provide(StepsItemState.Context, state);
        return Li(
            Part.Slot("steps-item", Forms.TextFieldState.FormatInt(value)),
            StepsData.Dataset(state),
            Splat(Attributes),
            ChildContent is null ? Spread() : ChildContent);
    }
}

/// <summary>
/// The button that navigates directly to its step (Kobalte's <c>Steps.Trigger</c>): a native
/// <c>&lt;button type="button"&gt;</c> with the roving <c>tabindex</c> (the current step's
/// trigger is the tab stop), <c>aria-current="step"</c> while current, and
/// <c>aria-controls</c> at its <see cref="StepsContent"/> only while current — the only
/// step whose panel is mounted by default, so a non-current trigger never references an id
/// that is not in the DOM (a force-mounted non-current panel is likewise not referenced
/// until its step becomes current) — plus the item's state dataset, and click navigation
/// through the root's gated change path (linear mode applies). Arrow keys, Home and End move
/// focus only; Enter/Space activate natively. Must be used inside a <see cref="StepsItem"/>
/// (using it outside throws that context's error).
/// </summary>
public sealed class StepsTrigger : Component
{
    /// <summary>The trigger's content, typically a <see cref="StepsIndicator"/>, <see cref="StepsTitle"/> and <see cref="StepsDescription"/>.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var item = Use(StepsItemState.Context);
        var group = item.Group;
        var value = item.Value;
        Element button = null!;
        button = Html.Button(
            Attr("type", "button"),
            Id(group.TriggerId(value)),
            Part.Slot("steps-trigger"),
            Attr("aria-controls", () => group.IsCurrent(value) ? group.ContentId(value) : null),
            Attr("aria-current", () => group.IsCurrent(value) ? "step" : null),
            StepsData.Dataset(item),
            Attr("disabled", () => item.Disabled.Value ? "" : null),
            Attr("tabindex", () => group.IsTabStop(button) ? "0" : "-1"),
            Splat(Attributes),
            OnClick(() =>
            {
                if (item.Disabled.Value) return;
                group.NoteFocused(button);
                group.ChangeStep(value);
            }),
            On("focusin", () => group.NoteFocused(button)),
            OnKeyDown(e => group.MoveFocus(e.Key, button)),
            ChildContent is null ? Spread() : ChildContent);
        var entry = new StepsTriggerEntry(button, value, () => item.Disabled.Value);
        group.Register(entry);
        OnCleanup(() => group.Unregister(entry));
        return button;
    }
}

/// <summary>
/// The visual marker for a step's status (Kobalte's <c>Steps.Indicator</c>): a
/// <c>&lt;span&gt;</c> publishing the item's state dataset, showing the step number by
/// default or the caller's content (a checkmark, an icon, …). Must be used inside a
/// <see cref="StepsItem"/> (using it outside throws that context's error).
/// </summary>
/// <remarks>
/// Deviation from Kobalte: upstream renders only the caller's children (no default); here
/// the step number is the default content, so a bare indicator still reads as a stepper.
/// </remarks>
public sealed class StepsIndicator : Component
{
    /// <summary>The indicator's content. Null shows the item's step number.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var item = Use(StepsItemState.Context);
        return Span(
            Part.Slot("steps-indicator"),
            StepsData.Dataset(item),
            Splat(Attributes),
            ChildContent is null ? Text(Forms.TextFieldState.FormatInt(item.Value)) : ChildContent);
    }
}

/// <summary>
/// The step's title: a <c>&lt;span&gt;</c> publishing the item's state dataset, typically
/// inside the <see cref="StepsTrigger"/> next to the indicator. An extension beyond
/// Kobalte (upstream items carry no title part). Must be used inside a
/// <see cref="StepsItem"/> (using it outside throws that context's error).
/// </summary>
public sealed class StepsTitle : Component
{
    /// <summary>The title's text/content.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var item = Use(StepsItemState.Context);
        return Span(
            Part.Slot("steps-title"),
            StepsData.Dataset(item),
            Splat(Attributes),
            ChildContent is null ? Spread() : ChildContent);
    }
}

/// <summary>
/// The step's description: a <c>&lt;span&gt;</c> publishing the item's state dataset,
/// typically inside the <see cref="StepsTrigger"/> under the title. An extension beyond
/// Kobalte (upstream items carry no description part). Must be used inside a
/// <see cref="StepsItem"/> (using it outside throws that context's error).
/// </summary>
public sealed class StepsDescription : Component
{
    /// <summary>The description's text/content.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var item = Use(StepsItemState.Context);
        return Span(
            Part.Slot("steps-description"),
            StepsData.Dataset(item),
            Splat(Attributes),
            ChildContent is null ? Spread() : ChildContent);
    }
}

/// <summary>
/// A purely visual divider between two steps (Kobalte's <c>Steps.Separator</c>): a
/// <c>&lt;div aria-hidden="true"&gt;</c> publishing the item's state dataset (reflecting the
/// step it follows), typically hidden visually after the last item via consumer CSS. Must be
/// used inside a <see cref="StepsItem"/> (using it outside throws that context's error).
/// </summary>
public sealed class StepsSeparator : Component
{
    /// <summary>The separator's content (typically empty — consumer CSS draws the line).</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var item = Use(StepsItemState.Context);
        return Div(
            Attr("aria-hidden", "true"),
            Part.Slot("steps-separator"),
            StepsData.Dataset(item),
            Splat(Attributes),
            ChildContent is null ? Spread() : ChildContent);
    }
}

/// <summary>
/// The panel for one step (Kobalte's <c>Steps.Content</c>): a <c>&lt;div&gt;</c> labelled by
/// its step's trigger (<c>aria-labelledby</c>), mounted only while its step is the current
/// one (or while <see cref="ForceMount"/> is set, with <c>data-current</c> absent) and
/// publishing <c>data-current=""</c> while current. Must be used inside a
/// <see cref="Steps"/> (using it outside throws the context error).
/// </summary>
/// <remarks>
/// <para>
/// Deviation from Kobalte: the step is <see cref="Value"/>, 1-indexed, where upstream's
/// <c>index</c> is 0-indexed. A component builds exactly one root node, so the panel sits in
/// a bare wrapper <c>&lt;span&gt;</span> (no slot, no attributes of its own) that is always
/// present; the panel appears and leaves with the step, and the caller's attributes land on
/// the panel while it is mounted. Like upstream, the swap is synchronous (no exit hold), and
/// no <c>role="tabpanel"</c> is published (upstream's content has none either — the triggers
/// are plain buttons here, not tabs).
/// </para>
/// </remarks>
public sealed class StepsContent : Component
{
    /// <summary>The step this panel belongs to (1-indexed). Defaults to 1.</summary>
    public int Value { get; set; } = 1;

    /// <summary>Whether to render the panel even while its step is not current (for exit animations or always-mounted state).</summary>
    public bool ForceMount { get; set; }

    /// <summary>The panel's content.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var group = Use(StepsState.Context);
        var value = Value;
        var forceMount = ForceMount;
        return Span(
            When(
                () => forceMount || group.IsCurrent(value),
                () => Div(
                    Id(group.ContentId(value)),
                    Part.Slot("steps-content"),
                    Attr("aria-labelledby", group.TriggerId(value)),
                    Attr("data-current", () => group.IsCurrent(value) ? "" : null),
                    Splat(Attributes),
                    ChildContent is null ? Spread() : ChildContent)));
    }
}

/// <summary>
/// A button that returns to the previous (non-skipped) step: a native
/// <c>&lt;button type="button"&gt;</c>, disabled (with <c>data-disabled</c>) at the first
/// step. Without content it shows "Previous". Must be used inside a <see cref="Steps"/>
/// (using it outside throws the context error). Kobalte's <c>Steps.PrevTrigger</c> under
/// this library's shorter part name — <see cref="StepsPrevTrigger"/> is the same part under
/// Kobalte's spelling.
/// </summary>
public sealed class StepsPrev : Component
{
    /// <summary>The button's content. Null shows "Previous".</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var group = Use(StepsState.Context);
        return Html.Button(
            Attr("type", "button"),
            Part.Slot("steps-prev"),
            Attr("disabled", () => group.HasPrevStep() ? null : ""),
            DataState.Disabled(() => !group.HasPrevStep()),
            Splat(Attributes),
            OnClick(() => group.GoToPrevStep()),
            ChildContent is null ? Text(I18n.Translate(I18nKeys.StepsPrevious, "Previous")) : ChildContent);
    }
}

/// <summary>
/// A button that advances to the next (non-skipped) step: a native
/// <c>&lt;button type="button"&gt;</c>, disabled (with <c>data-disabled</c>) at the last
/// step; in linear mode a click while the current step is invalid is blocked and fires
/// <see cref="Steps.OnStepInvalid"/>. Without content it shows "Next". Must be used inside
/// a <see cref="Steps"/> (using it outside throws the context error). Kobalte's
/// <c>Steps.NextTrigger</c> under this library's shorter part name —
/// <see cref="StepsNextTrigger"/> is the same part under Kobalte's spelling.
/// </summary>
public sealed class StepsNext : Component
{
    /// <summary>The button's content. Null shows "Next".</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var group = Use(StepsState.Context);
        return Html.Button(
            Attr("type", "button"),
            Part.Slot("steps-next"),
            Attr("disabled", () => group.HasNextStep() ? null : ""),
            DataState.Disabled(() => !group.HasNextStep()),
            Splat(Attributes),
            OnClick(() => group.GoToNextStep()),
            ChildContent is null ? Text(I18n.Translate(I18nKeys.StepsNext, "Next")) : ChildContent);
    }
}

/// <summary>
/// Kobalte's name for <see cref="StepsPrev"/> (its <c>Steps.PrevTrigger</c>): this part
/// under <c>data-slot="steps-prev-trigger"</c>. Prefer <see cref="StepsPrev"/>; this alias
/// exists for callers porting Kobalte markup literally. Must be used inside a
/// <see cref="Steps"/> (using it outside throws the context error).
/// </summary>
public sealed class StepsPrevTrigger : Component
{
    /// <summary>The button's content. Null shows "Previous".</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build() =>
        new StepsPrev
        {
            ChildContent = ChildContent,
            Attributes = Part.WithSlot("steps-prev-trigger", Attributes),
        }.Render();
}

/// <summary>
/// Kobalte's name for <see cref="StepsNext"/> (its <c>Steps.NextTrigger</c>): this part
/// under <c>data-slot="steps-next-trigger"</c>. Prefer <see cref="StepsNext"/>; this alias
/// exists for callers porting Kobalte markup literally. Must be used inside a
/// <see cref="Steps"/> (using it outside throws the context error).
/// </summary>
public sealed class StepsNextTrigger : Component
{
    /// <summary>The button's content. Null shows "Next".</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build() =>
        new StepsNext
        {
            ChildContent = ChildContent,
            Attributes = Part.WithSlot("steps-next-trigger", Attributes),
        }.Render();
}
