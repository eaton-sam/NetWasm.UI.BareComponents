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
}
