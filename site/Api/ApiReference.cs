using System.Collections.Generic;
using BareComponents.Site.Services;
using NetWasm.UI;
using static NetWasm.UI.Html;

namespace BareComponents.Site.Api;

/// <summary>
/// Renders one type's generated API documentation: its summary and remarks, one table per
/// member kind (<c>Name | Type | Description</c>), and the <c>data-*</c> attributes its
/// documentation mentions. The data comes from <see cref="ApiData"/> (generated host-side
/// from the library's XML docs by tools/ApiDocsGen).
/// </summary>
public sealed class ApiReference : Component
{
    /// <summary>The documented type's full name, e.g. <c>NetWasm.UI.BareComponents.Button</c>.</summary>
    public string FullName { get; set; } = "";

    /// <inheritdoc/>
    protected override Node Build()
    {
        var type = ApiDocs.ByFullName(FullName);
        if (type is null)
        {
            return Section(
                Class("space-y-2"),
                H3(Class("text-lg font-semibold"), ShortName(FullName)),
                P(Class("text-sm text-zinc-500 dark:text-zinc-400"), "No generated API documentation for ", Html.Code(FullName), " yet."));
        }

        var parts = new List<Content>
        {
            H3(Class("text-lg font-semibold"), type.Name, Span(Class("ml-2 align-middle font-mono text-xs font-normal text-zinc-500 dark:text-zinc-400"), type.Kind)),
        };
        parts.Add(P(Class("font-mono text-xs text-zinc-500 dark:text-zinc-400"), type.FullName));

        foreach (var paragraph in Paragraphs(type.Summary))
        {
            parts.Add(P(Class("text-sm leading-relaxed text-zinc-700 dark:text-zinc-300"), paragraph));
        }

        if (type.Remarks.Length > 0)
        {
            parts.Add(H3(Class("pt-2 text-base font-semibold"), "Remarks"));
            foreach (var paragraph in Paragraphs(type.Remarks))
            {
                parts.Add(P(Class("text-sm leading-relaxed text-zinc-700 dark:text-zinc-300"), paragraph));
            }
        }

        AddMemberTable(parts, type, "property", "Properties");
        AddMemberTable(parts, type, "method", "Methods");
        AddMemberTable(parts, type, "event", "Events");
        AddMemberTable(parts, type, "field", "Fields");

        var dataAttributes = ApiDocs.DataAttributes(type);
        if (dataAttributes.Length > 0)
        {
            parts.Add(H3(Class("pt-2 text-base font-semibold"), "Data attributes"));
            var rows = new List<Content>();
            foreach (var attribute in dataAttributes)
            {
                rows.Add(Tr(Td(Class("px-4 py-2 font-mono text-[0.8125rem]"), Html.Code(attribute))));
            }
            parts.Add(Div(
                Class("overflow-x-auto rounded-xl border border-zinc-200 dark:border-zinc-800"),
                Table(
                    Class("w-full text-left text-sm"),
                    Thead(Tr(
                        Th(Class("border-b border-zinc-200 dark:border-zinc-800 bg-zinc-50 dark:bg-zinc-900 px-4 py-2 text-xs font-semibold tracking-wide text-zinc-500 dark:text-zinc-400 uppercase"), "Attribute"))),
                    Tbody(Spread(rows.ToArray())))));
        }

        return Section(Class("space-y-3"), Spread(parts.ToArray()));
    }

    private static void AddMemberTable(List<Content> parts, ApiType type, string kind, string heading)
    {
        var rows = new List<Content>();
        foreach (var member in type.Members)
        {
            if (member.Kind != kind) continue;
            rows.Add(Tr(
                Td(Class("px-4 py-2 align-top font-mono text-[0.8125rem] font-medium whitespace-nowrap text-zinc-900 dark:text-zinc-100"), member.Name),
                Td(Class("px-4 py-2 align-top font-mono text-[0.8125rem] whitespace-nowrap text-zinc-600 dark:text-zinc-400"), member.TypeDisplay),
                Td(Class("px-4 py-2 align-top text-sm text-zinc-700 dark:text-zinc-300"), member.Summary)));
        }
        if (rows.Count == 0) return;

        parts.Add(H3(Class("pt-2 text-base font-semibold"), heading));
        parts.Add(Div(
            Class("overflow-x-auto rounded-xl border border-zinc-200 dark:border-zinc-800"),
            Table(
                Class("w-full text-left text-sm"),
                Thead(Tr(
                    Th(Class("border-b border-zinc-200 dark:border-zinc-800 bg-zinc-50 dark:bg-zinc-900 px-4 py-2 text-xs font-semibold tracking-wide text-zinc-500 dark:text-zinc-400 uppercase"), "Name"),
                    Th(Class("border-b border-zinc-200 dark:border-zinc-800 bg-zinc-50 dark:bg-zinc-900 px-4 py-2 text-xs font-semibold tracking-wide text-zinc-500 dark:text-zinc-400 uppercase"), "Type"),
                    Th(Class("border-b border-zinc-200 dark:border-zinc-800 bg-zinc-50 dark:bg-zinc-900 px-4 py-2 text-xs font-semibold tracking-wide text-zinc-500 dark:text-zinc-400 uppercase"), "Description"))),
                Tbody(Spread(rows.ToArray())))));
    }

    private static string ShortName(string fullName)
    {
        var dot = fullName.LastIndexOf('.');
        return dot < 0 ? fullName : fullName.Substring(dot + 1);
    }

    private static List<string> Paragraphs(string text)
    {
        var result = new List<string>();
        var start = 0;
        var i = 0;
        while (i < text.Length)
        {
            if (text[i] == '\n' && i + 1 < text.Length && text[i + 1] == '\n')
            {
                AddParagraph(result, text, start, i);
                i += 2;
                start = i;
            }
            else
            {
                i++;
            }
        }
        AddParagraph(result, text, start, text.Length);
        return result;
    }

    private static void AddParagraph(List<string> result, string text, int start, int end)
    {
        // ASCII trim (space/tab/CR/LF) instead of string.Trim(): no culture tables in the Wasm.
        while (start < end && (text[start] == ' ' || text[start] == '\t' || text[start] == '\r' || text[start] == '\n')) start++;
        while (end > start && (text[end - 1] == ' ' || text[end - 1] == '\t' || text[end - 1] == '\r' || text[end - 1] == '\n')) end--;
        if (end > start) result.Add(text.Substring(start, end - start));
    }
}
