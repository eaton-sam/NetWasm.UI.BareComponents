using System;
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
        var source = Normalize(Source);
        var caption = Caption;

        return Div(
            Class("overflow-hidden rounded-xl border border-zinc-800 bg-zinc-950 text-zinc-100"),
            Div(
                Class("flex items-center justify-between gap-3 border-b border-zinc-800 bg-zinc-900 px-4 py-2"),
                Span(Class("font-mono text-xs text-zinc-400"), caption),
                CopyButton(copied, () => source)),
            CodePre(source, Lang));
    }

    /// <summary>Normalizes line endings to LF and trims trailing whitespace, for display and copying (shared with <see cref="CodeTabs"/>).</summary>
    /// <param name="source">The raw source text.</param>
    internal static string Normalize(string source)
    {
        source = source.Replace("\r\n", "\n").Replace("\r", "\n");
        // ASCII trim of trailing whitespace (no culture tables in the Wasm).
        var sourceEnd = source.Length;
        while (sourceEnd > 0 && (source[sourceEnd - 1] == '\n' || source[sourceEnd - 1] == ' ' || source[sourceEnd - 1] == '\t')) sourceEnd--;
        if (sourceEnd < source.Length) source = source.Substring(0, sourceEnd);
        return source;
    }

    /// <summary>The highlighted <c>&lt;pre&gt;</c> element shared by <see cref="CodeBlock"/> and <see cref="CodeTabs"/>.</summary>
    /// <param name="source">The normalized source text.</param>
    /// <param name="lang">The highlighter language (<c>cs</c>, <c>nwui</c>, <c>css</c>, <c>xml</c> or <c>sh</c>).</param>
    internal static Node CodePre(string source, string lang) =>
        El(
            "pre",
            Class("overflow-x-auto p-4 font-mono text-[0.8125rem] leading-relaxed"),
            Html.Code(Spread(Highlighter.Highlight(source, lang))));

    /// <summary>The copy button shared by <see cref="CodeBlock"/> and <see cref="CodeTabs"/>: copies <paramref name="sourceText"/> when clicked and shows "Copied" briefly.</summary>
    /// <param name="copied">The signal tracking whether the confirmation is showing.</param>
    /// <param name="sourceText">Reads the text to copy at click time (so a tabbed viewer copies the active tab).</param>
    internal static Node CopyButton(Signal<bool> copied, Func<string> sourceText) =>
        Button(
            Class("rounded-md border border-zinc-700 px-2.5 py-1 text-xs text-zinc-300 transition hover:bg-zinc-800 hover:text-white"),
            Attr("type", "button"),
            Attr("aria-label", "Copy code"),
            OnClick(() =>
            {
                SiteJs.CopyText(sourceText());
                copied.Value = true;
                _ = ResetLater(copied);
            }),
            Text(() => copied.Value ? "Copied" : "Copy"));

    /// <summary>Returns the confirmation signal to false after a short delay.</summary>
    /// <param name="copied">The signal tracking whether the confirmation is showing.</param>
    internal static async Task ResetLater(Signal<bool> copied)
    {
        await Task.Delay(1500);
        // Not inside an event handler any more, so batch to flush the DOM update.
        Scheduler.Batch(() => copied.Value = false);
    }
}
