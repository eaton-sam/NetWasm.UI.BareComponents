# AGENTS.md

NetWasm.UI.BareComponents is an **unstyled, accessible component library for NetWasm.UI**. It mirrors [Kobalte](https://kobalte.dev) (the SolidJS toolkit) and [Base UI](https://base-ui.com) (the React one) in spirit, and is built on the headless primitives NetWasm.UI already ships. "Bare" means no styling: components provide behavior, state and ARIA, and consumers style them through published attributes.

## What this repo is

- A **library**, not an app: reusable components packaged as a NuGet library, plus tests and a demo app that exercises them.
- **Unstyled.** No CSS in the library, ever: no colors, spacing, typography or layout classes. Every part publishes state as `data-*` and ARIA attributes so a design system can target it.
- **Kobalte parity is the goal.** Kobalte's component set, part names and prop semantics are the specification; Kobalte's source and its `.test.tsx` files are the logic reference. See `PLAN.md` for the full inventory and phases.
- **Built on NwUi.Primitives.** Accordion, Tabs, Dialog, AlertDialog, Popover, Tooltip, Menu, Select, Combobox, MultiCombobox, Command, Disclosure, DropZone, FocusScope, RovingFocus and Typeahead already exist. Compose or extend them before porting behavior again.

## Stack

| Piece | Notes |
| --- | --- |
| C# / .NET | .NET SDK 10.0.3xx or 11. Target `netstandard2.1` for the library (runs in `net10.0-netwasm` apps and in `net10.0` tests); test and sample projects target `net10.0` / `net10.0-netwasm`. |
| NetWasm.UI | Packages are `NwUi.*` on NuGet, namespaces `NetWasm.UI.*`. Library references `NwUi` and `NwUi.Primitives`; apps reference `NwUi.Browser`. |
| NetWasm | Compiler/runtime. No reflection at runtime; closed-world AOT compilation. |
| Kobalte | Reference only (SolidJS/TypeScript, MIT). No JavaScript from it ships in our apps. |

## Layout

```text
NetWasm.UI.BareComponents.slnx
global.json                           # .NET SDK + NetWasm.Sdk pin
Directory.Build.props
opencode.json                         # OpenCode config with upstream references
.config/dotnet-tools.json              # tailwindcss.cli for the demo's CSS (no npm)
docs/                                 # accessibility audit report and the docs-site plan
AGENTS.md
PLAN.md                               # Kobalte parity inventory, phases and per-component notes
src/NetWasm.UI.BareComponents/         # the library (unstyled components)
tests/NetWasm.UI.BareComponents.Tests/ # unit tests (NwUi.Testing + in-memory DOM)
samples/BareComponents.Demo/          # NetWasm.UI wasm client (the demo app)
samples/BareComponents.Server/        # ASP.NET Core host for the demo
.opencode/agents/                     # orchestrator (primary) + implementer/reviewer subagents
.opencode/skills/                     # project agent skills (netwasm-ui, kobalte)
```

Update this file when the layout changes.

## Commands

Day-to-day:

```shell
dotnet build                                                         # the whole solution
dotnet test                                                          # unit tests
dotnet pack src\NetWasm.UI.BareComponents -c Release -o artifacts     # the NuGet package
dotnet run --project samples\BareComponents.Server                    # demo at http://localhost:5180
dotnet nwui-dev                                                      # standalone wasm dev server, e.g. the docs site in site\ (not installed everywhere)
```

The docs site in `site/` is a standalone wasm app: `dotnet run --project site` serves it for the root URL. Use `dotnet nwui-dev` instead when checking routed pages: only the dev server falls back to `index.html` for deep links. Where `nwui-dev` is not installed, verify deep links by publishing (`dotnet publish site -c Release`) and serving the output with SPA fallback - a throwaway static server is fine for a check, but never add a server dependency to the repo for it.

The demo's `wwwroot/app.css` is built by Tailwind on every demo build (`BuildTailwind` target) using the `tailwindcss.cli` .NET tool from `.config/dotnet-tools.json`; run it by hand with `dotnet tailwindcss -i samples\BareComponents.Demo\Styles\tailwind.css -o samples\BareComponents.Demo\wwwroot\app.css --minify`. No npm.

Use `dotnet nwui-dev`, not `dotnet run`, for a standalone browser sample: only the dev server falls back to `index.html` for deep links. The ASP.NET Core host serves SPA fallback itself.

## Size budget

Measure with `dotnet build samples/BareComponents.Demo -c Release` (and `dotnet build samples/BareComponents.Server -c Release` for the `client` folder under its Release output), then Brotli at quality 11 (`System.IO.Compression.BrotliStream`, `CompressionLevel.SmallestSize`) each `.wasm` and every `.wasm`/`.js`/`.mjs` file in that client folder.
`size-budget.json` at the repo root is the baseline; each `budgetBrotliBytes` is the measured Brotli size rounded up to the next 1024 bytes (headroom under 1 KB).
Deliberate growth updates `size-budget.json` in the same change that grows the Wasm; unexplained growth beyond the budget fails review.

## Non-negotiable rules

1. **No reflection.** NetWasm leaves out runtime reflection, `dynamic` and runtime assembly loading. Use source-generated `System.Text.Json` and libraries that do not rely on reflection.
2. **Signals, not re-renders.** `Build()` and template markup run exactly once. Only reads inside reactive lambdas update. Never expect a component to re-execute `Build()`.
3. **Templates have one root node.** Every `.nwui` template, `@if`/`else` branch, `@switch` case and `@foreach` body has exactly one root node. Control flow is only `@if`, `@switch`, `@foreach`.
4. **Unstyled.** Never add visual CSS or hard-coded styling classes in the library. State goes into `data-*`/ARIA attributes; attributes from the caller are splatted onto the root with `Splat(Attributes, baseClass: …)`.
5. **Kobalte API conventions.** Compound parts share an internal context; ownable state gets `Open`/`DefaultOpen`/`OnOpenChange` (or `Value`/`DefaultValue`/`OnValueChange`, `Checked`/…); callbacks fire only for user changes; events are named `On<Event>` and pass values, not DOM events; internals stay `internal`.
6. **Reuse NwUi.Primitives.** If the behavior already exists there, compose or extend it instead of re-porting. Check `src/NetWasm.UI.Primitives` in the `netwasm-ui` reference.
7. **Accessibility is the product.** Follow the WAI-ARIA Authoring Practices pattern each component implements, keep focus restore and the Escape stack correct, and test keyboard paths.
8. **Keep the Wasm small.** Avoid `Regex`, `StringComparison.OrdinalIgnoreCase`, `char.IsWhiteSpace`, `ToLowerInvariant` and non-string interpolation where an ASCII loop works.
9. **Key and dispose correctly.** `@foreach` needs `@key` when items have identity; register `OnCleanup` for listeners, timers and JS handles.

## Component API conventions

Every component follows these; callers learn the library from one component and expect the rest to work the same.

- **Ownable state is a triple.** `Open`/`DefaultOpen`/`OnOpenChange`, `Value`/`DefaultValue`/`OnValueChange`, `Checked`/`DefaultChecked`/`OnCheckedChange`: the controlled prop is a `Signal<T>?`, the default is a plain value and the callback is `Action<T>?`. One line covers both modes: `var open = Open ?? new Signal<bool>(DefaultOpen);`. Fire the callback only for user changes, never when the caller writes the signal.
- **Events are `On<Event>` and carry values**, not DOM events: `Action<string> OnValueChange`, not `Action<DomEvent>`.
- **Caller attributes go on the root** with `Splat(Attributes, baseClass: …)`, after the component's own attributes. `class` and `style` are joined; any other caller attribute wins.
- **Every part publishes `data-slot="<part>"`** (for example `data-slot="dialog-content"`) through `Part.Slot(...)`, plus its state as `data-*` and ARIA attributes (`data-state`, `data-disabled`, `data-orientation`, `data-checked`, …). No CSS and no styling classes, ever.
- **Content goes in slots**: `ChildContent`, named slots (`Trigger`, `Title`) and `Slot<T>` for item content.
- **`Disabled` is a `Prop<bool>`** and sets both `disabled` (where the element supports it) and `data-disabled`.
- **Internals stay internal**: contexts, state classes and helpers. A part used outside its root throws the context's error.
- **No `As`/`asChild` polymorphism in v1.** Components render a fixed semantic element (`Button` is a `<button>`, `Link` is an `<a>`); compose parts when a different element is needed. This is a documented deviation from Kobalte.

## Documentation

- Agents: `orchestrator` (primary, SubQ Savant 1.4) plans and delegates; `implementer` and `reviewer` (Muse Ember 1.1 subagents) write and check the code. See `.opencode/agents/`.
- Skills (load with the `skill` tool): `netwasm-ui`, `kobalte` in `.opencode/skills/`.
- References (attach by alias in the client): `netwasm-ui`, `netwasm`, `kobalte` in `opencode.json` — each is the upstream repo at `main`.
- Kobalte docs: <https://kobalte.dev> · index: <https://kobalte.dev/llms.txt>
- NetWasm.UI docs: <https://matengo.github.io/NetWasm.UI/> · all guides in one file: <https://matengo.github.io/NetWasm.UI/llms-full.txt>
- Core guides: [headless libraries](https://github.com/matengo/NetWasm.UI/blob/main/docs/headless-libraries.md), [component library tutorial](https://github.com/matengo/NetWasm.UI/blob/main/docs/component-library-tutorial.md), [templates](https://github.com/matengo/NetWasm.UI/blob/main/docs/templates.md), [testing](https://github.com/matengo/NetWasm.UI/blob/main/docs/testing.md)
- NetWasm docs: <https://github.com/zion-sati/NetWasm/tree/main/docs>
- The parity plan: `PLAN.md`.

## C# style

File-scoped namespaces, nullable enabled, `sealed` components, one public type per file (related compound parts may share a file), XML docs on every public member. Public API changes are breaking changes for consumers: prefer additive changes and record them in a changelog.
