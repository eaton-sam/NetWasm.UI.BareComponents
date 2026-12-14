using BareComponents.Demo.Pages;
using NetWasm.UI;
using NetWasm.UI.Routing;
using static NetWasm.UI.Html;

namespace BareComponents.Demo;

/// <summary>
/// The layout: a header, a sidebar listing every component page, the routed page and a
/// footer. Routes and sidebar links both come from <see cref="ComponentCatalog"/>, so a
/// new page is one catalog entry plus its component.
/// </summary>
public sealed class AppRoot : Component
{
    protected override Node Build()
    {
        var entries = ComponentCatalog.All;
        var routes = new Route[entries.Length + 1];
        routes[0] = Route("/", () => new HomePage().Render());
        var sidebarLinks = new Content[entries.Length + 1];
        const string linkClass = "rounded-md px-2.5 py-1.5 text-sm text-zinc-700 transition hover:bg-zinc-100";
        const string activeClass = "bg-zinc-900 font-medium text-white hover:bg-zinc-900";
        sidebarLinks[0] = NavLink("/", activeClass, Class(linkClass), "Home");
        for (var i = 0; i < entries.Length; i++)
        {
            var entry = entries[i];
            routes[i + 1] = Route(entry.Path, () => entry.Create().Render());
            sidebarLinks[i + 1] = NavLink(entry.Path, activeClass, Class(linkClass), entry.Name);
        }

        return Div(
            Class("flex min-h-screen flex-col bg-white text-zinc-900"),
            Header(
                Class("border-b border-zinc-200"),
                Div(
                    Class("mx-auto flex max-w-6xl items-center gap-4 px-4 py-3"),
                    Link("/", Class("font-semibold hover:text-zinc-700"), "BareComponents"),
                    Span(
                        Class("ml-auto hidden text-sm text-zinc-500 sm:block"),
                        "Unstyled components for NetWasm.UI"))),
            Div(
                Class("mx-auto flex w-full max-w-6xl flex-1 flex-col gap-6 px-4 py-6 md:flex-row md:gap-8"),
                El(
                    "aside",
                    Class("shrink-0 md:w-56"),
                    Nav(
                        Class("flex flex-wrap gap-1 md:flex-col md:items-stretch"),
                        Attr("aria-label", "Components"),
                        Spread(sidebarLinks))),
                Main(
                    Class("min-w-0 flex-1"),
                    Routes(NotFound, routes))),
            Footer(
                Class("mx-auto w-full max-w-6xl px-4 pb-8 text-sm text-zinc-500"),
                P("Unstyled components for NetWasm.UI, hosted by ASP.NET Core.")));
    }

    private static Node NotFound() =>
        Section(
            Class("space-y-3"),
            H1(Class("text-2xl font-semibold"), "404"),
            P("Nothing lives at ", Code(Text(() => Router.Current!.PathName)), "."),
            Link("/", "Back home"));
}
