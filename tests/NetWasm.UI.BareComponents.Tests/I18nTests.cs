using System.Collections.Generic;
using NetWasm.UI;
using NetWasm.UI.BareComponents.Forms;
using NetWasm.UI.BareComponents.Date;
using NetWasm.UI.Testing;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents.Tests;

/// <summary>
/// Covers <see cref="I18nProvider"/> and <see cref="I18n.Translate(string, string)"/>:
/// the English fallback with no provider, dictionary overrides (including argument
/// substitution and unknown-key fallthrough), nested providers (nearest wins), the
/// <c>display:contents</c> root publishing <c>data-locale</c>, and component defaults
/// resolving through a provider (Calendar month/weekday names, Rating star labels,
/// PasswordInput toggle labels — with an explicit label prop still winning) while the
/// existing component suites keep asserting the English defaults without one.
/// </summary>
public class I18nTests
{
    private static IReadOnlyDictionary<string, string> Messages(params (string Key, string Value)[] entries)
    {
        var messages = new Dictionary<string, string>();
        foreach (var (key, value) in entries) messages[key] = value;
        return messages;
    }

    private static I18nProvider Provider(IReadOnlyDictionary<string, string>? messages, Content content,
        string locale = "en", Content[]? attributes = null) => new()
    {
        Locale = locale,
        Messages = messages,
        Attributes = attributes ?? [],
        ChildContent = new Slot(() => content),
    };

    [Fact]
    public void Without_a_provider_the_english_fallback_is_used()
    {
        using (var r = TestRenderer.Render(new TranslateProbe
        {
            Id = "plain",
            Key = "test.greeting",
            Fallback = "Hello {0}",
            Arg0 = "world",
        }))
        {
            Assert.Equal("Hello world", r.Find("#plain").Text);
        }

        using (var r = TestRenderer.Render(new TranslateProbe
        {
            Id = "pair",
            Key = "test.pair",
            Fallback = "Digit {0} of {1}",
            Arg0 = "2",
            Arg1 = "4",
        }))
        {
            Assert.Equal("Digit 2 of 4", r.Find("#pair").Text);
        }
    }

    [Fact]
    public void A_provider_overrides_the_key_and_substitutes_arguments()
    {
        var provider = Provider(
            Messages(("test.greeting", "Hallo {0} ({1})")),
            new TranslateProbe { Id = "greeting", Key = "test.greeting", Fallback = "Hello {0} ({1})", Arg0 = "Welt", Arg1 = "3" });

        using var r = TestRenderer.Render(provider);

        Assert.Equal("Hallo Welt (3)", r.Find("#greeting").Text);
    }

    [Fact]
    public void An_unknown_key_falls_back_to_the_english_text()
    {
        var provider = Provider(
            Messages(("test.other", "Etwas anderes")),
            new TranslateProbe { Id = "greeting", Key = "test.greeting", Fallback = "Hello" });

        using var r = TestRenderer.Render(provider);

        Assert.Equal("Hello", r.Find("#greeting").Text);
    }

    [Fact]
    public void A_provider_without_messages_uses_the_english_fallbacks()
    {
        var provider = Provider(null,
            new TranslateProbe { Id = "greeting", Key = "test.greeting", Fallback = "Hello" });

        using var r = TestRenderer.Render(provider);

        Assert.Equal("Hello", r.Find("#greeting").Text);
    }

    [Fact]
    public void Nested_providers_resolve_to_the_nearest_one()
    {
        var inner = Provider(
            Messages(("test.greeting", "Inner")),
            new TranslateProbe { Id = "inner", Key = "test.greeting", Fallback = "Hello" },
            locale: "de");
        var outer = Provider(
            Messages(("test.greeting", "Outer")),
            new Slot(() => new Content[]
            {
                new TranslateProbe { Id = "outer", Key = "test.greeting", Fallback = "Hello" },
                inner,
            }),
            locale: "en");

        using var r = TestRenderer.Render(outer);

        Assert.Equal("Outer", r.Find("#outer").Text);
        Assert.Equal("Inner", r.Find("#inner").Text);
    }

    [Fact]
    public void Argument_text_is_never_reinterpreted_as_a_placeholder()
    {
        var provider = Provider(
            Messages(("test.pair", "{0} {1}")),
            new TranslateProbe { Id = "pair", Key = "test.pair", Fallback = "{0} {1}", Arg0 = "{1}", Arg1 = "x" });

        using var r = TestRenderer.Render(provider);

        Assert.Equal("{1} x", r.Find("#pair").Text);
    }

    [Fact]
    public void The_provider_root_publishes_data_locale_and_adds_no_layout_box()
    {
        var provider = Provider(
            Messages(("test.greeting", "Bonjour")),
            new TranslateProbe { Id = "greeting", Key = "test.greeting", Fallback = "Hello" },
            locale: "fr",
            attributes: [Attr("data-testid", "the-provider"), Attr("style", "color:red")]);

        using var r = TestRenderer.Render(provider);

        var root = r.Find("[data-testid=the-provider]");
        Assert.Equal("div", root.Tag);
        Assert.Equal("i18n-provider", root.GetAttribute("data-slot"));
        Assert.Equal("fr", root.GetAttribute("data-locale"));
        Assert.Contains("display:contents", root.GetAttribute("style"));
        Assert.Contains("color:red", root.GetAttribute("style"));
        Assert.Equal("Bonjour", r.Find("#greeting").Text);
    }

    [Fact]
    public void An_empty_locale_counts_as_en()
    {
        var provider = Provider(null,
            new TranslateProbe { Id = "greeting", Key = "test.greeting", Fallback = "Hello" },
            locale: "");

        using var r = TestRenderer.Render(provider);

        Assert.Equal("en", r.Find("[data-slot=i18n-provider]").GetAttribute("data-locale"));
    }

    [Fact]
    public void Rating_star_labels_resolve_through_the_provider()
    {
        var provider = Provider(
            Messages(
                (I18nKeys.RatingStar, "{0} star-x"),
                (I18nKeys.RatingStars, "{0} stars-x")),
            new Rating { Max = 3, DefaultValue = 0 });

        using var r = TestRenderer.Render(provider);

        var items = r.FindAll("[data-slot=rating-item]");
        Assert.Equal(3, items.Count);
        Assert.Equal("1 star-x", items[0].GetAttribute("aria-label"));
        Assert.Equal("2 stars-x", items[1].GetAttribute("aria-label"));
        Assert.Equal("3 stars-x", items[2].GetAttribute("aria-label"));
    }

    [Fact]
    public void Calendar_names_resolve_through_the_provider()
    {
        var calendar = new Calendar
        {
            DefaultValue = new DateValue(2024, 1, 15),
            ChildContent = new Slot(() => new Content[]
            {
                new CalendarHeader
                {
                    ChildContent = new Slot(() => new Content[]
                    {
                        new CalendarPrev(),
                        new CalendarTitle(),
                        new CalendarNext(),
                    }),
                },
                new CalendarGrid(),
            }),
        };
        var provider = Provider(
            Messages(
                (I18nKeys.CalendarMonth1, "Januarx"),
                (I18nKeys.CalendarWeekday0, "Sux"),
                (I18nKeys.CalendarWeekdayLong0, "Sonntagx"),
                (I18nKeys.CalendarWeekdayLong1, "Montagx"),
                (I18nKeys.CalendarPreviousMonth, "Vorheriger Monat-x"),
                (I18nKeys.CalendarPrevious, "Zurueck-x")),
            calendar);

        using var r = TestRenderer.Render(provider);

        Assert.Equal("Januarx 2024", r.Find("[data-slot=calendar]").GetAttribute("aria-label"));
        Assert.Equal("Januarx 2024", r.Find("[data-slot=calendar-title]").Text);
        Assert.Equal("Januarx 2024", r.Find("[data-slot=calendar-grid]").GetAttribute("aria-label"));
        Assert.Equal("Vorheriger Monat-x", r.Find("[data-slot=calendar-prev]").GetAttribute("aria-label"));
        Assert.Equal("Zurueck-x", r.Find("[data-slot=calendar-prev]").Text);

        var firstWeekday = r.Find("[data-slot=calendar-weekday]");
        Assert.Equal("Sux", firstWeekday.Text);
        Assert.Equal("Sonntagx", firstWeekday.GetAttribute("abbr"));

        TestElement? jan15 = null;
        foreach (var button in r.FindAll("[data-slot=calendar-cell]"))
        {
            if (button.GetAttribute("data-value") == "2024-01-15") jan15 = button;
        }

        Assert.NotNull(jan15);
        Assert.Equal("Montagx, Januarx 15, 2024 selected", jan15!.GetAttribute("aria-label"));
    }

    [Fact]
    public void Password_toggle_labels_resolve_through_the_provider_and_props_win()
    {
        var messages = Messages(
            (I18nKeys.PasswordShow, "Passwort anzeigen-x"),
            (I18nKeys.PasswordHide, "Passwort verbergen-x"));

        var localized = Provider(messages, Password());

        using (var r = TestRenderer.Render(localized))
        {
            var toggle = r.Find("[data-slot=password-input-toggle]");
            Assert.Equal("Passwort anzeigen-x", toggle.GetAttribute("aria-label"));
            r.Click(toggle);
            Assert.Equal("Passwort verbergen-x", toggle.GetAttribute("aria-label"));
        }

        var custom = Provider(messages, Password(toggle: new PasswordInputToggle
        {
            ShowPasswordLabel = "Custom show",
            ChildContent = new Slot(() => Text("Toggle")),
        }));

        using (var r = TestRenderer.Render(custom))
        {
            Assert.Equal("Custom show", r.Find("[data-slot=password-input-toggle]").GetAttribute("aria-label"));
        }
    }

    [Fact]
    public void Breadcrumbs_label_resolves_through_the_provider()
    {
        var breadcrumbs = new Breadcrumbs
        {
            ChildContent = new Slot(() => Text("Trail")),
        };
        var provider = Provider(Messages((I18nKeys.BreadcrumbsLabel, "Brotkrumen-x")), breadcrumbs);

        using var r = TestRenderer.Render(provider);

        Assert.Equal("Brotkrumen-x", r.Find("[data-slot=breadcrumbs]").GetAttribute("aria-label"));
    }

    private static PasswordInput Password(PasswordInputToggle? toggle = null) => new()
    {
        Id = "secret",
        ChildContent = new Slot(() => new Content[]
        {
            new PasswordInputInput(),
            toggle ?? new PasswordInputToggle { ChildContent = new Slot(() => Text("Toggle")) },
        }),
    };

    /// <summary>Renders one <see cref="I18n.Translate(string, string)"/> result (with up to two arguments) as its text.</summary>
    private sealed class TranslateProbe : Component
    {
        public string Id = "";
        public string Key = "";
        public string Fallback = "";
        public string? Arg0;
        public string? Arg1;

        protected override Node Build()
        {
            var text = Arg1 is not null
                ? I18n.Translate(Key, Fallback, Arg0 ?? "", Arg1)
                : Arg0 is not null
                    ? I18n.Translate(Key, Fallback, Arg0)
                    : I18n.Translate(Key, Fallback);
            return Div(Attr("id", Id), Text(text));
        }
    }
}
