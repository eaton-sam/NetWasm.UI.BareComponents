using System.Collections.Generic;
using BareComponents.Site.Code;
using NetWasm.UI;
using static NetWasm.UI.Html;

namespace BareComponents.Site.Pages;

/// <summary>
/// The /styling page: the unstyled model, part markers and caller attributes, styling state via
/// data-* attributes, the CSS variables parts publish, and a before/after CSS example.
/// </summary>
public sealed class StylingGuidePage : Component
{
    private const string MarkupSnippet = """
        @using NetWasm.UI.BareComponents

        <Dialog>
            <DialogTrigger class="my-dialog-trigger">Edit profile</DialogTrigger>
            <DialogContent class="my-dialog" data-size="lg">
                <DialogTitle class="my-dialog-title">Edit profile</DialogTitle>
                <DialogDescription class="my-dialog-description">
                    Change your details and save.
                </DialogDescription>
                <DialogClose class="my-dialog-close">Close</DialogClose>
            </DialogContent>
        </Dialog>
        """;

    private const string PartCss = """
        /* Target a part by its published slot name… */
        [data-slot="dialog-content"] {
          border-radius: 0.75rem;
          padding: 1.5rem;
        }

        /* …or by the class you passed; both land on the same element. */
        .my-dialog {
          box-shadow: 0 25px 50px -12px rgb(0 0 0 / 0.25);
        }
        """;

    private const string StateCss = """
        .my-dialog-trigger[data-state="open"] {
          border-color: #0284c7;
        }

        .my-menu-item[data-highlighted] {
          background: #f4f4f5;
        }

        .my-checkbox-control[data-checked] {
          background: #0284c7;
          color: #fff;
        }

        .my-slider-track[data-orientation="vertical"] {
          width: 1.5rem;
          height: 12rem;
        }

        .my-drawer[data-placement="right"] {
          transform: translateX(var(--nwui-drawer-swipe, 0px));
        }

        .my-button[data-disabled] {
          opacity: 0.5;
          cursor: not-allowed;
        }
        """;

    private const string VariableCss = """
        .my-slider-range {
          left: var(--nwui-slider-range-start);
          right: calc(100% - var(--nwui-slider-range-end));
        }

        .my-slider-thumb {
          left: var(--nwui-slider-thumb-position);
        }

        .my-resizable-panel {
          flex: 0 0 var(--nwui-panel-size);
        }

        .my-color-swatch {
          background: var(--nwui-color);
        }
        """;

    private const string SaveMarkup = """
        @using NetWasm.UI.BareComponents

        <Button class="save-button" Disabled="@busy">Save</Button>
        """;

    private const string BeforeCss = """
        /* Before: base styles only. */
        .save-button {
          padding: 0.5rem 1rem;
          border: 1px solid transparent;
          border-radius: 0.5rem;
          background: #18181b;
          color: #fff;
          cursor: pointer;
        }
        """;

    private const string AfterCss = """
        /* After: style the state the component publishes. */
        .save-button {
          /* …base styles from before… */
        }

        .save-button[data-disabled] {
          opacity: 0.5;
          cursor: not-allowed;
        }
        """;

    /// <inheritdoc/>
    protected override Node Build() =>
        Section(
            Class("space-y-10"),
            Div(
                Class("space-y-2"),
                P(Class("text-xs font-semibold tracking-widest text-zinc-500 dark:text-zinc-400 uppercase"), "Overview"),
                H1(Class("text-3xl font-semibold tracking-tight"), "Styling"),
                P(
                    Class("max-w-2xl text-sm leading-relaxed text-zinc-600 dark:text-zinc-400"),
                    "BareComponents ships zero CSS. Every component renders semantic HTML and publishes the hooks a stylesheet needs (part names, state attributes and a few CSS custom properties), so you can style it with plain CSS, Tailwind's data-* variants or any CSS-in-JS solution.")),

            Section(
                Class("space-y-3"),
                H2(Class("text-xl font-semibold"), "The unstyled model"),
                P(
                    Class("max-w-3xl text-sm leading-relaxed text-zinc-600 dark:text-zinc-400"),
                    "The library owns behavior, state and accessibility, never appearance. It sets no colors, spacing, typography or layout, so there is nothing to override. Instead every part publishes three kinds of styling hooks:"),
                Ul(
                    Class("max-w-3xl list-disc space-y-2 pl-5 text-sm leading-relaxed text-zinc-600 dark:text-zinc-400"),
                    Li(
                        Html.Code("data-slot=\"<part>\""),
                        " on every part, for example ",
                        Html.Code("dialog-content"),
                        ", ",
                        Html.Code("slider-thumb"),
                        " or ",
                        Html.Code("dropdown-menu-item"),
                        ", so a design system can target parts without depending on the element or on class names."),
                    Li(
                        Html.Code("data-*"),
                        " state attributes (",
                        Html.Code("data-state"),
                        ", ",
                        Html.Code("data-disabled"),
                        ", ",
                        Html.Code("data-checked"),
                        ", ",
                        Html.Code("data-highlighted"),
                        ", ",
                        Html.Code("data-orientation"),
                        ", placement attributes, …) alongside ARIA attributes such as ",
                        Html.Code("aria-expanded"),
                        ", ",
                        Html.Code("aria-selected"),
                        " and ",
                        Html.Code("aria-checked"),
                        " for assistive technology."),
                    Li(
                        "CSS custom properties for dynamic geometry and color, such as ",
                        Html.Code("--nwui-slider-range-start"),
                        ", ",
                        Html.Code("--nwui-panel-size"),
                        " and ",
                        Html.Code("--nwui-color"),
                        ", instead of inline layout styles.")),
                P(
                    Class("max-w-3xl text-sm leading-relaxed text-zinc-600 dark:text-zinc-400"),
                    "Boolean state attributes are empty attributes: present while the state is true and absent while it is false, never set to ",
                    Html.Code("\"false\""),
                    ". Selectors like ",
                    Html.Code("[data-disabled]"),
                    " therefore work directly.")),

            Section(
                Class("space-y-3"),
                H2(Class("text-xl font-semibold"), "Styling a part and caller attributes"),
                P(
                    Class("max-w-3xl text-sm leading-relaxed text-zinc-600 dark:text-zinc-400"),
                    "Pass ",
                    Html.Code("class"),
                    " (or any other HTML attribute) to a part and it lands on the root element the part renders. Internally every part splats caller attributes with ",
                    Html.Code("Splat(Attributes, baseClass: …)"),
                    " after its own attributes: ",
                    Html.Code("class"),
                    " and ",
                    Html.Code("style"),
                    " are joined with the component's values, and any other caller attribute wins. Compound parts forward their attributes to the primitive part they wrap, so the rule holds everywhere."),
                new CodeBlock { Source = MarkupSnippet, Lang = "nwui", Caption = "MyDialog.nwui" },
                P(
                    Class("max-w-3xl text-sm leading-relaxed text-zinc-600 dark:text-zinc-400"),
                    "You can style the class you passed, the published slot name, or both:"),
                new CodeBlock { Source = PartCss, Lang = "css", Caption = "dialog.css" }),

            Section(
                Class("space-y-3"),
                H2(Class("text-xl font-semibold"), "Styling state"),
                P(
                    Class("max-w-3xl text-sm leading-relaxed text-zinc-600 dark:text-zinc-400"),
                    "When a part changes state its ",
                    Html.Code("data-*"),
                    " attributes change with it, so an attribute selector styles any state:"),
                new CodeBlock { Source = StateCss, Lang = "css", Caption = "state.css" },
                ReferenceTable(
                    new[] { "Attribute", "Published on", "When and what value" },
                    new[]
                    {
                        new[] { "data-slot", "Every part", "The part name (button, dialog-content, slider-thumb, …)." },
                        new[] { "data-state", "Openable and expandable parts", "\"open\" or \"closed\"." },
                        new[] { "data-expanded / data-closed", "Same parts, Kobalte's pair", "Empty attribute: the expanded one is present while open, the closed one while closed." },
                        new[] { "data-disabled", "Parts that can be disabled", "Empty attribute while disabled; the matching disabled attribute is set where the element supports it." },
                        new[] { "data-checked / data-indeterminate / data-unchecked", "Checkboxes, switches and check items", "Exactly one is present, matching the check state." },
                        new[] { "data-selected", "Tabs, options, swatch items and other selectable parts", "Empty attribute while selected." },
                        new[] { "data-pressed", "Toggle buttons and toggle group items", "Empty attribute while pressed." },
                        new[] { "data-highlighted", "Menu items, listbox options and other highlighted items", "Empty attribute while highlighted by focus or the pointer." },
                        new[] { "data-orientation", "Parts with a horizontal or vertical orientation", "\"horizontal\" or \"vertical\"." },
                        new[] { "data-placement", "DrawerContent", "\"top\", \"right\", \"bottom\" or \"left\"." },
                        new[] { "data-side / data-align", "Anchored content (Popover, Tooltip, HoverCard, menus)", "Where collision handling placed the content." },
                        new[] { "data-required / data-invalid / data-readonly", "Form fields and their parts", "Empty attributes mirroring the field's validation and read-only state." },
                    })),

            Section(
                Class("space-y-3"),
                H2(Class("text-xl font-semibold"), "CSS variables"),
                P(
                    Class("max-w-3xl text-sm leading-relaxed text-zinc-600 dark:text-zinc-400"),
                    "Parts whose geometry or color changes with interaction publish it as a CSS custom property rather than an inline layout style. Read the variable in your own CSS:"),
                new CodeBlock { Source = VariableCss, Lang = "css", Caption = "variables.css" },
                ReferenceTable(
                    new[] { "Variable", "Published on", "Carries" },
                    new[]
                    {
                        new[] { "--nwui-slider-range-start / --nwui-slider-range-end", "SliderRange (and ColorSliderRange)", "The range endpoints as percent along the value axis." },
                        new[] { "--nwui-slider-thumb-position", "SliderThumb (and color slider thumbs)", "The thumb's position as a percent along the value axis." },
                        new[] { "--nwui-panel-size", "ResizablePanel", "The panel's size percent; data-size carries the same value." },
                        new[] { "--nwui-color / --nwui-color-alpha", "ColorSwatch and color picker value swatch", "The color's CSS string and its alpha (transparent and 0 when no color is set)." },
                        new[] { "--nwui-color-slider-gradient", "ColorSliderTrack", "The linear-gradient for the channel being edited." },
                        new[] { "--nwui-color-area-hue / --nwui-color-area-x / --nwui-color-area-y", "ColorArea, background and thumb", "Hue in degrees and the thumb position as percents." },
                        new[] { "--nwui-color-wheel-angle / --nwui-color-wheel-radius", "ColorWheel thumb (and track)", "Hue in whole degrees and the ring radius as a percent." },
                        new[] { "--nwui-color-picker-value", "ColorPicker root", "The current color's CSS string." },
                        new[] { "--nwui-drawer-swipe / --nwui-drawer-snap-offset / --nwui-drawer-snap-size", "DrawerContent", "The swipe translate offset and the active snap point's offset and size in px." },
                        new[] { "--nwui-accordion-content-height", "AccordionContent", "The measured content height in px, for open and close animations." },
                        new[] { "--nwui-anchor-width / --nwui-anchor-height / --nwui-available-width / --nwui-available-height", "Anchored content (Popover, DropdownMenu, …)", "The trigger's size and the available viewport space." },
                        new[] { "--nwui-navigation-menu-viewport-left/-top/-width/-height", "NavigationMenuViewport and Indicator", "The measured viewport and indicator geometry in px." },
                        new[] { "--nwui-toast-swipe-x / --nwui-toast-swipe-y", "Toast", "The current swipe offset in px (--nwui-toast-swipe-end-x/y after a dismissing release)." },
                    })),

            Section(
                Class("space-y-3"),
                H2(Class("text-xl font-semibold"), "Before and after"),
                P(
                    Class("max-w-3xl text-sm leading-relaxed text-zinc-600 dark:text-zinc-400"),
                    "A button with a class and a disabled state starts as semantic markup:"),
                new CodeBlock { Source = SaveMarkup, Lang = "nwui", Caption = "SaveButton.nwui" },
                P(
                    Class("max-w-3xl text-sm leading-relaxed text-zinc-600 dark:text-zinc-400"),
                    "Add a base rule for the class you passed, then a state rule keyed on the attribute the component publishes:"),
                Div(
                    Class("grid gap-3 lg:grid-cols-2"),
                    Div(Class("min-w-0"), new CodeBlock { Source = BeforeCss, Lang = "css", Caption = "before.css" }),
                    Div(Class("min-w-0"), new CodeBlock { Source = AfterCss, Lang = "css", Caption = "after.css" })),
                P(
                    Class("max-w-3xl text-sm leading-relaxed text-zinc-600 dark:text-zinc-400"),
                    "Every family page shows this in practice: each live demo is styled by a small stylesheet targeting the ",
                    Html.Code("data-slot"),
                    " names and state attributes of the real component. Start with ",
                    Link("/components/button", Class("font-medium text-zinc-900 dark:text-zinc-100 underline"), "Button"),
                    ", ",
                    Link("/components/slider", Class("font-medium text-zinc-900 dark:text-zinc-100 underline"), "Slider"),
                    " or ",
                    Link("/components/dialog", Class("font-medium text-zinc-900 dark:text-zinc-100 underline"), "Dialog"),
                    ".")),

            Nav(
                Class("flex flex-wrap items-center justify-between gap-3 border-t border-zinc-200 dark:border-zinc-800 pt-6"),
                Attr("aria-label", "Overview pages"),
                Link("/getting-started", Class("rounded-lg border border-zinc-300 dark:border-zinc-700 bg-white dark:bg-zinc-900 px-4 py-2 text-sm font-medium transition hover:bg-zinc-100 dark:hover:bg-zinc-800"), "← Getting Started"),
                Link("/components", Class("rounded-lg border border-zinc-300 dark:border-zinc-700 bg-white dark:bg-zinc-900 px-4 py-2 text-sm font-medium transition hover:bg-zinc-100 dark:hover:bg-zinc-800"), "Browse components →")));

    private static Content ReferenceTable(string[] headers, string[][] rows)
    {
        var headCells = new List<Content>();
        foreach (var header in headers)
        {
            headCells.Add(Th(Class("border-b border-zinc-200 dark:border-zinc-800 bg-zinc-50 dark:bg-zinc-900 px-4 py-2 text-xs font-semibold tracking-wide text-zinc-500 dark:text-zinc-400 uppercase"), header));
        }

        var bodyRows = new List<Content>();
        foreach (var row in rows)
        {
            var cells = new List<Content>();
            for (var i = 0; i < row.Length; i++)
            {
                cells.Add(Td(
                    Class(i == 0
                        ? "px-4 py-2 align-top font-mono text-[0.8125rem] text-zinc-900 dark:text-zinc-100"
                        : "px-4 py-2 align-top text-sm text-zinc-700 dark:text-zinc-300"),
                    row[i]));
            }
            bodyRows.Add(Tr(Spread(cells.ToArray())));
        }

        return Div(
            Class("overflow-x-auto rounded-xl border border-zinc-200 dark:border-zinc-800"),
            Table(
                Class("w-full text-left text-sm"),
                Thead(Tr(Spread(headCells.ToArray()))),
                Tbody(Spread(bodyRows.ToArray()))));
    }
}
