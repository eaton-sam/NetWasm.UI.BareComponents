# Browser Test Plan

Goal: exercise **every interactive component** in a real browser, catch behavior bugs (pointer,
keyboard, focus, ARIA state, overlay placement), and keep a regression suite. The library's unit
tests run against an in-memory DOM; this layer covers what only a browser can show.

## Known issues to reproduce first

| # | Issue | Reproduction | Expected | Notes |
|---|---|---|---|---|
| 1 | Context menu activates on left click | `/components/context-menu`: left-click the trigger area | Only right click, long press, Shift+F10 or the ContextMenu key opens it | Likely because the trigger composes the menu primitive's click toggle |
| 2 | Overlays flash at the top-left before positioning | Any overlay page: click the trigger, watch the first frame | The panel appears already placed (near the trigger) | Investigate whether it is the library wrappers or the example CSS showing the panel before placement |
| 3 | Snap drawer disappears / renders off screen; dragging selects text | `/components/drawer`: open the snap example, drag the panel | The drawer stays in the viewport at every snap point; dragging never starts a text selection | Check the snap offset math and whether the drag sets `user-select: none` / `touch-action` during the gesture |

Each confirmed issue gets a failing browser test first, then a fix.

## Harness

- New test project `tests/BareComponents.NetWasm.UI.BrowserTests` (`net10.0`, xUnit,
  `Microsoft.Playwright`). No npm: Playwright is a NuGet package and its browser is installed by
  `pwsh bin/Debug/net10.0/playwright.ps1 install chromium` (documented in the project README).
- `SiteFixture` (`IAsyncLifetime`), shared per test collection:
  1. `dotnet publish site -c Release -o <temp>` once per run (or reuse an existing publish via
     `BC_SITE_PUBLISH`), so the tested bytes are the real site.
  2. Start an in-process static server (`HttpListener`) over the publish folder with SPA fallback
     (`/components/x` -> `index.html`), correct MIME types (`.wasm`, `.mjs`, `.js`, `.css`,
     `.json`), on a free port.
  3. Launch Chromium: `PLAYWRIGHT_CHROMIUM` executable path when set (this environment has a
     headless Chromium), otherwise the Playwright-managed one.
  4. One page per test, with a helper that opens a route, waits for the app to render
     (`[data-slot]` or the page `h1`), and **asserts no console errors, page errors or failed
     requests** (404s included - that is how the Pages preload bug was found).
- Helpers: `Click`, `Hover`, `Press`, `Type`, `Drag(from, to)`, `OpenOverlay(trigger)`,
  `ExpectFocused(selector)`, `ExpectAttribute(selector, name, value)`, `Rect(selector)`.
- Coverage guard: a test reads `/components` in the browser, extracts every family link, and
  asserts each slug appears in `BrowserTestCatalog.All` (the test project's list). A family
  without a browser test fails the suite, so "every interactive component" stays true.
- Run: `dotnet test tests/BareComponents.NetWasm.UI.BrowserTests -c Release`. Serial execution
  (one browser, `[Collection]`), so the tests do not fight over ports.

## Interaction matrix

Every family that responds to input. Static families (Badge, Separator, Divider, Skeleton as
markup only) are covered by the page smoke test (renders, no console errors) only.

### Display

| Component | Interactions to test |
|---|---|
| Button | Click fires the counter; disabled button ignores clicks; keyboard Enter/Space. |
| Link | Follows href; guarded click while disabled does nothing; `aria-disabled` while disabled. |
| Card | Header action counter; parts render with `data-slot`. |
| Alert | Show/hide warning; `role="alert"` present only while shown. |
| Breadcrumbs | Links navigate; current item has `aria-current="page"`; separator toggles. |
| Image | Toggle good/broken source: img loads, then fallback shows on error; status readout. |
| Progress | +10% clamps at 100; indeterminate has no `aria-valuenow`. |
| Meter | +10 clamps at max; `data-low`/`data-high` thresholds change with the value. |
| Statistic | Increment updates the value; trend `data-direction` changes with sign. |

### Forms

| Component | Interactions to test |
|---|---|
| FormControl | Typing an invalid email shows the error part and `aria-invalid`; a valid one clears both. |
| TextField | Live validation, description/error ids in `aria-describedby`; disabled field ignores typing. |
| PasswordInput | Toggle switches type/`data-visible`/`aria-pressed`; caps-lock hint on an uppercase key. |
| Search | Enter fires the search callback; clear empties the input and returns focus. |
| Checkbox | Click toggles `checked`; indeterminate clears on toggle; disabled ignores clicks. |
| CheckboxGroup | Select-all goes none -> all, `indeterminate` when some; item values readout. |
| Switch | Click toggles `aria-checked` and the hidden input's checked state; Space toggles. |
| ToggleButton | Click toggles `aria-pressed`/`data-pressed`; disabled cannot press. |
| ToggleGroup | Single mode replaces the selection; multiple mode toggles; ArrowLeft/Right moves focus without selecting; Space selects. |
| RadioGroup | ArrowDown selects the next enabled radio; checked state and roving tabindex. |
| SegmentedControl | Click picks a segment; `data-state="active"`; disabled segment inert. |
| Rating | Click selects; hover previews; ArrowRight/Left steps; half step; read-only does not change. |
| NumberField | Spin buttons step; typing 250 with max 100 clamps on Enter; ArrowUp/Down/Home/End; increment disables at max. |
| OTPField | Typing advances; paste distributes; completion callback; Backspace retreats; Clear empties. |
| FileField | Clear all empties the controlled list; the input's `name` leaves with the list. |

### Navigation and selection

| Component | Interactions to test |
|---|---|
| Tabs | Click and arrows move and select; panel switches; disabled tab skipped. |
| Accordion | Trigger toggles its panel; single vs multiple; ArrowDown moves focus only. |
| Select | Opens, ArrowDown moves, Enter picks, Escape closes; typed typeahead; disabled option skipped. |
| Combobox | Typing filters, Enter picks, Escape clears; empty message; disabled option skipped. |
| MultiCombobox | Enter adds a chip, chip remove deletes it, Backspace removes the last. |
| Pagination | First/Previous/Next/Last and a page click; current page `aria-current`; Next disabled on the last page. |
| Steps | Next/Back and a trigger jump; `data-state` complete/current/upcoming. |

### Overlays

| Component | Interactions to test |
|---|---|
| Dialog | Opens (`:modal`), Escape closes, backdrop click closes, focus moves in and returns to the trigger. |
| AlertDialog | Backdrop click does NOT close; Cancel closes; Action closes and runs. |
| Drawer | Each placement pins to its edge (rect against the viewport); Escape closes; snap drag (known issue 3). |
| Popover | Opens on click, closes on Escape/outside click; placement `data-side`/`data-align`. |
| Tooltip | Hover opens after the delay; Tab focus opens instantly; Escape closes; `aria-describedby`. |
| HoverCard | Hover opens after the delay; leaving closes after the close delay; link inside is reachable. |
| Collapsible | Trigger toggles `hidden`/`aria-expanded`. |
| DropdownMenu | Opens, arrows move, Enter selects, checkbox and radio items toggle, submenu opens to the right, Escape closes and restores focus. |
| ContextMenu | Right click opens at the pointer; left click does nothing (known issue 1); keyboard opens; submenu. |
| Menubar | Two menus: ArrowLeft/Right switches while open; hover switching; one open at a time. |
| NavigationMenu | Hover opens after the delay, viewport shows only the active panel, indicator moves, Escape restores focus. |
| Toast | Show, action, promise resolves to success, close, F6 focuses the region, pause on hover. |
| LiveAnnouncer | Polite and assertive buttons write their regions. |

### Pointer, date and color

| Component | Interactions to test |
|---|---|
| Slider | Drag the thumb and the track; Arrow/Home/End; range thumbs clamp; vertical. |
| Resizable | Drag a handle resizes both panes within min/max; keyboard arrows; Enter collapses. |
| Calendar | Click a day; Arrow keys move; PageDown pages; disabled dates skipped; min/max limits. |
| DateField | Type into segments, arrow between them, Home/End/Page keys, invalid state. |
| TimeField | Segment spin, AM/PM toggle, 12/24 hour. |
| DatePicker | Trigger opens the calendar; picking commits and closes; Escape closes; focus returns. |
| ColorSwatch | Reactive `data-color`/`data-alpha`. |
| ColorArea | Pointer drag and arrows change the color. |
| ColorSlider | Drag and keys per channel. |
| ColorWheel | Ring press and arrows change the hue. |
| ColorChannelField | ArrowUp steps the channel; clamping at bounds. |
| ColorField | Invalid text keeps raw text with `data-invalid`; a valid value normalizes. |
| ColorSwatchPicker | Click a preset; arrows move the roving focus; Enter picks. |
| ColorPicker | Popover opens; picking a preset and moving the area update the trigger text; Escape closes. |
| I18nProvider | Switching the dictionary changes the rendered labels. |

## Per-test assertions (all pages)

1. Exactly one `h1` with the family name.
2. The live demo panel rendered (`data-slot` of the family root present).
3. At least one code block and one API table.
4. No console errors, page errors or failed requests (404 included).
5. Caller-visible state attributes update after each interaction (assert ARIA/`data-*`, not pixels,
   except the overlay placement and drawer rect checks which need geometry).

## Bug handling

- Confirm in the browser, then add the failing test.
- Fix small, clear defects in `src/` following AGENTS.md (unit test in the existing suite too when
  the behavior is testable in the fake DOM), or document the finding with a reproduction if it
  needs a design decision.
- Keep the library suite (1186 tests) and the site build green.

## Milestones

1. **Harness**: test project, fixture (publish + server + browser), helpers, coverage guard, and
   smoke tests for `/`, `/components`, `/api` and `/components/button`.
2. **Known issues**: reproduce 1-3, write the failing tests, fix 1 (context menu) and 3 (drawer),
   investigate 2 (overlay flash) and fix it if the cause is in our code.
3. **Batch A**: Display + Forms (all rows above).
4. **Batch B**: Navigation + Overlays.
5. **Batch C**: Pointer + Date + Color.
6. **Final run**: full suite green, report any remaining bugs with reproductions.

## Non-goals

- Visual regression screenshots (the rect assertions cover placement bugs).
- Screen reader testing (see `docs/accessibility.md`).
- Testing the demo app (the docs site demos are the target).
