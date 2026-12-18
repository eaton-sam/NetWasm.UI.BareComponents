using BareComponents.Site.Code;
using NetWasm.UI;
using static NetWasm.UI.Html;

namespace BareComponents.Site.Pages;

/// <summary>
/// The /getting-started page: installing the package, the project kinds that consume it, a first
/// component in C# and in .nwui, where to put CSS and links to the next pages.
/// </summary>
public sealed class GettingStartedPage : Component
{
    private const string InstallCommand = "dotnet add package NwUi.BareComponents";

    private const string BrowserCsproj = """
        <Project Sdk="NetWasm.Sdk">
          <PropertyGroup>
            <TargetFramework>net10.0-netwasm</TargetFramework>
            <OutputType>JsModule</OutputType>
            <NetWasmJavaScriptHosts>page</NetWasmJavaScriptHosts>
          </PropertyGroup>
          <ItemGroup>
            <PackageReference Include="NwUi.Browser" Version="0.22.0" />
            <PackageReference Include="NetWasm.UI.BareComponents" Version="0.1.0" />
          </ItemGroup>
        </Project>
        """;

    private const string TestCsproj = """
        <Project Sdk="Microsoft.NET.Sdk">
          <PropertyGroup>
            <TargetFramework>net10.0</TargetFramework>
          </PropertyGroup>
          <ItemGroup>
            <PackageReference Include="NwUi.Testing" Version="0.22.0" />
            <ProjectReference Include="..\MyApp\MyApp.csproj" />
          </ItemGroup>
        </Project>
        """;

    private const string CSharpSnippet = """
        using NetWasm.UI;
        using NetWasm.UI.BareComponents;
        using NetWasm.UI.Reactive;
        using static NetWasm.UI.Html;

        public sealed class SaveButton : Component
        {
            private readonly Signal<bool> saved = new(false);

            protected override Node Build() =>
                new Button
                {
                    Attributes = [Class("my-button")],
                    OnClick = () => saved.Value = true,
                    ChildContent = new Slot(() => Text(
                        () => saved.Value ? "Saved" : "Save")),
                };
        }
        """;

    private const string NwuiSnippet = """
        @using NetWasm.UI.BareComponents

        <section class="my-app">
            <Button class="my-button" OnClick="@(() => saved.Value = true)">
                @(saved.Value ? "Saved" : "Save")
            </Button>
        </section>

        @code {
            private readonly Signal<bool> saved = new(false);
        }
        """;

    private const string CssSnippet = """
        .my-button {
          padding: 0.5rem 1rem;
          border: 1px solid transparent;
          border-radius: 0.5rem;
          background: #18181b;
          color: #fff;
          font: 500 0.875rem/1.25rem system-ui, sans-serif;
          cursor: pointer;
        }

        .my-button[data-disabled] {
          opacity: 0.5;
          cursor: not-allowed;
        }
        """;

    /// <inheritdoc/>
    protected override Node Build() =>
        Section(
            Class("space-y-10"),
            Div(
                Class("space-y-2"),
                P(Class("text-xs font-semibold tracking-widest text-zinc-500 dark:text-zinc-400 uppercase"), "Overview"),
                H1(Class("text-3xl font-semibold tracking-tight"), "Getting Started"),
                P(
                    Class("max-w-2xl text-sm leading-relaxed text-zinc-600 dark:text-zinc-400"),
                    "BareComponents is a netstandard2.1 library, so the same components work from a NetWasm.UI browser app and from a plain net10.0 test project. Install it, pick the right project kind, and render your first component in C# or ",
                    Html.Code(".nwui"),
                    ".")),

            Section(
                Class("space-y-3"),
                H2(Class("text-xl font-semibold"), "Installation"),
                P(
                    Class("max-w-2xl text-sm leading-relaxed text-zinc-600 dark:text-zinc-400"),
                    "Add the package to your project with the .NET CLI:"),
                Div(
                    Class("max-w-xl"),
                    new CodeBlock { Source = InstallCommand, Lang = "sh", Caption = "Terminal" }),
                P(
                    Class("max-w-2xl text-sm leading-relaxed text-zinc-600 dark:text-zinc-400"),
                    "The package carries no CSS and no JavaScript of its own. Its dependencies are ",
                    Html.Code("NwUi"),
                    " and ",
                    Html.Code("NwUi.Primitives"),
                    ", which supply the signals, components and headless primitives it builds on.")),

            Section(
                Class("space-y-3"),
                H2(Class("text-xl font-semibold"), "Project kinds"),
                P(
                    Class("max-w-3xl text-sm leading-relaxed text-zinc-600 dark:text-zinc-400"),
                    "Two kinds of project consume the library, and they reference different NwUi packages:"),
                Div(
                    Class("grid gap-3 md:grid-cols-2"),
                    Div(
                        Class("rounded-xl border border-zinc-200 dark:border-zinc-800 p-4"),
                        H3(Class("text-sm font-semibold text-zinc-900 dark:text-zinc-100"), "Browser app"),
                        P(
                            Class("mt-1 text-sm leading-relaxed text-zinc-600 dark:text-zinc-400"),
                            "Targets ",
                            Html.Code("net10.0-netwasm"),
                            " with the NetWasm SDK and references ",
                            Html.Code("NwUi.Browser"),
                            ": the browser host and the ",
                            Html.Code(".nwui"),
                            " source generator. The app supplies its own ",
                            Html.Code("index.html"),
                            ", entry ",
                            Html.Code("app.mjs"),
                            " and CSS.")),
                    Div(
                        Class("rounded-xl border border-zinc-200 dark:border-zinc-800 p-4"),
                        H3(Class("text-sm font-semibold text-zinc-900 dark:text-zinc-100"), "Tests"),
                        P(
                            Class("mt-1 text-sm leading-relaxed text-zinc-600 dark:text-zinc-400"),
                            "Targets ",
                            Html.Code("net10.0"),
                            " and references ",
                            Html.Code("NwUi.Testing"),
                            " (with xunit in this repo). It renders components into an in-memory DOM so markup, ARIA, keyboard, focus and controlled or disabled states can be asserted without a browser."))),
                Div(
                    Class("space-y-2"),
                    new CodeBlock { Source = BrowserCsproj, Lang = "xml", Caption = "MyApp.csproj: browser app" },
                    new CodeBlock { Source = TestCsproj, Lang = "xml", Caption = "MyApp.Tests.csproj: tests" })),

            Section(
                Class("space-y-3"),
                H2(Class("text-xl font-semibold"), "Your first component"),
                P(
                    Class("max-w-3xl text-sm leading-relaxed text-zinc-600 dark:text-zinc-400"),
                    "Every component is an ordinary NetWasm.UI component: its ",
                    Html.Code("Build()"),
                    " method runs once and returns a node tree, and reactivity comes from signals read inside reactive lambdas. The same example in both authoring styles:"),
                H3(Class("text-base font-semibold"), "In C#"),
                new CodeBlock { Source = CSharpSnippet, Lang = "cs", Caption = "SaveButton.cs" },
                P(
                    Class("max-w-3xl text-sm leading-relaxed text-zinc-600 dark:text-zinc-400"),
                    "Caller attributes go in ",
                    Html.Code("Attributes"),
                    " (here the ",
                    Html.Code("class"),
                    " the component splats onto its root). ",
                    Html.Code("Text(() => ...)"),
                    " keeps the label reactive without rebuilding the component."),
                H3(Class("text-base font-semibold"), "In .nwui"),
                P(
                    Class("max-w-3xl text-sm leading-relaxed text-zinc-600 dark:text-zinc-400"),
                    "Templates compile to the same tree: component tags are PascalCase, properties are attributes, and an ",
                    Html.Code("@code"),
                    " block holds the signals."),
                new CodeBlock { Source = NwuiSnippet, Lang = "nwui", Caption = "SaveButton.nwui" }),

            Section(
                Class("space-y-3"),
                H2(Class("text-xl font-semibold"), "Where to put your CSS"),
                P(
                    Class("max-w-3xl text-sm leading-relaxed text-zinc-600 dark:text-zinc-400"),
                    "The library ships no stylesheet. Put your CSS in the app's ",
                    Html.Code("wwwroot/"),
                    " folder (for example ",
                    Html.Code("wwwroot/app.css"),
                    "), link it from ",
                    Html.Code("index.html"),
                    ", and target the classes you pass plus the state attributes and CSS variables the components publish. If you use Tailwind, point its entry stylesheet at your components and build it into ",
                    Html.Code("wwwroot/app.css"),
                    " (this repository does that with the ",
                    Html.Code("tailwindcss.cli"),
                    " .NET tool, with no npm)."),
                new CodeBlock { Source = CssSnippet, Lang = "css", Caption = "wwwroot/app.css" },
                P(
                    Class("max-w-3xl text-sm leading-relaxed text-zinc-600 dark:text-zinc-400"),
                    "See the ",
                    Link("/styling", Class("font-medium text-zinc-900 dark:text-zinc-100 underline"), "Styling guide"),
                    " for the full list of published part markers, state attributes and CSS variables.")),

            Section(
                Class("space-y-3"),
                H2(Class("text-xl font-semibold"), "Next steps"),
                Div(
                    Class("grid gap-3 sm:grid-cols-3"),
                    NextCard(
                        "/styling",
                        "Styling guide",
                        "Style every part and state through data-slot, data-* and the published CSS variables."),
                    NextCard(
                        "/components",
                        "Browse components",
                        "Live demos, exact sources and generated API tables for every family."),
                    NextCard(
                        "/components/button",
                        "Try Button",
                        "The smallest family: a live demo, its source and the full generated API reference."))));

    private static Content NextCard(string href, string title, string text) =>
        Link(
            href,
            Class("block space-y-1 rounded-xl border border-zinc-200 dark:border-zinc-800 p-4 transition hover:border-zinc-400 dark:hover:border-zinc-600 hover:bg-zinc-50 dark:hover:bg-zinc-900"),
            Span(Class("block text-sm font-semibold text-zinc-900 dark:text-zinc-100"), title),
            Span(Class("block text-sm leading-relaxed text-zinc-600 dark:text-zinc-400"), text));
}
