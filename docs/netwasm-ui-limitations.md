# NetWasm.UI Limitations Affecting BareComponents
`NetWasm.UI.BareComponents` is built on **NetWasm.UI and `NwUi.Primitives` 0.22.0**. Some
Kobalte behavior cannot be ported exactly because of gaps in those packages. These are
framework limitations, not component defects; each component works around the gap where it
can and records the deviation in its XML docs (also in `PLAN.md` and
`docs/accessibility.md`).

File paths below are relative to `src/NetWasm.UI.BareComponents/` unless prefixed. The
pinned package API docs referenced as *NetWasm.UI.XML* / *NetWasm.UI.Primitives.XML* are the
`netstandard2.1` XML docs shipped with the `NwUi` and `NwUi.Primitives` 0.22.0 NuGet packages.

## Event data in the core
The `DomEvent` carries target/related-target node ids, `Key`, `Value`, `Values`,
`PointerType`, modifier booleans, `Button`, `Repeat`, `IsComposing` and (new in 0.22.0) the
file list (`Files`, `CarriesFiles`, `FilesCut`). Several other browser-event capabilities
Kobalte reads are still absent.

### File delivery — resolved in 0.22.0
- **Affected:** `FileField` (`FileField`, `FileFieldInput`, `FileFieldDropZone`).
- **Was missing in 0.21.0:** `DomEvent.Files`, the framework `BrowserFile` type and a
  files-only drop flag. The library shipped a mirroring `NetWasm.UI.BrowserFile` shim and
  returned empty from `FileFieldState.ReadEventFiles`, and the drop zone used the plain
  `PreventDefault` flag.
- **Now provided by 0.22.0:** `NetWasm.UI.BrowserFile` (`Name`, `RelativePath`, `Size`,
  `ContentType`, `LastModified`, `Id`, `Release`, `Keep`), `DomEvent.Files`/`CarriesFiles`/
  `FilesCut`, `ListenerFlags.PreventDefaultFiles`, `Binding.BindFile`, and the
  `NwUi.Primitives` `DropZone`, `FileEvents` and `FileValidators` helpers.
- **Library change:** the shim was deleted and `FileFieldState.ReadEventFiles` now returns
  `e.Files` (`Forms/FileField.cs`), so input `change` and drop events deliver picked and
  dropped files through the user-change path. The drop zone's `dragenter`/`dragover`/`drop`
  listeners use `ListenerFlags.PreventDefaultFiles`, which prevents the default only for
  file drags (text and links are dragged as usual).
- **Remaining note:** clearing the list does not reset the native picker's selection, so the
  input still publishes `name` only while the held list is non-empty. Browser files read from
  an event are held for the scope of the handler that read them unless released with
  `Release()`.
- **Impact:** none for file delivery; picking and dropping now update the file list in the
  browser.
- **Example:**

```csharp
// Forms/FileField.cs — the seam now reads the framework's files:
public static IReadOnlyList<BrowserFile> ReadEventFiles(DomEvent e) => e.Files;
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
OnWindow("pointermove", e => state.WindowPointerMove(e)); // no pointer id for setPointerCapture (0.22)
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

## Primitives seams and ownership (`NwUi.Primitives` 0.22)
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
- **Missing:** The menu primitive anchors panels to its own trigger element, not to a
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
- **Popover Anchor:** NwUi 0.22 has no separate anchor part, so `PopoverTrigger` is the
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

## What could be solved without NwUi.Primitives
The table splits the remaining limitations into the work this library can do itself with the
existing DOM API (`Html`, `Element`, `Attr`, listeners), work that needs a `NetWasm.UI` core
change (`DomEvent`, element queries, listeners or interop), and work that needs a
`NwUi.Primitives` seam. A verdict can be a combination; a limitation that is partly solvable
locally appears in both buckets. "Core" includes the JS-interop escape hatch where one exists,
but plain C# on the current DOM API cannot remove it. Package claims were checked against the
pinned `NetWasm.UI.XML` and `NetWasm.UI.Primitives.XML` docs (0.22.0).

| # | Limitation (affected component; source) | Verdict | What removes it |
| --- | --- | --- | --- |
| 1 | File delivery — `FileField` (`Forms/FileField.cs`) | resolved in 0.22 | `DomEvent.Files`/`BrowserFile` and `ListenerFlags.PreventDefaultFiles` now exist in 0.22.0; the shim was deleted and `ReadEventFiles` returns `e.Files`. |
| 2 | Pointer id/capture — `Slider`, `Resizable`, `Drawer`, `Toast`, `ColorArea`, `ColorWheel` (`Pointer/Slider.cs`, `Pointer/Resizable.cs`, `Overlays/Drawer.cs`, `Overlays/Toast.cs`, `ColorUi/ColorArea.cs`, `ColorUi/ColorWheel.cs`) | needs core | Pointer id on `DomEvent`. `Element.Call("setPointerCapture", …)` exists, but there is no id to pass to it. |
| 3 | Per-key `preventDefault` — `FileField`, `Slider`/`Resizable`/`ColorSlider`, `Combobox`/`MultiCombobox` (`Forms/FileField.cs`, `docs/accessibility.md` m3, `Navigation/Combobox.cs`) | needs core | Event-level or per-key cancel. `ListenerFlags.PreventDefault` is unconditional per listener; `PreventDefaultPlainClick` covers only plain clicks. |
| 4 | Wheel delta — `NumberField` (`Forms/NumberField.cs`) | needs core | Wheel delta fields on `DomEvent`; the event carries no delta, so the library cannot know the step direction. |
| 5 | Caps lock — `PasswordInput` (`Forms/PasswordInput.cs`) | needs core | Caps-lock/modifier-state on keyboard events; the library's letter-case guess is the most plain C# can do. |
| 6 | Caret position — `MultiCombobox` chips (`Navigation/MultiCombobox.cs`) | needs core | Input selection/caret read; the library has no API to read `selectionStart`/`selectionEnd` (only `Element.Select`). |
| 7 | Target queries — `Drawer` swipe guard (`Overlays/Drawer.cs`) | needs core | Tag/attribute/ancestor query by target node id. `DomEvent.TargetId` is only an integer and `Element.Contains` needs a handle; arbitrary caller controls cannot be inspected. |
| 8 | Form-reset notification — `TextField`, `Checkbox`, `Switch`, `RadioGroup`, `NumberField`, `Rating`, `OTPField`, `DateField`, `TimeField`, `ColorField`, Color widgets, `Slider` (`Forms/TextField.cs`, `Forms/NumberField.cs`, `Pointer/Slider.cs`, …) | needs core | A reset notification (or target-to-form association); without it a custom control cannot tell that its owning `<form>` reset. |
| 9 | Clipboard-text API — `OTPField` paste (`Forms/OTPField.cs`), site copy buttons (`site/SiteJs.cs`, `site/site.interop.mjs`) | needs core | Clipboard read/write in the core (or explicit JS interop; plain C# has no clipboard API). |
| 10 | Content text reading/filtering — `Combobox`, `MultiCombobox`, `Select`, menu typeahead in `DropdownMenu`/`ContextMenu`/`Menubar` (`Navigation/Combobox.cs`, `Navigation/MultiCombobox.cs`, `Navigation/Select.cs`, `Overlays/DropdownMenu.cs`) | ours to fix + needs primitive change | Filtering over registered `Value`/`TextValue` can be owned by the library wrapper (it can always own `Query`); reading rendered content and primitive typeahead/trigger text needs the primitive to expose item text (#83 in the primitive XML). |
| 11 | Primitive-owned keys: vertical `Menubar` and menu triggers — `Menubar`, `ContextMenu` (`Overlays/Menubar.cs`, `Overlays/ContextMenu.cs`, `docs/accessibility.md` M2) | ours to fix + needs primitive change | `ContextMenu` already proves capture-phase listeners with `StopPropagation` can suppress the primitive trigger; the same pattern can route vertical menubar keys. A clean trigger-key opt-out belongs in `MenuTrigger`. |
| 12 | Regenerated content ids and submenu placement — `DropdownMenuSubContent`, `ContextMenuSubContent`, `MenubarSubContent` (`Overlays/MenuSubmenu.cs`, `Overlays/DropdownMenu.cs`, `Overlays/ContextMenu.cs`, `Overlays/Menubar.cs`) | ours to fix + needs primitive change | Submenu placement and pointer-grace timing are library-side (rects + timers); `aria-controls` needs the primitive's content id to be controllable/exposed, and a row/virtual anchor belongs in `AnchoredPanel`. |
| 13 | Popover missing parts — `Popover`, `HoverCard` (`Overlays/Popover.cs`, `Overlays/HoverCard.cs`) | ours to fix + needs primitive change | Title/Description parts can be added locally (markup + ids wired through attributes; `Portal` is not needed for a native popover). A separate Anchor needs a primitive `Popover` anchor part/anchor prop. |
| 14 | Overlay handler props — `Popover`, `Dialog`, `AlertDialog`, `Drawer`, `DropdownMenu` (`Overlays/Popover.cs`, `Overlays/Dialog.cs`, `Overlays/AlertDialog.cs`, `Overlays/Drawer.cs`, `Overlays/DropdownMenu.cs`) | needs primitive change | Auto-focus, Escape-keydown and outside-interaction callbacks must come from the primitive; its content types expose no such props. |
| 15 | Collapsible parts/seams — `Collapsible` (`Overlays/Collapsible.cs`) | ours to fix + needs primitive change | A local disclosure (button + panel + open signal) would provide `Root`/`Trigger`/`Content` and CSS variables; keeping `NwUi.Primitives.Disclosure` needs attribute/slot seams on its trigger and panel. |
| 16 | Tabs parts/props — `Tabs`, `Tab`, `TabPanel` (`Navigation/Tabs.cs`) | ours to fix + needs primitive change | The wrapper can publish orientation on tabs/panels, propagate root `Disabled` through context, and measure an indicator locally (as `NavigationMenu` does). Manual activation and id control need the primitive's tabs options. |
| 17 | AlertDialog backdrop — `AlertDialog` (`Overlays/AlertDialog.cs`) | ours to fix + needs primitive change | The wrapper can detect a backdrop click on the native dialog (target check + `GetRect`) and write the shared open state; the clean fix is `CloseOnBackdrop` on `AlertDialogContent`, matching `DialogContent`. |
| 18 | NavigationMenu popover mismatch — `NavigationMenu` (`Overlays/NavigationMenu.cs`) | ours to fix | Already solved locally: the component renders its own panels, viewport, indicator and CSS variables because a primitive popover keeps closed content mounted. No framework change required. |

**Counts (18 limitations, counting both fully and partly):**

- **resolved in 0.22.0:** 1 (row 1).
- **needs core:** 8 (8 fully core-reliant; rows 2–9).
- **needs primitive change:** 8 (1 fully primitive-reliant, row 14; 7 partly, rows 10–13 and 15–17).
- **ours to fix:** 8 (1 fully ours, row 18; 7 partly, rows 10–13 and 15–17).

Rows 10–13 and 15–17 are the seven combinations (ours + primitive); rows 2–9 are core-only,
row 14 is primitive-only and row 18 is ours-only.

## Required NetWasm.UI changes
These are the remaining additions the framework would need, checked against the 0.22.0 package
XML docs: none of the members below exists in 0.22.0 apart from the file-events additions
delivered in that release (listed first). (Interface names are descriptive; the change is what
matters.)

### Core (`NetWasm.UI`)

- **File events (`FileField`, row 1): delivered in 0.22.0.** `BrowserFile`, `DomEvent.Files`
  (`CarriesFiles`, `FilesCut`), `ListenerFlags.PreventDefaultFiles`, `Binding.BindFile` and
  the `NwUi.Primitives` `DropZone`/`FileEvents`/`FileValidators` helpers now exist; the
  library's shim was removed and `Forms/FileField.cs` uses them.
- **Pointer identity and capture (`Slider`, `Resizable`, `Drawer`, `Toast`, `ColorArea`,
  `ColorWheel`, row 2):** add a pointer id to `DomEvent` for `pointer*` events and typed
  `SetPointerCapture`/`ReleasePointerCapture` helpers (or document `Element.Call` for them,
  which already exists but has no pointer id to pass). `DomEvent.PointerType` exists; no
  pointer id or capture property exists.
- **Event-level/per-key `preventDefault` (`FileField`, `Slider`, `Resizable`, `ColorSlider`,
  `Combobox`, `MultiCombobox`, row 3):** let a listener cancel the default for selected keys
  (or expose a cancelable event to the handler). The 0.22.0 `ListenerFlags` values are
  `PreventDefault` (unconditional), `StopPropagation`, `PreventDefaultPlainClick` (plain
  clicks only), `PreventDefaultFiles` (file drags/pastes only), `Capture` and `Passive`;
  there is no per-key/event-level cancel.
- **Wheel delta (`NumberField`, row 4):** add wheel delta fields (`deltaX`/`deltaY`) to
  `DomEvent`. The pinned `DomEvent` has no wheel data.
- **Caps-lock/modifier state (`PasswordInput`, row 5):** add CapsLock (or
  `getModifierState`-style modifier state) to keyboard events. `DomEvent` currently exposes
  `Ctrl`, `Shift`, `Alt`, `Meta` and `Modifiers` only.
- **Caret/selection position (`MultiCombobox` chips, row 6):** expose the input's
  `selectionStart`/`selectionEnd` (and a set-caret counterpart). `Element` has `Select` (select
  all) but no caret/selection read.
- **Target element queries by node id (`Drawer` swipe guard, row 7):** add queries from a
  `DomEvent` target/related-target node id to tag name, attribute and ancestor/closest
  element. `DomEvent.TargetId` is only an id; `DomEvent.IsTarget` compares one known handle;
  `Dom.IDomQueries` exposes only `GetRect`, `ActiveElementId`, `Contains` and `Viewport`.
- **Form-reset notification (`TextField`/`Checkbox`/`NumberField`/…, row 8):** notify custom
  controls when their owning form resets (or provide the form-owner/ancestor lookup and target
  mapping needed to associate a `reset` event with the control). No such notification exists
  in `NetWasm.UI.XML`; `Forms.Form.Reset` only resets the core form model.
- **Clipboard text (`OTPField`, row 9):** add clipboard read/write text API to the core.
  Nothing in `NetWasm.UI.XML` exposes the clipboard; the site currently uses its own
  `[JSImport]` (`site/SiteJs.cs`, `site/site.interop.mjs`).

### Primitives (`NwUi.Primitives`)

0.22.0 added only the file helpers (`DropZone`, `FileEvents`, `FileValidators`); the items
below are still absent.

- **`AnchoredPanel` virtual anchor / `getAnchorRect` (submenus, rows 12–13):** let an
  anchored panel take a caller element or computed rect instead of only its own trigger
  element. `AnchoredPanel.Anchor`/`Position` only measure the bound element; there is no
  virtual-anchor or rect provider. This also gives submenus a real row anchor and lets
  `ContextMenu` drop its hidden second trigger.
- **Menu content id control (submenus, row 12):** let `MenuContent` accept a caller id (or
  expose its generated id) so a sub trigger can point `aria-controls` at it. The primitive
  generates the id internally; `MenuContent` has only placement props.
- **Trigger click/keydown opt-out (`Menubar`/`ContextMenu`, row 11):** let `MenuTrigger` opt
  out of the left-click toggle and the ArrowUp/ArrowDown/Enter/Space open keys (or configure
  its open keys). `MenuTrigger` has no such props; the primitive unconditionally owns them.
- **Item text exposure for typeahead/selection (`Combobox`, `MultiCombobox`, `Select`, menu
  typeahead, row 10):** read the rendered item content (or expose an item text accessor) when
  `TextValue` is not set, for typeahead, picked/trigger text. `TextValue` already exists on
  menu/select/combobox items, but the primitive cannot read content text (the primitive XML
  references issue #83) and does not filter options itself.
- **Disclosure attribute/slot seams (`Collapsible`, row 15):** accept caller attributes,
  data slots and content hooks for the trigger and panel (and optionally content-size CSS
  variables). `Disclosure` exposes only `Open`/`DefaultOpen`/`OnOpenChange`/`Disabled`,
  `Trigger` and `ChildContent`; its trigger/panel markup has no seam.
- **Tabs options/parts (`Tabs`, row 16):** add manual activation mode, root-level `Disabled`,
  an indicator part (or selected-tab geometry/CSS variables), and id control/prefix (the
  current ids are generated and `Tab.Value` must be id-safe). `Tabs` currently has only
  `Value`/`DefaultValue`/`OnValueChange`/`Vertical`/`Dir`, and `Tab.Disabled` is per tab.
- **Popover `Anchor` part (row 13):** allow a separate anchor element for
  `PopoverContent` instead of always using `PopoverTrigger`. `Primitives.Popover` has only
  `PopoverTrigger`, `PopoverContent` and `PopoverClose`; no `Anchor` part.
- **AlertDialog backdrop-dismiss prop (row 17):** add `CloseOnBackdrop` to
  `AlertDialogContent` (or its root) like `DialogContent.CloseOnBackdrop` already exists;
  `AlertDialogContent` currently hard-codes no backdrop close.
- **Overlay event-handler hooks (row 14):** add handler props for auto-focus on open, focus
  restore/callbacks on close, Escape keydown and outside interaction on the overlay content
  (Popover, Dialog, AlertDialog, Drawer, menu). `DialogContent`/`PopoverContent` expose only
  the `AutoFocus` boolean; no handler props exist. `PopoverContent` and `MenuContent` also
  generate their ids, so caller `id` props do not win.
