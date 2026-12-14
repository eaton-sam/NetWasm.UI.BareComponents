using System.Threading.Tasks;
using NetWasm.UI;
using NetWasm.UI.Reactive;
using static NetWasm.UI.Html;

namespace BareComponents.Site.Code;

/// <summary>A highlighted code block with a caption bar and a copy button (via the site's JS interop module).</summary>
public sealed class CodeBlock : Component
{
    /// <summary>The source text to show (and copy).</summary>
    public string Source { get; set; } = "";

    /// <summary><c>cs</c>, <c>nwui</c>, <c>css</c>, <c>xml</c> or <c>sh</c>.</summary>
    public string Lang { get; set; } = "cs";

    /// <summary>The caption in the bar (usually the file name); empty shows just the copy button.</summary>
    public string Caption { get; set; } = "";

    /// <inheritdoc/>
    protected override Node Build()
    {
        var copied = new Signal<bool>(false);
        var source = Source.Replace("\r\n", "\n").Replace("\r", "\n");
        // ASCII trim of trailing whitespace (no culture tables in the Wasm).
        var sourceEnd = source.Length;
        while (sourceEnd > 0 && (source[sourceEnd - 1] == '\n' || source[sourceEnd - 1] == ' ' || source[sourceEnd - 1] == '\t')) sourceEnd--;
        if (sourceEnd < source.Length) source = source.Substring(0, sourceEnd);
        var lang = Lang;
        var caption = Caption;
        var highlighted = Highlighter.Highlight(source, lang);

        return Div(
            Class("overflow-hidden rounded-xl border border-zinc-800 bg-zinc-950 text-zinc-100"),
            Div(
                Class("flex items-center justify-between gap-3 border-b border-zinc-800 bg-zinc-900 px-4 py-2"),
                Span(Class("font-mono text-xs text-zinc-400"), caption),
                Button(
                    Class("rounded-md border border-zinc-700 px-2.5 py-1 text-xs text-zinc-300 transition hover:bg-zinc-800 hover:text-white"),
                    Attr("type", "button"),
                    Attr("aria-label", "Copy code"),
                    OnClick(() =>
                    {
                        SiteJs.CopyText(source);
                        copied.Value = true;
                        _ = ResetLater(copied);
                    }),
                    Text(() => copied.Value ? "Copied" : "Copy"))),
            El(
                "pre",
                Class("overflow-x-auto p-4 font-mono text-[0.8125rem] leading-relaxed"),
                Html.Code(Spread(highlighted))));
    }

    private static async Task ResetLater(Signal<bool> copied)
    {
        await Task.Delay(1500);
        // Not inside an event handler any more, so batch to flush the DOM update.
        Scheduler.Batch(() => copied.Value = false);
    }
}
