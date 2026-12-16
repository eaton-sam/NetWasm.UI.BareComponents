using BareComponents.Site.Code;
using NetWasm.UI;
using static NetWasm.UI.Html;

namespace BareComponents.Site.Pages;

/// <summary>
/// The introduction/home page: a hero (name, tagline, install command, primary links), what the
/// library is, its core ideas and cards linking to the next pages.
/// </summary>
public sealed class HomePage : Component
{
    /// <inheritdoc/>
    protected override Node Build() =>
        Section(
            Class("space-y-12"),
            Hero(),
            WhatItIs(),
            CoreIdeas(),
            NextSteps());

    private static Node Hero() =>
        Div(
            Class("space-y-5 pt-2"),
            P(Class("text-xs font-semibold tracking-widest text-zinc-500 dark:text-zinc-400 uppercase"), "Unstyled components for NetWasm.UI"),
            H1(Class("text-4xl font-semibold tracking-tight"), "BareComponents"),
            P(
                Class("max-w-2xl text-lg leading-relaxed text-zinc-600 dark:text-zinc-400"),
                "Accessible, Kobalte-style components for NetWasm.UI with behavior, state and ARIA built in, and no CSS at all."),
            Div(
                Class("max-w-xl"),
                new CodeBlock { Source = "dotnet add package NwUi.BareComponents", Lang = "sh", Caption = "Install" }),
            Div(
                Class("flex flex-wrap items-center gap-2 pt-1"),
                Link("/getting-started", Class("rounded-lg bg-zinc-900 px-4 py-2 text-sm font-medium text-white transition hover:bg-zinc-700 dark:bg-zinc-100 dark:text-zinc-900 dark:hover:bg-zinc-300"), "Get started"),
                Link("/components", Class("rounded-lg border border-zinc-300 dark:border-zinc-700 bg-white dark:bg-zinc-900 px-4 py-2 text-sm font-medium transition hover:bg-zinc-100 dark:hover:bg-zinc-800"), "Browse components"),
                Link("/api", Class("rounded-lg border border-zinc-300 dark:border-zinc-700 bg-white dark:bg-zinc-900 px-4 py-2 text-sm font-medium transition hover:bg-zinc-100 dark:hover:bg-zinc-800"), "API reference")));

    private static Node WhatItIs() =>
        Section(
            Class("space-y-4"),
            H2(Class("text-xl font-semibold"), "What is BareComponents?"),
            P(
                Class("max-w-3xl text-sm leading-relaxed text-zinc-600 dark:text-zinc-400"),
                "BareComponents is a headless component library for NetWasm.UI. It mirrors Kobalte's component families, part names and prop semantics in C# and ",
                Html.Code(".nwui"),
                ", and builds on the primitives NwUi.Primitives already ships (Dialog, Popover, Menu, Select, Combobox, Tabs, Accordion, Tooltip, FocusScope, RovingFocus, Typeahead and the rest) instead of re-implementing their behavior."),
            Div(
                Class("grid gap-3 md:grid-cols-3"),
                FeatureCard(
                    "Unstyled",
                    "No CSS and no visual classes ship in the package. Every part publishes data-slot, its state as data-* and ARIA attributes, and leaves every visual decision to your stylesheet."),
                FeatureCard(
                    "Accessible",
                    "Components implement the WAI-ARIA Authoring Practices pattern for their role: roles, states, keyboard handling, focus management and restore, and overlay dismissal are covered by tests."),
                FeatureCard(
                    "Kobalte parity",
                    "Component families, part names and prop semantics follow Kobalte, composed on NwUi.Primitives, with documented deviations where the platform differs.")));

    private static Node CoreIdeas() =>
        Section(
            Class("space-y-4"),
            H2(Class("text-xl font-semibold"), "Core ideas"),
            Div(
                Class("grid gap-3 sm:grid-cols-2"),
                FeatureCard(
                    "Behavior, state and ARIA only",
                    "The library owns interaction logic and accessibility attributes. It never sets colors, spacing, typography or layout, so there is nothing to override."),
                FeatureCard(
                    "Controlled, uncontrolled or both",
                    "Ownable state is a triple: Open / DefaultOpen / OnOpenChange, Value / DefaultValue / OnValueChange, Checked / DefaultChecked / OnCheckedChange. Pass a Signal for controlled use or a default for uncontrolled; the callback fires only for user changes."),
                FeatureCard(
                    "State is published as data-*",
                    "data-slot names each part, and data-state, data-disabled, data-checked, data-highlighted, data-orientation and placement attributes describe its current state so plain CSS can style every state."),
                FeatureCard(
                    "Signal-first, built once",
                    "Build() and template markup run exactly once. Controlled props take a Signal and reactive lambdas update the DOM in place; there is no re-render model to fight."),
                FeatureCard(
                    "Culture-free date and color cores",
                    "DateValue/DateMath and ColorValue/Hsv/Hsl do their own ASCII-only parsing, arithmetic and formatting, without culture tables or Intl, which keeps the Wasm small and the behavior deterministic."),
                FeatureCard(
                    "Caller attributes on the root",
                    "Attributes from the caller are splatted onto the component root: class and style are joined and any other attribute wins, so standard HTML attributes, ARIA and listeners compose cleanly.")));

    private static Node NextSteps() =>
        Section(
            Class("space-y-4"),
            H2(Class("text-xl font-semibold"), "Where to go next"),
            Div(
                Class("grid gap-3 sm:grid-cols-2"),
                NextCard(
                    "/getting-started",
                    "Getting Started",
                    "Install the package, choose the right project kind, and render a first component in C# or .nwui."),
                NextCard(
                    "/styling",
                    "Styling guide",
                    "How the unstyled model works: part markers, state attributes, CSS variables and styling by state."),
                NextCard(
                    "/components",
                    "Components",
                    "A page per family with live demos, the exact source that ran and the generated API reference."),
                NextCard(
                    "/api",
                    "API reference",
                    "Every public type, property and event, generated from the library's XML doc comments.")));

    private static Content FeatureCard(string title, string text) =>
        Div(
            Class("rounded-xl border border-zinc-200 dark:border-zinc-800 p-4"),
            H3(Class("text-sm font-semibold text-zinc-900 dark:text-zinc-100"), title),
            P(Class("mt-1 text-sm leading-relaxed text-zinc-600 dark:text-zinc-400"), text));

    private static Content NextCard(string href, string title, string text) =>
        Link(
            href,
            Class("block space-y-1 rounded-xl border border-zinc-200 dark:border-zinc-800 p-4 transition hover:border-zinc-400 dark:hover:border-zinc-600 hover:bg-zinc-50 dark:hover:bg-zinc-900"),
            Span(Class("block text-sm font-semibold text-zinc-900 dark:text-zinc-100"), title),
            Span(Class("block text-sm leading-relaxed text-zinc-600 dark:text-zinc-400"), text));
}
