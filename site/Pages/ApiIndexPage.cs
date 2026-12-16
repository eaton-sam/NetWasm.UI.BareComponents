using System.Collections.Generic;
using BareComponents.Site.Services;
using NetWasm.UI;
using static NetWasm.UI.Html;

namespace BareComponents.Site.Pages;

/// <summary>The /api index: namespaces linking to their documented types.</summary>
public sealed class ApiIndexPage : Component
{
    /// <inheritdoc/>
    protected override Node Build()
    {
        var parts = new List<Content>
        {
            Div(
                Class("space-y-2"),
                H1(Class("text-3xl font-semibold tracking-tight"), "API reference"),
                P(
                    Class("max-w-2xl text-sm leading-relaxed text-zinc-600 dark:text-zinc-400"),
                    "Generated from the library's XML doc comments (plus the type signatures, read "
                    + "host-side with MetadataLoadContext): every public type in the component library, "
                    + "the Date core and the Color core.")),
        };

        foreach (var ns in ApiDocs.Namespaces())
        {
            var types = ApiDocs.InNamespace(ns);
            var items = new List<Content>();
            foreach (var type in types)
            {
                items.Add(Li(
                    Class("flex flex-wrap items-baseline gap-2 py-1"),
                    Link("/api/" + ApiDocs.SlugOf(type), Class("font-mono text-sm font-medium text-zinc-900 dark:text-zinc-100 hover:underline"), type.Name),
                    Span(Class("font-mono text-xs text-zinc-400 dark:text-zinc-500"), type.Kind),
                    Span(Class("text-xs text-zinc-500 dark:text-zinc-400"), type.FullName)));
            }
            parts.Add(Section(
                Class("space-y-2"),
                H2(Class("font-mono text-lg font-semibold"), ns.Length == 0 ? "(global)" : ns),
                Ul(Class("divide-y divide-zinc-100"), Spread(items.ToArray()))));
        }

        return Section(Class("space-y-8"), Spread(parts.ToArray()));
    }
}
