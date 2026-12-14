using BareComponents.Site.Code;
using NetWasm.UI;
using static NetWasm.UI.Html;

namespace BareComponents.Site.Pages;

/// <summary>The home page: name, tagline, install command and links into the docs.</summary>
public sealed class HomePage : Component
{
    /// <inheritdoc/>
    protected override Node Build() =>
        Section(
            Class("space-y-10"),
            Div(
                Class("space-y-4"),
                P(Class("text-xs font-semibold tracking-widest text-zinc-500 uppercase"), "Unstyled components for NetWasm.UI"),
                H1(Class("text-4xl font-semibold tracking-tight"), "BareComponents"),
                P(
                    Class("max-w-2xl text-base leading-relaxed text-zinc-600"),
                    "Accessible, headless components modeled on Kobalte: behavior, state and ARIA ship in ",
                    Html.Code("NetWasm.UI.BareComponents"),
                    "; every visual decision stays in your CSS, targeted through the published ",
                    Html.Code("data-*"),
                    " attributes."),
                Div(
                    Class("flex flex-wrap items-center gap-2 pt-2"),
                    Link("/components", Class("rounded-lg bg-zinc-900 px-4 py-2 text-sm font-medium text-white transition hover:bg-zinc-700"), "Browse components"),
                    Link("/api", Class("rounded-lg border border-zinc-300 bg-white px-4 py-2 text-sm font-medium transition hover:bg-zinc-100"), "API reference"),
                    Link("/components/button", Class("rounded-lg border border-zinc-900 px-4 py-2 text-sm font-medium text-zinc-900 transition hover:bg-zinc-100"), "Try the live Button demo →"))),
            Div(
                Class("max-w-xl"),
                new CodeBlock { Source = "dotnet add package NetWasm.UI.BareComponents", Lang = "sh", Caption = "Install" }),
            Div(
                Class("space-y-3"),
                H2(Class("text-xl font-semibold"), "How it works"),
                P(
                    Class("max-w-2xl text-sm leading-relaxed text-zinc-600"),
                    "Each family has one page here: a live demo running the real component, the exact ",
                    Html.Code(".nwui"),
                    " source that produced it, and the API reference generated from the library's XML doc comments. The demo app exercises the same components from the other side.")));
}
