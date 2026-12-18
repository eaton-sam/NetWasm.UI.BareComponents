using NetWasm.UI;
using NetWasm.UI.BareComponents;
using NetWasm.UI.Reactive;
using static NetWasm.UI.Html;

namespace BareComponents.Site.Code;

/// <summary>
/// A tabbed code viewer for a demo page: the demo's exact <c>.nwui</c> source and its family's
/// example CSS in two tabs on the library's own <see cref="Tabs"/> components (dogfooding them -
/// roving tabindex, arrow/Home/End keys and <c>aria-selected</c> come from <see cref="Tabs"/>), with
/// the active file's caption and a copy button for the active tab in the header bar, like
/// <see cref="CodeBlock"/>. Defaults to the <c>.nwui</c> tab. When there is no CSS source it
/// renders a plain <see cref="CodeBlock"/> instead of a one-tab tablist.
/// </summary>
public sealed class CodeTabs : Component
{
    /// <summary>The demo's exact <c>.nwui</c> source to show (and copy) on the first tab.</summary>
    public string NwuiSource { get; set; } = "";

    /// <summary>The caption for the <c>.nwui</c> tab (usually the demo file name, for example <c>ButtonDemo.nwui</c>).</summary>
    public string NwuiCaption { get; set; } = "";

    /// <summary>The family's example stylesheet text for the <c>css</c> tab, or null when the family has none.</summary>
    public string? CssSource { get; set; }

    /// <summary>The caption for the <c>css</c> tab (usually the stylesheet file name, for example <c>button.css</c>).</summary>
    public string CssCaption { get; set; } = "";

    /// <inheritdoc/>
    protected override Node Build()
    {
        var nwuiSource = CodeBlock.Normalize(NwuiSource);
        var cssSource = CssSource is null ? null : CodeBlock.Normalize(CssSource);
        if (string.IsNullOrEmpty(cssSource))
        {
            return new CodeBlock { Source = nwuiSource, Lang = "nwui", Caption = NwuiCaption }.Render();
        }

        var nwuiCaption = NwuiCaption;
        var cssCaption = CssCaption;
        var cssText = cssSource;
        var active = new Signal<string>("nwui");
        var copied = new Signal<bool>(false);

        Tab MakeTab(string value, string label) => new()
        {
            Value = value,
            Attributes =
            [
                Class("rounded-md px-2.5 py-1 font-mono text-xs text-zinc-400 transition hover:bg-zinc-800 hover:text-zinc-200 data-[state=active]:bg-zinc-800 data-[state=active]:text-white"),
            ],
            ChildContent = new Slot(() => Text(label)),
        };

        TabPanel MakePanel(string value, string source, string lang) => new()
        {
            Value = value,
            Attributes = [],
            ChildContent = new Slot(() => CodeBlock.CodePre(source, lang)),
        };

        return new Tabs
        {
            Value = active,
            OnValueChange = value =>
            {
                // Controlled: the page writes its own signal back from the callback.
                active.Value = value;
                copied.Value = false;
            },
            Attributes =
            [
                Class("overflow-hidden rounded-xl border border-zinc-800 bg-zinc-950 text-zinc-100"),
            ],
            ChildContent = new Slot(() => new Content[]
            {
                Div(
                    Class("flex flex-wrap items-center justify-between gap-3 border-b border-zinc-800 bg-zinc-900 px-4 py-2"),
                    new TabList
                    {
                        Attributes =
                        [
                            Class("flex items-center gap-1"),
                            Attr("aria-label", "Demo source files"),
                        ],
                        ChildContent = new Slot(() => new Content[]
                        {
                            MakeTab("nwui", ".nwui"),
                            MakeTab("css", "css"),
                        }),
                    },
                    Div(
                        Class("flex items-center gap-3"),
                        Span(
                            Class("font-mono text-xs text-zinc-400"),
                            Text(() => active.Value == "css" ? cssCaption : nwuiCaption)),
                        CodeBlock.CopyButton(copied, () => active.Peek() == "css" ? cssText : nwuiSource))),
                MakePanel("nwui", nwuiSource, "nwui"),
                MakePanel("css", cssText, "css"),
            }),
        }.Render();
    }
}
