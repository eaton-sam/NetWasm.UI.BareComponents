using System.Collections.Generic;
using NetWasm.UI;
using static NetWasm.UI.Html;

namespace BareComponents.Site.Pages;

/// <summary>The /components index: every family, grouped by area, linking to its page.</summary>
public sealed class ComponentsIndexPage : Component
{
    /// <inheritdoc/>
    protected override Node Build()
    {
        var parts = new List<Content>
        {
            Div(
                Class("space-y-2"),
                H1(Class("text-3xl font-semibold tracking-tight"), "Components"),
                P(Class("max-w-2xl text-sm leading-relaxed text-zinc-600 dark:text-zinc-400"), "One page per family: live demos, the source that produced them, and the generated API reference.")),
        };

        foreach (var group in SiteCatalog.Groups)
        {
            var entries = SiteCatalog.InGroup(group);
            if (entries.Length == 0) continue;
            var cards = new List<Content>();
            foreach (var entry in entries)
            {
                cards.Add(Link(
                    entry.Path,
                    Class("block space-y-1 rounded-xl border border-zinc-200 dark:border-zinc-800 p-4 transition hover:border-zinc-400 dark:hover:border-zinc-600 hover:bg-zinc-50 dark:hover:bg-zinc-900"),
                    Span(Class("block text-sm font-semibold text-zinc-900 dark:text-zinc-100"), entry.Name),
                    Span(Class("block text-sm leading-relaxed text-zinc-600 dark:text-zinc-400"), entry.Description)));
            }
            parts.Add(Section(
                Class("space-y-3"),
                H2(Class("text-lg font-semibold"), group),
                Div(Class("grid gap-3 sm:grid-cols-2"), Spread(cards.ToArray()))));
        }

        return Section(Class("space-y-8"), Spread(parts.ToArray()));
    }
}
