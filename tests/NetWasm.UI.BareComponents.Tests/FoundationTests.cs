using NetWasm.UI;
using NetWasm.UI.BareComponents.Internal;
using NetWasm.UI.Reactive;
using NetWasm.UI.Testing;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents.Tests;

/// <summary>
/// Covers the Phase 0 foundations: <see cref="Controllable{T}"/> (controlled/uncontrolled and
/// the user-change callback), <see cref="DataState"/> (the shared <c>data-*</c> vocabulary),
/// <see cref="Part"/> (the <c>data-slot</c> marker), <see cref="Presence"/> (show/hide with
/// exit animation) and the <see cref="TestKit"/> helpers themselves.
/// </summary>
public class FoundationTests
{
    // ---- Controllable ----

    [Fact]
    public void Controlled_uses_the_callers_signal()
    {
        var signal = new Signal<bool>(true);
        var controllable = new Controllable<bool>(signal, defaultValue: false);

        Assert.Same(signal, controllable.Signal);
        Assert.True(controllable.Value);
    }

    [Fact]
    public void Uncontrolled_is_seeded_with_the_default()
    {
        var controllable = new Controllable<string>(null, "idle");

        Assert.NotNull(controllable.Signal);
        Assert.Equal("idle", controllable.Value);
    }

    [Fact]
    public void Value_writes_through_to_the_signal_without_a_callback()
    {
        var signal = new Signal<int>(1);
        var controllable = new Controllable<int>(signal, defaultValue: 0);

        controllable.Value = 5;

        Assert.Equal(5, signal.Value);
    }

    [Fact]
    public void Set_writes_the_signal_then_invokes_the_callback()
    {
        var controllable = new Controllable<string>(null, "a");
        string? callbackValue = null;
        string? valueInsideCallback = null;

        controllable.Set("b", v =>
        {
            callbackValue = v;
            valueInsideCallback = controllable.Value;
        });

        Assert.Equal("b", controllable.Value);
        Assert.Equal("b", callbackValue);
        Assert.Equal("b", valueInsideCallback);

        // The user-change path tolerates a missing callback.
        controllable.Set("c", null);
        Assert.Equal("c", controllable.Value);
    }

    [Fact]
    public void Set_in_controlled_mode_does_not_write_the_callers_signal_but_fires_the_callback_once()
    {
        var signal = new Signal<bool>(false);
        var controllable = new Controllable<bool>(signal, defaultValue: true);
        var calls = 0;
        var callbackValue = false;

        Assert.True(controllable.IsControlled);

        controllable.Set(true, v =>
        {
            calls++;
            callbackValue = v;
        });

        // The caller owns the signal: Set leaves it alone and only notifies.
        Assert.False(signal.Value);
        Assert.False(controllable.Value);
        Assert.Equal(1, calls);
        Assert.True(callbackValue);
    }

    [Fact]
    public void Set_with_an_unchanged_value_fires_no_callback()
    {
        var controlledSignal = new Signal<string>("same");
        var controlled = new Controllable<string>(controlledSignal, "other");
        var uncontrolled = new Controllable<string>(null, "same");
        var calls = 0;

        controlled.Set("same", _ => calls++);
        uncontrolled.Set("same", _ => calls++);

        Assert.Equal(0, calls);
        Assert.Equal("same", controlledSignal.Value);
        Assert.Equal("same", uncontrolled.Value);
    }

    [Fact]
    public void Set_in_uncontrolled_mode_writes_the_signal_before_the_callback()
    {
        var controllable = new Controllable<int>(null, 1);
        var calls = 0;
        var valueInsideCallback = 0;

        Assert.False(controllable.IsControlled);

        controllable.Set(2, v =>
        {
            calls++;
            Assert.Equal(2, v);
            valueInsideCallback = controllable.Value;
        });

        Assert.Equal(1, calls);
        Assert.Equal(2, valueInsideCallback);
        Assert.Equal(2, controllable.Signal.Value);
    }

    // ---- DataState + Part ----

    [Fact]
    public void DataState_publishes_open_and_the_expanded_pair_reactively()
    {
        var probe = new Probe();
        using var r = TestRenderer.Render(probe);
        var el = r.Find("#reactive");

        Assert.Equal("closed", el.GetAttribute("data-state"));
        Assert.False(el.HasAttribute("data-expanded"));
        Assert.True(el.HasAttribute("data-closed"));

        probe.Open.Value = true;

        Assert.Equal("open", el.GetAttribute("data-state"));
        Assert.True(el.HasAttribute("data-expanded"));
        Assert.False(el.HasAttribute("data-closed"));
    }

    [Fact]
    public void DataState_publishes_the_checked_triple_reactively()
    {
        var probe = new Probe();
        using var r = TestRenderer.Render(probe);
        var el = r.Find("#reactive");

        Assert.False(el.HasAttribute("data-checked"));
        Assert.False(el.HasAttribute("data-indeterminate"));
        Assert.True(el.HasAttribute("data-unchecked"));

        probe.CheckedState.Value = true;

        Assert.True(el.HasAttribute("data-checked"));
        Assert.False(el.HasAttribute("data-indeterminate"));
        Assert.False(el.HasAttribute("data-unchecked"));

        probe.CheckedState.Value = null;

        Assert.False(el.HasAttribute("data-checked"));
        Assert.True(el.HasAttribute("data-indeterminate"));
        Assert.False(el.HasAttribute("data-unchecked"));
    }

    [Fact]
    public void DataState_omits_disabled_and_highlighted_when_false_and_publishes_orientation()
    {
        var probe = new Probe();
        using var r = TestRenderer.Render(probe);
        var el = r.Find("#reactive");

        Assert.False(el.HasAttribute("data-disabled"));
        Assert.False(el.HasAttribute("data-highlighted"));
        Assert.Equal("vertical", el.GetAttribute("data-orientation"));

        probe.OrientationState.Value = "horizontal";
        Assert.Equal("horizontal", el.GetAttribute("data-orientation"));

        probe.DisabledState.Value = true;
        probe.HighlightedState.Value = true;

        Assert.Equal("", el.GetAttribute("data-disabled"));
        Assert.Equal("", el.GetAttribute("data-highlighted"));

        probe.DisabledState.Value = false;
        probe.HighlightedState.Value = false;

        Assert.False(el.HasAttribute("data-disabled"));
        Assert.False(el.HasAttribute("data-highlighted"));
    }

    [Fact]
    public void DataState_bool_overloads_render_the_same_attributes()
    {
        using var r = TestRenderer.Render(new Probe());
        var el = r.Find("#static");

        Assert.Equal("open", el.GetAttribute("data-state"));
        Assert.False(el.HasAttribute("data-expanded"));
        Assert.True(el.HasAttribute("data-closed"));
        Assert.True(el.HasAttribute("data-checked"));
        Assert.False(el.HasAttribute("data-indeterminate"));
        Assert.False(el.HasAttribute("data-unchecked"));
        Assert.True(el.HasAttribute("data-disabled"));
        Assert.False(el.HasAttribute("data-highlighted"));
        Assert.Equal("horizontal", el.GetAttribute("data-orientation"));
    }

    [Fact]
    public void Part_marks_the_slot_and_its_value()
    {
        using var r = TestRenderer.Render(new Probe());

        Assert.Equal("probe", r.Find("#reactive").GetAttribute("data-slot"));

        var staticEl = r.Find("#static");
        Assert.Equal("probe-static", staticEl.GetAttribute("data-slot"));
        Assert.Equal("answer", staticEl.GetAttribute("data-slot-value"));
    }

    // ---- Presence ----

    [Fact]
    public void Presence_shows_and_hides_content()
    {
        var probe = new PresenceProbe();
        using var r = TestRenderer.Render(probe);

        Assert.Equal("hello", r.Find("#panel").Text);

        probe.Shown.Value = false;

        Assert.Throws<InvalidOperationException>(() => r.Find("#panel"));
        Assert.DoesNotContain("hello", r.Html);

        probe.Shown.Value = true;

        Assert.Equal("hello", r.Find("#panel").Text);
    }

    // ---- TestKit ----

    [Fact]
    public void TestKit_keys_pointer_and_focus_helpers_drive_events()
    {
        var probe = new KeyProbe();
        using var r = TestRenderer.Render(probe);
        var el = r.Find("#target");

        TestKit.ArrowDown(r, el);
        Assert.Equal("ArrowDown", probe.LastKey);

        TestKit.ArrowUp(r, el);
        Assert.Equal("ArrowUp", probe.LastKey);

        TestKit.Enter(r, el);
        Assert.Equal("Enter", probe.LastKey);

        TestKit.Space(r, el);
        Assert.Equal(" ", probe.LastKey);

        TestKit.Escape(r, el);
        Assert.Equal("Escape", probe.LastKey);

        TestKit.Tab(r, el);
        Assert.Equal("Tab", probe.LastKey);

        TestKit.Press(r, el, "Home", EventModifiers.Ctrl);
        Assert.Equal("Home", probe.LastKey);

        TestKit.PointerDown(r, el);
        Assert.Equal("pointerdown:mouse", probe.LastPointer);

        TestKit.PointerEnter(r, el, "touch");
        Assert.Equal("pointerenter:touch", probe.LastPointer);

        TestKit.PointerLeave(r, el);
        Assert.Equal("pointerleave:mouse", probe.LastPointer);

        r.Focus(el);
        TestKit.AssertFocused(r, el);
    }

    [Fact]
    public void TestKit_ClickOutside_reaches_document_listeners_as_outside()
    {
        var probe = new OutsideProbe();
        using var r = TestRenderer.Render(probe);

        // A press inside the panel is not an outside press.
        TestKit.PointerDown(r, r.Find("#panel"));
        Assert.False(probe.OutsidePointerDown);
        Assert.False(probe.OutsideClick);

        TestKit.ClickOutside(r);

        Assert.True(probe.OutsidePointerDown);
        Assert.True(probe.OutsideClick);
    }

    // ---- Test components ----

    /// <summary>One reactive element carrying every <see cref="DataState"/> helper, plus a static-overload element.</summary>
    private sealed class Probe : Component
    {
        public readonly Signal<bool> Open = new(false);
        public readonly Signal<bool?> CheckedState = new(false);
        public readonly Signal<bool> DisabledState = new(false);
        public readonly Signal<bool> HighlightedState = new(false);
        public readonly Signal<string> OrientationState = new("vertical");

        protected override Node Build() => Div(
            Div(
                Attr("id", "reactive"),
                DataState.State(() => Open.Value),
                DataState.Expanded(() => Open.Value),
                DataState.Checked(() => CheckedState.Value),
                DataState.Disabled(() => DisabledState.Value),
                DataState.Highlighted(() => HighlightedState.Value),
                DataState.Orientation(() => OrientationState.Value),
                Part.Slot("probe")),
            Span(
                Attr("id", "static"),
                DataState.State(true),
                DataState.Expanded(false),
                DataState.Checked(true),
                DataState.Disabled(true),
                DataState.Highlighted(false),
                DataState.Orientation("horizontal"),
                Part.Slot("probe-static", "answer")));
    }

    /// <summary>Shows a panel through <see cref="Presence"/> while <see cref="Shown"/> is true.</summary>
    private sealed class PresenceProbe : Component
    {
        public readonly Signal<bool> Shown = new(true);

        protected override Node Build() => Div(
            Presence.Show(() => Shown.Value, () => P(Attr("id", "panel"), "hello")));
    }

    /// <summary>Records the last key and pointer event dispatched to its button.</summary>
    private sealed class KeyProbe : Component
    {
        public string? LastKey;
        public string? LastPointer;

        protected override Node Build() => Button(
            Attr("id", "target"),
            OnKeyDown(e => LastKey = e.Key),
            On("pointerdown", Record),
            On("pointerenter", Record),
            On("pointerleave", Record),
            "target");

        private void Record(DomEvent e) => LastPointer = e.Type + ":" + e.PointerType;
    }

    /// <summary>Records document pointer/click presses that land outside its panel.</summary>
    private sealed class OutsideProbe : Component
    {
        public bool OutsidePointerDown;
        public bool OutsideClick;

        protected override Node Build()
        {
            var panel = Div(Attr("id", "panel"), "panel");
            OnDocument("pointerdown", e => { if (!e.Inside) OutsidePointerDown = true; }, within: panel);
            OnDocument("click", e => { if (!e.Inside) OutsideClick = true; }, within: panel);
            return Div(panel);
        }
    }
}
