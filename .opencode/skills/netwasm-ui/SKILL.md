---
name: NetWasm.UI
description: Build browser apps, components and component libraries with NetWasm.UI, a signal-driven C# UI framework compiled ahead-of-time to WebAssembly with NetWasm. Use when writing or changing .nwui templates, NetWasm.UI components, signals, forms, routing, services or Resource/Suspense code, or when a project references the NwUi packages.
---

# NetWasm.UI

NetWasm.UI is a reflection-free C# UI framework for the browser. It is inspired by Solid and
Svelte, not Blazor. A component builds its DOM **once**, and fine-grained signals patch only the
nodes that changed. There is no virtual DOM and no re-render. Apps are compiled ahead-of-time to
WebAssembly by the NetWasm SDK (`net10.0-netwasm`).

Full documentation: https://matengo.github.io/NetWasm.UI/llms-full.txt (one file), or the
guides in https://github.com/matengo/NetWasm.UI/tree/main/docs. The `netwasm-ui` reference in
`opencode.json` points at the upstream repository; read the relevant guide there before using an
API this skill does not show.

## Project setup

```shell
dotnet new install NwUi.Templates
dotnet new netwasm-ui -o MyApp          # app: router, a C# component, .nwui pages, CSS
dotnet new netwasm-ui-hosted -o MyApp   # client + ASP.NET Core server + shared library (.NET 11)
                                        # --ssr: server rendering; --server netwasm: wasi:http server
dotnet new netwasm-ui-lib -o MyUi       # headless component library with tests
cd MyApp
dotnet nwui-dev                         # http://localhost:8765, rebuilds and reloads on save
```

- Package IDs start with `NwUi`; namespaces are `NetWasm.UI.*`. An app references
  `NwUi.Browser`, which brings in `NwUi` (core, forms, router and the `.nwui` generator). A
  component library references `NwUi` directly, and `NwUi.Primitives` for the headless
  components that already ship with the framework.
- The NetWasm SDK is pinned in `global.json` (`msbuild-sdks`). The project uses
  `<Project Sdk="NetWasm.Sdk">` and `<TargetFramework>net10.0-netwasm</TargetFramework>`.
- Use `dotnet nwui-dev`, not `dotnet run`: only the dev server falls back to `index.html` for
  deep links. There is no hot reload; a rebuild and reload takes about 3 s.
- `System.Text.Json`, `HttpClient` and LINQ are in the box. Do not add `NetWasm.System.*`
  packages.
- A component library usually targets `netstandard2.1` so the same build runs in the browser and
  in `net10.0` tests; an app or `net10.0-netwasm`-only library puts its components in the test
  project instead (`.nwui` files compile there as well).

## The core model

- `Build()` (or a template's markup) runs **exactly once**, untracked. Reading `signal.Value`
  there, or in `OnInit`, is a snapshot that never updates.
- Only code inside a reactive lambda updates: `Text(() => …)`, `Class(() => …)`, `When(…)`,
  `Each(…)`, `@expr` in a template, or an `Effect`.
- Writing a signal re-runs exactly the lambdas that read it. A write of an equal value notifies
  nobody. A list mutated in place is not seen: assign a new list or call `signal.Touch()`.

## `.nwui` templates

`Foo.nwui` becomes `public partial class Foo : Component` in `RootNamespace` plus the folder
path. HTML with Razor-style `@`:

```razor
<section>
    <h2>@Title</h2>
    <p>Count: <strong>@Count</strong> · doubled: @doubled</p>
    <button @onclick="() => Count++">+1</button>
    <button disabled="@(Count == 0)" @onclick="Reset">Reset</button>
    @if (Count >= 10) {
        <p class="hint">That's a lot of clicks!</p>
    }
    <ul>
        @foreach (var todo in todos) {
            <li @key="todo.Id">@todo.Text</li>
        }
    </ul>
</section>

@prop string Title = "Counter";

@code {
    [Reactive] private partial int Count { get; set; }
    private readonly Signal<IReadOnlyList<Todo>> todos = new(new Todo[0]);
    private Computed<int> doubled = null!;

    partial void OnInit() => doubled = new Computed<int>(() => Count * 2);

    private void Reset() => Count = 0;
}
```

Rules that cause most mistakes:

- Every template, `@if`/`else` branch, `@switch` case and `@foreach` body has **exactly one root
  node**, and `@if`/`@switch`/`@foreach` must sit inside an element.
- Only `@if`/`else if`/`else`, `@switch` (C# `case` labels, no fall-through, `break;` optional)
  and `@foreach` exist. There is no `@for` or `@while`.
- Create `Computed`, `Resource` and effects, and call `Use`/`Provide`/`OnMount`, in
  `partial void OnInit()`, not in field initializers.
- An uppercase tag is a component: `<Badge Label="hi" Count="@n" />`. Literal attribute values
  are strings; pass other types as code: `Step="@(2)"`.
- PascalCase names on a component tag set properties. Lowercase or dashed names (`class`,
  `aria-*`) and `@on…` handlers go to the component's `Attributes`; the component applies them
  with `@attributes="Attributes"`.
- Plain component properties are read once. Use `@prop Type Name = default;` (a `Prop<T>`) for
  values that follow the parent's signals, or a `Signal<T>` property for two-way state
  (`<Dialog @bind-Open="isOpen" />`).
- Child content: `public Slot? ChildContent { get; set; }` and `@render(ChildContent)`. Named
  slots: `<template slot="Header">…</template>`. Slots with a value: a `Slot<T>` property,
  `<template slot="Row" context="item">…</template>` and `@render(Row, item)`.
- Generic components need explicit type arguments: `<ItemSelect TItem="Fruit" …>`; declare them with
  `@typeparam TItem`.
- `@foreach` needs `@key` on its root when items have an identity. Replacing an item with a new
  object under the same key rebuilds rows that contain components or `@bind`; keep the same
  object to keep the row.
- Other directives: `@using`, `@namespace`, `@inject IApi Api`, `@ref="field"`,
  `@onclick:preventDefault`, `@* comment *@`, `@@` for a literal `@`. DOM event names match in any
  case (`@onClick` listens for `click`); other names are custom events, kept as written.
- An uppercase tag is a component, never a void element: write `<input>`, `<br>`, `<img>` in
  lower case.
- Generator errors are `NWUI001` (syntax), `NWUI002` (structure, such as several root nodes) and
  `NWUI003` (unsupported). C# errors point at the `.nwui` line. `NWUI005` next to `CS0246` at a
  capitalized tag means no component of that name exists: write the element in lower case or use
  the component it suggests.

## Components in C#

Templates compile to these calls; use C# when it is clearer.

```csharp
using NetWasm.UI;
using NetWasm.UI.Reactive;
using static NetWasm.UI.Html;

public sealed class CounterView : Component
{
    private readonly Signal<int> count = new(0);

    protected override Node Build()
    {
        var doubled = new Computed<int>(() => count.Value * 2);
        return Section(
            H2("Counter"),
            P("Count: ", Strong(Text(count)), " · doubled: ", Text(doubled)),
            Button(OnClick(() => count.Value++), "+1"),
            Button(Disabled(() => count.Value == 0), OnClick(() => count.Value = 0), "Reset"),
            When(() => count.Value >= 10, () => P("That's a lot of clicks!")));
    }
}
```

- Elements take `params Content[]`: attributes, listeners, text and children mix in any order.
  Unlisted elements: `El("article", …)`; SVG: `SvgEl("circle", …)`.
- Keyed lists: `Ul(Each(items, item => item.Id, item => Li(item.Text)))`.
- `Value(() => …)` and `Checked(() => …)` set DOM properties, not attributes.
- Lifecycle: `OnMount(() => …)` after the DOM is applied, `OnCleanup(() => …)` on teardown,
  `SetInterval(tick, ms)` stops by itself, `After(ms, action)` runs once (dispose to cancel).
  `e.PointerType` is `"mouse"`, `"pen"` or `"touch"` on `pointer…` events.

## State

- `Signal<T>`: `.Value` (tracked), `.Peek()` (untracked), `.Update(f)`, `.Touch()`.
- `[Reactive] public partial int Count { get; set; }` in any `partial` class or `@code` block;
  it also generates `CountSignal`. Initial values must be constants (`[Reactive("Ada")]`); use a
  `Signal<T>` field for lists and objects.
- `Computed<T>` caches derived values; `Effect` is only for side effects.
- `Selector<T>` for "is this row selected?" across many rows.
- `Scheduler.Batch(() => …)` around several writes outside event handlers (timers, JS callbacks).
- Shared state: a store class with signals, provided with `Provide(Context, value)` and read with
  `Use(Context)` while building, or registered as a service (below).
- `EventChannel<T>` for things that happen (toasts, messages), not for state.

## Services

```csharp
var services = new Services()
    .Add(new HttpClient { BaseAddress = new Uri(origin) })
    .AddLazy<IWeatherApi, WeatherApi>();      // constructor-injected by a source generator
BrowserApp.Start(new App(), services);
```

Resolve with `Inject<T>()` while building, `@inject IWeatherApi Api` in a template, or a
component constructor parameter. There is no reflection-based container.

## Async data

```csharp
users = Resource.Create(ct => api.GetUsersAsync(ct));
// Reloads when the source changes; a null source loads nothing:
details = Resource.Create(() => selected.Value == 0 ? (int?)null : selected.Value,
                          (id, ct) => api.GetDetailsAsync(id, ct));
```

Read `State`, `Value` (throws on error), `Latest`, `Loading`, `Error`. Wrap content in
`<Suspense>` with a `<template slot="Fallback">`, and that in an `<ErrorBoundary>`. Create the
resource inside the suspended content. Use a source-generated `JsonSerializerContext` for JSON.

## Forms

```razor
<form novalidate @onsubmit="() => form.Submit(SaveAsync)">
    <label for="@email.Id">E-mail</label>
    <input @bind="email" type="email" />
    @render(FieldError(email))
    <button type="submit" disabled="@form.Submitting">Save</button>
</form>

@code {
    private readonly Form form = new();
    private Field<string> email = null!;
    partial void OnInit() => email = form.Field("", Validators.Required(), Validators.Email());
    private Task SaveAsync() => Task.CompletedTask;
}
```

`@bind` covers `Field<string>`, `Field<bool>`, `Signal<string>` and `Signal<bool>`, and radio
buttons bound to a `Signal<string>` (each `<input type="radio">` needs its `value`). For other
controls, bind the value yourself and add `@attributes="FieldAttributes(field)"`.

## Routing

```csharp
Routes(
    NotFound,
    Route("/", Home),
    Route("/todos/{id}", p => new TodoPage(p.GetInt("id")).Render()),
    Route("/settings/*", () => SettingsLayout()))   // nested Routes inside are relative
```

Links: `<Link href="/x">`, `<NavLink href="/x" activeClass="on">`; code:
`Router.Current!.Navigate("/x")`. Pages are disposed on navigation; keep state in a store. The
server needs an SPA fallback to `index.html`; there is no hash routing.

## Building a component library (this project)

This repository is a component library, so follow the library conventions in
`docs/headless-libraries.md` and `docs/component-library-tutorial.md`:

- **Layers.** Headless components ship behavior, state and ARIA, no CSS. A design system wraps
  them, sets classes and ships a stylesheet as an `NwUiAsset`. Apps override styles last. Keep
  `NetWasm.UI.BareComponents` completely unstyled: expose `class` and other attributes via
  splatting, publish state as attributes (`data-state`, `aria-expanded`, …), never as hard-coded
  classes.
- **Model the API on Kobalte** (see the `kobalte` skill): compound parts sharing an internal
  context, `Open`/`DefaultOpen`/`OnOpenChange` style triples for ownable state, and published
  `data-*` state for styling. Port Kobalte's state machines, keyboard handling and ARIA from its
  source and tests; reuse `NwUi.Primitives` where it already implements the behavior.
- **API conventions** (callers expect every component to work the same):
  - Controlled/uncontrolled/change callback for each ownable state:
    `Open`/`DefaultOpen`/`OnOpenChange`, `Value`/`DefaultValue`/`OnValueChange`. One line covers
    both modes: `var open = Open ?? new Signal<bool>(DefaultOpen);`. Fire the callback only for
    user changes, not when the caller writes the signal.
  - Splat `Attributes` on the element a caller thinks of as the component, after the component's
    own attributes; `class` and `style` are joined, other caller attributes win.
  - `Disabled` is a `Prop<bool>` and sets both `disabled` and `data-disabled` where relevant.
  - Content in slots (`ChildContent`, named slots, `Slot<T>` for item content).
  - Name events `On<Something>` and pass the value, not the DOM event
    (`Action<string> OnValueChange`, not `Action<DomEvent>`).
  - Keep state types, contexts and helpers `internal`.
- **Compound components** share state through `Provide`/`Use` with an `internal` context keyed by
  object, parts register themselves in build order, ids come from one `UseId` in the root, and
  `OnCleanup` unregisters parts that `@if`/`@foreach` removes.
- **State for styling** uses consistent attributes: `data-state` (`open`/`closed` for expansion,
  `active`/`inactive` for selection), `data-disabled`, `data-orientation`, `data-side`,
  `data-align`, plus the CSS variables the framework publishes.
- **Use the platform first**: native `<dialog>` + `showModal()`, the `popover` attribute,
  `<details>`, `inert`, CSS transitions. Build in C# only what the platform does not cover.
- **Testing** uses `NwUi.Testing` against an in-memory DOM (`FakeDomHost`), in a plain `net10.0`
  test project:
  `using var r = TestRenderer.Render(new Counter()); r.Click(r.Find("button.increment"));`.
  The renderer exposes `Find`/`FindAll` (limited CSS selectors: tag, `#id`, `.class`,
  `[attr=value]`, descendant), `Html`, `Focused`, `Click`, `Input`, `Change`, `KeyDown`, `Focus`,
  `Dispatch`, `DispatchDocument`, `SetRect`, `Viewport`, `AdvanceTime`. Updates are synchronous;
  time only moves with `AdvanceTime`. No CSS, layout, animations or default browser actions.
  For real browser behavior (CSS, layout, animation) use Playwright E2E tests.

## NetWasm constraints

- **No reflection.** Libraries that use it throw `PlatformNotSupportedException`. Use
  source-generated JSON, and packages with `net8.0`–`net10.0` or .NET Standard assets.
- **Keep the Wasm small**: avoid `ToLowerInvariant`, `char.IsWhiteSpace`,
  `StringComparison.OrdinalIgnoreCase`, `Regex` and interpolating non-string values where you can;
  they pull in large tables. Prefer ASCII loops.
- JS interop: `[JSImport]` methods are `static extern`; a JS Promise maps to `Task`/`Task<T>`.
  See `docs/js-interop.md`.
- One app per Wasm module; several apps on a page need separate modules (`docs/embedding.md`).

## When something does not update

1. Is the read inside a lambda or `@expr`? A read in `Build`/`OnInit` is a snapshot.
2. Is it a plain property instead of `@prop`/`Prop<T>` or a `Signal<T>`?
3. Was a list mutated in place without `Touch()`?
4. Was `Use(context)` called inside a reactive lambda instead of while building?
