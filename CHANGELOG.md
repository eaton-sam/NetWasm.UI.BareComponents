# Changelog

All notable changes to NetWasm.UI.BareComponents are recorded here. The format follows
[Keep a Changelog](https://keepachangelog.com/) and the project uses
[Semantic Versioning](https://semver.org/).

## Versioning policy

- While the version is `0.x`, a minor release may change the public API; every such change is
  listed here. From `1.0` on, breaking changes need a major version.
- `NwUi`/`NwUi.Primitives` are upgraded together with this library. A consumer should cap the
  range (`[0.22.0, 0.23.0)`) as described in `AGENTS.md`.
- The public surface is everything documented in the generated XML docs under
  `NetWasm.UI.BareComponents` and `NetWasm.UI.BareComponents.{Date,Color}`; `internal` types (contexts, states,
  helpers) are not public API.

## Unreleased

### Added

- Vertical `Menubar` keyboard navigation: with `Orientation="vertical"`, ArrowUp/ArrowDown
  move between triggers (wrapping, skipping disabled triggers, Home/End) and switch the open
  menu while one is open, while ArrowLeft/ArrowRight keep their horizontal meaning. The
  trigger routes these keys in a capture-phase `keydown` listener with `StopPropagation` so
  the primitive `MenuTrigger` does not open the menu on ArrowUp/ArrowDown; Enter/Space open
  the focused menu. Inside an open menu item navigation stays ArrowUp/ArrowDown and
  ArrowLeft/ArrowRight switch menus (documented limit; Kobalte rotates the menu axes).
- Kobalte's submenu pointer grace area (safe polygon): each menu content tracks the
  horizontal pointer direction on `pointermove`, a sub trigger's `pointerleave` builds the
  polygon from the leave point and the open submenu panel's rect, and it is cleared after
  `SubmenuCoordinator.GraceMs` (300 ms). Parent items inside the polygon in the matching
  direction do not close the submenu, so a diagonal pointer path from the trigger into the
  submenu keeps it open for dropdown menu, context menu and menubar submenus.
- `PopoverTitle` and `PopoverDescription` parts for `Popover`: semantic `h2`/`p` elements
  with ids derived from the popover root's `UseId` (`<id>-title`/`<id>-description`),
  registered while rendered so `PopoverContent` publishes reactive
  `aria-labelledby`/`aria-describedby` only for the parts that exist (caller attributes still
  win).
- `PopoverAnchor` part for `Popover`: an optional element to anchor the content against
  instead of the visible trigger. The wrapper implements the primitive's trigger-only anchor
  through a hidden `aria-hidden` proxy trigger fixed over the anchor's measured rectangle
  (`data-slot="popover-anchor-proxy"`), re-measured on open, mount, resize, scroll and anchor
  resize; closing moves focus from the proxy back to the visible trigger.
- `AlertDialogContent.CloseOnBackdrop` (`Prop<bool>`, `false` by default, matching Kobalte's
  alert dialog): opt-in backdrop dismissal. A backdrop press/click on the dialog element
  itself (checked against the dialog's box with `GetRect`) closes through the shared open
  signal and reports the user change once.
- `TextMatch`, an ASCII case-insensitive filter helper for Combobox/MultiCombobox/Select
  callers: `Contains`, `StartsWith` and `Equals` over item text (`TextValue`), folding only
  `'A'`–`'Z'` with an ASCII loop and treating null/empty safely, so callers filter registered
  values without culture tables. The site Combobox/MultiCombobox demos and the sample demo
  pages now use it instead of `StringComparison.OrdinalIgnoreCase` or hand-rolled fold loops.

### Changed

- `Menubar` with `Orientation="vertical"` now navigates its trigger row with
  ArrowUp/ArrowDown as well as ArrowLeft/ArrowRight (with wrapping, Home/End and disabled
  skipping) instead of letting ArrowUp/ArrowDown open the focused menu; horizontal behavior
  is unchanged. Submenus of `DropdownMenu`, `ContextMenu` and `Menubar` now keep open when
  the pointer moves diagonally from a sub trigger into the submenu panel (pointer grace area,
  cleared after 300 ms). Sub triggers still omit `aria-controls` because the nested primitive
  generates the panel id and the core offers no attribute read.
- Upgraded to NetWasm.UI 0.22.0 (`NwUi`, `NwUi.Primitives`, `NwUi.Browser`, `NwUi.Testing` and
  `NwUi.AspNetCore`).
- `FileField` now reads picked and dropped files from `DomEvent.Files` using the framework's
  `NetWasm.UI.BrowserFile`, and its drop zone uses the files-only `ListenerFlags.PreventDefaultFiles`
  flag. The library's temporary `NetWasm.UI.BrowserFile` shim was removed; the type now comes
  from `NwUi` with the same namespace and public surface.
- `Collapsible` no longer wraps `NwUi.Primitives.Disclosure`; it is implemented locally as the
  `Collapsible`, `CollapsibleTrigger` and `CollapsibleContent` parts (breaking change: the root's
  `Trigger` slot and panel `ChildContent` are replaced by the part components). The content
  publishes `--nwui-collapsible-content-height` while open for CSS height animations, stays
  mounted with `hidden` while closed unless `ForceMount`, publishes `data-expanded`/`data-closed`
  alongside `data-state`, and in controlled mode no longer writes the caller's `Open` signal
  (write it back from `OnOpenChange`).
- `Tabs` no longer wraps `NwUi.Primitives.Tabs` (breaking change: the root's `Vertical` boolean is
  replaced by `Orientation` `"horizontal"`/`"vertical"`; controlled mode no longer writes the
  caller's `Value` signal - write it back from `OnValueChange`; ids use Kobalte's
  `-trigger-`/`-content-` shape). It gains `ActivationMode` (`"automatic"` default or
  `"manual"`, where arrows/Home/End move focus only and Enter/Space selects), root `Disabled`,
  optional `Id` for derived ids, `data-orientation`/`data-selected` on tabs and panels, and a new
  `TabsIndicator` part (a decorative span inside the list publishing the selected tab's measured
  geometry as `--nwui-tabs-indicator-left`/`-width` for horizontal or `-top`/`-height` for
  vertical as functional positioning for consumer CSS).

## [0.1.0] - 2026-12-13

First release: 60 Kobalte-parity component families plus extensions, all unstyled and
accessible, with 1174 unit tests and a demo app with one route per component.

The NuGet package is `NwUi.BareComponents`. Namespaces stay `NetWasm.UI.BareComponents`, the way
the `NwUi` packages use `NetWasm.UI.*` namespaces.

### Added

- **Foundations**: `Controllable<T>`, `DataState`, `Part` and `Presence` helpers; `FormControl`
  label/description/error wiring; `LiveAnnouncer`; `I18nProvider` with a plain string dictionary.
- **Display**: `Badge`, `Button`, `Card`, `Separator`, `Divider`, `Skeleton`, `Alert`,
  `Breadcrumbs`, `Progress`, `Meter`, `Statistic`, `Image`, `Link`.
- **Forms**: `TextField`, `PasswordInput`, `Search`, `Checkbox`, `CheckboxGroup`, `Switch`,
  `RadioGroup`, `ToggleButton`, `ToggleGroup`, `SegmentedControl`, `NumberField`, `FileField`,
  `OTPField`, `Rating`.
- **Overlays and navigation**: `Dialog`, `AlertDialog`, `Drawer`, `Popover`, `Tooltip`,
  `HoverCard`, `DropdownMenu`, `ContextMenu`, `Menubar`, `NavigationMenu`, `Toast`,
  `Collapsible`, `Tabs`, `Accordion`, `Select`, `Combobox`, `MultiCombobox`, `Pagination`,
  `Steps`, `Slider`, `Resizable`.
- **Date and time**: the pure `DateValue`/`TimeValue`/`DateMath` core, `Calendar`, `DateField`,
  `TimeField`, `DatePicker`.
- **Color**: the pure `ColorValue`/`Hsv`/`Hsl` core with multi-format parsing and WCAG contrast,
  `ColorSwatch`, `ColorArea`, `ColorSlider`, `ColorWheel`, `ColorChannelField`, `ColorField`,
  `ColorSwatchPicker`, `ColorPicker`.

### Known limitations

- `FileField` cannot read files from browser events on the pinned NwUi 0.21 (`DomEvent.Files`
  is not in the package yet); the API is ready behind one seam.
- No browser E2E toolchain yet; browser-only behavior is verified manually.
- English is the only built-in locale; other languages pass a message dictionary to
  `I18nProvider`.
