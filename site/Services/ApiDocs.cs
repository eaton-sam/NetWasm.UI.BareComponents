using System;
using System.Collections.Generic;
using BareComponents.Site.Api;

namespace BareComponents.Site.Services;

/// <summary>Static access over the generated API data (<see cref="ApiData"/>).</summary>
internal static class ApiDocs
{
    /// <summary>Finds a type by its full name (<c>NetWasm.UI.BareComponents.Button</c>), or null.</summary>
    /// <param name="fullName">The type's full name.</param>
    public static ApiType? ByFullName(string fullName)
    {
        var types = ApiData.Types;
        for (var i = 0; i < types.Length; i++)
        {
            if (types[i].FullName == fullName) return types[i];
        }
        return null;
    }

    /// <summary>Finds a type by its URL slug (see <see cref="SlugOf(ApiType)"/>), or null.</summary>
    /// <param name="slug">The URL segment under <c>/api/</c>.</param>
    public static ApiType? BySlug(string slug)
    {
        var types = ApiData.Types;
        for (var i = 0; i < types.Length; i++)
        {
            if (SlugOf(types[i]) == slug) return types[i];
        }
        return null;
    }

    /// <summary>
    /// The URL slug for a type: its full name lower-cased (ASCII only, no culture tables) with
    /// dots turned into dashes, e.g. <c>netwasm-ui-barecomponents-button</c>.
    /// </summary>
    /// <param name="type">The type to slugify.</param>
    public static string SlugOf(ApiType type) => SlugOf(type.FullName);

    /// <summary>The URL slug for a full type name (see <see cref="SlugOf(ApiType)"/>).</summary>
    /// <param name="fullName">A type's full name.</param>
    public static string SlugOf(string fullName)
    {
        var chars = new char[fullName.Length];
        var n = 0;
        foreach (var c in fullName)
        {
            if (c >= 'A' && c <= 'Z') chars[n++] = (char)(c + ('a' - 'A'));
            else if (c == '.' || c == '+') chars[n++] = '-';
            else if (c == '`') { /* generic arity is not part of the slug */ }
            else if ((c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '-') chars[n++] = c;
            // Anything else is dropped.
        }
        return new string(chars, 0, n);
    }

    /// <summary>The namespace part of a full type name, or the empty string for a top-level name.</summary>
    /// <param name="fullName">A type's full name.</param>
    public static string NamespaceOf(string fullName)
    {
        var dot = fullName.LastIndexOf('.');
        return dot < 0 ? "" : fullName.Substring(0, dot);
    }

    /// <summary>All namespaces that have documented types, in first-appearance (sorted) order.</summary>
    public static string[] Namespaces()
    {
        var result = new List<string>();
        foreach (var type in ApiData.Types)
        {
            var ns = NamespaceOf(type.FullName);
            if (!result.Contains(ns)) result.Add(ns);
        }
        return result.ToArray();
    }

    /// <summary>The documented types in one namespace, in generated (sorted) order.</summary>
    /// <param name="ns">The namespace.</param>
    public static ApiType[] InNamespace(string ns)
    {
        var result = new List<ApiType>();
        foreach (var type in ApiData.Types)
        {
            if (NamespaceOf(type.FullName) == ns) result.Add(type);
        }
        return result.ToArray();
    }

    /// <summary>
    /// The <c>data-*</c> attribute tokens mentioned in a type's summary, remarks and member
    /// summaries (for example <c>data-disabled</c>), distinct and sorted. ASCII scan only.
    /// </summary>
    /// <param name="type">The type whose documentation to scan.</param>
    public static string[] DataAttributes(ApiType type)
    {
        var found = new List<string>();
        Scan(type.Summary, found);
        Scan(type.Remarks, found);
        foreach (var member in type.Members) Scan(member.Summary, found);
        found.Sort(string.CompareOrdinal);
        return found.ToArray();
    }

    private static void Scan(string text, List<string> found)
    {
        var i = 0;
        while (i < text.Length)
        {
            if (i + 5 <= text.Length
                && text[i] == 'd' && text[i + 1] == 'a' && text[i + 2] == 't' && text[i + 3] == 'a' && text[i + 4] == '-')
            {
                var start = i;
                i += 5;
                while (i < text.Length)
                {
                    var c = text[i];
                    if ((c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '-') i++;
                    else break;
                }
                while (i > start && text[i - 1] == '-') i--;
                if (i - start > 5)
                {
                    var token = text.Substring(start, i - start);
                    if (!found.Contains(token)) found.Add(token);
                }
            }
            else
            {
                i++;
            }
        }
    }
}
