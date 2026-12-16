using System.Collections.Generic;
using BareComponents.Site.Api;
using BareComponents.Site.Code;
using BareComponents.Site.Demos;
using BareComponents.Site.Styles;
using NetWasm.UI;
using NetWasm.UI.Reactive;
using static NetWasm.UI.Html;

namespace BareComponents.Site.Pages;

/// <summary>
/// The /components/&lt;slug&gt; page: title and description, an anatomy line (the family's part
/// names), one live demo panel per demo (with a Show code / Hide code toggle showing the exact
/// .nwui source that ran and the family's example CSS, in tabs), then an API reference section per part and previous/next links to the
/// neighbouring families in catalog order. Families without a demo yet show a placeholder where
/// the demo will go.
/// </summary>
public sealed class ComponentPage : Component
{
    /// <summary>The family slug from the route.</summary>
    public string Slug { get; set; } = "";

    /// <inheritdoc/>
    protected override Node Build()
    {
        var entry = SiteCatalog.BySlug(Slug);
        if (entry is null)
        {
            return Section(
                Class("space-y-3"),
                H1(Class("text-3xl font-semibold tracking-tight"), "Not found"),
                P(Class("text-sm text-zinc-600 dark:text-zinc-400"), "No component family has the slug ", Html.Code(Slug), "."),
                Link("/components", Class("text-sm font-medium text-zinc-900 dark:text-zinc-100 underline"), "Browse the index"));
        }

        var showCode = new Signal<bool>(true);
        var parts = new List<Content>
        {
            Div(
                Class("space-y-2"),
                P(Class("text-xs font-semibold tracking-widest text-zinc-500 dark:text-zinc-400 uppercase"), entry.Group),
                H1(Class("text-3xl font-semibold tracking-tight"), entry.Name),
                P(Class("max-w-2xl text-sm leading-relaxed text-zinc-600 dark:text-zinc-400"), entry.Description)),
        };

        if (entry.ApiTypes.Length > 0)
        {
            var anatomy = "";
            foreach (var fullName in entry.ApiTypes)
            {
                if (anatomy.Length > 0) anatomy += ", ";
                anatomy += ShortName(fullName);
            }
            parts.Add(P(
                Class("text-sm text-zinc-600 dark:text-zinc-400"),
                Strong("Anatomy: "),
                Html.Code(anatomy)));
        }

        if (entry.Demos.Length == 0)
        {
            parts.Add(Div(
                Class("rounded-xl border border-dashed border-zinc-300 dark:border-zinc-700 p-6 text-sm text-zinc-500 dark:text-zinc-400"),
                P("A live demo for ", Strong(entry.Name), " is on its way. Its API reference below is generated from the library's XML docs in the meantime.")));
        }

        foreach (var demo in entry.Demos)
        {
            parts.Add(Section(
                Class("space-y-3"),
                H2(Class("text-lg font-semibold"), demo.Title),
                Div(
                    Class("overflow-hidden rounded-xl border border-zinc-200 dark:border-zinc-800"),
                    Div(
                        Class("flex items-center justify-between gap-3 border-b border-zinc-200 dark:border-zinc-800 bg-zinc-50 dark:bg-zinc-900 px-4 py-2"),
                        Span(Class("text-xs font-semibold tracking-wide text-zinc-500 dark:text-zinc-400 uppercase"), "Live demo"),
                        Button(
                            Class("rounded-md border border-zinc-300 dark:border-zinc-700 bg-white dark:bg-zinc-900 px-2.5 py-1 text-xs font-medium text-zinc-700 dark:text-zinc-300 transition hover:bg-zinc-100 dark:hover:bg-zinc-800"),
                            Attr("type", "button"),
                            Attr("aria-expanded", () => showCode.Value ? "true" : "false"),
                            OnClick(() => showCode.Value = !showCode.Value),
                            Text(() => showCode.Value ? "Hide code" : "Show code"))),
                    // The examples are styled with literal light CSS, so they keep a light
                    // stage in both themes instead of going half-dark around the components.
                    Div(Class("bg-white p-4 text-zinc-900"), demo.Render()),
                    When(
                        () => showCode.Value,
                        () => Div(
                            Class("border-t border-zinc-200 dark:border-zinc-800 p-4"),
                            new CodeTabs
                            {
                                NwuiSource = DemoSource(demo.SourceKey),
                                NwuiCaption = demo.SourceKey + ".nwui",
                                CssSource = ExampleSources.ForSlug(entry.Slug),
                                CssCaption = entry.Slug + ".css",
                            })))));
        }

        if (entry.ApiTypes.Length > 0)
        {
            parts.Add(H2(Class("pt-2 text-xl font-semibold"), "API reference"));
            foreach (var fullName in entry.ApiTypes)
            {
                parts.Add(new ApiReference { FullName = fullName });
            }
        }

        // Previous / next family in catalog order (SiteCatalog.All), at the foot of the page.
        var index = -1;
        for (var i = 0; i < SiteCatalog.All.Length; i++)
        {
            if (SiteCatalog.All[i].Slug == entry.Slug) { index = i; break; }
        }
        if (index >= 0 && SiteCatalog.All.Length > 1)
        {
            var navParts = new List<Content>();
            if (index > 0)
            {
                var prev = SiteCatalog.All[index - 1];
                navParts.Add(Link(
                    prev.Path,
                    Class("rounded-lg border border-zinc-300 dark:border-zinc-700 bg-white dark:bg-zinc-900 px-4 py-2 text-sm font-medium transition hover:bg-zinc-100 dark:hover:bg-zinc-800"),
                    "← Previous: " + prev.Name));
            }
            else
            {
                navParts.Add(Span());
            }
            if (index < SiteCatalog.All.Length - 1)
            {
                var next = SiteCatalog.All[index + 1];
                navParts.Add(Link(
                    next.Path,
                    Class("rounded-lg border border-zinc-300 dark:border-zinc-700 bg-white dark:bg-zinc-900 px-4 py-2 text-sm font-medium transition hover:bg-zinc-100 dark:hover:bg-zinc-800"),
                    "Next: " + next.Name + " →"));
            }
            parts.Add(Nav(
                Class("flex flex-wrap items-center justify-between gap-3 border-t border-zinc-200 dark:border-zinc-800 pt-6"),
                Attr("aria-label", "Component pages"),
                Spread(navParts.ToArray())));
        }

        return Section(Class("space-y-8"), Spread(parts.ToArray()));
    }

    private static string ShortName(string fullName)
    {
        var dot = fullName.LastIndexOf('.');
        return dot < 0 ? fullName : fullName.Substring(dot + 1);
    }

    /// <summary>The generated source for a demo key (add a case per demo as families are wired up).</summary>
    private static string DemoSource(string sourceKey) => sourceKey switch
    {
        "ButtonDemo" => DemoSources.ButtonDemo,
        "LinkDemo" => DemoSources.LinkDemo,
        "SeparatorDemo" => DemoSources.SeparatorDemo,
        "DividerDemo" => DemoSources.DividerDemo,
        "BadgeDemo" => DemoSources.BadgeDemo,
        "CardDemo" => DemoSources.CardDemo,
        "SkeletonDemo" => DemoSources.SkeletonDemo,
        "AlertDemo" => DemoSources.AlertDemo,
        "BreadcrumbsDemo" => DemoSources.BreadcrumbsDemo,
        "ProgressDemo" => DemoSources.ProgressDemo,
        "MeterDemo" => DemoSources.MeterDemo,
        "StatisticDemo" => DemoSources.StatisticDemo,
        "ImageDemo" => DemoSources.ImageDemo,
        "FormControlDemo" => DemoSources.FormControlDemo,
        "TextFieldDemo" => DemoSources.TextFieldDemo,
        "PasswordInputDemo" => DemoSources.PasswordInputDemo,
        "SearchDemo" => DemoSources.SearchDemo,
        "NumberFieldDemo" => DemoSources.NumberFieldDemo,
        "OTPFieldDemo" => DemoSources.OTPFieldDemo,
        "FileFieldDemo" => DemoSources.FileFieldDemo,
        "CheckboxDemo" => DemoSources.CheckboxDemo,
        "CheckboxGroupDemo" => DemoSources.CheckboxGroupDemo,
        "SwitchDemo" => DemoSources.SwitchDemo,
        "ToggleButtonDemo" => DemoSources.ToggleButtonDemo,
        "ToggleGroupDemo" => DemoSources.ToggleGroupDemo,
        "RadioGroupDemo" => DemoSources.RadioGroupDemo,
        "SegmentedControlDemo" => DemoSources.SegmentedControlDemo,
        "RatingDemo" => DemoSources.RatingDemo,
        "TabsDemo" => DemoSources.TabsDemo,
        "AccordionDemo" => DemoSources.AccordionDemo,
        "SelectDemo" => DemoSources.SelectDemo,
        "ComboboxDemo" => DemoSources.ComboboxDemo,
        "MultiComboboxDemo" => DemoSources.MultiComboboxDemo,
        "PaginationDemo" => DemoSources.PaginationDemo,
        "StepsDemo" => DemoSources.StepsDemo,
        "DialogDemo" => DemoSources.DialogDemo,
        "AlertDialogDemo" => DemoSources.AlertDialogDemo,
        "DrawerDemo" => DemoSources.DrawerDemo,
        "PopoverDemo" => DemoSources.PopoverDemo,
        "TooltipDemo" => DemoSources.TooltipDemo,
        "HoverCardDemo" => DemoSources.HoverCardDemo,
        "CollapsibleDemo" => DemoSources.CollapsibleDemo,
        "DropdownMenuDemo" => DemoSources.DropdownMenuDemo,
        "ContextMenuDemo" => DemoSources.ContextMenuDemo,
        "MenubarDemo" => DemoSources.MenubarDemo,
        "NavigationMenuDemo" => DemoSources.NavigationMenuDemo,
        "ToastDemo" => DemoSources.ToastDemo,
        "LiveAnnouncerDemo" => DemoSources.LiveAnnouncerDemo,
        "SliderDemo" => DemoSources.SliderDemo,
        "ResizableDemo" => DemoSources.ResizableDemo,
        "CalendarDemo" => DemoSources.CalendarDemo,
        "DateFieldDemo" => DemoSources.DateFieldDemo,
        "TimeFieldDemo" => DemoSources.TimeFieldDemo,
        "DatePickerDemo" => DemoSources.DatePickerDemo,
        "ColorSwatchDemo" => DemoSources.ColorSwatchDemo,
        "ColorAreaDemo" => DemoSources.ColorAreaDemo,
        "ColorSliderDemo" => DemoSources.ColorSliderDemo,
        "ColorWheelDemo" => DemoSources.ColorWheelDemo,
        "ColorChannelFieldDemo" => DemoSources.ColorChannelFieldDemo,
        "ColorFieldDemo" => DemoSources.ColorFieldDemo,
        "ColorSwatchPickerDemo" => DemoSources.ColorSwatchPickerDemo,
        "ColorPickerDemo" => DemoSources.ColorPickerDemo,
        "I18nProviderDemo" => DemoSources.I18nProviderDemo,
        _ => "",
    };
}
