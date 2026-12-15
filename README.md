# NetWasm.UI.BareComponents

Unstyled, accessible components for NetWasm.UI, modeled on Kobalte.

The NuGet package is **`NwUi.BareComponents`**; the namespace is `NetWasm.UI.BareComponents`.

**[See the interactive docs/demo](https://eaton-sam.github.io/NetWasm.UI.BareComponents/)**

> [!WARNING]
> This library is an **AI-driven port of [Kobalte](https://kobalte.dev) to NetWasm.UI** and is
> **experimental**. The components were implemented by AI agents from Kobalte's source and tests,
> the API may change between releases, and it should not be used in production without your own
> review and testing.

## What it is

BareComponents is a headless component library for [NetWasm.UI](https://matengo.github.io/NetWasm.UI/).
It mirrors [Kobalte](https://kobalte.dev)'s component families, part names and prop semantics in C#
and `.nwui`, and is built on the primitives `NwUi.Primitives` already ships (Dialog, Popover,
Menu, Select, Combobox, Tabs, Accordion, Tooltip, FocusScope, RovingFocus, Typeahead and the rest)
instead of re-implementing their behavior.

- **Unstyled.** No CSS and no visual classes ship in the package. Components provide behavior,
  state and ARIA; you provide the looks.
- **Headless and accessible.** Every component implements the WAI-ARIA Authoring Practices pattern
  for its role: roles, states, keyboard handling, focus management and restore, and overlay
  dismissal.
- **Kobalte parity.** 60+ component families follow Kobalte's parts and prop semantics, with
  documented deviations where the platform differs.
- **Signal-first.** `Build()` and template markup run exactly once; controlled props take a
  `Signal<T>` and reactivity comes from signals read inside reactive lambdas. There is no
  re-render model.
- **Culture-free date and color cores.** `DateValue`/`TimeValue`/`DateMath` and
  `ColorValue`/`Hsv`/`Hsl` do their own ASCII-only parsing, arithmetic and formatting, without
  culture tables or `Intl`.

The library targets `netstandard2.1`, so the same components work in a `net10.0-netwasm` browser
app and in a plain `net10.0` test project.

## Install

```shell
dotnet add package NwUi.BareComponents
```

A browser app also references `NwUi.Browser` (the browser host and the `.nwui` source generator);
test projects reference `NwUi.Testing`.

## Quick start

In C#:

```csharp
using NetWasm.UI;
using NetWasm.UI.BareComponents;
using NetWasm.UI.Reactive;
using static NetWasm.UI.Html;

public sealed class SaveButton : Component
{
    private readonly Signal<bool> saved = new(false);

    protected override Node Build() =>
        new Button
        {
            Attributes = [Class("my-button")],
            OnClick = () => saved.Value = true,
            ChildContent = new Slot(() => Text(
                () => saved.Value ? "Saved" : "Save")),
        }.Render();
}
```

In `.nwui`:

```nwui
@using NetWasm.UI.BareComponents

<section class="my-app">
    <Button class="my-button" OnClick="@(() => saved.Value = true)">
        @(saved.Value ? "Saved" : "Save")
    </Button>
</section>

@code {
    private readonly Signal<bool> saved = new(false);
}
```

Ownable state follows the same triple everywhere: `Open`/`DefaultOpen`/`OnOpenChange`,
`Value`/`DefaultValue`/`OnValueChange`, `Checked`/`DefaultChecked`/`OnCheckedChange`. Pass a
`Signal<T>` for controlled use or a default for uncontrolled use; the callback fires only for user
changes. Caller attributes go on the root (e.g. `Attributes` in C#, attributes on the tag in
`.nwui`): `class` and `style` are joined with the component's own, and any other caller attribute
wins.

## Styling

The package ships no CSS. Every part publishes `data-slot="<part>"` plus its state as `data-*`
attributes (`data-state`, `data-disabled`, `data-checked`, `data-highlighted`,
`data-orientation`, `data-selected`, `data-pressed`, placement attributes, …) and ARIA
attributes, and exposes dynamic geometry and color as CSS custom properties
(`--nwui-slider-range-start`, `--nwui-panel-size`, `--nwui-color`, …) instead of inline styles.

Pass `class` to the parts you render, then style the class, the slot, or the state:

```css
.my-button {
  padding: 0.5rem 1rem;
  border-radius: 0.5rem;
  background: #18181b;
  color: #fff;
}

.my-button[data-disabled] {
  opacity: 0.5;
  cursor: not-allowed;
}

[data-slot="dialog-content"][data-state="open"] {
  /* … */
}
```

Boolean state attributes are empty attributes: present while the state is true and absent while
it is false, never `"false"`.

## Documentation

- Docs site: <https://eaton-sam.github.io/NetWasm.UI.BareComponents/> (see
  [Building from source](#building-from-source) to run it locally).
- [Accessibility audit](https://github.com/eaton-sam/NetWasm.UI.BareComponents/blob/main/docs/accessibility.md)
  (`docs/accessibility.md` in the repository): per-family WAI-ARIA verdicts, findings and fixed
  issues.

## Components

- **Display**: Badge, Button, Card, Divider, Image, Link, Meter, Progress, Separator, Skeleton,
  Statistic, Alert
- **Forms**: Checkbox, CheckboxGroup, Combobox, FormControl, FileField, MultiCombobox, NumberField,
  OTPField, PasswordInput, RadioGroup, Rating, Search, SegmentedControl, Select, Switch, TextField,
  ToggleButton, ToggleGroup
- **Navigation**: Accordion, Breadcrumbs, Pagination, Steps, Tabs
- **Overlays**: AlertDialog, Collapsible, ContextMenu, Dialog, Drawer, DropdownMenu, HoverCard,
  Menubar, NavigationMenu, Popover, Toast, Tooltip
- **Pointer**: Resizable, Slider
- **Date & time**: Calendar, DateField, DatePicker, TimeField (with the `DateValue`/`TimeValue`
  core)
- **Color**: ColorArea, ColorChannelField, ColorField, ColorPicker, ColorSlider, ColorSwatch,
  ColorSwatchPicker, ColorWheel (with the `ColorValue` core)
- **Infrastructure**: I18nProvider, LiveAnnouncer

## Accessibility

Accessibility is the library's product: components implement the WAI-ARIA Authoring Practices
pattern for their role, with roles, states, ARIA relationships, keyboard handling, focus
management and restore, and Escape/backdrop dismissal covered by unit tests in an in-memory DOM.
No visual appearance is imposed (the library ships no CSS), so visible focus indicators and other
styling remain the consumer's responsibility. See the
[accessibility audit](https://github.com/eaton-sam/NetWasm.UI.BareComponents/blob/main/docs/accessibility.md)
for per-family verdicts and the few documented deviations from Kobalte.

## Building from source

```shell
dotnet build                                                        # the solution (library + tests)
dotnet test                                                         # unit tests
dotnet pack src\NetWasm.UI.BareComponents -c Release -o artifacts   # the NuGet package
dotnet run --project samples\BareComponents.Server                  # demo at http://localhost:5180
```

The docs site is a standalone wasm app in `site/`:

```shell
dotnet run --project site        # serves the site at the root URL
dotnet nwui-dev                  # from site/; dev server with SPA fallback for deep links
```

The site is deliberately not in the solution file; build it standalone with `dotnet build site`.

## License

MIT. See the license metadata of the `NwUi.BareComponents` package.
