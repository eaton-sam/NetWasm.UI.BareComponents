using System;
using BareComponents.Site.Demos;
using NetWasm.UI;

namespace BareComponents.Site;

/// <summary>One live demo on a component page: its title, its generated-source key and how to render it.</summary>
public sealed class SiteDemo
{
    /// <summary>Creates one demo entry.</summary>
    /// <param name="title">The heading shown above the demo panel.</param>
    /// <param name="sourceKey">The <c>DemoSources</c> const holding this demo's exact .nwui source.</param>
    /// <param name="render">Builds a fresh demo component (its source file is its documentation).</param>
    public SiteDemo(string title, string sourceKey, Func<Node> render)
    {
        Title = title;
        SourceKey = sourceKey;
        Render = render;
    }

    /// <summary>The heading shown above the demo panel.</summary>
    public string Title { get; }

    /// <summary>The <c>DemoSources</c> const holding this demo's exact source.</summary>
    public string SourceKey { get; }

    /// <summary>Builds a fresh demo.</summary>
    public Func<Node> Render { get; }
}

/// <summary>One component family in the docs: slug, name, group, description, demos and API types.</summary>
public sealed class SiteCatalogEntry
{
    /// <summary>Creates one catalog entry.</summary>
    /// <param name="slug">The URL segment under <c>/components/</c>.</param>
    /// <param name="name">The display name shown in the sidebar and the indexes.</param>
    /// <param name="group">The sidebar/index area this family belongs to.</param>
    /// <param name="description">A one-line summary of the component.</param>
    /// <param name="apiTypes">Full names of the family's parts, for the API sections (primary part first).</param>
    /// <param name="demos">The family's live demos (empty until the family is wired up).</param>
    public SiteCatalogEntry(string slug, string name, string group, string description, string[]? apiTypes = null, SiteDemo[]? demos = null)
    {
        Slug = slug;
        Name = name;
        Group = group;
        Description = description;
        ApiTypes = apiTypes ?? Array.Empty<string>();
        Demos = demos ?? Array.Empty<SiteDemo>();
    }

    /// <summary>The URL segment under <c>/components/</c>.</summary>
    public string Slug { get; }

    /// <summary>The route path, <c>/components/&lt;slug&gt;</c>.</summary>
    public string Path => "/components/" + Slug;

    /// <summary>The display name shown in the sidebar and the indexes.</summary>
    public string Name { get; }

    /// <summary>The sidebar/index area this family belongs to (one of <see cref="SiteCatalog.Groups"/>).</summary>
    public string Group { get; }

    /// <summary>A one-line summary of the component.</summary>
    public string Description { get; }

    /// <summary>Full names of the family's parts, for the API sections (primary part first).</summary>
    public string[] ApiTypes { get; }

    /// <summary>The family's live demos (empty until the family is wired up).</summary>
    public SiteDemo[] Demos { get; }
}

/// <summary>
/// Every component family, in display order, with its group, live demos and API types.
/// Slugs, names and descriptions are copied from the demo app's catalog
/// (<c>samples/BareComponents.Demo/ComponentCatalog.cs</c>) so the demo routes and the docs
/// match. Button, the Display families and Forms batches A (FormControl, TextField,
/// PasswordInput, Search, NumberField, OTPField, FileField) and B (Checkbox, CheckboxGroup,
/// Switch, ToggleButton, ToggleGroup, RadioGroup, SegmentedControl, Rating), the Navigation &
/// selection families (Tabs, Accordion, Select, Combobox, MultiCombobox, Pagination, Steps),
/// Overlays batch A (Dialog, AlertDialog, Drawer, Popover, Tooltip, HoverCard, Collapsible) and
/// batch B (DropdownMenu, ContextMenu, Menubar, NavigationMenu, Toast) plus LiveAnnouncer, and the
/// Pointer and Date &amp; time families (Slider, Resizable, Calendar, DateField, TimeField,
/// DatePicker, each also listing the DateValue/TimeValue core struct it is built on, Calendar
/// also listing DateMath), the Color families (ColorSwatch through ColorPicker, each also
/// listing the ColorValue/Hsv/Hsl core types, ColorField also listing ColorFormat and
/// ColorChannelField also listing ColorChannel)
/// and I18nProvider (listing I18n and I18nKeys beside it) are wired end to end (demo + every
/// public part's API section).
/// </summary>
public static class SiteCatalog
{
    /// <summary>The sidebar/index areas, in display order.</summary>
    public static readonly string[] Groups =
    {
        "Display", "Forms", "Navigation", "Overlays", "Pointer", "Date & time", "Color", "Infrastructure",
    };

    /// <summary>All component families, in display order.</summary>
    public static readonly SiteCatalogEntry[] All =
    {
        new("button", "Button", "Display", "A native button with disabled state published as data attributes.",
            new[] { "NetWasm.UI.BareComponents.Button" },
            new[] { new SiteDemo("Clicks and a reactive disabled state", "ButtonDemo", () => new ButtonDemo().Render()) }),
        new("separator", "Separator", "Display", "A semantic divider between groups of content, horizontal or vertical.",
            new[] { "NetWasm.UI.BareComponents.Separator" },
            new[] { new SiteDemo("Semantic, decorative and vertical separators", "SeparatorDemo", () => new SeparatorDemo().Render()) }),
        new("badge", "Badge", "Display", "A small status label announced politely to assistive technology.",
            new[] { "NetWasm.UI.BareComponents.Badge" },
            new[] { new SiteDemo("Variants and a live count badge", "BadgeDemo", () => new BadgeDemo().Render()) }),
        new("card", "Card", "Display", "A container grouping a title, description, content and footer.",
            new[] { "NetWasm.UI.BareComponents.Card", "NetWasm.UI.BareComponents.CardHeader", "NetWasm.UI.BareComponents.CardTitle", "NetWasm.UI.BareComponents.CardDescription", "NetWasm.UI.BareComponents.CardContent", "NetWasm.UI.BareComponents.CardFooter", "NetWasm.UI.BareComponents.CardHeaderAction" },
            new[] { new SiteDemo("A complete card with header action and footer", "CardDemo", () => new CardDemo().Render()) }),
        new("skeleton", "Skeleton", "Display", "An aria-hidden loading placeholder, sized by consumer CSS.",
            new[] { "NetWasm.UI.BareComponents.Skeleton" },
            new[] { new SiteDemo("Loading shapes and a reactive placeholder", "SkeletonDemo", () => new SkeletonDemo().Render()) }),
        new("alert", "Alert", "Display", "An important message with role=\"alert\" and title and description parts.",
            new[] { "NetWasm.UI.BareComponents.Alert", "NetWasm.UI.BareComponents.AlertTitle", "NetWasm.UI.BareComponents.AlertDescription" },
            new[] { new SiteDemo("Warning, success and error alerts", "AlertDemo", () => new AlertDemo().Render()) }),
        new("link", "Link", "Display", "A native anchor with a guarded, optionally disabled click.",
            new[] { "NetWasm.UI.BareComponents.Link" },
            new[] { new SiteDemo("A guarded link click and a reactive disabled state", "LinkDemo", () => new LinkDemo().Render()) }),
        new("divider", "Divider", "Display", "The legacy separator line, optionally with centred content.",
            new[] { "NetWasm.UI.BareComponents.Divider" },
            new[] { new SiteDemo("Horizontal, vertical, labelled and inset dividers", "DividerDemo", () => new DividerDemo().Render()) }),
        new("breadcrumbs", "Breadcrumbs", "Navigation", "A nav trail showing the user's location in the hierarchy.",
            new[] { "NetWasm.UI.BareComponents.Breadcrumbs", "NetWasm.UI.BareComponents.BreadcrumbsList", "NetWasm.UI.BareComponents.BreadcrumbsItem", "NetWasm.UI.BareComponents.BreadcrumbsLink", "NetWasm.UI.BareComponents.BreadcrumbsSeparator" },
            new[] { new SiteDemo("A trail with a current page and a custom separator", "BreadcrumbsDemo", () => new BreadcrumbsDemo().Render()) }),
        new("progress", "Progress", "Display", "A determinate or indeterminate progressbar with label, value and fill.",
            new[] { "NetWasm.UI.BareComponents.Progress", "NetWasm.UI.BareComponents.ProgressLabel", "NetWasm.UI.BareComponents.ProgressValueLabel", "NetWasm.UI.BareComponents.ProgressTrack", "NetWasm.UI.BareComponents.ProgressFill" },
            new[] { new SiteDemo("Determinate, reactive and indeterminate progress", "ProgressDemo", () => new ProgressDemo().Render()) }),
        new("meter", "Meter", "Display", "A gauge of a value in a known range, with low/high/optimum thresholds.",
            new[] { "NetWasm.UI.BareComponents.Meter", "NetWasm.UI.BareComponents.MeterLabel", "NetWasm.UI.BareComponents.MeterValueLabel", "NetWasm.UI.BareComponents.MeterTrack", "NetWasm.UI.BareComponents.MeterFill" },
            new[] { new SiteDemo("Thresholds and a reactive gauge", "MeterDemo", () => new MeterDemo().Render()) }),
        new("statistic", "Statistic", "Display", "A labelled numeric value with a unit, trend and description.",
            new[] { "NetWasm.UI.BareComponents.Statistic", "NetWasm.UI.BareComponents.StatisticLabel", "NetWasm.UI.BareComponents.StatisticValue", "NetWasm.UI.BareComponents.StatisticUnit", "NetWasm.UI.BareComponents.StatisticTrend", "NetWasm.UI.BareComponents.StatisticDescription" },
            new[] { new SiteDemo("A complete statistic and a reactive value", "StatisticDemo", () => new StatisticDemo().Render()) }),
        new("image", "Image", "Display", "An image with loading status and a fallback shown until it loads.",
            new[] { "NetWasm.UI.BareComponents.Image", "NetWasm.UI.BareComponents.ImageImg", "NetWasm.UI.BareComponents.ImageFallback", "NetWasm.UI.BareComponents.ImageLoadingStatus" },
            new[] { new SiteDemo("Loaded and failed images with a fallback", "ImageDemo", () => new ImageDemo().Render()) }),
        new("form-control", "FormControl", "Forms", "Shared label, description and error wiring for a form field.",
            new[] { "NetWasm.UI.BareComponents.Forms.FormControl", "NetWasm.UI.BareComponents.Forms.FormControlLabel", "NetWasm.UI.BareComponents.Forms.FormControlDescription", "NetWasm.UI.BareComponents.Forms.FormControlError" },
            new[] { new SiteDemo("Required and live-invalid wiring around a plain input", "FormControlDemo", () => new FormControlDemo().Render()) }),
        new("text-field", "Text Field", "Forms", "A native input or textarea with label, description, error and an ownable value.",
            new[] { "NetWasm.UI.BareComponents.Forms.TextField", "NetWasm.UI.BareComponents.Forms.TextFieldLabel", "NetWasm.UI.BareComponents.Forms.TextFieldInput", "NetWasm.UI.BareComponents.Forms.TextFieldTextArea", "NetWasm.UI.BareComponents.Forms.TextFieldDescription", "NetWasm.UI.BareComponents.Forms.TextFieldError" },
            new[] { new SiteDemo("Controlled value, live email validation and a textarea", "TextFieldDemo", () => new TextFieldDemo().Render()) }),
        new("password-input", "Password Input", "Forms", "A password field with a visibility toggle and a caps-lock hint.",
            new[] { "NetWasm.UI.BareComponents.Forms.PasswordInput", "NetWasm.UI.BareComponents.Forms.PasswordInputInput", "NetWasm.UI.BareComponents.Forms.PasswordInputToggle", "NetWasm.UI.BareComponents.Forms.TextFieldLabel", "NetWasm.UI.BareComponents.Forms.TextFieldDescription", "NetWasm.UI.BareComponents.Forms.TextFieldError" },
            new[] { new SiteDemo("Visibility toggle and a caps-lock hint", "PasswordInputDemo", () => new PasswordInputDemo().Render()) }),
        new("search", "Search", "Forms", "A clearable search box: Enter submits, Escape and the clear button empty it.",
            new[] { "NetWasm.UI.BareComponents.Forms.Search", "NetWasm.UI.BareComponents.Forms.SearchInput", "NetWasm.UI.BareComponents.Forms.SearchClear", "NetWasm.UI.BareComponents.Forms.TextFieldLabel", "NetWasm.UI.BareComponents.Forms.TextFieldDescription", "NetWasm.UI.BareComponents.Forms.TextFieldError" },
            new[] { new SiteDemo("Clear and submit a search query", "SearchDemo", () => new SearchDemo().Render()) }),
        new("live-announcer", "LiveAnnouncer", "Infrastructure", "Visually hidden polite and assertive regions for announcements.",
            new[] { "NetWasm.UI.BareComponents.LiveAnnouncer", "NetWasm.UI.BareComponents.LivePoliteness" },
            new[] { new SiteDemo("Polite and assertive announcements", "LiveAnnouncerDemo", () => new LiveAnnouncerDemo().Render()) }),
        new("i18n-provider", "I18nProvider", "Infrastructure", "A plain string dictionary localizing component default labels, with English fallbacks.",
            new[] { "NetWasm.UI.BareComponents.I18nProvider", "NetWasm.UI.BareComponents.I18n", "NetWasm.UI.BareComponents.I18nKeys" },
            new[] { new SiteDemo("English defaults and a pseudo-locale dictionary, switched live", "I18nProviderDemo", () => new I18nProviderDemo().Render()) }),
        new("checkbox", "Checkbox", "Forms", "A native checkbox input with a styled control, indicator and field wiring.",
            new[] { "NetWasm.UI.BareComponents.Forms.Checkbox", "NetWasm.UI.BareComponents.Forms.CheckboxInput", "NetWasm.UI.BareComponents.Forms.CheckboxControl", "NetWasm.UI.BareComponents.Forms.CheckboxIndicator", "NetWasm.UI.BareComponents.Forms.CheckboxLabel", "NetWasm.UI.BareComponents.Forms.CheckboxDescription", "NetWasm.UI.BareComponents.Forms.CheckboxError" },
            new[] { new SiteDemo("Checked, indeterminate and disabled", "CheckboxDemo", () => new CheckboxDemo().Render()) }),
        new("switch", "Switch", "Forms", "A button with role=\"switch\" over a hidden form input, with thumb, label and description.",
            new[] { "NetWasm.UI.BareComponents.Forms.Switch", "NetWasm.UI.BareComponents.Forms.SwitchInput", "NetWasm.UI.BareComponents.Forms.SwitchControl", "NetWasm.UI.BareComponents.Forms.SwitchThumb", "NetWasm.UI.BareComponents.Forms.SwitchLabel", "NetWasm.UI.BareComponents.Forms.SwitchDescription", "NetWasm.UI.BareComponents.Forms.SwitchError" },
            new[] { new SiteDemo("On and off, a required error and a disabled switch", "SwitchDemo", () => new SwitchDemo().Render()) }),
        new("toggle-button", "Toggle Button", "Forms", "A two-state pressed button with aria-pressed and published state.",
            new[] { "NetWasm.UI.BareComponents.Forms.ToggleButton" },
            new[] { new SiteDemo("Pressed, uncontrolled and disabled", "ToggleButtonDemo", () => new ToggleButtonDemo().Render()) }),
        new("toggle-group", "Toggle Group", "Forms", "A group of toggle buttons with single or multiple selection and roving tabindex.",
            new[] { "NetWasm.UI.BareComponents.Forms.ToggleGroup", "NetWasm.UI.BareComponents.Forms.ToggleGroupItem" },
            new[] { new SiteDemo("Single, multiple and vertical groups", "ToggleGroupDemo", () => new ToggleGroupDemo().Render()) }),
        new("checkbox-group", "Checkbox Group", "Forms", "A set of checkboxes sharing one value list, with a select-all checkbox.",
            new[] { "NetWasm.UI.BareComponents.Forms.CheckboxGroup", "NetWasm.UI.BareComponents.Forms.CheckboxGroupLabel", "NetWasm.UI.BareComponents.Forms.CheckboxGroupSelectAll", "NetWasm.UI.BareComponents.Forms.CheckboxGroupDescription", "NetWasm.UI.BareComponents.Forms.CheckboxGroupError" },
            new[] { new SiteDemo("Select all reflecting some, all and none", "CheckboxGroupDemo", () => new CheckboxGroupDemo().Render()) }),
        new("radio-group", "Radio Group", "Forms", "A radiogroup whose arrow keys move focus and select, with roving tabindex.",
            new[] { "NetWasm.UI.BareComponents.Forms.RadioGroup", "NetWasm.UI.BareComponents.Forms.RadioGroupLabel", "NetWasm.UI.BareComponents.Forms.RadioGroupItem", "NetWasm.UI.BareComponents.Forms.RadioGroupItemInput", "NetWasm.UI.BareComponents.Forms.RadioGroupItemControl", "NetWasm.UI.BareComponents.Forms.RadioGroupItemIndicator", "NetWasm.UI.BareComponents.Forms.RadioGroupItemLabel", "NetWasm.UI.BareComponents.Forms.RadioGroupDescription", "NetWasm.UI.BareComponents.Forms.RadioGroupError" },
            new[] { new SiteDemo("Arrow-key selection, horizontal and disabled", "RadioGroupDemo", () => new RadioGroupDemo().Render()) }),
        new("segmented-control", "Segmented Control", "Forms", "A single-selection radiogroup of segments with roving tabindex.",
            new[] { "NetWasm.UI.BareComponents.Forms.SegmentedControl", "NetWasm.UI.BareComponents.Forms.SegmentedControlItem" },
            new[] { new SiteDemo("Horizontal and vertical segments", "SegmentedControlDemo", () => new SegmentedControlDemo().Render()) }),
        new("rating", "Rating", "Forms", "A radiogroup rating with hover preview, half steps and a hidden form input.",
            new[] { "NetWasm.UI.BareComponents.Forms.Rating" },
            new[] { new SiteDemo("Hover preview, half steps, read-only and disabled", "RatingDemo", () => new RatingDemo().Render()) }),
        new("number-field", "Number Field", "Forms", "A spinbutton input with raw-text commits, clamping, step snapping and spin buttons.",
            new[] { "NetWasm.UI.BareComponents.Forms.NumberField", "NetWasm.UI.BareComponents.Forms.NumberFieldLabel", "NetWasm.UI.BareComponents.Forms.NumberFieldInput", "NetWasm.UI.BareComponents.Forms.NumberFieldIncrement", "NetWasm.UI.BareComponents.Forms.NumberFieldDecrement", "NetWasm.UI.BareComponents.Forms.NumberFieldDescription", "NetWasm.UI.BareComponents.Forms.NumberFieldError" },
            new[] { new SiteDemo("Stepping, clamping and spin buttons", "NumberFieldDemo", () => new NumberFieldDemo().Render()) }),
        new("otp-field", "OTP Field", "Forms", "Single-character code slots with roving focus, paste distribution and completion.",
            new[] { "NetWasm.UI.BareComponents.Forms.OTPField", "NetWasm.UI.BareComponents.Forms.OtpFieldLabel", "NetWasm.UI.BareComponents.Forms.OtpFieldInput", "NetWasm.UI.BareComponents.Forms.OtpFieldHiddenInput", "NetWasm.UI.BareComponents.Forms.OtpFieldDescription", "NetWasm.UI.BareComponents.Forms.OtpFieldError" },
            new[] { new SiteDemo("Typing, pasting and completing a six-digit code", "OTPFieldDemo", () => new OTPFieldDemo().Render()) }),
        new("file-field", "File Field", "Forms", "A file picker with trigger, drop zone, file list and clear (event file delivery pending upstream files).",
            new[] { "NetWasm.UI.BareComponents.Forms.FileField", "NetWasm.UI.BareComponents.Forms.FileFieldLabel", "NetWasm.UI.BareComponents.Forms.FileFieldInput", "NetWasm.UI.BareComponents.Forms.FileFieldTrigger", "NetWasm.UI.BareComponents.Forms.FileFieldDropZone", "NetWasm.UI.BareComponents.Forms.FileFieldList", "NetWasm.UI.BareComponents.Forms.FileFieldItem", "NetWasm.UI.BareComponents.Forms.FileFieldClear", "NetWasm.UI.BareComponents.Forms.FileFieldDescription", "NetWasm.UI.BareComponents.Forms.FileFieldError" },
            new[] { new SiteDemo("Controlled file list, drop zone and clear", "FileFieldDemo", () => new FileFieldDemo().Render()) }),
        new("dialog", "Dialog", "Overlays", "A modal dialog on the native <dialog>: Escape, backdrop and close-button dismissal with focus restore.",
            new[] { "NetWasm.UI.BareComponents.Dialog", "NetWasm.UI.BareComponents.DialogTrigger", "NetWasm.UI.BareComponents.DialogContent", "NetWasm.UI.BareComponents.DialogTitle", "NetWasm.UI.BareComponents.DialogDescription", "NetWasm.UI.BareComponents.DialogClose" },
            new[] { new SiteDemo("A controlled edit-profile form and an uncontrolled dialog", "DialogDemo", () => new DialogDemo().Render()) }),
        new("alert-dialog", "Alert Dialog", "Overlays", "A confirming alertdialog: backdrop dismissal off by default and opt-in with CloseOnBackdrop, focus starts on Cancel.",
            new[] { "NetWasm.UI.BareComponents.AlertDialog", "NetWasm.UI.BareComponents.AlertDialogTrigger", "NetWasm.UI.BareComponents.AlertDialogContent", "NetWasm.UI.BareComponents.AlertDialogTitle", "NetWasm.UI.BareComponents.AlertDialogDescription", "NetWasm.UI.BareComponents.AlertDialogAction", "NetWasm.UI.BareComponents.AlertDialogCancel" },
            new[] { new SiteDemo("Confirm or cancel a deletion, controlled and uncontrolled", "AlertDialogDemo", () => new AlertDialogDemo().Render()) }),
        new("drawer", "Drawer", "Overlays", "A side sheet on the dialog primitive, positioned by a data-placement styling hook.",
            new[] { "NetWasm.UI.BareComponents.Drawer", "NetWasm.UI.BareComponents.DrawerTrigger", "NetWasm.UI.BareComponents.DrawerContent", "NetWasm.UI.BareComponents.DrawerTitle", "NetWasm.UI.BareComponents.DrawerDescription", "NetWasm.UI.BareComponents.DrawerClose", "NetWasm.UI.BareComponents.DrawerSnapPoint" },
            new[] { new SiteDemo("Controlled placement and swipeable snap points", "DrawerDemo", () => new DrawerDemo().Render()) }),
        new("popover", "Popover", "Overlays", "A non-modal panel anchored to its trigger or a PopoverAnchor, with PopoverTitle/PopoverDescription wiring and Escape/outside-click dismissal.",
            new[] { "NetWasm.UI.BareComponents.Popover", "NetWasm.UI.BareComponents.PopoverTrigger", "NetWasm.UI.BareComponents.PopoverAnchor", "NetWasm.UI.BareComponents.PopoverContent", "NetWasm.UI.BareComponents.PopoverTitle", "NetWasm.UI.BareComponents.PopoverDescription", "NetWasm.UI.BareComponents.PopoverClose" },
            new[] { new SiteDemo("A controlled panel with a title and description, one placed above its trigger, and one anchored to a separate element", "PopoverDemo", () => new PopoverDemo().Render()) }),
        new("tooltip", "Tooltip", "Overlays", "A short description on hover and focus, with provider delays and a skip window.",
            new[] { "NetWasm.UI.BareComponents.Tooltip", "NetWasm.UI.BareComponents.TooltipProvider", "NetWasm.UI.BareComponents.TooltipTrigger", "NetWasm.UI.BareComponents.TooltipContent" },
            new[] { new SiteDemo("Provider delays on a toolbar and one quick tooltip", "TooltipDemo", () => new TooltipDemo().Render()) }),
        new("hover-card", "Hover Card", "Overlays", "A preview panel with hover intent: open and close delays, immediate open on focus.",
            new[] { "NetWasm.UI.BareComponents.HoverCard", "NetWasm.UI.BareComponents.HoverCardTrigger", "NetWasm.UI.BareComponents.HoverCardContent" },
            new[] { new SiteDemo("A profile preview with a link, and custom delays", "HoverCardDemo", () => new HoverCardDemo().Render()) }),
        new("collapsible", "Collapsible", "Overlays", "An expandable region built from CollapsibleTrigger and CollapsibleContent parts, with a published content-height variable.",
            new[] { "NetWasm.UI.BareComponents.Collapsible", "NetWasm.UI.BareComponents.CollapsibleTrigger", "NetWasm.UI.BareComponents.CollapsibleContent" },
            new[] { new SiteDemo("Controlled, open-by-default and disabled collapsibles", "CollapsibleDemo", () => new CollapsibleDemo().Render()) }),
        new("dropdown-menu", "Dropdown Menu", "Overlays", "A menu of actions from a trigger button: roving items, typeahead, checkbox and radio items and submenus.",
            new[] { "NetWasm.UI.BareComponents.DropdownMenu", "NetWasm.UI.BareComponents.DropdownMenuTrigger", "NetWasm.UI.BareComponents.DropdownMenuContent", "NetWasm.UI.BareComponents.DropdownMenuItem", "NetWasm.UI.BareComponents.DropdownMenuCheckboxItem", "NetWasm.UI.BareComponents.DropdownMenuRadioGroup", "NetWasm.UI.BareComponents.DropdownMenuRadioItem", "NetWasm.UI.BareComponents.DropdownMenuItemIndicator", "NetWasm.UI.BareComponents.DropdownMenuLabel", "NetWasm.UI.BareComponents.DropdownMenuGroup", "NetWasm.UI.BareComponents.DropdownMenuSeparator", "NetWasm.UI.BareComponents.DropdownMenuShortcut", "NetWasm.UI.BareComponents.DropdownMenuSub", "NetWasm.UI.BareComponents.DropdownMenuSubTrigger", "NetWasm.UI.BareComponents.DropdownMenuSubContent" },
            new[] { new SiteDemo("Groups, a submenu, checkbox and radio items, and a controlled menu", "DropdownMenuDemo", () => new DropdownMenuDemo().Render()) }),
        new("context-menu", "Context Menu", "Overlays", "A menu opened by right-click, long press or Shift+F10 on its trigger area, anchored at the pointer.",
            new[] { "NetWasm.UI.BareComponents.ContextMenu", "NetWasm.UI.BareComponents.ContextMenuTrigger", "NetWasm.UI.BareComponents.ContextMenuContent", "NetWasm.UI.BareComponents.ContextMenuItem", "NetWasm.UI.BareComponents.ContextMenuCheckboxItem", "NetWasm.UI.BareComponents.ContextMenuRadioGroup", "NetWasm.UI.BareComponents.ContextMenuRadioItem", "NetWasm.UI.BareComponents.ContextMenuItemIndicator", "NetWasm.UI.BareComponents.ContextMenuLabel", "NetWasm.UI.BareComponents.ContextMenuGroup", "NetWasm.UI.BareComponents.ContextMenuSeparator", "NetWasm.UI.BareComponents.ContextMenuShortcut", "NetWasm.UI.BareComponents.ContextMenuSub", "NetWasm.UI.BareComponents.ContextMenuSubTrigger", "NetWasm.UI.BareComponents.ContextMenuSubContent" },
            new[] { new SiteDemo("A right-click area with a submenu, controlled and uncontrolled", "ContextMenuDemo", () => new ContextMenuDemo().Render()) }),
        new("menubar", "Menubar", "Overlays", "A row of menus with one open at a time: roving triggers, cross-menu arrows, hover switching and the primitive menu keys.",
            new[] { "NetWasm.UI.BareComponents.Menubar", "NetWasm.UI.BareComponents.MenubarMenu", "NetWasm.UI.BareComponents.MenubarTrigger", "NetWasm.UI.BareComponents.MenubarContent", "NetWasm.UI.BareComponents.MenubarItem", "NetWasm.UI.BareComponents.MenubarCheckboxItem", "NetWasm.UI.BareComponents.MenubarRadioGroup", "NetWasm.UI.BareComponents.MenubarRadioItem", "NetWasm.UI.BareComponents.MenubarItemIndicator", "NetWasm.UI.BareComponents.MenubarLabel", "NetWasm.UI.BareComponents.MenubarGroup", "NetWasm.UI.BareComponents.MenubarSeparator", "NetWasm.UI.BareComponents.MenubarShortcut", "NetWasm.UI.BareComponents.MenubarSub", "NetWasm.UI.BareComponents.MenubarSubTrigger", "NetWasm.UI.BareComponents.MenubarSubContent" },
            new[] { new SiteDemo("Three menus with a submenu, plus a controlled open value", "MenubarDemo", () => new MenubarDemo().Render()) }),
        new("navigation-menu", "Navigation Menu", "Overlays", "Site navigation with hover intent: delayed open/close, one panel open at a time, roving triggers and Escape restore.",
            new[] { "NetWasm.UI.BareComponents.NavigationMenu", "NetWasm.UI.BareComponents.NavigationMenuList", "NetWasm.UI.BareComponents.NavigationMenuItem", "NetWasm.UI.BareComponents.NavigationMenuTrigger", "NetWasm.UI.BareComponents.NavigationMenuContent", "NetWasm.UI.BareComponents.NavigationMenuLink", "NetWasm.UI.BareComponents.NavigationMenuIndicator", "NetWasm.UI.BareComponents.NavigationMenuViewport" },
            new[] { new SiteDemo("A controlled viewport menu with an indicator, and a vertical one", "NavigationMenuDemo", () => new NavigationMenuDemo().Render()) }),
        new("toast", "Toast", "Overlays", "Status notifications from a provider queue: auto-dismiss, pause on hover, swipe-to-dismiss, update and promise toasts, action and close buttons, F6 region hotkey.",
            new[] { "NetWasm.UI.BareComponents.ToastProvider", "NetWasm.UI.BareComponents.ToastRegion", "NetWasm.UI.BareComponents.ToastList", "NetWasm.UI.BareComponents.Toast", "NetWasm.UI.BareComponents.ToastTitle", "NetWasm.UI.BareComponents.ToastDescription", "NetWasm.UI.BareComponents.ToastAction", "NetWasm.UI.BareComponents.ToastClose", "NetWasm.UI.BareComponents.ToastProgress", "NetWasm.UI.BareComponents.ToastOptions", "NetWasm.UI.BareComponents.ToastRecord", "NetWasm.UI.BareComponents.ToastSwipeDirection", "NetWasm.UI.BareComponents.ToastSwipeDelta" },
            new[] { new SiteDemo("Plain, action, sticky, assertive, promise and updatable toasts", "ToastDemo", () => new ToastDemo().Render()) }),
        new("tabs", "Tabs", "Navigation", "Layered sections with a roving tablist, automatic or manual activation, root/tab disabled, orientation and a measured indicator publishing CSS variables.",
            new[] { "NetWasm.UI.BareComponents.Tabs", "NetWasm.UI.BareComponents.TabList", "NetWasm.UI.BareComponents.Tab", "NetWasm.UI.BareComponents.TabPanel", "NetWasm.UI.BareComponents.TabsIndicator" },
            new[] { new SiteDemo("Controlled tabs with a disabled tab and indicator, a vertical set, and manual activation", "TabsDemo", () => new TabsDemo().Render()) }),
        new("accordion", "Accordion", "Navigation", "Stacked disclosures in single (collapsible) or multiple mode, with focus-only arrow movement between triggers.",
            new[] { "NetWasm.UI.BareComponents.Accordion", "NetWasm.UI.BareComponents.AccordionItem", "NetWasm.UI.BareComponents.AccordionTrigger", "NetWasm.UI.BareComponents.AccordionContent" },
            new[] { new SiteDemo("Single collapsible and multiple controlled accordions", "AccordionDemo", () => new AccordionDemo().Render()) }),
        new("select", "Select", "Forms", "A select-only combobox: a trigger button over a roving-focus listbox with typeahead, groups and a hidden form input.",
            new[] { "NetWasm.UI.BareComponents.Select", "NetWasm.UI.BareComponents.SelectTrigger", "NetWasm.UI.BareComponents.SelectValue", "NetWasm.UI.BareComponents.SelectContent", "NetWasm.UI.BareComponents.SelectItem", "NetWasm.UI.BareComponents.SelectGroup", "NetWasm.UI.BareComponents.SelectLabel", "NetWasm.UI.BareComponents.SelectSeparator" },
            new[] { new SiteDemo("Grouped options with a disabled choice", "SelectDemo", () => new SelectDemo().Render()) }),
        new("combobox", "Combobox", "Forms", "An editable combobox whose caller filters by the query: virtual focus in the input, custom values, groups and an empty message.",
            new[] { "NetWasm.UI.BareComponents.Combobox", "NetWasm.UI.BareComponents.ComboboxLabel", "NetWasm.UI.BareComponents.ComboboxInput", "NetWasm.UI.BareComponents.ComboboxContent", "NetWasm.UI.BareComponents.ComboboxItem", "NetWasm.UI.BareComponents.ComboboxEmpty", "NetWasm.UI.BareComponents.ComboboxGroup", "NetWasm.UI.BareComponents.ComboboxGroupLabel" },
            new[] { new SiteDemo("Caller-filtered options with an empty message", "ComboboxDemo", () => new ComboboxDemo().Render()) }),
        new("multi-combobox", "MultiCombobox", "Forms", "A multi-select combobox with chips: picking toggles, Backspace and chip remove buttons take values out (caller-filtered).",
            new[] { "NetWasm.UI.BareComponents.MultiCombobox", "NetWasm.UI.BareComponents.MultiComboboxLabel", "NetWasm.UI.BareComponents.MultiComboboxChips", "NetWasm.UI.BareComponents.MultiComboboxChip", "NetWasm.UI.BareComponents.MultiComboboxChipRemove", "NetWasm.UI.BareComponents.MultiComboboxInput", "NetWasm.UI.BareComponents.MultiComboboxContent", "NetWasm.UI.BareComponents.MultiComboboxItem", "NetWasm.UI.BareComponents.MultiComboboxEmpty", "NetWasm.UI.BareComponents.MultiComboboxGroup", "NetWasm.UI.BareComponents.MultiComboboxGroupLabel" },
            new[] { new SiteDemo("Picks become removable chips", "MultiComboboxDemo", () => new MultiComboboxDemo().Render()) }),
        new("pagination", "Pagination", "Navigation", "A page list with computed elision: boundary and sibling pages, ellipses, and first/previous/next/last jumps.",
            new[] { "NetWasm.UI.BareComponents.Pagination", "NetWasm.UI.BareComponents.PaginationList", "NetWasm.UI.BareComponents.PaginationItems", "NetWasm.UI.BareComponents.PaginationItem", "NetWasm.UI.BareComponents.PaginationLink", "NetWasm.UI.BareComponents.PaginationEllipsis", "NetWasm.UI.BareComponents.PaginationPrevious", "NetWasm.UI.BareComponents.PaginationNext", "NetWasm.UI.BareComponents.PaginationFirst", "NetWasm.UI.BareComponents.PaginationLast", "NetWasm.UI.BareComponents.PaginationPageItem" },
            new[] { new SiteDemo("Elided pages with first/previous/next/last jumps", "PaginationDemo", () => new PaginationDemo().Render()) }),
        new("steps", "Steps", "Navigation", "A wizard sequence: step items with complete/current/upcoming state, one panel per step, and prev/next navigation.",
            new[] { "NetWasm.UI.BareComponents.Steps", "NetWasm.UI.BareComponents.StepsList", "NetWasm.UI.BareComponents.StepsItem", "NetWasm.UI.BareComponents.StepsTrigger", "NetWasm.UI.BareComponents.StepsIndicator", "NetWasm.UI.BareComponents.StepsTitle", "NetWasm.UI.BareComponents.StepsDescription", "NetWasm.UI.BareComponents.StepsSeparator", "NetWasm.UI.BareComponents.StepsContent", "NetWasm.UI.BareComponents.StepsPrev", "NetWasm.UI.BareComponents.StepsNext", "NetWasm.UI.BareComponents.StepsPrevTrigger", "NetWasm.UI.BareComponents.StepsNextTrigger" },
            new[] { new SiteDemo("A controlled wizard with previous/next", "StepsDemo", () => new StepsDemo().Render()) }),
        new("slider", "Slider", "Pointer", "A pointer-and-keyboard slider: single or range thumbs, step snapping, drag and published range/thumb position variables.",
            new[] { "NetWasm.UI.BareComponents.Slider", "NetWasm.UI.BareComponents.SliderLabel", "NetWasm.UI.BareComponents.SliderValueLabel", "NetWasm.UI.BareComponents.SliderTrack", "NetWasm.UI.BareComponents.SliderRange", "NetWasm.UI.BareComponents.SliderThumb" },
            new[] { new SiteDemo("Single, range, vertical and disabled sliders", "SliderDemo", () => new SliderDemo().Render()) }),
        new("resizable", "Resizable", "Pointer", "Resizable split panes: drag handles with separator ARIA, panel min/max and collapse, sizes published as a CSS variable.",
            new[] { "NetWasm.UI.BareComponents.Resizable", "NetWasm.UI.BareComponents.ResizablePanel", "NetWasm.UI.BareComponents.ResizableHandle" },
            new[] { new SiteDemo("Two controlled panes, then three with a nested vertical split", "ResizableDemo", () => new ResizableDemo().Render()) }),
        new("calendar", "Calendar", "Date & time", "A single-date month grid on the culture-free DateValue core: APG grid keyboard, min/max and disabled dates, multi-month windows.",
            new[] { "NetWasm.UI.BareComponents.Calendar", "NetWasm.UI.BareComponents.CalendarHeader", "NetWasm.UI.BareComponents.CalendarPrev", "NetWasm.UI.BareComponents.CalendarNext", "NetWasm.UI.BareComponents.CalendarTitle", "NetWasm.UI.BareComponents.CalendarGrid", "NetWasm.UI.BareComponents.CalendarWeekday", "NetWasm.UI.BareComponents.CalendarWeek", "NetWasm.UI.BareComponents.CalendarDay", "NetWasm.UI.BareComponents.CalendarDayButton", "NetWasm.UI.BareComponents.CalendarCell", "NetWasm.UI.BareComponents.Date.DateValue", "NetWasm.UI.BareComponents.Date.DateMath" },
            new[] { new SiteDemo("Today's month, then a controlled two-month window clamped to 2024", "CalendarDemo", () => new CalendarDemo().Render()) }),
        new("date-field", "Date Field", "Date & time", "Segmented month/day/year spinbutton inputs on the culture-free DateValue core, with min/max bounds and a hidden ISO form input.",
            new[] { "NetWasm.UI.BareComponents.Forms.DateField", "NetWasm.UI.BareComponents.Forms.DateFieldLabel", "NetWasm.UI.BareComponents.Forms.DateFieldInput", "NetWasm.UI.BareComponents.Forms.DateFieldSegment", "NetWasm.UI.BareComponents.Forms.DateFieldDescription", "NetWasm.UI.BareComponents.Forms.DateFieldError", "NetWasm.UI.BareComponents.Date.DateValue" },
            new[] { new SiteDemo("Controlled segments, caller invalid and disabled", "DateFieldDemo", () => new DateFieldDemo().Render()) }),
        new("time-field", "Time Field", "Date & time", "Segmented hour/minute/second inputs with wraparound arrows and an AM/PM segment on a 12-hour clock, plus a hidden HH:mm:ss form input.",
            new[] { "NetWasm.UI.BareComponents.Forms.TimeField", "NetWasm.UI.BareComponents.Forms.TimeFieldLabel", "NetWasm.UI.BareComponents.Forms.TimeFieldInput", "NetWasm.UI.BareComponents.Forms.TimeFieldSegment", "NetWasm.UI.BareComponents.Forms.TimeFieldDescription", "NetWasm.UI.BareComponents.Forms.TimeFieldError", "NetWasm.UI.BareComponents.Date.TimeValue" },
            new[] { new SiteDemo("24-hour uncontrolled and 12-hour controlled times", "TimeFieldDemo", () => new TimeFieldDemo().Render()) }),
        new("date-picker", "Date Picker", "Date & time", "A segmented date input plus a calendar popover sharing one value: picking a day commits the value, closes the panel and returns focus to the trigger.",
            new[] { "NetWasm.UI.BareComponents.Forms.DatePicker", "NetWasm.UI.BareComponents.Forms.DatePickerLabel", "NetWasm.UI.BareComponents.Forms.DatePickerTrigger", "NetWasm.UI.BareComponents.Forms.DatePickerValue", "NetWasm.UI.BareComponents.Forms.DatePickerContent", "NetWasm.UI.BareComponents.Forms.DatePickerCalendar", "NetWasm.UI.BareComponents.Forms.DatePickerDescription", "NetWasm.UI.BareComponents.Forms.DatePickerError", "NetWasm.UI.BareComponents.Forms.DateFieldInput", "NetWasm.UI.BareComponents.Forms.DateFieldSegment", "NetWasm.UI.BareComponents.Date.DateValue" },
            new[] { new SiteDemo("Field plus popover calendar, and a page-controlled open state", "DatePickerDemo", () => new DatePickerDemo().Render()) }),
        new("color-swatch", "Color Swatch", "Color", "A span presenting one color from the culture-free ColorValue core: data-color/data-alpha plus --nwui-color/--nwui-color-alpha custom properties and a checkerboard hint.",
            new[] { "NetWasm.UI.BareComponents.ColorSwatch", "NetWasm.UI.BareComponents.Color.ColorValue", "NetWasm.UI.BareComponents.Color.Hsv", "NetWasm.UI.BareComponents.Color.Hsl" },
            new[] { new SiteDemo("Opaque, translucent with checkerboard, and no color", "ColorSwatchDemo", () => new ColorSwatchDemo().Render()) }),
        new("color-field", "Color Field", "Color", "A text field editing a ColorValue in any accepted form: raw typing, commit normalization into hex/rgb/hsl, invalid text staying raw with data-invalid, and a hidden CSS-string form input.",
            new[] { "NetWasm.UI.BareComponents.ColorField", "NetWasm.UI.BareComponents.ColorFieldDescription", "NetWasm.UI.BareComponents.ColorFieldError", "NetWasm.UI.BareComponents.ColorFieldInput", "NetWasm.UI.BareComponents.ColorFieldLabel", "NetWasm.UI.BareComponents.Color.ColorValue", "NetWasm.UI.BareComponents.Color.Hsv", "NetWasm.UI.BareComponents.Color.Hsl", "NetWasm.UI.BareComponents.Color.ColorFormat" },
            new[] { new SiteDemo("Hex commits, invalid text staying raw, and rgb display", "ColorFieldDemo", () => new ColorFieldDemo().Render()) }),
        new("color-channel-field", "Color Channel Field", "Color", "One channel of a color as a spinbutton: bytes, hue degrees or percents (alpha included), clamped commits and arrow/Page/Home/End stepping on a shared color value.",
            new[] { "NetWasm.UI.BareComponents.ColorChannelField", "NetWasm.UI.BareComponents.ColorChannelFieldDescription", "NetWasm.UI.BareComponents.ColorChannelFieldError", "NetWasm.UI.BareComponents.ColorChannelFieldInput", "NetWasm.UI.BareComponents.ColorChannelFieldLabel", "NetWasm.UI.BareComponents.Color.ColorValue", "NetWasm.UI.BareComponents.Color.Hsv", "NetWasm.UI.BareComponents.Color.Hsl", "NetWasm.UI.BareComponents.Color.ColorChannel" },
            new[] { new SiteDemo("RGB, hue, saturation, lightness and alpha sharing one color", "ColorChannelFieldDemo", () => new ColorChannelFieldDemo().Render()) }),
        new("color-area", "Color Area", "Color", "A two-dimensional saturation/lightness picker: pointer drags on the area and thumb, arrow-key steps, thumb position and hue published as CSS variables.",
            new[] { "NetWasm.UI.BareComponents.ColorArea", "NetWasm.UI.BareComponents.ColorAreaBackground", "NetWasm.UI.BareComponents.ColorAreaLabel", "NetWasm.UI.BareComponents.ColorAreaThumb", "NetWasm.UI.BareComponents.Color.ColorValue", "NetWasm.UI.BareComponents.Color.Hsv", "NetWasm.UI.BareComponents.Color.Hsl" },
            new[] { new SiteDemo("Drag saturation/lightness, controlled, and disabled", "ColorAreaDemo", () => new ColorAreaDemo().Render()) }),
        new("color-slider", "Color Slider", "Color", "One channel of a color as a slider composed on Slider: the channel gradient as a CSS variable, drags and arrow/Page/Home/End stepping on a shared color.",
            new[] { "NetWasm.UI.BareComponents.ColorSlider", "NetWasm.UI.BareComponents.ColorSliderLabel", "NetWasm.UI.BareComponents.ColorSliderRange", "NetWasm.UI.BareComponents.ColorSliderThumb", "NetWasm.UI.BareComponents.ColorSliderTrack", "NetWasm.UI.BareComponents.ColorSliderValueLabel", "NetWasm.UI.BareComponents.Color.ColorValue", "NetWasm.UI.BareComponents.Color.Hsv", "NetWasm.UI.BareComponents.Color.Hsl" },
            new[] { new SiteDemo("Hue and saturation sliders sharing one color", "ColorSliderDemo", () => new ColorSliderDemo().Render()) }),
        new("color-wheel", "Color Wheel", "Color", "A circular hue picker: pointer angle around the track center, wrapping arrow-key steps, angle and ring radius published as CSS variables for the thumb.",
            new[] { "NetWasm.UI.BareComponents.ColorWheel", "NetWasm.UI.BareComponents.ColorWheelLabel", "NetWasm.UI.BareComponents.ColorWheelThumb", "NetWasm.UI.BareComponents.ColorWheelTrack", "NetWasm.UI.BareComponents.ColorWheelValueLabel", "NetWasm.UI.BareComponents.Color.ColorValue", "NetWasm.UI.BareComponents.Color.Hsv", "NetWasm.UI.BareComponents.Color.Hsl" },
            new[] { new SiteDemo("Hue ring, controlled, and disabled", "ColorWheelDemo", () => new ColorWheelDemo().Render()) }),
        new("color-swatch-picker", "Color Swatch Picker", "Color", "A single-choice listbox of swatches: roving tabindex with grid-aware arrows (no wrapping), Home/End, and click/Enter/Space picking into one shared color.",
            new[] { "NetWasm.UI.BareComponents.ColorSwatchPicker", "NetWasm.UI.BareComponents.ColorSwatchPickerItem", "NetWasm.UI.BareComponents.ColorSwatchPickerItemIndicator", "NetWasm.UI.BareComponents.Color.ColorValue", "NetWasm.UI.BareComponents.Color.Hsv", "NetWasm.UI.BareComponents.Color.Hsl" },
            new[] { new SiteDemo("Grid presets and a stacked list", "ColorSwatchPickerDemo", () => new ColorSwatchPickerDemo().Render()) }),
        new("color-picker", "Color Picker", "Color", "A trigger plus popover composing area, sliders, hex and channel fields and a swatch picker around one shared color, with value display parts and a hidden CSS-string form input.",
            new[] { "NetWasm.UI.BareComponents.ColorPicker", "NetWasm.UI.BareComponents.ColorPickerContent", "NetWasm.UI.BareComponents.ColorPickerTrigger", "NetWasm.UI.BareComponents.ColorPickerValueSwatch", "NetWasm.UI.BareComponents.ColorPickerValueText", "NetWasm.UI.BareComponents.Color.ColorValue", "NetWasm.UI.BareComponents.Color.Hsv", "NetWasm.UI.BareComponents.Color.Hsl" },
            new[] { new SiteDemo("Area, sliders, fields and presets in one popover, plus a presets-only picker", "ColorPickerDemo", () => new ColorPickerDemo().Render()) }),
    };

    /// <summary>Finds a family by slug, or null when the slug is not in the catalog.</summary>
    /// <param name="slug">The URL segment under <c>/components/</c>.</param>
    public static SiteCatalogEntry? BySlug(string slug)
    {
        foreach (var entry in All)
        {
            if (entry.Slug == slug) return entry;
        }
        return null;
    }

    /// <summary>The families in one group, in catalog order.</summary>
    /// <param name="group">One of <see cref="Groups"/>.</param>
    public static SiteCatalogEntry[] InGroup(string group)
    {
        var count = 0;
        foreach (var entry in All) if (entry.Group == group) count++;
        var result = new SiteCatalogEntry[count];
        var i = 0;
        foreach (var entry in All) if (entry.Group == group) result[i++] = entry;
        return result;
    }
}
