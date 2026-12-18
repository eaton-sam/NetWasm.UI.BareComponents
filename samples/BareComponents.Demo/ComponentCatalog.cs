using System;
using BareComponents.Demo.Pages.Components;
using NetWasm.UI;

namespace BareComponents.Demo;

/// <summary>One demo page: where it lives, what it is called, and how to build it.</summary>
public sealed class ComponentCatalogEntry
{
    /// <summary>Creates one catalog entry.</summary>
    /// <param name="slug">The URL segment under <c>/components/</c>.</param>
    /// <param name="name">The display name shown in the sidebar and on the home index.</param>
    /// <param name="description">A one-line summary of the component.</param>
    /// <param name="create">Builds a fresh page component for the route.</param>
    public ComponentCatalogEntry(string slug, string name, string description, Func<Component> create)
    {
        Slug = slug;
        Name = name;
        Description = description;
        Create = create;
    }

    /// <summary>The URL segment under <c>/components/</c>.</summary>
    public string Slug { get; }

    /// <summary>The route path, <c>/components/&lt;slug&gt;</c>.</summary>
    public string Path => "/components/" + Slug;

    /// <summary>The display name shown in the sidebar and on the home index.</summary>
    public string Name { get; }

    /// <summary>A one-line summary of the component.</summary>
    public string Description { get; }

    /// <summary>Builds a fresh page component for the route.</summary>
    public Func<Component> Create { get; }
}

/// <summary>
/// Every component with a demo page, in display order. AppRoot turns each entry into a
/// <c>/components/&lt;slug&gt;</c> route and a sidebar link, and the home page lists them,
/// so adding a page later is one entry here plus the page itself.
/// </summary>
public static class ComponentCatalog
{
    /// <summary>All demo pages, in display order.</summary>
    public static readonly ComponentCatalogEntry[] All =
    {
        new("button", "Button", "A native button with disabled state published as data attributes.", () => new ButtonPage()),
        new("separator", "Separator", "A semantic divider between groups of content, horizontal or vertical.", () => new SeparatorPage()),
        new("badge", "Badge", "A small status label announced politely to assistive technology.", () => new BadgePage()),
        new("card", "Card", "A container grouping a title, description, content and footer.", () => new CardPage()),
        new("skeleton", "Skeleton", "An aria-hidden loading placeholder, sized by consumer CSS.", () => new SkeletonPage()),
        new("alert", "Alert", "An important message with role=\"alert\" and title and description parts.", () => new AlertPage()),
        new("link", "Link", "A native anchor with a guarded, optionally disabled click.", () => new LinkPage()),
        new("divider", "Divider", "The legacy separator line, optionally with centred content.", () => new DividerPage()),
        new("breadcrumbs", "Breadcrumbs", "A nav trail showing the user's location in the hierarchy.", () => new BreadcrumbsPage()),
        new("progress", "Progress", "A determinate or indeterminate progressbar with label, value and fill.", () => new ProgressPage()),
        new("meter", "Meter", "A gauge of a value in a known range, with low/high/optimum thresholds.", () => new MeterPage()),
        new("statistic", "Statistic", "A labelled numeric value with a unit, trend and description.", () => new StatisticPage()),
        new("image", "Image", "An image with loading status and a fallback shown until it loads.", () => new ImagePage()),
        new("form-control", "FormControl", "Shared label, description and error wiring for a form field.", () => new FormControlPage()),
        new("text-field", "Text Field", "A native input or textarea with label, description, error and an ownable value.", () => new TextFieldPage()),
        new("password-input", "Password Input", "A password field with a visibility toggle and a caps-lock hint.", () => new PasswordInputPage()),
        new("search", "Search", "A clearable search box: Enter submits, Escape and the clear button empty it.", () => new SearchPage()),
        new("live-announcer", "LiveAnnouncer", "Visually hidden polite and assertive regions for announcements.", () => new LiveAnnouncerPage()),
        new("i18n-provider", "I18nProvider", "A plain string dictionary localizing component default labels, with English fallbacks.", () => new I18nProviderPage()),
        new("checkbox", "Checkbox", "A native checkbox input with a styled control, indicator and field wiring.", () => new CheckboxPage()),
        new("switch", "Switch", "A button with role=\"switch\" over a hidden form input, with thumb, label and description.", () => new SwitchPage()),
        new("toggle-button", "Toggle Button", "A two-state pressed button with aria-pressed and published state.", () => new ToggleButtonPage()),
        new("toggle-group", "Toggle Group", "A group of toggle buttons with single or multiple selection and roving tabindex.", () => new ToggleGroupPage()),
        new("checkbox-group", "Checkbox Group", "A set of checkboxes sharing one value list, with a select-all checkbox.", () => new CheckboxGroupPage()),
        new("radio-group", "Radio Group", "A radiogroup whose arrow keys move focus and select, with roving tabindex.", () => new RadioGroupPage()),
        new("segmented-control", "Segmented Control", "A single-selection radiogroup of segments with roving tabindex.", () => new SegmentedControlPage()),
        new("rating", "Rating", "A radiogroup rating with hover preview, half steps and a hidden form input.", () => new RatingPage()),
        new("number-field", "Number Field", "A spinbutton input with raw-text commits, clamping, step snapping and spin buttons.", () => new NumberFieldPage()),
        new("otp-field", "OTP Field", "Single-character code slots with roving focus, paste distribution and completion.", () => new OTPFieldPage()),
        new("file-field", "File Field", "A file picker with trigger, drop zone, file list and clear (event file delivery pending upstream files).", () => new FileFieldPage()),
        new("dialog", "Dialog", "A modal dialog on the native <dialog>: Escape, backdrop and close-button dismissal with focus restore.", () => new DialogPage()),
        new("alert-dialog", "Alert Dialog", "A confirming alertdialog: backdrop dismissal off by default and opt-in with CloseOnBackdrop, focus starts on Cancel.", () => new AlertDialogPage()),
        new("drawer", "Drawer", "A side sheet on the dialog primitive, positioned by a data-placement styling hook.", () => new DrawerPage()),
        new("popover", "Popover", "A non-modal panel anchored to its trigger or a PopoverAnchor, with PopoverTitle/PopoverDescription and Escape/outside-click dismissal.", () => new PopoverPage()),
        new("tooltip", "Tooltip", "A short description on hover and focus, with provider delays and a skip window.", () => new TooltipPage()),
        new("hover-card", "Hover Card", "A preview panel with hover intent: open and close delays, immediate open on focus.", () => new HoverCardPage()),
        new("collapsible", "Collapsible", "An expandable region built from CollapsibleTrigger and CollapsibleContent parts, with a published content-height variable.", () => new CollapsiblePage()),
        new("dropdown-menu", "Dropdown Menu", "A menu of actions from a trigger button: roving items, typeahead, checkbox and radio items (submenus deferred).", () => new DropdownMenuPage()),
        new("context-menu", "Context Menu", "A menu opened by right-click, long press or Shift+F10 on its trigger area, anchored to the area element.", () => new ContextMenuPage()),
        new("menubar", "Menubar", "A row of menus with one open at a time: roving triggers, cross-menu arrows and the primitive menu keys.", () => new MenubarPage()),
        new("navigation-menu", "Navigation Menu", "Site navigation with hover intent: delayed open/close, one panel open at a time, roving triggers and Escape restore.", () => new NavigationMenuPage()),
        new("toast", "Toast", "Status notifications from a provider queue: auto-dismiss, pause on hover, swipe-to-dismiss, update and promise toasts, action and close buttons, F8 region hotkey.", () => new ToastPage()),
        new("tabs", "Tabs", "Layered sections with a roving tablist: arrows move and select, Home/End jump, inactive panels stay hidden.", () => new TabsPage()),
        new("accordion", "Accordion", "Stacked disclosures in single (collapsible) or multiple mode, with focus-only arrow movement between triggers.", () => new AccordionPage()),
        new("select", "Select", "A select-only combobox: a trigger button over a roving-focus listbox with typeahead, groups and a hidden form input.", () => new SelectPage()),
        new("combobox", "Combobox", "An editable combobox whose caller filters by the query: virtual focus in the input, custom values, groups and an empty message.", () => new ComboboxPage()),
        new("multi-combobox", "MultiCombobox", "A multi-select combobox with chips: picking toggles, Backspace and chip remove buttons take values out (caller-filtered).", () => new MultiComboboxPage()),
        new("pagination", "Pagination", "A page list with computed elision: boundary and sibling pages, ellipses, and first/previous/next/last jumps.", () => new PaginationPage()),
        new("steps", "Steps", "A wizard sequence: step items with complete/current/upcoming state, one panel per step, and prev/next navigation.", () => new StepsPage()),
        new("slider", "Slider", "A pointer-and-keyboard slider: single or range thumbs, step snapping, drag and published range/thumb position variables.", () => new SliderPage()),
        new("resizable", "Resizable", "Resizable split panes: drag handles with separator ARIA, panel min/max and collapse, sizes published as a CSS variable.", () => new ResizablePage()),
        new("calendar", "Calendar", "A single-date month grid on the culture-free DateValue core: APG grid keyboard, min/max and disabled dates, multi-month windows.", () => new CalendarPage()),
        new("date-field", "Date Field", "Segmented month/day/year spinbutton inputs on the culture-free DateValue core, with min/max bounds and a hidden ISO form input.", () => new DateFieldPage()),
        new("time-field", "Time Field", "Segmented hour/minute/second inputs with wraparound arrows and an AM/PM segment on a 12-hour clock, plus a hidden HH:mm:ss form input.", () => new TimeFieldPage()),
        new("date-picker", "Date Picker", "A segmented date input plus a calendar popover sharing one value: picking a day commits the value, closes the panel and returns focus to the trigger.", () => new DatePickerPage()),
        new("color-swatch", "Color Swatch", "A span presenting one color from the culture-free ColorValue core: data-color/data-alpha plus --nwui-color/--nwui-color-alpha custom properties and a checkerboard hint.", () => new ColorSwatchPage()),
        new("color-field", "Color Field", "A text field editing a ColorValue in any accepted form: raw typing, commit normalization into hex/rgb/hsl, invalid text staying raw with data-invalid, and a hidden CSS-string form input.", () => new ColorFieldPage()),
        new("color-channel-field", "Color Channel Field", "One channel of a color as a spinbutton: bytes, hue degrees or percents (alpha included), clamped commits and arrow/Page/Home/End stepping on a shared color value.", () => new ColorChannelFieldPage()),
        new("color-area", "Color Area", "A two-dimensional saturation/lightness picker: pointer drags on the area and thumb, arrow-key steps, thumb position and hue published as CSS variables.", () => new ColorAreaPage()),
        new("color-slider", "Color Slider", "One channel of a color as a slider composed on Slider: the channel gradient as a CSS variable, drags and arrow/Page/Home/End stepping on a shared color.", () => new ColorSliderPage()),
        new("color-wheel", "Color Wheel", "A circular hue picker: pointer angle around the track center, wrapping arrow-key steps, angle and ring radius published as CSS variables for the thumb.", () => new ColorWheelPage()),
        new("color-swatch-picker", "Color Swatch Picker", "A single-choice listbox of swatches: roving tabindex with grid-aware arrows (no wrapping), Home/End, and click/Enter/Space picking into one shared color.", () => new ColorSwatchPickerPage()),
        new("color-picker", "Color Picker", "A trigger plus popover composing area, sliders, hex and channel fields and a swatch picker around one shared color, with value display parts and a hidden CSS-string form input.", () => new ColorPickerPage()),
    };
}
