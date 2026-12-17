# NetWasm.UI Limitations Affecting BareComponents
`NetWasm.UI.BareComponents` is built on **NetWasm.UI and `NwUi.Primitives` 0.21.0**. Some
Kobalte behavior cannot be ported exactly because of gaps in those packages. These are
framework limitations, not component defects; each component works around the gap where it
can and records the deviation in its XML docs (also in `PLAN.md` and
`docs/accessibility.md`).

File paths below are relative to `src/NetWasm.UI.BareComponents/` unless prefixed. The
pinned package API docs referenced as *NetWasm.UI.XML* / *NetWasm.UI.Primitives.XML* are the
`netstandard2.1` XML docs shipped with the `NwUi` and `NwUi.Primitives` 0.21.0 NuGet packages.

## Event data in the core
The pinned `DomEvent` carries only the values in its API docs (target/related-target node
ids, `Key`, `Value`, `Values`, `PointerType`, modifier booleans, `Button`, `Repeat`,
`IsComposing`). Several browser-event capabilities Kobalte reads are absent.

### File delivery: no `DomEvent.Files` or `BrowserFile`
- **Affected:** `FileField` (`FileField`, `FileFieldInput`, `FileFieldDropZone`).
- **Missing:** `DomEvent.Files` and the framework `BrowserFile` type are upstream-unreleased
  in 0.21.0, so `change` and `drop` events carry no files (`Forms/BrowserFile.cs`,
  `Forms/FileField.cs`, `PLAN.md` Risks). The drop zone also lacks a files-only
  `PreventDefaultFiles` flag and uses the plain `PreventDefault` flag.
- **Workaround:** The library ships a mirroring `NetWasm.UI.BrowserFile` shim (same
  constructor/properties, no-op `Release()`). The input and drop zone call one seam,
  `FileFieldState.ReadEventFiles(DomEvent)`, returning empty on 0.21 (`Forms/FileField.cs`);
  files still arrive through `DefaultFiles`/controlled `Files` and `HandleFiles`. Since the
  native picker's value cannot be cleared through the framework, the input publishes `name`
  only while the file list is non-empty, so a cleared field stops submitting.
- **Impact:** In a real 0.21 browser, picking or dropping a file does not update the file
  list; validation, previews and submission of user-picked files require the framework fix
  or a caller-provided handler.
- **Example:**

```csharp
// Forms/FileField.cs — the one-line seam once the package ships file events:
public static IReadOnlyList<BrowserFile> ReadEventFiles(DomEvent e) => Empty; // => e.Files
```

### No pointer capture (and no pointer id)
- **Affected:** `Slider`, `Resizable`, `Drawer`, `Toast` swipe, `ColorArea`, `ColorWheel`
  (and `ColorSlider` via `Slider`); `PLAN.md` Risks.
- **Missing:** `DomEvent` has no pointer id and there is no pointer-capture call;
  `ListenerFlags` only has capture-phase/passive/prevent-default options
  (`Pointer/Slider.cs`, `Pointer/Resizable.cs`, `ColorUi/ColorArea.cs`,
  `ColorUi/ColorWheel.cs`, `Overlays/Toast.cs`, `Overlays/Drawer.cs`).
- **Workaround:** Drags capture the rect/size at `pointerdown` and use window
  `pointermove`/`pointerup` listeners with the absolute pointer position (Slider,
  ColorArea, ColorWheel) or deltas (Resizable, Drawer, Toast). Consumer CSS must set
  `touch-action: none` on the drag surface (the library ships no styles).
- **Impact:** A mid-drag track resize uses the captured rect, touch gestures can claim the
  drag unless CSS opts out, and `window` listeners remain active for the whole gesture.
- **Example:**

```csharp
OnWindow("pointermove", e => state.WindowPointerMove(e)); // no setPointerCapture in 0.21
```

```css
[data-slot="slider-track"] { touch-action: none; }
```

### No per-key `preventDefault`
- **Affected:** `FileField` drop zone (Space), `Slider`/`Resizable`/`ColorSlider` (arrows),
  `Combobox`/`MultiCombobox` inputs (arrows, Enter) and the primitive `ComboboxInput`.
  See `Forms/FileField.cs`, `docs/accessibility.md` m3,
  `tests/NetWasm.UI.BareComponents.BrowserTests/InteractionBrowserHelpers.cs` (issue #78),
  `Navigation/Combobox.cs`, and *NetWasm.UI.Primitives.XML* (`ComboboxInput` remarks).
- **Missing:** `ListenerFlags.PreventDefault` is unconditional per listener; there is no
  per-key cancel, so a handler cannot cancel the default of Space/Enter only
  (*NetWasm.UI.XML* `ListenerFlags`).
- **Workaround:** None in the library: Space on a focused drop zone opens the picker but
  can scroll the page; arrow keys on sliders/handles can scroll the page (browser tests
  wait for scroll to settle); combobox arrows also move the input caret and Enter inside a
  `<form>` can submit it.
- **Impact:** Incidental page scrolling during keyboard use and stray form submission from
  combobox inputs.

```csharp
OnKeyDown(e => { if (e.Key == "Enter" || e.Key == " ") OpenPicker(); }); // scroll not cancelled
```

### No wheel delta
- **Affected:** `NumberField` (`Forms/NumberField.cs` class and `NumberFieldInput` remarks).
- **Missing:** Framework events carry no wheel delta, so step direction cannot be known.
- **Workaround / impact:** Wheel stepping is omitted; use the increment/decrement buttons
  and ArrowUp/ArrowDown/PageUp/PageDown instead. Kobalte's mouse-wheel stepping does
  nothing here.

### Other missing event inputs (caps lock, caret, target queries)
- **Caps lock in `PasswordInput`** (`Forms/PasswordInput.cs`): browsers expose
  `getModifierState("CapsLock")`, but `DomEvent` carries only Ctrl/Shift/Alt/Meta. The
  component guesses from `keydown` (a single ASCII letter whose case disagrees with Shift
  sets `data-caps-lock`, cleared on blur), so the hint needs a typed letter, can misread
  on-screen keyboards/dead keys/shift-mapped layouts, and is unknown before the first key.
  Example: `OnKeyDown(e => state.UpdateCapsLock(e.Key, e.Shift));`
- **Caret position in `MultiCombobox` chips** (`Navigation/MultiCombobox.cs`): a component
  cannot read the input caret, so Arrow navigation between chips is unsupported; each
  chip's remove button is in the tab order and Backspace in an empty input removes the
  last chip.
- **Target queries in `Drawer` swipe guard** (`Overlays/Drawer.cs`): `DomEvent` carries only
  the target's node id — no tag, attribute or ancestor query — so Kobalte's
  `locationIsDraggable` ancestor walk cannot be ported for arbitrary caller markup. The
  guard covers non-primary buttons, backdrop presses and `DrawerClose` only, so a swipe
  starting on arbitrary caller-rendered controls in the panel can begin a drag.

## Forms, selection and text
### No form-reset notification for custom controls
- **Affected:** `TextField`, `Checkbox`, `CheckboxGroup`, `Switch`, `RadioGroup`,
  `NumberField`, `Rating`, `OTPField`, `DateField`, `TimeField`, `ColorField`, `ColorArea`,
  `ColorSlider`, `ColorWheel`, `ColorPicker`, `Slider`. Each class remarks says "there is no
  form-reset listener in NetWasm.UI" (`Forms/TextField.cs`, `Forms/Checkbox.cs`,
  `Forms/CheckboxGroup.cs`, `Forms/NumberField.cs`, `Forms/OTPField.cs`, `Forms/Switch.cs`,
  `Forms/RadioGroup.cs`, `Forms/Rating.cs`, `Forms/DateField.cs`, `Forms/TimeField.cs`,
  `ColorUi/ColorField.cs`, `ColorUi/ColorArea.cs`, `ColorUi/ColorSlider.cs`,
  `ColorUi/ColorWheel.cs`, `ColorUi/ColorPicker.cs`, `Pointer/Slider.cs`).
- **Missing:** No form-reset listener/notification for custom controls.
- **Workaround:** `Select`, `Combobox` and `MultiCombobox` restore through their native
  hidden-input path (`Navigation/Select.cs`, `Navigation/Combobox.cs`,
  `Navigation/MultiCombobox.cs`). Others need a controlled signal or caller restore.
  `FileField`'s native picker value cannot be reset either; gating `name` on a non-empty
  list stops a cleared field from submitting (`Forms/FileField.cs`).
- **Impact:** A native `<form>` reset does not restore the listed controls to their
  `Default*` values.
- **Example:** an uncontrolled `new NumberField { DefaultValue = 1 }` keeps its typed
  value after form reset; `new NumberField { Value = valueSignal }` lets the caller restore
  it (same pattern for the other controls).

### No clipboard-text API in the core
- **Affected:** `OTPField` paste (`Forms/OTPField.cs`: "no clipboard-text API is exposed");
  the docs site's copy buttons (outside the library).
- **Missing:** No clipboard wrapper in NetWasm.UI, so the site declares its own
  `[JSImport("copyText", "site.interop")]` calling
  `navigator.clipboard?.writeText(text)` (`site/SiteJs.cs`, `site/site.interop.mjs`).
- **Workaround:** `OTPField` relies on the native multi-character `input` event (slots
  have no `maxlength`) so a paste/autofill arrives whole and distributes across slots.
- **Impact:** Ctrl+V/context-menu paste works through the input event, but an explicit
  paste/copy button needs caller JS interop and C# cannot access the clipboard directly.
- **Example:**

```csharp
[JSImport("copyText", "site.interop")] public static extern void CopyText(string text);
```

### No content-text reading; caller-side filtering and explicit `TextValue`
- **Affected:** `Combobox`, `MultiCombobox`, `Select`, and menu typeahead in
  `DropdownMenu`/`ContextMenu`/`Menubar`.
- **Missing:** Primitives cannot read the text of rich item content and do not filter
  options themselves; typing only updates `Query` and opens the list
  (`Navigation/Combobox.cs`, `Navigation/MultiCombobox.cs`, `Navigation/Select.cs`). The
  primitive reads `TextValue` for the trigger text, picked value and typeahead; items
  without it fall back to `Value` (Select/Combobox) or are skipped by typeahead until the
  primitive reads rendered text (`Overlays/DropdownMenu.cs`).
- **Workaround:** The caller owns `Query`, filters and renders matching items reactively,
  keyed by the query so build order matches display order (navigation follows build order,
  not DOM order). Items with rich content or icons set `TextValue` explicitly.
- **Impact:** Matching logic lives in application code, and a label differing from `Value`
  needs `TextValue` or it is matched/displayed by bare value.
- **Example:**

```razor
<Combobox Query="@query" DefaultValue="C#">
    <ComboboxContent>
        @foreach (var lang in Languages.Where(l => Matches(l, query.Value)))
        {
            <ComboboxItem @key="@(query.Value + "|" + lang)" Value="@lang" TextValue="@lang" />
        }
        <ComboboxEmpty>No language matches.</ComboboxEmpty>
    </ComboboxContent>
</Combobox>
```

## Primitives seams and ownership (`NwUi.Primitives` 0.21)
### Primitive-owned keys: vertical `Menubar` and menu triggers
- **Affected:** `Menubar` (`Overlays/Menubar.cs`), `ContextMenu` (`Overlays/ContextMenu.cs`).
- **Missing:** The primitive `MenuTrigger` unconditionally owns ArrowUp/ArrowDown as its
  open keys, leaving no way for a vertical menubar to use ArrowUp/ArrowDown between
  triggers while ArrowLeft/Right enter menus (`Overlays/Menubar.cs`,
  `docs/accessibility.md` M2).
- **Workaround:** `Menubar` always navigates triggers with ArrowLeft/ArrowRight and
  Home/End; `Orientation="vertical"` only publishes `data-orientation`/`aria-orientation`.
  `ContextMenu` adds capture-phase `click`/`keydown` listeners to swallow the primitive
  trigger's toggle and ArrowDown/ArrowUp/Enter/Space keys, leaving right-click/Shift+F10
  (`Overlays/ContextMenu.cs`).
- **Impact:** A vertical menubar's keyboard model does not match APG menubar keys
  (`M2` open/deferred); arrow keys between triggers stay horizontal.
- **Example:** `<Menubar Orientation="vertical">` publishes vertical state attributes, but
  ArrowLeft/ArrowRight still move between triggers while ArrowUp/ArrowDown open a menu.

### Regenerated content ids and submenu placement
- **Affected:** `DropdownMenuSubContent`, `ContextMenuSubContent`, `MenubarSubContent`
  via `Overlays/MenuSubmenu.cs` (`DropdownMenu`, `ContextMenu`, `Menubar`).
- **Missing:** The 0.21 menu primitive anchors panels to its own trigger element, not to a
  row, regenerates the content element's id internally, and exposes no submenu placement
  hook, pointer-grace area or shortcut part (`Overlays/MenuSubmenu.cs`,
  `Overlays/DropdownMenu.cs`, `Overlays/ContextMenu.cs`, `Overlays/Menubar.cs`).
- **Workaround:** Submenu placement is computed locally next to the trigger row (flipping
  on collision); sub triggers omit `aria-controls` because the primitive overwrites the
  panel id (they still use `aria-labelledby`); shortcut hints are labelled markup; there
  is no pointer-grace area.
- **Impact:** Submenu placement is library code, `aria-controls` is absent on sub
  triggers, a diagonal pointer path closes the submenu, and shortcuts are visual only.
- **Example:** `<DropdownMenuSubContent Side="right" Align="start">` places itself from the
  row; shortcut content is plain labelled markup such as
  `<DropdownMenuItem>Copy <span aria-hidden="true">Ctrl+C</span></DropdownMenuItem>`.

### Missing parts and seams: Popover, Collapsible, Tabs, Dialog/AlertDialog, NavigationMenu
- **Affected:** `Popover`, `HoverCard`, `Collapsible`, `Tabs`, `Accordion`, `Dialog`,
  `AlertDialog`, `Drawer`, `NavigationMenu`.
- **Popover Anchor:** NwUi 0.21 has no separate anchor part, so `PopoverTrigger` is the
  anchor; no `Portal` (content is a native top-layer popover), no `Title`/`Description`
  parts, and no `onOpenAutoFocus`/`onCloseAutoFocus`/`onEscapeKeyDown`/outside-interaction
  handler props (the primitive does not expose them; same handler gap on `Dialog`,
  `AlertDialog`, `Drawer`, `DropdownMenu`). *Impact:* no anchoring to a separate element;
  give content `aria-label`/`aria-labelledby` yourself (`Overlays/Popover.cs`).
- **Collapsible parts:** The primitive renders trigger and panel itself with no seam to
  attach caller attributes or `data-slot`, so there are no `Root`/`Trigger`/`Content`
  parts. `Collapsible` uses the primitive's two-slot API (`Trigger` + `ChildContent`), puts
  `data-slot="collapsible"` on the one part carrying caller attributes, and styles through
  root selectors; no `--kb-collapsible-content-height`/`-width` variables or height
  animation (`Overlays/Collapsible.cs`).
- **Tabs:** No `Indicator` part, activation is always automatic (no manual mode), no root
  `disabled` prop (per-tab only), ids are generated so `Tab.Value` must stay id-safe, and
  orientation is published only on root and list (`Navigation/Tabs.cs`).
- **AlertDialog backdrop:** The primitive hard-codes "backdrop click does not close", so
  there is no `CloseOnBackdrop` prop (`Overlays/AlertDialog.cs`).
- **NavigationMenu:** `NwUi.Primitives.Popover` keeps closed content in the DOM, which
  does not fit the indicator/viewport model; the component renders its own panels and
  computes viewport/indicator geometry and CSS variables locally (`Overlays/NavigationMenu.cs`).
- **Example:** `<Popover><PopoverTrigger>Open</PopoverTrigger><PopoverContent
  aria-label="Filters" Side="bottom">…</PopoverContent></Popover>` — the trigger is also the
  anchor, and the content needs its own accessible name.

## Overlay first-frame flash (investigation result)
- **Affected:** anchored popovers/panels — `Popover`, `DropdownMenu`, `ContextMenu`,
  `Tooltip`, `Select`, `DatePicker`, `ColorPicker`; `Dialog`/`AlertDialog` are centered by
  CSS and `Drawer` is edge-pinned (`tests/NetWasm.UI.BareComponents.BrowserTests/OverlayFlashBrowserTests.cs`).
- **Finding:** A known issue reported overlays flashing at the top-left before positioning.
  An rAF probe over the live Release site in Chromium 153.0.8010.12 (Playwright 1.63)
  showed the first painted open frame already has its final inline placement and expected
  rect, never `(0, 0)`. Root cause is not in the BareComponents wrappers: `AnchoredPanel`
  (`NwUi.Primitives`) calls `showPopover()` then `Position()` synchronously in the same
  `OnMount` task, and `Position()` reads rects (flushing the queued style op) and sets
  inline top/left before paint
  (`tests/NetWasm.UI.BareComponents.BrowserTests/OverlayFlashBrowserTests.cs`).
- **Workaround / impact:** None needed on the pinned versions; no flash is observable. The
  probe test stays skipped as a future-browser regression check. If a future browser or
  framework paints between show and position, a "hidden until positioned" hook belongs in
  `NwUi.Primitives.AnchoredPanel`, which this library cannot change.
- **Example:**

```csharp
[Fact(Skip = "Not reproducible on Chromium 153 / Playwright 1.63: first painted open frame is already placed; kept as a probe for future browsers.")]
public async Task Popover_first_painted_frame_is_already_near_the_trigger() { /* probe */ }
```
