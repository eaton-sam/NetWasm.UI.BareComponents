using System.Runtime.InteropServices.JavaScript;
using NetWasm.UI.Browser;

namespace BareComponents.Site;

/// <summary>The site entry point, exported for wwwroot/app.mjs.</summary>
public static partial class Program
{
    /// <summary>Called from wwwroot/app.mjs once the module is loaded.</summary>
    [JSExport("start")]
    public static void Start() => BrowserApp.Start(new AppRoot(), "#app");
}
