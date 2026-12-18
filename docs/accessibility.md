# Accessibility Audit

Audit of the WAI-ARIA roles, states, keyboard behavior, focus management, naming and
disabled/hidden/form semantics of every public component family in
`NetWasm.UI.BareComponents`, against the WAI-ARIA Authoring Practices (APG) pattern each
component implements.

## Method

- Read `AGENTS.md`, `PLAN.md` (Phase 8 "Accessibility pass per component"), every public
  component under `src/NetWasm.UI.BareComponents` (root files and `Overlays/`, `Forms/`,
  `Navigation/`, `Pointer/`, `ColorUi/`, `Date/`, `Internal/`), their tests, and the demo pages
  in `samples/BareComponents.Demo`.
- For the primitives the library composes (`NwUi.Primitives` in the `netwasm-ui` reference:
  Accordion, Dialog, Menu, Select, Combobox, Popover, Tooltip, Tabs, RovingFocus, …) the
  primitive's own ARIA and key handling was inspected too, because a wrapper can only be as
  accessible as the part it forwards to.
- Where the APG pattern matters, the matching Kobalte source at
  `kobaltedev/kobalte@main` (`packages/core/src/<component>`) was read as the specification
  of parity: required roles, supported ARIA properties, keys and focus rules.
- Valid ARIA was checked against each element's role (for example `aria-selected` is only
  supported on `gridcell`, `option`, `row`, `tab` and `treeitem`; `aria-orientation` only on
  certain roles).

**Verified:** markup and ARIA produced by the source (roles, states, properties, id
references), keyboard handlers, focus moves and restore, hidden/inert panels, native form
wiring, and the unit tests that exercise them (1174 tests).

**Not verified in this environment:** real browser and assistive-technology behavior. There
is no screen reader, and the demo is a WebAssembly SPA with no browser automation available
in this session, so the demo pages were inspected statically only. Announcement timing,
accessible-name computation as spoken by a screen reader, and visual focus indicators (the
library ships no CSS) still need the pending manual spot checks. Pointer gestures are
covered only by the in-memory DOM tests.

## Verdicts per component family

Verdict key: **Pass** = roles/states/keys match the pattern; **Note** = conforms but with a
documented deviation or a consumer responsibility; **Concerns** = a gap that should be
tracked or fixed (see findings).

### Static and display

| Family | APG pattern | Roles/states | Keyboard | Focus | Verdict |
| --- | --- | --- | --- | --- | --- |
| Button | Button | Native `<button>`; `type="button"` default; `disabled` + `data-disabled` | Native Enter/Space | Native | Pass |
| Link | Link | Native `<a>`; disabled: no `href`, `role="link"`, `aria-disabled` | Native Enter | Disabled anchor (no `href`) is not focusable | Pass |
| Separator | Separator | `role="separator"` + `aria-orientation`; decorative now `role="none"` + `aria-hidden` | n/a | n/a | Pass |
| Divider | Separator | `role="separator"`; `aria-orientation` only while vertical | n/a | n/a | Pass |
| Badge | (no APG; status text) | `role="status"`, `aria-label` from `TextValue` | n/a | n/a | Pass |
| Card | (no APG; grouping) | Root `aria-labelledby`/`aria-describedby` wired to Title/Description parts | n/a | n/a | Pass |
| Skeleton | (no APG; decorative) | `aria-hidden="true"`, state as `data-*` | n/a | n/a | Pass |
| Alert | Alert | `role="alert"` | n/a | n/a | Pass |
| Breadcrumbs | Breadcrumb | `<nav aria-label>`, `<ol>/<li>`, `aria-current="page"`, hidden separators | Native link keys | n/a | Pass |
| Progress | Progressbar/Meter | `role="progressbar"`, `aria-valuemin/max/now/text`, `aria-labelledby`; indeterminate omits now/text | n/a | n/a | Pass |
| Meter | Meter | `role="meter"`, `aria-valuemin/max/now/text`, `aria-labelledby` | n/a | n/a | Pass |
| Statistic | (no APG; live value) | Labelled root; value `aria-live="polite"` `aria-atomic`; trend decorative or a hidden sentence | n/a | n/a | Pass |
| Image | Image | Real `<img>` with `alt`; hidden until loaded; fallback `hidden` while not shown | n/a | n/a | Pass |

### Forms and fields

| Family | APG pattern | Roles/states | Keyboard | Focus | Verdict |
| --- | --- | --- | --- | --- | --- |
| FormControl | (form-control wiring) | `<label for>`, description/error ids into `aria-describedby`, error `role="alert"` | n/a | n/a | Pass |
| Text Field | Textbox | Native input/textarea; `aria-invalid/required/disabled/readonly/describedby`; native `required` | Native editing | Native | Pass |
| Password Input | Textbox + toggle | `type="password"` / `type="text"`, toggle `aria-pressed`, `aria-controls`, dynamic label | Native editing; toggle click | Toggle focusable | Pass |
| Search | Searchbox | `type="search"`, clear button named, group wrapper | Enter submits, Escape clears, clear button | Clear button returns focus to input | Pass |
| Checkbox | Checkbox | Native input, `indeterminate` property, `aria-invalid/required/disabled/describedby`, control div toggles | Space on input; click/Space on control focuses input | Native | Pass |
| Checkbox Group | Checkbox group | `role="group"`, `aria-labelledby/describedby/disabled/required`, select-all indeterminate | Native per item | Native | Pass |
| Switch | Switch | Button `role="switch"` + `aria-checked`, `aria-labelledby/describedby/invalid/required`; hidden input `aria-hidden`, `tabindex="-1"` | Enter/Space on the button | One tab stop (button) | Pass |
| Toggle Button | Button (toggle) | `aria-pressed`, `data-pressed`; in a group: roving `tabindex` | Native activation; arrows/Home/End move focus | Roving | Pass |
| Toggle Group | Toolbar-ish group | `role="group"`, roving tabindex, `data-orientation` | Arrows by orientation, Home/End | Roving | Pass |
| Radio Group | Radio group | `role="radiogroup"`, `aria-orientation/labelledby/describedby/required/disabled`; native radios, roving tabindex | Arrows move **and select**, Home/End, Space | Roving | Pass |
| Segmented Control | Radio group | `role="radiogroup"`, items `role="radio"` + `aria-checked`; group has no default name | Arrows move and select, Home/End, Space/Enter | Roving | Concerns |
| Rating | Radio group | `role="radiogroup"`, items `role="radio"` + `aria-checked`, hidden carrier input; group has no default name | Arrows/Home/End select and move, Space/Enter | Roving | Concerns |
| Number Field | Spinbutton | Input `role="spinbutton"` with `aria-valuemin/max/now/text`, `aria-invalid/required/disabled/readonly/describedby`; spin buttons named with `aria-controls` | Arrows, PageUp/Down, Home/End, Enter commit, Escape revert | Spin buttons `tabindex="-1"` return focus to input | Pass |
| OTP Field | Textbox group | `role="group"`, slots named "Digit N of M", roving tabindex, hidden carrier `aria-hidden`; per-slot label overrides the field `<label for>` name | Typing advances, Backspace/Delete, arrows, Home/End, paste distributes | Roving | Concerns |
| File Field | File upload / drop zone | `role="group"`, hidden file input (tabindex -1), drop zone `role="button"` + `aria-disabled`, named trigger/clear buttons | Trigger/zone activation; Enter/Space on the zone | Trigger/zone | Concerns |

### Overlays and menus

| Family | APG pattern | Roles/states | Keyboard | Focus | Verdict |
| --- | --- | --- | --- | --- | --- |
| Dialog | Dialog (modal) | Trigger `aria-haspopup="dialog"`/`aria-expanded`/`aria-controls`; native `<dialog aria-modal="true">`, `aria-labelledby/describedby` from rendered parts | Escape, Tab trapped by the native modal | Moves in on open, restores on close | Pass |
| Alert Dialog | Alert dialog | `role="alertdialog"`, `aria-modal`, labelled/described; backdrop dismissal ignored by default, opt-in `CloseOnBackdrop` on `AlertDialogContent` | Escape; focus starts on Cancel | Restores | Pass |
| Drawer | Dialog (modal) | Same as Dialog + placement/swipe dataset | Escape, Tab trapped | Restores | Pass |
| Popover | Dialog (non-modal) | Trigger `aria-haspopup="dialog"`/`expanded`/`controls`; content `role="dialog"`, `aria-labelledby`/`aria-describedby` from rendered `PopoverTitle`/`PopoverDescription`; hidden `aria-hidden` anchor proxy only with `PopoverAnchor` | Escape, Tab is free (no trap) | Focus enters, restores only if it was inside | Pass |
| Tooltip | Tooltip | Trigger `aria-describedby` while open; content `role="tooltip"`, top layer | Hover/focus; Escape | Never takes focus | Pass |
| Hover Card | (no APG; preview) | Trigger popover ARIA; content `role="dialog"` (Kobalte has no role) | Focus/hover intents; Escape | Doesn't steal focus by default (`AutoFocus=false`) | Note |
| Collapsible | Disclosure | Trigger `aria-expanded`/`aria-controls`; panel `role="region"`, `aria-labelledby`, `hidden` while closed (unless `ForceMount`); `data-state` plus the expanded pair | Click, Enter/Space (keydown; the native click after a key press is ignored once) | Native | Pass |
| Dropdown Menu | Menu button / Menu | Trigger `aria-haspopup="menu"`/`expanded`/`controls`; `role="menu"`; items `menuitem`, `menuitemcheckbox`, `menuitemradio`, groups/separators; sub triggers `aria-haspopup`/`expanded` | Arrows, Home/End, Enter/Space, Escape, Tab closes, typeahead | Roving, restores to trigger | Pass |
| Context Menu | Menu | Same menu roles; trigger plus an invisible `aria-hidden` anchor for point placement | ContextMenu/Shift+F10 opens; arrows | Restores to the visible trigger | Pass |
| Menubar | Menubar | Root `role="menubar"` + `aria-orientation`; triggers `role="menuitem"` with menu ARIA; `role="menu"` panels | ArrowLeft/Right + Home/End between triggers (vertical also Up/Down, with wrapping and disabled skipping); Down/Up open in horizontal, Enter/Space opens; Escape | Roving, restores | Note |
| Navigation Menu | Disclosure navigation | `<nav aria-label>`, list/items, trigger `aria-expanded`/`aria-controls`; panel has no role (Kobalte uses menus) | Arrows/Home/End, orientation open key, Escape restores trigger | Roving; panel links focused on open | Pass |
| Toast | Toast (live region) | `section role="region"` named, `tabindex="-1"`; toasts `role="status"` + `aria-live`/`aria-atomic`, labelled/described by rendered parts | Hotkey focuses region (F8 default); Escape dismisses a toast | Region focused by hotkey; dismiss returns focus there | Pass |

### Selection and navigation

| Family | APG pattern | Roles/states | Keyboard | Focus | Verdict |
| --- | --- | --- | --- | --- | --- |
| Tabs | Tabs | `role="tablist"` + `aria-orientation`/`data-orientation`; tabs `role="tab"` with `aria-selected`/`aria-controls`/`data-selected`, roving tabindex, root + per-tab disabled (`disabled`/`aria-disabled`/`data-disabled`); panels `role="tabpanel"` + `aria-labelledby`, `tabindex="0"`, `hidden` while inactive; `TabsIndicator` is `aria-hidden` | Automatic: Arrows/Home/End move and select; manual: arrows/Home/End move focus, Enter/Space selects; Tab leaves the list; RTL swaps horizontal arrows | Roving; panel `tabindex="0"` | Pass |
| Accordion | Accordion | Trigger button in a heading, `aria-expanded`/`aria-controls`, `aria-disabled` when locked; content `role="region"` + `aria-labelledby`, `hidden` while closed | Enter/Space native; arrows/Home/End move focus | Native | Pass |
| Select | Select-only combobox | Trigger `role="combobox"` + `aria-haspopup="listbox"`/`expanded`/`controls`/`aria-autocomplete="none"`; `role="listbox"`, options `aria-selected`, groups/labels, hidden form input | Arrows/Home/End/PageUp/Down, typeahead, Enter/Space/Tab select, Escape closes | Focus moves into the list (roving) and back to the trigger | Pass |
| Combobox | Editable combobox | Input `role="combobox"` + `aria-autocomplete="list"`/`expanded`/`controls`/`activedescendant`; listbox/options with `aria-selected`, groups, empty state | Arrows/Home/End, Enter selects, Escape closes, Tab leaves, typeahead/filtering by the caller | Virtual focus stays in the input | Pass |
| Multi Combobox | Multi-select combobox | Same as Combobox + listbox `aria-multiselectable="true"`, chips and remove buttons | Same + Backspace/chip removal | Virtual focus in the input | Pass |
| Pagination | Navigation | `<nav aria-label>`; page links `aria-current="page"`; disabled jump buttons native + `aria-disabled`; ellipsis glyph hidden with a visually hidden "More pages" | Native buttons/links | Native | Pass |
| Steps | Stepper (no APG pattern) | Triggers with `aria-current="step"` and `aria-controls`; content `aria-labelledby`; roving tabindex | Arrows/Home/End move focus only; Enter/Space/click activate | Roving | Concerns |

### Pointer, date and time

| Family | APG pattern | Roles/states | Keyboard | Focus | Verdict |
| --- | --- | --- | --- | --- | --- |
| Slider | Slider | Thumb `role="slider"` + `aria-valuemin/max/now/text`, `aria-orientation`, `aria-labelledby`, now `aria-disabled`; hidden form inputs | All four arrows, PageUp/Down, Home/End (multi-thumb neighbour-aware) | Thumb tab stop (roving-free, one per thumb) | Pass |
| Resizable | Window splitter | Handle `role="separator" tabindex="0"` + `aria-orientation`, `aria-controls` (preceding panel), `aria-valuemin/max/now/text` | Arrows, Shift+arrows, Home/End, Enter/Space toggles collapse | Handle itself | Pass |
| Calendar | Date grid | Table `role="grid"` + `aria-label`/`aria-multiselectable`/`aria-readonly`/`aria-disabled`; header row hidden; cells `role="gridcell"` with `aria-selected`/`aria-current="date"`/`aria-disabled`; day buttons labelled and roving | Arrows, PageUp/Down (± year with Shift), Home/End, Enter/Space | Roving tab stop, focus follows page changes | Pass |
| Date Field | Spinbutton date segments | `role="group"`; segments native inputs `role="spinbutton"` with `aria-label`, `aria-valuemin/max/now`, invalid/required/disabled/readonly/describedby, roving tabindex; separators presentation/hidden | Digits, arrows (focus and value), Backspace/Delete, distribution on paste | Roving | Concerns |
| Time Field | Spinbutton time segments | Same as Date Field, AM/PM segment with `aria-valuetext` | Same as Date Field | Roving | Concerns |
| Date Picker | Date picker dialog | Group; trigger `aria-haspopup="dialog"`/`expanded`/`controls`; popover content `role="dialog"`; calendar grid inside | Trigger keys; calendar grid keys; Escape closes | Focus moves into the panel (`AutoFocus`), returns to the trigger on close | Pass |

### Color

| Family | APG pattern | Roles/states | Keyboard | Focus | Verdict |
| --- | --- | --- | --- | --- | --- |
| Color Swatch | (no APG; decorative) | Plain `<span>` + `data-color`; no default role or name (Kobalte has `role="img"` + a name) | n/a | n/a | Note |
| Color Field | Textbox | Group; text input with `aria-invalid/required/disabled/readonly/describedby`; hidden carrier | Enter commits, Escape reverts; native editing | Native | Pass |
| Color Channel Field | Spinbutton | Input `role="spinbutton"` + `aria-valuemin/max/now/text`, `aria-disabled/readonly/describedby` | Arrows, PageUp/Down, Home/End, Enter/Escape | Native | Pass |
| Color Area | 2D slider (no APG) | Root `role="group"`; thumb focusable `role="presentation"` with `aria-label`; hidden range inputs are the sliders (`aria-roledescription`, values) | Arrows, PageUp/Down, Home/End | Thumb is the tab stop | Concerns |
| Color Slider | Slider | Root `role="group"`; composed Slider thumb with `role="slider"`, channel `aria-valuetext` override | Arrows, PageUp/Down, Home/End | Thumb | Pass |
| Color Wheel | Slider | Root `role="group"`; thumb `role="slider"` with `aria-valuemin/max/now/text`, label, now `aria-disabled`; hidden range input | Arrows, PageUp/Down, Home/End | Thumb | Pass |
| Color Swatch Picker | Listbox | Root `role="listbox"` (+ `aria-orientation` for stack, `aria-disabled`); items `role="option"` with `aria-selected`/`aria-disabled`/`aria-label`, roving tabindex; root name from the caller | Arrows (grid-aware), Home/End, Enter/Space | Roving | Pass |
| Color Picker | Dialog popover | Group; trigger `aria-haspopup="dialog"`/`expanded`/`controls`; content `role="dialog"`; composed widgets | Trigger keys, Escape | Focus moves in, returns to the trigger | Pass |

### Infrastructure

| Family | APG pattern | Roles/states | Keyboard | Focus | Verdict |
| --- | --- | --- | --- | --- | --- |
| Live Announcer | Live regions | Polite `role="status"` + `aria-live="polite"`; assertive `role="alert"` + `aria-live="assertive"` + `aria-atomic`; visually hidden | n/a | Never takes focus | Pass |
| I18n Provider | (no UI) | Provides translated default strings only; no DOM semantics of its own | n/a | n/a | Pass |

## Findings

19 findings: **0 blocker**, **4 major**, **15 minor**. Five were fixed in this audit
(marked *fixed*); the rest are reported for follow-up.

### Blocker

None.

### Major

| # | File:line | Finding | Fix | Status |
| --- | --- | --- | --- | --- |
| M1 | `Overlays/Menubar.cs:825` | `role="menubar"` owned plain buttons: the triggers had no `role="menuitem"`, violating the menubar pattern's required owned elements (Kobalte's `MenuTrigger` sets it inside a menubar). | Add `Attr("role", "menuitem")` to the trigger's own attributes (caller attributes still override). | *fixed* |
| M2 | `Overlays/Menubar.cs` (trigger row and `ContentKeyDown`) | Trigger-row and in-menu navigation always used ArrowLeft/ArrowRight; a vertical menubar should use ArrowUp/ArrowDown between triggers. The primitive `MenuTrigger` unconditionally handles ArrowDown/Up as "open", and `MenuContent` has no orientation. | Trigger row fixed: a vertical menubar routes ArrowUp/ArrowDown/Left/Right/Home/End in a capture-phase keydown listener with `StopPropagation` (suppressing the primitive open keys; ArrowLeft/Right keep their horizontal meaning and Enter/Space open). Inside an open menu items stay ArrowUp/Down and ArrowLeft/Right switch menus (the primitive content cannot rotate; needs primitive orientation). | *fixed* (trigger row; in-menu axis deferred to primitive) |
| M3 | `Forms/OTPField.cs:662`, `Forms/DateField.cs:1060`, `Forms/TimeField.cs:1107` | Each slot/segment has its own `aria-label` ("Digit 1 of 6", "Month", …), which wins over the native `<label for>` association, so the field's visible label is missing from the widget's accessible name (Kobalte prepends the field label to the segment name). | Include the label id in each slot's `aria-describedby` (or name via `aria-labelledby` of label + a hidden segment name). | open |
| M4 | `ColorUi/ColorArea.cs:671-687` | The only focusable element is the thumb with `role="presentation"`, `aria-label` and key handling but no value semantics; the actual `role="slider"` elements are `tabindex="-1"` hidden range inputs. This is Kobalte's exact markup, but a screen-reader user focusing the thumb hears a name without a role or value. | Give the thumb `role="slider"` (or `aria-valuetext`/values) and keep the hidden inputs as form carriers; needs a Kobalte-parity decision. | open |

### Minor

| # | File:line | Finding | Fix | Status |
| --- | --- | --- | --- | --- |
| m1 | `Navigation/Steps.cs:640` | `aria-controls` is published on every trigger, but `StepsContent` mounts only while its step is current (`:789-798`), so non-current triggers reference ids that are not in the DOM (the part's own docs say "while current"). The force-mount test intentionally cross-references all pairs, so this needs a design decision. | Publish `aria-controls` only while current, or keep all panels mounted with `hidden`. | open |
| m2 | `Overlays/MenuSubmenu.cs` (`RenderTrigger`, `RenderContent`) | Sub-trigger `aria-controls` would point at the submenu panel, but the primitive regenerates the content element's id internally (applied after caller attributes) and the core `Element` has no attribute read, so the id cannot be read or set. | Keep `aria-controls` omitted (the panel's `aria-labelledby` names the trigger) until the primitive exposes/accepts the content id; the pointer grace area is now ported (Kobalte's safe polygon and 300 ms timer). | open (documented) |
| m3 | `Forms/FileField.cs:562-568` | The drop zone (`role="button"`) handles Space to open the picker but does not prevent the page scroll that Space causes on a focused non-button element. | Prevent default for Space/Enter only; blocked by `ListenerFlags` being unconditional (framework support needed). | open |
| m4 | `Forms/FileField.cs:456-473` | The visually hidden, out-of-tab-order file input stays in the accessibility tree (no `aria-hidden`), unlike the other carrier inputs (Switch/OTP/Number/Rating), so AT users meet a second, hidden control. | Add `aria-hidden="true"` (the trigger/drop zone are the intended widget) or document it as the fallback control. | open |
| m5 | `Overlays/NavigationMenu.cs:781` | `aria-orientation` is published on `<nav>` (role `navigation`), which does not support that property; it is ignored. | Keep `data-orientation` on the nav and put `aria-orientation` on the list/menubar-like container. | open |
| m6 | `Separator.cs:29-32` | A decorative separator used `role="none"`, which drops semantics but does not hide the element from AT, despite the docs claiming it does. | Add `aria-hidden="true"` while decorative. | *fixed* |
| m7 | `Navigation/Calendar.cs:1303` | The day `<button>` published `aria-selected`, which `role="button"` does not support (the enclosing `td role="gridcell"` already carries it at `:1227`; Kobalte's trigger has none). | Remove it from the button and assert it on the gridcell. | *fixed* |
| m8 | `Pointer/Slider.cs:932-933` | The `span role="slider"` had no `aria-disabled` when disabled (only `data-disabled` and `tabindex="-1"`). | Publish `aria-disabled="true"` while disabled. | *fixed* |
| m9 | `ColorUi/ColorWheel.cs:594-595` | Same as m8 for the color-wheel thumb. | Publish `aria-disabled="true"` while effectively disabled. | *fixed* |
| m10 | `Overlays/Toast.cs:990` | The default region hotkey is F8; Kobalte uses F6, and the key is not announced anywhere (documented as the caller's job). | Consider F6 as the default and/or fold the hotkey into the region label. | open |
| m11 | `ColorUi/ColorSwatch.cs:83-101` | A swatch is a bare span with no role or accessible name (Kobalte publishes `role="img"` plus an Intl color name). Documented as a deviation because there are no color names. | Add `role="img"` and a fallback name (the CSS string, as `ColorSwatchPickerItem` already does). | open |
| m12 | `Overlays/HoverCard.cs:335-345` | Hover-card content is `role="dialog"` because it composes `PopoverContent`; Kobalte's hover card has no dialog role. Non-modal, so no focus trap, but the role implies more than a preview. | Allow the role to be overridden (already possible through attributes) or document a recommended role. | open |
| m13 | `Pointer/Resizable.cs:854-870` | The focusable separator has no accessible name by default (APG window splitter expects one, e.g. "Resize panels"); callers must add `aria-label`. | Add a default `aria-label` through `I18nKeys` or document the requirement on the handle. | open |
| m14 | `Forms/DateField.cs:405-433`, `Forms/TimeField.cs` (same handler) | Segments support arrows/Backspace/Delete but not Home/End/PageUp/PageDown, which Kobalte's spin-button segments implement. | Add Home/End (segment min/max) and Page keys (larger step) to the segment key path. | open |
| m15 | `Forms/SegmentedControl.cs:303-311`, `Forms/Rating.cs:400-410` | Both roots are `role="radiogroup"` with no default accessible name and no label part; the caller must splat `aria-label`. | Add an optional label part/prop (with an `I18nKeys` entry) or document the requirement on the roots. | open |

## Fixes applied in this audit

All fixes are covered by the existing test suites, with the assertions updated or added:

1. `Overlays/Menubar.cs`: menubar triggers now have `role="menuitem"` (asserted in
   `MenubarTests.Renders_the_menubar_with_roving_tabindex_slots_and_roles`).
2. `Navigation/Calendar.cs`: removed `aria-selected` from the day button; the gridcell keeps
   it (`CalendarTests.Selected_today_and_bounds_publish_their_data_and_labels` now asserts
   the gridcell carries it and the button does not).
3. `Separator.cs`: a decorative separator now carries `aria-hidden="true"`
   (`SeparatorTests.A_decorative_separator_is_hidden_from_assistive_technology`).
4. `Pointer/Slider.cs`: the thumb publishes `aria-disabled` while disabled
   (`SliderTests.Disabled_*`).
5. `ColorUi/ColorWheel.cs`: the thumb publishes `aria-disabled` while effectively disabled
   (`ColorWheelTests.Disabled_*`).

## Post-audit fixes

The remaining fixable findings were addressed afterwards (tests updated with them):

- **M3**: OTP slots, date segments and time segments are named with `aria-labelledby` (the
  field label id plus a visually hidden segment name), so the visible label stays in the
  accessible name; a caller `aria-label` still wins.
- **M4**: the ColorArea thumb is `role="slider"` with value semantics (a documented deviation
  from Kobalte, whose thumb is `role="presentation"`).
- **m1**: Steps publishes `aria-controls` only while its panel is mounted.
- **m2**: submenu sub triggers no longer publish a dangling `aria-controls` (the primitive content id cannot be read or set; kept documented, and the submenu pointer grace area is now ported).
- **m4**: the hidden FileField input is `aria-hidden`.
- **m5**: NavigationMenu keeps `data-orientation` on the nav and puts `aria-orientation` on
  the list.
- **m10**: the Toast region hotkey defaults to F6 and is folded into the region's default name.
- **m11**: ColorSwatch publishes `role="img"` and a default accessible name.
- **m13**: the Resizable separator has a default `aria-label`.
- **m14**: date/time segments support Home/End and PageUp/PageDown.
- **m15**: SegmentedControl and Rating roots have default group labels.

- **M2**: a vertical menubar routes ArrowUp/ArrowDown (plus ArrowLeft/ArrowRight, Home/End)
  between triggers in a capture-phase keydown listener and suppresses the primitive trigger's
  open keys; inside an open menu the primitive content still navigates items with
  ArrowUp/ArrowDown and switches menubar menus with ArrowLeft/ArrowRight (documented; Kobalte
  rotates the menu axes, which needs a primitive `MenuContent` orientation).

Still deferred, with reasons: **M2's in-menu axis** (the Menu primitive content has no
orientation), **m2's `aria-controls`** (the primitive content id cannot be read or set),
**m3** (per-key `preventDefault` is a framework gap) and **m12** (documented role override
for HoverCard content).

## Build and test results

Run after the fixes:

- `dotnet build`: **succeeded**, 0 warnings, 0 errors.
- `dotnet test`: **1186 passed**, 0 failed, 0 skipped (1174 before the post-audit fixes, plus
  the updated and added assertions).
