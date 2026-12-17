# Kobalte Parity Plan

Implement Kobalte's component set for NetWasm.UI as unstyled C# components on top of
`NwUi.Primitives`, using Kobalte's logic and tests as the behavior reference.

- Status: phases 0-7 complete (every Kobalte-parity component with tests and demo pages); phase 8
  is mostly done (i18n, parity audit and the docs site are in place) and the 1.0 checklist holds
  what is left. The docs site lives in `site/`, and a Playwright browser suite covers every
  interactive family.
- Reference: Kobalte v2 (`kobaltedev/kobalte@main`), https://kobalte.dev
- Framework: NetWasm.UI 0.21 (`netwasm-ui` reference), `NwUi.Primitives`
- Goal: every component in Kobalte's public inventory has a C# counterpart with the same
  behavior and a comparable part-based API, and no styling.

## Principles

1. **Unstyled.** Behavior, state and ARIA only. Every part publishes state as `data-*` and ARIA
   attributes; consumers style it. No CSS ships from this library.
2. **Kobalte is the spec.** Part names, prop semantics, keyboard behavior and edge cases come
   from Kobalte's source and its `.test.tsx` files. Deviations are allowed only where C# or
   NetWasm.UI forces them, and each is documented in the component's XML docs.
3. **Signals first.** Kobalte is SolidJS; its reactive core maps to `Signal<T>`, `Computed<T>`,
   `Effect` and `[Reactive]` properties. Port the state machine, not the Solid idioms
   (`createMemo`, `splitProps`, `mergeProps`, JSX).
4. **Reuse the framework.** `NwUi.Primitives` already implements many behaviors (see the mapping
   below). Compose or extend before porting.
5. **Platform first.** Prefer native `<dialog>`, the Popover API, `<details>`, `inert` and form
   elements; write C# only for what the platform does not cover.
6. **Small Wasm.** Avoid culture tables, reflection, regex and unnecessary interop. Data-heavy
   features (color, dates) must stay opt-in and measurable.
7. **Accessibility is the product.** Each component follows its WAI-ARIA Authoring Practices
   pattern and is tested for keyboard and focus behavior.
8. **Missing primitive support is not a reason to defer.** When `NwUi.Primitives` does not
   support a feature Kobalte has, implement it in this library on top of the primitive (or
   around it), porting Kobalte's logic and tests. Defer only what C# or NetWasm.UI truly makes
   impossible, and document exactly why.

## Where the building blocks come from

`NwUi.Primitives` (in the `netwasm-ui` reference, `src/NetWasm.UI.Primitives`) provides:
Accordion, AlertDialog, Command, Combobox, Dialog, Disclosure, DropZone, FocusScope, Menu,
MultiCombobox, Popover, RovingFocus, Select, Tabs, Tooltip, Typeahead.

NetWasm.UI core provides: `UseId`, `Portal`, `OnDocument`/`OnWindow` listeners with `within`,
element calls (`ShowModal`, `ShowPopover`, `Focus`, `FocusFirst`, `Call`, …), DOM reads
(`GetRect`, `Viewport`, `OnResize`), pointer/keyboard events, `AnimateExit`, forms (`Form`,
`Field<T>`, `FieldAttributes`), services/DI, routing, `Resource<T>`/`Suspense` and
`EventChannel<T>`.

Kobalte's shared internals map as:

| Kobalte internal | NetWasm.UI equivalent |
| --- | --- |
| `create-controllable-signal` | `State ?? new Signal<T>(DefaultState)` + `OnStateChange` convention |
| `create-disclosure-state` | `Signal<bool>` + `data-expanded`/`data-closed` helpers |
| `create-collection` / `create-dom-collection` | C# `List<T>` of registered parts + `OnCleanup` unregister |
| `create-roving-collection` | `NwUi.Primitives.RovingFocus` |
| `create-register-id` | `UseId(prefix)` |
| `create-tag-name` (polymorphism) | `As` option on simple components (decision in phase 0) |
| `create-toggle-state` | `Signal<bool>` |
| `polymorphic` (`as`/`asChild`) | `As` where practical; semantic elements by default |
| `popper` | `NwUi.Primitives` Popover placement engine |
| `dismissable-layer` | `OnDocument` outside-pointer + the framework's overlay Escape stack |
| `focus-scope` | `NwUi.Primitives.FocusScope` |
| `selection` / `listbox` | `RovingFocus` + `Typeahead` + existing Select/Combobox |
| `form-control` | `Field<T>` / `Form` + a shared field context |
| `live-announcer` | New `LiveAnnouncer` (aria-live region) |
| `i18n` | New `I18nProvider` with a plain string dictionary |

## Data attribute vocabulary

Follow `NwUi.Primitives` where it already defines a name; otherwise take Kobalte's:

| Purpose | Attribute |
| --- | --- |
| Expansion | `data-state="open" \| "closed"` (Kobalte: `data-expanded` / `data-closed`; we use both: `data-state` plus the Kobalte pair where docs rely on it) |
| Selection | `data-state="active" \| "inactive"`, plus `data-selected` |
| Check state | `data-checked`, `data-indeterminate`, `data-unchecked` |
| Validation | `data-valid`, `data-invalid`, `data-required` |
| Disabled | `data-disabled` |
| Highlight | `data-highlighted` |
| Orientation | `data-orientation="horizontal" \| "vertical"` |
| Placement | `data-side`, `data-align`, `data-placement` |
| Part marker | `data-slot="<part>"` on every part (e.g. `data-slot="dialog-content"`) |

The mapping is decided once in phase 0 and applied everywhere.

## Phases

Phases can overlap once their dependencies are done.

### Phase 0 — Foundations

Deliverables:

- [x] API conventions checklist in `AGENTS.md` (controlled/uncontrolled/callback; `On<Event>`
      value callbacks; attributes on root; slots; `internal` internals). See "Component API
      conventions" in `AGENTS.md`.
- [x] Shared helpers: `Controllable<T>`, `DataState`, part marker helper, presence helper
      (`src/NetWasm.UI.BareComponents/Internal/`).
- [x] `FormControl` context: label/description/error/required/invalid wiring shared by every field
      (`src/NetWasm.UI.BareComponents/Forms/`).
- [x] `LiveAnnouncer` (polite/assertive regions) exposed publicly; fields and Toast use their own
      live regions where they need one.
- [x] Test kit on `NwUi.Testing`: render helper, key sequences, focus assertions, `SetRect`
      pointer helpers, controlled-state assertions (`tests/.../TestKit.cs`).
- [x] Demo harness: one route per component, demo-only CSS, no library styles
      (`samples/BareComponents.Demo/ComponentCatalog.cs` + `Pages/Components/`).
- [x] `As` polymorphism decision: none in v1. Components render a fixed semantic element
      (`Button` = `<button>`, `Link` = `<a>`) and callers compose parts for anything else.
      Recorded in `AGENTS.md`.
- [x] Reference component: `Button` + `Separator` implemented end to end as the pattern, now on
      the shared helpers (`Part`, `DataState`) with tests and demo pages.
- [x] Size budget baseline (`size-budget.json`, rule documented in `AGENTS.md`).

Exit criteria: `dotnet test` green, demo runs, the pattern is documented and reviewed.

### Phase 1 — Static & display

These establish the trivial-markup pattern; many need no state at all.

| Component | Building block | Notes |
| --- | --- | --- |
| Badge | Markup only | Span + `data-slot`. |
| Card | Markup only | Header/Title/Description/Content/Footer parts. |
| Separator | Markup only | `role="separator"`, orientation, decorative. |
| Divider | Separator | Kobalte keeps both; Divider is legacy. |
| Skeleton | Markup only | `aria-hidden`, arbitrary children. |
| Button | Markup | Disabled, `data-disabled`; use `Link` for anchors. |
| Link | Markup | Anchor, disabled state via `aria-disabled`. |
| Alert | Markup | `role="alert"`, title/description parts. |
| Breadcrumbs | Markup | `nav`, `ol`, `aria-current`, separator part. |
| Progress | Native ARIA | `role="progressbar"`, value/min/max, indeterminate, label part. |
| Meter | Native ARIA | `role="meter"`, thresholds, label part. |
| Statistic | Markup | Label/Value/Unit/Delta parts; no ICU formatting. |
| Image | Element reads | Load/error state, fallback slot, aspect ratio via attributes only. |

Exit: 13 components, tests, demo pages.

Status: all 13 components implemented with tests (Button, Link, Separator, Divider, Badge, Card,
Skeleton, Alert, Breadcrumbs, Progress, Meter, Statistic, Image); demo pages tracked by the
demo-harness item in phase 0. Deviation: `StatisticTrend` is the "Delta" part (Kobalte's name);
`StatisticUnit` is an extension beyond Kobalte.

### Phase 2 — Form controls

| Component | Building block | Notes |
| --- | --- | --- |
| Text Field | `Field<T>` + FormControl | Input/TextArea, label, description, error message, validation. |
| Checkbox | Native input | Indeterminate via JS property, `data-checked`/`data-indeterminate`, hidden input for forms. |
| Checkbox Group | Context + Checkbox | Select-all state, values list. |
| Switch | Native input/button | `role="switch"`, `aria-checked`, form value. |
| Radio Group | `RovingFocus` | Arrow keys wrap, `data-checked`. |
| Toggle Button | Markup | `aria-pressed`. |
| Toggle Group | `RovingFocus` | Single/multiple, orientation. |
| Password Input | Text Field | Visibility toggle, caps-lock hint. |
| Search | Text Field | Clear button, submit event, `Esc` clears. |
| Segmented Control | Tabs/`RovingFocus` | Single selection, keyboard. |
| Number Field | Spin buttons | Parse/format, min/max/step, large-step, wheel, keyboard, clamping, raw text state. Culture-agnostic by default. |
| File Field | `DropZone` | File input, drag/drop, file list, accept/multiple, size formatting. |
| OTP Field | Roving inputs | Per-digit inputs, paste, arrow/backspace, completion. |
| Rating | RovingFocus | Half steps optional, hover preview, keyboard. |

Exit: form controls usable with `Form`/`Field<T>`, tests, demo.

Status: all 14 controls implemented with tests and demo pages (Text Field, Checkbox, Checkbox
Group, Switch, Radio Group, Toggle Button, Toggle Group, Password Input, Search, Segmented
Control, Number Field, File Field, OTP Field, Rating). File Field is limited by the pinned NwUi
0.21: `DomEvent.Files`/`BrowserFile` are not in the package yet, so picked/dropped files cannot be
read from events; the component ships a mirroring shim and a single seam (`ReadEventFiles`) that
returns them once the framework ships them (see Risks).

### Phase 3 — Overlays, menus and toasts

Behavior largely exists in `NwUi.Primitives`; the work is API adaptation, parity gaps and tests.

| Component | Building block | Notes |
| --- | --- | --- |
| Dialog | `Dialog` | Root/Trigger/Portal/Overlay/Content/Title/Description/Close; controlled open; focus restore. |
| Alert Dialog | `AlertDialog` | On Dialog; cancel/action parts. |
| Drawer | `Dialog` | Side `data-placement`, swipe optional (pointer events). |
| Popover | `Popover` | Anchor, placement props, controlled open. |
| Tooltip | `Tooltip` | Delays, skip-delay, provider. |
| Hover Card | `Popover` | Open/close delays, hover intent, focus behavior. |
| Dropdown Menu | `Menu` | Trigger/Content/Item/CheckboxItem/RadioGroup/RadioItem/Sub/Group/Label/Separator/Shortcut; disabled, typeahead, submenus. |
| Context Menu | `Menu` | Right-click + long-press trigger, point anchoring. |
| Menubar | `Menu` + roving | Cross-menu arrow navigation, one open at a time. |
| Navigation Menu | `Menu`/`Popover` | Hover intent, delays, viewport, indicator, nested content. |
| Toast | New (EventChannel) | Region/hotkey, queue, durations, pause on hover, action/close/title/description, swipe optional. |
| Collapsible | `Disclosure` | Height animation hooks via `data-state`. |
| Live Announcer | New | Already in phase 0; expose publicly here. |

Exit: all overlay components share one dismissal/Escape model, tests for nested overlays.

Status: every Phase 3 component is implemented with tests and demo pages (Dialog, Alert Dialog,
Drawer, Popover, Tooltip, Hover Card, Dropdown Menu, Context Menu, Menubar, Navigation Menu,
Toast, Collapsible; Live Announcer was already public from Phase 0). They compose
`NwUi.Primitives` for dismissal, Escape stacking, placement and focus.

Parity gaps the primitives do not cover yet, implemented here from Kobalte (principle 8):

- [x] Menu submenus: `Sub`/`SubTrigger`/`SubContent` for Dropdown Menu, Context Menu and Menubar
      (`Overlays/MenuSubmenu.cs`, ported from Kobalte; local placement next to the trigger row).
- [x] Context Menu point anchoring (open at the pointer, not the trigger element): a zero-size
      fixed anchor carries the primitive trigger, so placement/collision stay the primitive's.
- [x] Menubar cross-menu hover switching and root open-value control
      (`Value`/`DefaultValue`/`OnValueChange` on the root, `Value` per menu).
- [x] Navigation Menu viewport and indicator (shared viewport, trigger/panel CSS vars,
      indicator offset/width; inline mode still works without a viewport).
- [x] Toast swipe-to-dismiss and promise/update toasts (Kobalte's swipe state machine;
      `Update`/`Promise<T>` on the provider).
- [x] Drawer swipe-to-dismiss and snap points (`DrawerSnapPoint`,
      `ActiveSnapPoint`/`DefaultActiveSnapPoint`/`OnActiveSnapPointChange`, CSS variables).

### Phase 4 — Selection & navigation

| Component | Building block | Notes |
| --- | --- | --- |
| Tabs | `Tabs` | Align part names, controlled value, orientation. |
| Accordion | `Accordion` | Single/multiple, collapsible, controlled. |
| Select | `Select` | Align Kobalte API (Option, OptionGroup, OptionIndicator, hidden select). |
| Combobox | `Combobox` | Single/multiple, filtering (caller or default), virtual focus, item indicators. |
| Pagination | Markup + signals | Page list elision, ellipsis, first/last/prev/next, current page. |
| Steps | Markup + context | Step state (complete/current/upcoming), orientation. |

Status: all Phase 4 components are implemented with tests and demo pages: Tabs, Accordion,
Select, Combobox, MultiCombobox (extension: the primitive splits Kobalte's single Combobox in
two), Pagination and Steps.

### Phase 5 — Pointer-driven controls

| Component | Building block | Notes |
| --- | --- | --- |
| Slider | Pointer + RovingFocus | Single/multi thumb, min/max/step, keyboard, vertical, `data-dragging`, ARIA value text. |
| Resizable | Pointer + `GetRect` | Split panes, constraints, collapse, keyboard resize, `data-dragging`. |

Status: Slider and Resizable are implemented with tests and demo pages. Slider has multi-thumb
clamping, pointer drags (window listeners; no pointer capture in NwUi 0.21), keyboard, inverted
and RTL. Resizable has percent sizes published as CSS variables, adjacent-pair resizing,
collapse thresholds, keyboard resize and controlled panel sizes.

### Phase 6 — Date & time

Pure date math first, UI second. No ICU: implement invariant/ISO parsing and formatting with an
explicit culture abstraction that defaults to invariant, and keep the tables out of the Wasm.

| Component | Building block | Notes |
| --- | --- | --- |
| Calendar | New date core | Month/year grid, keyboard (Home/End/PageUp/PageDown), range, disabled dates, multi-month. |
| Date Field | New date core | Segmented year/month/day inputs, parse/validate, arrow between segments. |
| Time Field | New date core | Segmented hour/minute/second/AM-PM. |
| Date Picker | Calendar + Date Field + Popover | Composition, open/close, value round-trip. |

Status: complete. The pure core (`DateValue`, `TimeValue`, `DateMath`, ISO-only, no ICU) and
Calendar, DateField, TimeField and DatePicker are implemented with tests and demo pages.
English month/weekday names wait for `I18nProvider` in phase 8.

### Phase 7 — Color

Build a pure color core (`Rgb`/`Hsl`/`Hsv`, parse/format, contrast) with unit tests, then the UI.

| Component | Building block | Notes |
| --- | --- | --- |
| Color Swatch | Markup | Color value, alpha checker via attributes only. |
| Color Area | Pointer | 2D saturation/brightness, keyboard. |
| Color Slider | Pointer | One channel, track background from color. |
| Color Wheel | Pointer math | Angle/radius → hue/saturation, keyboard. |
| Color Channel Field | Number Field | One channel with formatting. |
| Color Field | Text parsing | Multiple formats, validation, input normalization. |
| Color Swatch Picker | Collection + RovingFocus | Grid of swatches, keyboard. |
| Color Picker | All of the above | Composition + popover. |

Status: complete. The pure core (`ColorValue`, `Hsv`, `Hsl`, hex/rgb()/hsl() parsing, WCAG
contrast) and all eight parts (Color Swatch, Color Area, Color Slider, Color Wheel, Color
Channel Field, Color Field, Color Swatch Picker, Color Picker) are implemented with tests and
demo pages. Kobalte's format-switching and eye-dropper parts are left for the phase-8 audit.

### Phase 8 — I18n and parity audit

- [x] `I18nProvider` with a plain string dictionary (no culture/ICU data by default):
      `I18nProvider`, `I18n.Translate`, `I18nKeys`; English defaults stay byte-identical without a
      provider.
- [x] Parity audit against Kobalte's `llms.txt` inventory: every component checked off or
      explicitly deferred with a reason. All 60 inventory entries are implemented:
      Accordion, Alert, Alert Dialog, Badge, Breadcrumbs, Button, Calendar, Card, Checkbox,
      Checkbox Group, Collapsible, Color Area, Color Channel Field, Color Field, Color Picker,
      Color Slider, Color Swatch, Color Swatch Picker, Color Wheel, Combobox, Context Menu,
      Date Field, Date Picker, Dialog, Divider, Drawer, Dropdown Menu, File Field, Hover Card,
      I18n Provider, Image, Link, Menubar, Meter, Navigation Menu, Number Field, OTP Field,
      Pagination, Password Input, Popover, Progress, Radio Group, Rating, Resizable, Search,
      Segmented Control, Select, Separator, Skeleton, Slider, Statistic, Steps, Switch, Tabs,
      Text Field, Time Field, Toast, Toggle Button, Toggle Group, Tooltip.
      Extensions beyond Kobalte: MultiCombobox (the primitive splits Kobalte's Combobox),
      LiveAnnouncer and the FormControl family. File Field's event file delivery is limited by
      the pinned NwUi 0.21 (see Risks); everything else is implemented, not deferred.
- [x] Demo covers every component: `ComponentCatalog` has one `/components/<slug>` route per
      component family (63 entries).
- [ ] Accessibility pass per component (ARIA snapshot + screen reader spot checks): the ARIA
      roles/states and keyboard behavior were implemented and reviewed per component; screen
      reader spot checks are still pending (no screen reader in this environment).
- [x] Size report and budget per package (`size-budget.json`, one package).
- [x] XML docs and a per-component docs page: XML docs ship with the package
      (`GenerateDocumentationFile`), and the NetWasm.UI docs site in `site/` has a page per
      component family with live demos, code and the generated API reference.
- [x] Package split decision: **one package** for 1.0 (open question 1 resolved). NetWasm is a
      closed-world AOT compiler: components an app never references are not linked into its
      Wasm, so an app using only core does not download the forms/date/color code just because
      it references one NuGet package. Splitting would only split NuGet downloads and add
      versioning overhead, not reduce the shipped Wasm. Revisit only if a consumer needs a
      forms-free dependency graph or compile time becomes a problem.
- [ ] 1.0 checklist:
  - [x] Parity inventory audited against Kobalte (see Phase 8 audit).
  - [x] Demo covers every component (`ComponentCatalog` has one route per component).
  - [ ] Accessibility pass: ARIA/role/keyboard review per component done and the fixable
        findings fixed (`docs/accessibility.md`); screen-reader spot checks still pending (no
        screen reader in this environment).
  - [x] Per-component docs pages: the NetWasm.UI docs site in `site/`.
  - [x] Size report and budget (`size-budget.json`, Brotli-11 baseline, updated per change).
  - [x] Package split decided (one package, above).
  - [ ] Public API review before tagging 1.0; the changelog and versioning policy are in
        `CHANGELOG.md`.
  - [x] `dotnet pack` validation of the NuGet package (`NwUi.BareComponents`, versioned from
        the release tag, with `README.md` included).

## Definition of done (every component)

- [ ] Parts and props match Kobalte's public API; deviations documented in XML docs.
- [ ] ARIA roles/states and keyboard behavior follow the APG pattern Kobalte implements.
- [ ] Controlled, uncontrolled and change-callback modes work.
- [ ] `data-*` state is published and documented.
- [ ] `Splat(Attributes, baseClass: …)` puts caller attributes on the root.
- [ ] Unit tests: render, ARIA, keyboard, focus, controlled state, disabled, attributes.
- [ ] Form components integrate with `Form`/`Field<T>` and native submission.
- [ ] Demo page (styled by demo CSS only).
- [ ] No library CSS; size impact recorded.
- [ ] Checkbox in this plan ticked with a link to the PR/commit.

## Testing strategy

- **Unit (NwUi.Testing, every component):** markup contract, ARIA, keyboard, focus moves,
  outside clicks, controlled/uncontrolled behavior, disabled and form states.
- **Golden markup:** snapshot the rendered HTML for stable parts.
- **Browser E2E (Playwright, .NET):** `tests/NetWasm.UI.BareComponents.BrowserTests` drives every
  interactive component family on the docs site in Chromium (67 passing, 1 documented skip), with
  a coverage guard against the components index. No npm: Playwright is a NuGet package.
- **Accessibility:** ARIA tree snapshots plus manual screen-reader checks per phase.
- **Size:** record Brotli Wasm size per phase and fail on unexplained growth.

## Risks and open questions

| Risk | Impact | Mitigation |
| --- | --- | --- |
| Kobalte is Solid 2-based and still moving (v2/v3 plans) | API drift while porting | Pin the reference commit per phase; record the version in each component doc. |
| No ICU/culture data in NetWasm | Date/number/color parsing and formatting | Invariant core + explicit culture abstraction; ASCII-only tables; test invariant first. |
| Pointer capture, IME, clipboard, file APIs need JS interop | Slider, OTP, File Field, Resizable | Keep interop minimal and isolate it in small JS modules with C# wrappers. |
| NwUi 0.21 does not ship `BrowserFile` / `DomEvent.Files` (they are on main) | File Field cannot read picked or dropped files from events yet | Keep the event seam (`FileFieldState.ReadEventFiles`) and a shim mirroring upstream's API; delete the shim and return `e.Files` when the package is bumped. |
| Wasm size from color/date data | Larger downloads | Opt-in feature packages, measured budgets, no culture data. |
| Polymorphism (`as`/`asChild`) does not map to C# | API divergence | Fixed semantic elements by default; `As` only where valuable. |
| Exit animations differ (`Presence` vs `AnimateExit`) | Visual parity only; behavior unaffected | Use `AnimateExit`; document the difference. |
| Kobalte internals are private and change | Porting cost | Reuse `NwUi.Primitives` for shared layers; port only component-level logic. |

Open questions for the first review:

1. One package or split (`Core`, `Forms`, `Date`, `Color`)? Resolved: one package (Phase 8).
2. Mirror Kobalte part names exactly (`Root`, `Trigger`, …) or use suffix-free names
   (`Dialog`, `DialogTrigger`, …)? Resolved: suffix-free.
3. Do we re-export/wrap `NwUi.Primitives` components directly, or always provide our own
   API surface? Resolved: our own surface, composing theirs.
4. Is `As` polymorphism in scope for v1? Resolved: no (see `AGENTS.md`).
5. Which Kobalte version is the parity target: v2.x today, or wait for 3.0?
