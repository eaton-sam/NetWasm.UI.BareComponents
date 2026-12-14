---
name: Kobalte
description: Reference for Kobalte, the unstyled SolidJS component library this project mirrors. Use when designing or implementing accessible compound components (dialog, menu, combobox, slider, calendar, color picker, toast, …) to check API shape, state attributes, keyboard behavior and edge cases.
---

# Kobalte

Kobalte is an unstyled, accessible UI toolkit for SolidJS, MIT licensed. It is the primary
logic reference for this library: Solid's fine-grained signals map closely to NetWasm.UI's
`Signal`/`Computed` model, and Kobalte is a library of *behavior*, not looks, which is the same
boundary we keep.

Docs: https://kobalte.dev · full index: https://kobalte.dev/llms.txt · source:
https://github.com/kobaltedev/kobalte. The `kobalte` reference in `opencode.json` is the upstream
repository at `main`; read the component's source and tests there before implementing one.

## API shape to mirror

- **Compound parts.** A widget is a set of components sharing an internal context, for example
  `Dialog.Root`, `Trigger`, `Portal`, `Overlay`, `Content`, `Title`, `Description`, `Close`.
  Port the part names and responsibilities, adapted to C# naming (`Dialog`, `DialogTrigger`,
  `DialogContent`, …).
- **Controlled, uncontrolled, callback.** Every ownable state has three props:
  `checked` / `defaultChecked` / `onCheckedChange`, `value` / `defaultValue` /
  `onValueChange`, `open` / `defaultOpen` / `onOpenChange`. The callback fires only for user
  changes, not when the caller writes the value.
- **Polymorphic rendering.** `as` (change the element) and `asChild` (render the child instead).
  In C# prefer semantic elements by default; add an `As` option only where it earns its keep,
  because typed per-element props do not compose the way JSX does.
- **Data attributes for styling.** State is published, never styled:
  `data-checked`, `data-indeterminate`, `data-disabled`, `data-required`, `data-valid`,
  `data-invalid`, plus `data-expanded` / `data-closed`, `data-highlighted`, `data-selected`,
  `data-orientation`, `data-placement`, and part markers. CSS targets these, so consumers can
  style anything without us shipping a stylesheet.
- **Internals are private.** Contexts, state classes and helpers are `internal`; callers see
  only the parts. A part used outside its root throws with the context name.
- **Focus and dismissal.** Kobalte's shared layers are the model: `FocusScope`,
  `DismissableLayer` (outside pointer, Escape stack, focus restore), and `Popper` (flip/shift).
  NetWasm.UI already implements equivalents in `NwUi.Primitives`; reuse them.

## Component inventory (Kobalte v2)

Accordion · Alert Dialog · Alert · Badge · Breadcrumbs · Button · Calendar · Card ·
Checkbox Group · Checkbox · Collapsible · Color Area · Color Channel Field · Color Field ·
Color Picker · Color Slider · Color Swatch Picker · Color Swatch · Color Wheel · Combobox ·
Context Menu · Date Field · Date Picker · Dialog · Divider · Drawer · Dropdown Menu · File Field ·
Hover Card · Image · Link · Menubar · Meter · Navigation Menu · Number Field · OTP Field ·
Pagination · Password Input · Popover · Progress · Radio Group · Rating · Resizable · Search ·
Segmented Control · Select · Separator · Skeleton · Slider · Statistic · Steps · Switch · Tabs ·
Text Field · Time Field · Toast · Toggle Button · Toggle Group · Tooltip · I18n Provider.

Shared internals in Kobalte's source: `primitives/create-collection`, `create-disclosure-state`,
`create-dom-collection`, `create-register-id`, `create-roving-collection`, `create-toggle-state`,
`create-tree-collection`, plus `polymorphic`, `popper`, `selection`, `listbox`, `form-control`,
`live-announcer`, `i18n` and `dismissable-layer`.

## Mapping to NetWasm.UI

- Signals → `Signal<T>`, `Computed<T>`, `[Reactive]` partial properties.
- Context → `Context<T>` + `Provide`/`Use` (see `NetWasm.UI.Reactive`).
- Children and parts → `Slot`, `Slot<T>`, `ChildContent`, named slots.
- Attributes → `Splat(Attributes, baseClass: …)` on the root a caller would style.
- Presence and exit animation → `When(...).AnimateExit()` / `animate-exit`.
- Portals → `Portal`; focus containment → `FocusScope`; placement → `Popover`'s engine;
  roving focus and typeahead → `RovingFocus`, `Typeahead`.
- Where `NwUi.Primitives` already has a component (Accordion, Tabs, Dialog, AlertDialog,
  Popover, Tooltip, Menu, Select, Combobox, MultiCombobox, Command, Disclosure, DropZone), build
  on it instead of porting the Kobalte behavior again.
- Port the state machine, ARIA and keyboard logic; do not port Solid idioms (`createMemo`,
  `splitProps`, `mergeProps`, JSX) literally.

## Rules for using this reference

1. Read the Kobalte component's source and its `.test.tsx` before implementing the C# version:
   the tests encode the keyboard and edge-case behavior.
2. Follow the WAI-ARIA Authoring Practices pattern the component implements.
3. Keep Kobalte's public part names and prop semantics unless C# or NetWasm.UI forces a change;
   record deviations in the component's XML docs.
4. Attribute names: prefer Kobalte's names when they describe state better than NwUi.Primitives'
   (`data-highlighted`, `data-indeterminate`); otherwise follow `NwUi.Primitives`
   (`data-state=open|closed`, `data-disabled`, `data-orientation`). Document the mapping.
5. Kobalte is MIT: porting logic with attribution is fine; keep the notice when code is copied.
