using System;
using System.Collections.Generic;
using BareComponents.Site.Pages;
using NetWasm.UI;
using NetWasm.UI.BareComponents;
using NetWasm.UI.Reactive;
using NetWasm.UI.Routing;
using static NetWasm.UI.Html;

namespace BareComponents.Site;

/// <summary>
/// The site layout: a header (brand, Getting Started, Components and API links, GitHub and
/// the theme toggle), a sidebar with an Overview group and the component areas (from
/// <see cref="SiteCatalog"/>), the routed main area and a footer. On small screens the sidebar
/// and the main links live in a right-hand drawer opened from the header.
/// </summary>
public sealed class AppRoot : Component
{
    private const string NavClass = "rounded-md px-2.5 py-1.5 text-sm transition hover:bg-zinc-100 dark:hover:bg-zinc-800";

    private const string IconButtonClass = "inline-flex h-9 w-9 items-center justify-center rounded-md transition hover:bg-zinc-100 dark:hover:bg-zinc-800";

    private const string DrawerLinkClass = "block rounded-md px-2.5 py-2 text-sm transition hover:bg-zinc-100 dark:hover:bg-zinc-800";

    // Inactive links inherit the page's text colour; the active class supplies its own.
    private const string ActiveClass = "bg-zinc-900 font-medium text-white hover:bg-zinc-900 dark:bg-zinc-800 dark:text-white dark:hover:bg-zinc-800";

    /// <inheritdoc/>
    protected override Node Build()
    {
        var dark = new Signal<bool>(SiteJs.GetTheme() == "dark");
        var menuOpen = new Signal<bool>(false);

        // Close the mobile menu whenever the route changes (including browser back/forward).
        _ = new Effect(() =>
        {
            _ = Router.Current?.PathName;
            if (menuOpen.Peek()) menuOpen.Value = false;
        });

        return new Drawer
        {
            Open = menuOpen,
            OnOpenChange = open => menuOpen.Value = open,
            Placement = "right",
            Dismissible = false,
            ChildContent = new Slot(() => new Content[]
            {
                Div(
                    Class("flex min-h-screen flex-col bg-white text-zinc-900 dark:bg-zinc-950 dark:text-zinc-100"),
                    Header(
                        Class("border-b border-zinc-200 dark:border-zinc-800"),
                        Div(
                            Class("mx-auto flex max-w-6xl items-center gap-4 px-4 py-3"),
                            Link("/", Class("font-semibold whitespace-nowrap hover:text-zinc-700 dark:hover:text-zinc-300"), "BareComponents"),
                            Nav(
                                Class("ml-auto flex items-center gap-1"),
                                Attr("aria-label", "Main"),
                                Div(
                                    Class("hidden items-center gap-1 md:flex"),
                                    NavLink("/getting-started", ActiveClass, Class(NavClass), "Getting Started"),
                                    NavLink("/components", ActiveClass, Class(NavClass), "Components"),
                                    NavLink("/api", ActiveClass, Class(NavClass), "API"),
                                    External("https://github.com/eaton-sam/NetWasm.UI.BareComponents/", Class(NavClass), "GitHub")),
                                ThemeToggle(dark),
                                MenuTrigger()))),
                    Div(
                        Class("mx-auto flex w-full max-w-6xl flex-1 flex-col gap-6 px-4 py-6 md:flex-row md:gap-8"),
                        Sidebar(),
                        Main(
                            Class("min-w-0 flex-1"),
                            Routes(
                                NotFound,
                                Route("/", () => new HomePage().Render()),
                                Route("/getting-started", () => new GettingStartedPage().Render()),
                                Route("/styling", () => new StylingGuidePage().Render()),
                                Route("/components", () => new ComponentsIndexPage().Render()),
                                Route("/components/{slug}", p => new ComponentPage { Slug = p.Get("slug") }.Render()),
                                Route("/api", () => new ApiIndexPage().Render()),
                                Route("/api/{slug}", p => new ApiTypePage { Slug = p.Get("slug") }.Render())))),
                    Footer(
                        Class("mx-auto w-full max-w-6xl px-4 pb-8 text-sm text-zinc-500 dark:text-zinc-400"),
                        P("Unstyled components for NetWasm.UI. This site is a NetWasm.UI app: C# compiled to WebAssembly."))),
                MobileMenu(menuOpen),
            }),
        }.Render();
    }

    private static Node Sidebar() =>
        El(
            "aside",
            Class("hidden shrink-0 md:block md:w-56"),
            Div(Class("space-y-4"), Spread(SidebarGroups(menuOpen: null, inDrawer: false).ToArray())));

    private static Node MobileMenu(Signal<bool> menuOpen)
    {
        var primary = Nav(
            Class("flex flex-col gap-0.5 border-b border-zinc-200 pb-3 dark:border-zinc-800"),
            Attr("aria-label", "Mobile"),
            NavLink("/getting-started", ActiveClass, Class(DrawerLinkClass), OnClick(() => menuOpen.Value = false), "Getting Started"),
            NavLink("/components", ActiveClass, Class(DrawerLinkClass), OnClick(() => menuOpen.Value = false), "Components"),
            NavLink("/api", ActiveClass, Class(DrawerLinkClass), OnClick(() => menuOpen.Value = false), "API"),
            External("https://github.com/eaton-sam/NetWasm.UI.BareComponents/", Class(DrawerLinkClass), OnClick(() => menuOpen.Value = false), "GitHub"));
        var body = Div(
            Class("flex-1 overflow-y-auto px-3 py-3"),
            primary,
            Div(Class("space-y-4 pt-1"), Spread(SidebarGroups(menuOpen, inDrawer: true).ToArray())));
        return new DrawerContent
        {
            Attributes =
            [
                Class("site-menu-drawer"),
                Attr("data-site-menu", ""),
            ],
            ChildContent = new Slot(() => Div(
                Class("flex h-full flex-col"),
                Div(
                    Class("flex items-center justify-between gap-3 border-b border-zinc-200 px-4 py-3 dark:border-zinc-800"),
                    new DrawerTitle
                    {
                        Attributes = [Class("text-sm font-semibold")],
                        ChildContent = new Slot(() => Text("Menu")),
                    },
                    new DrawerClose
                    {
                        Attributes = [Class(IconButtonClass), Attr("aria-label", "Close menu")],
                        ChildContent = new Slot(() => CloseIcon()),
                    }),
                new DrawerDescription
                {
                    Attributes = [Class("sr-only")],
                    ChildContent = new Slot(() => Text("Site navigation")),
                },
                body)),
        }.Render();
    }

    private static List<Content> SidebarGroups(Signal<bool>? menuOpen, bool inDrawer)
    {
        var linkClass = inDrawer
            ? DrawerLinkClass
            : "rounded-md px-2.5 py-1.5 text-sm transition hover:bg-zinc-100 dark:hover:bg-zinc-800";
        var navClass = inDrawer ? "flex flex-col gap-0.5" : "flex flex-wrap gap-1 md:flex-col md:items-stretch";
        var labelClass = "px-2.5 pt-3 text-xs font-semibold tracking-widest text-zinc-400 uppercase first:pt-0 dark:text-zinc-500" +
            (inDrawer ? " site-group-label" : "");

        Content GroupLink(string href, string label) =>
            menuOpen is null
                ? NavLink(href, ActiveClass, Class(linkClass), label)
                : NavLink(href, ActiveClass, Class(linkClass), OnClick(() => menuOpen.Value = false), label);

        var groups = new List<Content>();
        groups.Add(Div(
            Class("space-y-1"),
            P(Class(labelClass), "Overview"),
            Nav(
                Class(navClass),
                Attr("aria-label", "Overview"),
                Spread(
                    GroupLink("/", "Introduction"),
                    GroupLink("/getting-started", "Getting Started"),
                    GroupLink("/styling", "Styling")))));
        foreach (var group in SiteCatalog.Groups)
        {
            var entries = SiteCatalog.InGroup(group);
            if (entries.Length == 0) continue;
            var links = new List<Content>();
            foreach (var entry in entries)
            {
                links.Add(GroupLink(entry.Path, entry.Name));
            }
            groups.Add(Div(
                Class("space-y-1"),
                P(Class(labelClass), group),
                Nav(
                    Class(navClass),
                    Attr("aria-label", group),
                    Spread(links.ToArray()))));
        }
        return groups;
    }

    /// <summary>The drawer trigger in the header: hidden on desktop, where the sidebar and links are visible.</summary>
    private static Node MenuTrigger() =>
        new DrawerTrigger
        {
            Attributes =
            [
                Class(IconButtonClass + " md:hidden"),
                Attr("aria-label", "Open menu"),
                Attr("title", "Menu"),
            ],
            ChildContent = new Slot(() => MenuIcon()),
        }.Render();

    /// <summary>The dark-mode switch in the header: an icon button that toggles and persists the theme.</summary>
    private static Element ThemeToggle(Signal<bool> dark) =>
        Button(
            Class(IconButtonClass),
            Attr("type", "button"),
            Attr("aria-label", "Toggle dark mode"),
            Attr("aria-pressed", () => dark.Value ? "true" : "false"),
            Attr("title", () => dark.Value ? "Switch to light mode" : "Switch to dark mode"),
            OnClick(() =>
            {
                dark.Value = !dark.Value;
                SiteJs.SetTheme(dark.Value ? "dark" : "light");
            }),
            When(() => dark.Value, SunIcon, MoonIcon));

    /// <summary>The three-line menu icon shown by the drawer trigger.</summary>
    private static Node MenuIcon() =>
        SvgEl(
            "svg",
            Class("block h-5 w-5 shrink-0"),
            Attr("viewBox", "0 0 24 24"),
            Attr("width", "20"),
            Attr("height", "20"),
            Attr("fill", "none"),
            Attr("stroke", "currentColor"),
            Attr("stroke-width", "1.75"),
            Attr("stroke-linecap", "round"),
            Attr("stroke-linejoin", "round"),
            Attr("aria-hidden", "true"),
            SvgEl("path", Attr("d", "M4 7h16M4 12h16M4 17h16")));

    /// <summary>The close icon shown by the drawer's close button.</summary>
    private static Node CloseIcon() =>
        SvgEl(
            "svg",
            Class("block h-5 w-5 shrink-0"),
            Attr("viewBox", "0 0 24 24"),
            Attr("width", "20"),
            Attr("height", "20"),
            Attr("fill", "none"),
            Attr("stroke", "currentColor"),
            Attr("stroke-width", "1.75"),
            Attr("stroke-linecap", "round"),
            Attr("stroke-linejoin", "round"),
            Attr("aria-hidden", "true"),
            SvgEl("path", Attr("d", "M6 6l12 12M18 6 6 18")));

    /// <summary>The crescent-moon icon shown in light mode (same 20px box as <see cref="SunIcon"/>).</summary>
    private static Node MoonIcon() =>
        SvgEl(
            "svg",
            Class("block h-5 w-5 shrink-0"),
            Attr("viewBox", "0 0 24 24"),
            Attr("width", "20"),
            Attr("height", "20"),
            Attr("fill", "none"),
            Attr("stroke", "currentColor"),
            Attr("stroke-width", "1.75"),
            Attr("stroke-linecap", "round"),
            Attr("stroke-linejoin", "round"),
            Attr("aria-hidden", "true"),
            SvgEl("path", Attr("d", "M20.5 14.5A8.5 8.5 0 0 1 9.5 3.5a8.5 8.5 0 1 0 11 11Z")));

    /// <summary>The sun icon shown in dark mode (same 20px box as <see cref="MoonIcon"/>).</summary>
    private static Node SunIcon() =>
        SvgEl(
            "svg",
            Class("block h-5 w-5 shrink-0"),
            Attr("viewBox", "0 0 24 24"),
            Attr("width", "20"),
            Attr("height", "20"),
            Attr("fill", "none"),
            Attr("stroke", "currentColor"),
            Attr("stroke-width", "1.75"),
            Attr("stroke-linecap", "round"),
            Attr("stroke-linejoin", "round"),
            Attr("aria-hidden", "true"),
            SvgEl("circle", Attr("cx", "12"), Attr("cy", "12"), Attr("r", "4")),
            SvgEl("path", Attr("d", "M12 2v2M12 20v2M4.93 4.93l1.41 1.41M17.66 17.66l1.41 1.41M2 12h2M20 12h2M6.34 17.66l-1.41 1.41M19.07 4.93l-1.41 1.41")));

    /// <summary>A link that leaves the site (the router ignores it) and opens in a new tab.</summary>
    public static Element External(string href, params Content[] content) =>
        A(Href(href), Attr("target", "_blank"), Attr("rel", "noopener"), Spread(content));

    private static Node NotFound() =>
        Section(
            Class("space-y-3"),
            H1(Class("text-2xl font-semibold"), "404"),
            P("Nothing lives at ", Html.Code(Text(() => Router.Current!.PathName)), "."),
            Link("/", Class("text-sm font-medium text-zinc-900 underline dark:text-zinc-100"), "Back home"));
}
