# Docs Site Plan - NetWasm.UI component documentation

Status: ready for handoff. Owner: a subagent (implementer), verified by the orchestrator.
Reference product: <https://kobalte.dev> (same information architecture, our own styling).

## Goal

Build `site/` as a **NetWasm.UI WebAssembly app** that documents the library the way Kobalte's
docs do:

- one page per component family, reached from a grouped sidebar;
- **live, interactive demos** (the real components rendered on the page);
- a **code block for every demo**, showing the exact source that produced it;
- an **API reference generated from the XML doc comments** (props per part, data attributes,
  keyboard interactions where documented);
- a home page, a components index and an API index.

No Markdown pipeline, no static site generator: the site is a NetWasm.UI app, like
`C:\Users\eaton\.local\share\opencode\repos\github.com\matengo\NetWasm.UI@main\site`.

## Non-goals for v1

- Search, dark-mode toggle, versioned docs, i18n of the site itself (Kobalte has search and a
  theme switch; add them only after the core works - the plan's last milestone).
- Deployment automation. Local `dotnet nwui-dev` is the v1 target; a GitHub Pages workflow is a
  follow-up (a wasm SPA needs the `404.html` fallback trick or a server host).
- Editing docs in Markdown. Docs pages are C#/`.nwui` components.

## What already exists to reuse

| Source | Use |
|---|---|
| `samples/BareComponents.Demo/ComponentCatalog.cs` | The 64 slugs, display names and one-line descriptions. |
| `samples/BareComponents.Demo/Pages/Components/*.nwui` | Working usage examples for every family - the seed for the live demos. |
| `src/NetWasm.UI.BareComponents/**` XML docs | The API reference source. The library build emits `NetWasm.UI.BareComponents.xml` (`GenerateDocumentationFile` is on). |
| `samples/BareComponents.Demo/Styles/tailwind.css` + `.config/dotnet-tools.json` | Tailwind via the `tailwindcss.cli` dotnet tool - no npm. |
| `docs/accessibility.md` | Content for an accessibility page. |
| `PLAN.md` | Feature inventory and deviations to mention per component. |

## Project setup

- New project `site/NetWasm.UI.BareComponents.Site.csproj`:
  - `NetWasm.Sdk`, `net10.0-netwasm`, `OutputType` `JsModule`, `NetWasmJavaScriptHosts` `page`,
    `NetWasmGarbageCollector` `NetWasm`, `NetWasmTypeNames` `false` (copy the demo csproj).
  - References `NwUi.Browser` (0.21.0) and the library project.
  - `RootNamespace` `BareComponents.Site`.
- **Do not add the site to `NetWasm.UI.BareComponents.slnx`**: the slnx currently holds only the
  library and tests, and the demo is deliberately out of it (a clean parallel build compiles a
  wasm project twice and fails). Build the site standalone: `dotnet build site`.
- Run with `dotnet run` from `site/` for a quick look at the root page, or `dotnet nwui-dev` when
  checking routed pages (only the dev server falls back to `index.html` for deep links). Where
  `nwui-dev` is not installed, verify deep links with `dotnet publish site -c Release` and a
  throwaway SPA-fallback static server over the output; never add a server dependency to the repo
  for this.
- Styling: see "Styling" below. Tailwind builds `site/wwwroot/app.css` through a `BuildTailwind`
  target like the demo's; the site is styled by the site's CSS only (the library ships none).

Suggested layout:

```text
site/
  NetWasm.UI.BareComponents.Site.csproj
  Program.cs                  # JSExport start
  AppRoot.cs                  # layout: header, sidebar, routed main
  SiteCatalog.cs              # slug, name, group, description, demo factory, API types
  Pages/                      # HomePage, ComponentPage, ComponentsIndex, ApiIndex, NotFound
  Demos/                      # one .nwui demo per family (the exact source shown)
  Api/
    ApiData.g.cs              # GENERATED from the XML docs - do not edit
    ApiReference.cs           # renders type/member tables
  Code/
    CodeBlock.cs              # highlighted code + copy button
    Highlighter.cs            # tiny ASCII-only C#/.nwui highlighter (port upstream's)
  Services/
    ApiDocs.cs                # static access over ApiData
  wwwroot/ index.html, app.mjs, app.css
  Styles/
    tailwind.css              # site chrome: @import "tailwindcss" + the example stylesheets
    examples/                 # hand-written CSS per family: button.css, dialog.css, ...
tools/
  ApiDocsGen/                 # host-side generator (net10.0 console), see below
```

## Styling

Two layers, like Kobalte's docs:

1. **Site chrome** (header, sidebar, page layout, prose, API tables): Tailwind utilities,
   written directly in the site's pages/layout and built by the `tailwindcss.cli` dotnet tool.
2. **Component examples**: semantic custom classes backed by hand-written CSS, one stylesheet
   per family (`site/Styles/examples/button.css`, `dialog.css`, ...), mirroring
   `apps/docs/src/examples/<component>.module.css` in Kobalte's docs app. NetWasm has no CSS
   modules, so scope the names with a fixed prefix and the part: `.bc-button`,
   `.bc-dialog-content`, `.bc-dialog-overlay`, `.bc-menu-item`. Each file also styles state via
   the published attributes (`.bc-button[data-disabled]`, `.bc-dialog-content[data-state="open"]`).
   Example code blocks therefore show short, readable class names - never a wall of Tailwind
   utilities.
3. The example stylesheets are imported from the Tailwind entry point
   (`@import "./examples/button.css";`) so everything ends up in one `app.css`.
4. Optional follow-up: a "CSS" tab in the code block showing the family stylesheet, and a
   `[data-theme="dark"]` set of overrides (Kobalte's `[data-theme*="dark"]` rules).

## Live demos

- Every demo is a small `.nwui` file in `site/Demos/` (e.g. `DialogDemo.nwui`, or several per
  family: `DialogBasicDemo.nwui`, `DialogControlledDemo.nwui`). It is compiled into the site and
  rendered in a bordered preview panel.
- **The code shown must be the code that ran.** Do not hand-copy snippets. Add an MSBuild target
  that reads `Demos/**/*.nwui` and generates `site/Demos/DemoSources.g.cs` with
  `public const string DialogBasic = @"...";` (escape `"` and backslashes; use raw string
  literals where possible). The code block looks the source up by key.
  - Alternative (upstream's): copy the demo files to `wwwroot/source/` and fetch them at runtime.
    The generated-const approach is preferred: no HTTP, no drift, works while prerendering.
- Demos must be interactive and self-contained (no services). Keep each demo small and focused on
  one behavior; several demos per family is fine.
- The highlighter is a small hand-written ASCII-only tokenizer for C# and `.nwui` (port
  `site/Code/Highlighter.cs` from the NetWasm.UI reference repo, adapting to our needs). No JS
  syntax-highlighting library, no npm.

## API reference from XML comments

The site is compiled to wasm with **no reflection**, so the API data is generated on the host and
compiled in as static data.

- New tool `tools/ApiDocsGen/ApiDocsGen.csproj` (`net10.0` console, host-only - it may use
  reflection because it never runs in the browser):
  - Inputs: `src/NetWasm.UI.BareComponents/bin/<Configuration>/netstandard2.1/NetWasm.UI.BareComponents.dll`
    and the matching `.xml`.
  - Load the assembly with `MetadataLoadContext` (inspect only, never execute).
  - Select public types in `NetWasm.UI.BareComponents` and its sub-namespaces (the date and color
  cores live under it), excluding `Internal`.
  - For each type: name, full name, kind (class/struct/enum), summary and remarks from the XML.
  - For each public property/method/event/field: name, kind, type display string (e.g.
    `Prop<bool>`, `Signal<string>?`, `Action<string>?`), and the XML summary.
  - Write `site/Api/ApiData.g.cs`:
    ```csharp
    internal static class ApiData
    {
        public static readonly ApiType[] Types = { new("NetWasm.UI.BareComponents.Button", "Button", "class", "...", "...", new ApiMember[] { ... }) };
    }
    ```
    Records (`ApiType`, `ApiMember`) are plain C# types in the site project with string fields
    only.
  - Resolve `<see cref>`/`<c>`/`<paramref>` into readable text exactly like the old generator did.
  - Skip compiler-generated members (`#ctor` may be kept if documented) and internal types.
- **Defaults** (`DefaultOpen = false`, ...) cannot be read from XML comments. v1's props table is
  `Name | Type | Description`; a `Default` column is a follow-up (a curated map in the generator
  or an analyzer that reads initializers).
- Wire generation into the site csproj with an incremental target (Inputs: dll+xml; Outputs:
  `ApiData.g.cs`) that runs `dotnet run --project tools/ApiDocsGen -- ...`. A standalone
  `eng/generate-api-docs.ps1` fallback is welcome for debugging.
- Rendering: `site/Api/ApiReference.cs` - a type page section with the summary, remarks and one
  table per member kind, plus a data-attributes table assembled from the `data-*` mentions in
  the XML (parse backticked `data-...` tokens from summaries/remarks into a "Data attributes"
  table if practical; otherwise list them in prose).

## Pages and navigation

- `/` home: hero (name, tagline), install command, links to Components / API / demo.
- `/components` index: grouped grid of every family (Display, Forms, Navigation, Overlays,
  Pointer, Date & time, Color, Infrastructure) using the catalog.
- `/components/<slug>`: the Kobalte-style page:
  1. title + one-line description;
  2. "Anatomy" line listing the parts (from the API type names of the family);
  3. examples: preview panel + code block (with a "Show code"/"Hide code" toggle and a copy
     button);
  4. "API reference": one section per part (`Button`, `Button.ChildContent` -> properties table),
     then data attributes and keyboard notes if documented.
- `/api` index: namespaces -> types, linking to `/api/<type-slug>`.
- `/api/<type-slug>`: the full type page (summary, remarks, members by kind).
- 404 page.
- Sidebar: grouped by area, one entry per family, active state from the current route.
- Header: brand, Components/API links, GitHub placeholder link.

## Catalog metadata

`SiteCatalog.cs` holds one entry per family:
`Slug, Name, Group, Description, Func<Component> Page, string[] ApiTypes, Demo[] Demos`
where `Demo` is `(string Title, string SourceKey, Func<Node> Render)`. Reuse the demo catalog's
slugs/names/descriptions so the demo routes and docs match.

## Milestones (each one verifiable on its own)

1. **Vertical slice**: project + Tailwind + routing + layout + catalog + the Button page with one
   live demo styled by `Styles/examples/button.css`, its code block and its generated API table.
   `dotnet build site` green, page checked in the browser.
2. **Generators**: `tools/ApiDocsGen` producing `ApiData.g.cs` for all types, the demo-source
   generation target, the highlighter, `CodeBlock` with copy.
3. **All API pages**: `/api` index + type pages, xref-free summaries rendered.
4. **All component pages**: demos and API sections for every family (batch by group; each batch
   builds and is spot-checked in the browser).
5. **Polish**: Kobalte-like styling, responsive sidebar, breadcrumbs/prev-next, theme toggle and
   site search only if time remains.
6. **Verification**: full build, browser pass over several pages, size note.

## Acceptance criteria

- `dotnet build` (solution) and `dotnet test` stay green - the library is not changed.
- `dotnet build site` succeeds with no warnings; `dotnet nwui-dev` serves the site.
- Every family in the catalog has a page with at least one interactive demo, its exact source in
  a code block, and API tables covering every public part generated from the XML docs.
- API content matches the XML docs: spot-check `Button`, `Dialog`, `Calendar` and `ColorPicker`.
- Example markup uses semantic classes (`bc-*`) styled by the per-family CSS files; Tailwind
  utilities stay in the site chrome.
- The site wasm has no reflection and no culture tables; the only JS/CSS comes from NwUi and the
  site's own Tailwind build.
- No npm is introduced.
- Record the site's size in the report; add an entry to `size-budget.json` only if the site becomes
  part of the measured deployment.

## Constraints to re-read before coding

- `AGENTS.md` (project rules and API conventions).
- `.opencode/skills/netwasm-ui/SKILL.md` (templates, signals, testing, wasm-size rules).
- `.opencode/skills/kobalte/SKILL.md` (Kobalte as the behavior reference).
- The NetWasm.UI reference docs in `C:\Users\eaton\.local\share\opencode\repos\github.com\matengo\NetWasm.UI@main\docs`
  (`templates.md`, `components.md`, `reactivity.md`, `libraries.md`, `testing.md`) and the
  upstream `site/` project for the docs-app patterns (SourceView, Highlighter, CodeBlock).

## Risks and notes

- **XML doc parsing**: member names are XML doc IDs (`P:Namespace.Type.Member`,
  `M:Namespace.Type.Method(System.String)`). Strip parameters for the display name and keep the
  type owner from the last dot before the member.
- **Wasm size**: the API data is a few hundred KB of strings at most; measure and report. It is a
  separate app, so it does not affect `size-budget.json` for the demo unless we add it.
- **No browser E2E toolchain**: verify pages manually in the in-app browser (the subagent has the
  browser tools) and keep the logic (XML parsing, catalog grouping, highlighter) covered by plain
  `net10.0` unit tests where it lives in a testable project.
- **Subagent scope**: implement in the milestone order, build after each batch, and report the
  files, the API coverage, the verification and any deviation from this plan.
