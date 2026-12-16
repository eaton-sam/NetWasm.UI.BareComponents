using BareComponents.Site.Api;
using BareComponents.Site.Services;
using NetWasm.UI;
using static NetWasm.UI.Html;

namespace BareComponents.Site.Pages;

/// <summary>The /api/&lt;slug&gt; page: one documented type (summary, remarks, member tables).</summary>
public sealed class ApiTypePage : Component
{
    /// <summary>The type slug from the route (see <see cref="ApiDocs.SlugOf(Api.ApiType)"/>).</summary>
    public string Slug { get; set; } = "";

    /// <inheritdoc/>
    protected override Node Build()
    {
        var type = ApiDocs.BySlug(Slug);
        if (type is null)
        {
            return Section(
                Class("space-y-3"),
                H1(Class("text-3xl font-semibold tracking-tight"), "Not found"),
                P(Class("text-sm text-zinc-600 dark:text-zinc-400"), "No documented type has the slug ", Html.Code(Slug), "."),
                Link("/api", Class("text-sm font-medium text-zinc-900 dark:text-zinc-100 underline"), "Browse the API index"));
        }

        return Section(
            Class("space-y-6"),
            P(
                Class("text-sm text-zinc-500 dark:text-zinc-400"),
                Link("/api", Class("hover:underline"), "API"),
                " / ",
                type.FullName),
            H1(Class("text-3xl font-semibold tracking-tight"), type.Name),
            new ApiReference { FullName = type.FullName });
    }
}
