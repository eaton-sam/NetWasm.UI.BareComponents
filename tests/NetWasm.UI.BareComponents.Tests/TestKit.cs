using NetWasm.UI;
using NetWasm.UI.Testing;

namespace NetWasm.UI.BareComponents.Tests;

/// <summary>
/// Small keyboard, pointer and focus helpers on top of <see cref="TestRenderer"/>, so component
/// tests read as the user's actions ("arrow down", "click outside") instead of raw event
/// plumbing. Key names are <c>KeyboardEvent.key</c> values; note <see cref="Space"/> sends a
/// single space character, which is what handlers compare against.
/// </summary>
internal static class TestKit
{
    /// <summary>Dispatches <c>keydown</c> for <paramref name="key"/> on <paramref name="el"/>.</summary>
    public static void Press(TestRenderer r, TestElement el, string key, EventModifiers modifiers = default) =>
        r.KeyDown(el, key, modifiers);

    /// <summary>Presses <c>ArrowDown</c> on <paramref name="el"/>.</summary>
    public static void ArrowDown(TestRenderer r, TestElement el, EventModifiers modifiers = default) =>
        Press(r, el, "ArrowDown", modifiers);

    /// <summary>Presses <c>ArrowUp</c> on <paramref name="el"/>.</summary>
    public static void ArrowUp(TestRenderer r, TestElement el, EventModifiers modifiers = default) =>
        Press(r, el, "ArrowUp", modifiers);

    /// <summary>Presses <c>Home</c> on <paramref name="el"/>.</summary>
    public static void Home(TestRenderer r, TestElement el, EventModifiers modifiers = default) =>
        Press(r, el, "Home", modifiers);

    /// <summary>Presses <c>End</c> on <paramref name="el"/>.</summary>
    public static void End(TestRenderer r, TestElement el, EventModifiers modifiers = default) =>
        Press(r, el, "End", modifiers);

    /// <summary>Presses <c>Enter</c> on <paramref name="el"/>.</summary>
    public static void Enter(TestRenderer r, TestElement el, EventModifiers modifiers = default) =>
        Press(r, el, "Enter", modifiers);

    /// <summary>Presses the space key on <paramref name="el"/> (sent as <c>" "</c>, the <c>KeyboardEvent.key</c> value).</summary>
    public static void Space(TestRenderer r, TestElement el, EventModifiers modifiers = default) =>
        Press(r, el, " ", modifiers);

    /// <summary>Presses <c>Escape</c> on <paramref name="el"/>.</summary>
    public static void Escape(TestRenderer r, TestElement el, EventModifiers modifiers = default) =>
        Press(r, el, "Escape", modifiers);

    /// <summary>Presses <c>Tab</c> on <paramref name="el"/>.</summary>
    public static void Tab(TestRenderer r, TestElement el, EventModifiers modifiers = default) =>
        Press(r, el, "Tab", modifiers);

    /// <summary>Dispatches <c>pointerdown</c> on <paramref name="el"/> (a mouse press by default).</summary>
    public static void PointerDown(TestRenderer r, TestElement el, string pointerType = "mouse") =>
        r.Dispatch(el, new DomEvent("pointerdown") { PointerType = pointerType });

    /// <summary>Dispatches a primary-button <c>pointerdown</c> at (<paramref name="clientX"/>, <paramref name="clientY"/>) on <paramref name="el"/> (a mouse press by default), for swipe gestures.</summary>
    public static void PointerDownAt(TestRenderer r, TestElement el, int clientX, int clientY, string pointerType = "mouse") =>
        r.Dispatch(el, new DomEvent("pointerdown", clientX: clientX, clientY: clientY) { PointerType = pointerType });

    /// <summary>Dispatches a <c>pointermove</c> to (<paramref name="clientX"/>, <paramref name="clientY"/>) on <paramref name="el"/> (bubbling to window listeners, as a real move does).</summary>
    public static void PointerMove(TestRenderer r, TestElement el, int clientX, int clientY, string pointerType = "mouse") =>
        r.Dispatch(el, new DomEvent("pointermove", clientX: clientX, clientY: clientY) { PointerType = pointerType });

    /// <summary>Dispatches a <c>pointerup</c> at (<paramref name="clientX"/>, <paramref name="clientY"/>) on <paramref name="el"/>.</summary>
    public static void PointerUp(TestRenderer r, TestElement el, int clientX, int clientY, string pointerType = "mouse") =>
        r.Dispatch(el, new DomEvent("pointerup", clientX: clientX, clientY: clientY) { PointerType = pointerType });

    /// <summary>Dispatches a <c>pointercancel</c> at (<paramref name="clientX"/>, <paramref name="clientY"/>) on <paramref name="el"/>.</summary>
    public static void PointerCancel(TestRenderer r, TestElement el, int clientX, int clientY, string pointerType = "mouse") =>
        r.Dispatch(el, new DomEvent("pointercancel", clientX: clientX, clientY: clientY) { PointerType = pointerType });

    /// <summary>Dispatches <c>pointerenter</c> on <paramref name="el"/> (a mouse press by default).</summary>
    public static void PointerEnter(TestRenderer r, TestElement el, string pointerType = "mouse") =>
        r.Dispatch(el, new DomEvent("pointerenter") { PointerType = pointerType });

    /// <summary>Dispatches <c>pointerleave</c> on <paramref name="el"/> (a mouse press by default).</summary>
    public static void PointerLeave(TestRenderer r, TestElement el, string pointerType = "mouse") =>
        r.Dispatch(el, new DomEvent("pointerleave") { PointerType = pointerType });

    /// <summary>
    /// Simulates a press outside any component: a mouse <c>pointerdown</c> then <c>click</c>
    /// targeted at the document itself, because dismiss handlers listen for either. Document
    /// listeners registered with <c>within</c> see <c>Inside == false</c>, as for a real
    /// outside press (see <see cref="TestRenderer.DispatchDocument"/>).
    /// </summary>
    public static void ClickOutside(TestRenderer r)
    {
        r.DispatchDocument(new DomEvent("pointerdown") { PointerType = "mouse" });
        r.DispatchDocument(new DomEvent("click"));
    }

    /// <summary>Asserts that <paramref name="el"/> currently has focus (<see cref="TestRenderer.Focused"/>).</summary>
    public static void AssertFocused(TestRenderer r, TestElement el) =>
        Assert.Equal(el, r.Focused);
}
