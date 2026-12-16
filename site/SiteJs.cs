using System.Runtime.InteropServices.JavaScript;

namespace BareComponents.Site;

/// <summary>The [JSImport] declarations for site.interop.mjs.</summary>
internal static partial class SiteJs
{
    private const string Module = "site.interop";

    /// <summary>Copies text to the clipboard (best effort: the promise rejection is swallowed).</summary>
    [JSImport("copyText", Module)]
    public static extern void CopyText(string text);

    /// <summary>Sets the document title (used for the 404 page, which has no route title).</summary>
    [JSImport("setTitle", Module)]
    public static extern void SetTitle(string title);

    /// <summary>The current theme, <c>"dark"</c> or <c>"light"</c> (from the <c>data-theme</c> attribute on &lt;html&gt;).</summary>
    [JSImport("getTheme", Module)]
    public static extern string GetTheme();

    /// <summary>Applies and persists a theme, <c>"dark"</c> or <c>"light"</c>.</summary>
    [JSImport("setTheme", Module)]
    public static extern void SetTheme(string theme);
}
