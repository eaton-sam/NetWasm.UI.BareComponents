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

### Changed

- Upgraded to NetWasm.UI 0.22.0 (`NwUi`, `NwUi.Primitives`, `NwUi.Browser`, `NwUi.Testing` and
  `NwUi.AspNetCore`).
- `FileField` now reads picked and dropped files from `DomEvent.Files` using the framework's
  `NetWasm.UI.BrowserFile`, and its drop zone uses the files-only `ListenerFlags.PreventDefaultFiles`
  flag. The library's temporary `NetWasm.UI.BrowserFile` shim was removed; the type now comes
  from `NwUi` with the same namespace and public surface.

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
