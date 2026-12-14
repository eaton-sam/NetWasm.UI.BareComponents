using NetWasm.UI;
using NetWasm.UI.Reactive;
using NetWasm.UI.Testing;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents.Tests;

/// <summary>
/// Covers the <see cref="Statistic"/> family: the root <c>&lt;div&gt;</c> with its explicit or
/// generated id, <c>aria-labelledby</c>/<c>aria-describedby</c> wired only while a
/// <see cref="StatisticLabel"/>/<see cref="StatisticDescription"/> is rendered (and following
/// them as they leave and return), the value's live-region attributes and culture-free
/// formatting (whole numbers, fractions, trailing-zero trimming, negatives, no grouping),
/// its <c>Format</c> and content overrides, reactive values, the unit extension, the trend's
/// directions and accessible sentences (and their overrides), caller attributes, and every
/// part throwing outside a statistic.
/// </summary>
public class StatisticTests
{
    private const string VisuallyHiddenStyle =
        "position:absolute; width:1px; height:1px; padding:0; margin:-1px; overflow:hidden; clip:rect(0,0,0,0); white-space:nowrap; border:0";

    private static StatisticLabel MakeLabel(string text = "Web traffic") => new()
    {
        ChildContent = new Slot(() => Text(text)),
    };

    private static StatisticDescription MakeDescription(string text = "vs. last 24 hours") => new()
    {
        ChildContent = new Slot(() => Text(text)),
    };

    private static StatisticValue MakeValue(Prop<double>? value = null, Func<double, string>? format = null, Slot? content = null) => new()
    {
        Value = value ?? 0,
        Format = format,
        ChildContent = content,
    };

    private static StatisticUnit MakeUnit(string text = "ms") => new()
    {
        ChildContent = new Slot(() => Text(text)),
    };

    private static StatisticTrend MakeTrend(Prop<double>? change = null, string text = "+2.5%", Func<double, string>? format = null, Slot? accessibleText = null) => new()
    {
        Change = change ?? 0,
        Format = format,
        AccessibleText = accessibleText,
        ChildContent = new Slot(() => Text(text)),
    };

    private static Statistic Root(string? id, Content[] parts) => new()
    {
        Id = id,
        ChildContent = new Slot(() => parts),
    };

    [Fact]
    public void Renders_a_div_root_with_its_id_and_no_aria_references_by_default()
    {
        using var r = TestRenderer.Render(Root("traffic", [MakeValue(40)]));

        var root = r.Find("div[data-slot=statistic]");
        Assert.Equal("traffic", root.GetAttribute("id"));
        Assert.False(root.HasAttribute("aria-labelledby"));
        Assert.False(root.HasAttribute("aria-describedby"));
    }

    [Fact]
    public void Label_is_a_span_wired_to_the_root_via_aria_labelledby()
    {
        using var r = TestRenderer.Render(Root("traffic", [MakeLabel()]));

        var label = r.Find("span[data-slot=statistic-label]");
        Assert.Equal("traffic-label", label.GetAttribute("id"));
        Assert.Equal("Web traffic", label.Text);
        Assert.Equal("traffic-label", r.Find("[data-slot=statistic]").GetAttribute("aria-labelledby"));
        Assert.False(r.Find("[data-slot=statistic]").HasAttribute("aria-describedby"));
    }

    [Fact]
    public void Description_is_a_div_wired_to_the_root_via_aria_describedby()
    {
        using var r = TestRenderer.Render(Root("traffic", [MakeDescription()]));

        var description = r.Find("div[data-slot=statistic-description]");
        Assert.Equal("traffic-description", description.GetAttribute("id"));
        Assert.Equal("vs. last 24 hours", description.Text);
        Assert.Equal("traffic-description", r.Find("[data-slot=statistic]").GetAttribute("aria-describedby"));
        Assert.False(r.Find("[data-slot=statistic]").HasAttribute("aria-labelledby"));
    }

    [Fact]
    public void Generates_the_statistic_id_and_derives_the_part_ids_from_it()
    {
        using var r = TestRenderer.Render(Root(null, [MakeLabel(), MakeDescription()]));

        var root = r.Find("[data-slot=statistic]");
        var id = root.GetAttribute("id");
        Assert.False(string.IsNullOrEmpty(id));
        Assert.StartsWith("statistic", id);

        Assert.Equal(id + "-label", r.Find("[data-slot=statistic-label]").GetAttribute("id"));
        Assert.Equal(id + "-description", r.Find("[data-slot=statistic-description]").GetAttribute("id"));
        Assert.Equal(id + "-label", root.GetAttribute("aria-labelledby"));
        Assert.Equal(id + "-description", root.GetAttribute("aria-describedby"));
    }

    [Fact]
    public void Aria_references_follow_label_and_description_as_they_leave_and_return()
    {
        var statistic = new DynamicStatistic();
        using var r = TestRenderer.Render(statistic);

        var root = r.Find("[data-slot=statistic]");
        Assert.Equal("traffic-label", root.GetAttribute("aria-labelledby"));
        Assert.Equal("traffic-description", root.GetAttribute("aria-describedby"));

        statistic.ShowLabel.Value = false;
        Assert.False(root.HasAttribute("aria-labelledby"));
        Assert.Empty(r.FindAll("[data-slot=statistic-label]"));
        Assert.Equal("traffic-description", root.GetAttribute("aria-describedby"));

        statistic.ShowDescription.Value = false;
        Assert.False(root.HasAttribute("aria-describedby"));
        Assert.Empty(r.FindAll("[data-slot=statistic-description]"));

        statistic.ShowLabel.Value = true;
        statistic.ShowDescription.Value = true;
        Assert.Equal("traffic-label", root.GetAttribute("aria-labelledby"));
        Assert.Equal("traffic-description", root.GetAttribute("aria-describedby"));
    }

    [Fact]
    public void Value_is_a_polite_atomic_live_region_rendering_the_value_by_default()
    {
        using var r = TestRenderer.Render(Root("traffic", [MakeValue(40)]));

        var value = r.Find("div[data-slot=statistic-value]");
        Assert.Equal("polite", value.GetAttribute("aria-live"));
        Assert.Equal("true", value.GetAttribute("aria-atomic"));
        Assert.Equal("40", value.Text);
    }

    [Theory]
    // Whole numbers render without a fraction.
    [InlineData(0, "0")]
    [InlineData(40, "40")]
    [InlineData(-5, "-5")]
    // No thousands grouping, ever.
    [InlineData(1000, "1000")]
    [InlineData(255650, "255650")]
    // Fractions: up to three digits, trailing zeros trimmed, rounded at the third.
    [InlineData(3.5, "3.5")]
    [InlineData(1.2, "1.2")]
    [InlineData(12.34, "12.34")]
    [InlineData(12.3456, "12.346")]
    [InlineData(0.001, "0.001")]
    [InlineData(2.0004, "2")]
    // Negatives keep their sign (a value rounding to zero does not).
    [InlineData(-2.25, "-2.25")]
    [InlineData(-0.0001, "0")]
    public void Default_formatting_is_culture_free_with_up_to_three_fraction_digits(double value, string expected)
    {
        using var r = TestRenderer.Render(Root("traffic", [MakeValue(value)]));

        Assert.Equal(expected, r.Find("[data-slot=statistic-value]").Text);
    }

    [Fact]
    public void Format_receives_the_raw_value_and_overrides_the_default_formatting()
    {
        var seen = double.NaN;
        var value = MakeValue(1234567.89, format: v =>
        {
            seen = v;
            return "formatted";
        });
        using var r = TestRenderer.Render(Root("traffic", [value]));

        Assert.Equal("formatted", r.Find("[data-slot=statistic-value]").Text);
        Assert.Equal(1234567.89, seen);
    }

    [Fact]
    public void ChildContent_overrides_the_formatted_value()
    {
        var value = MakeValue(12.4, format: _ => "unused", content: new Slot(() => Text("12.4 ms")));
        using var r = TestRenderer.Render(Root("traffic", [value]));

        Assert.Equal("12.4 ms", r.Find("[data-slot=statistic-value]").Text);
        // The live-region contract stays.
        Assert.Equal("polite", r.Find("[data-slot=statistic-value]").GetAttribute("aria-live"));
        Assert.Equal("true", r.Find("[data-slot=statistic-value]").GetAttribute("aria-atomic"));
    }

    [Fact]
    public void A_signal_value_updates_the_rendered_value_reactively()
    {
        var state = new Signal<double>(10);
        using var r = TestRenderer.Render(Root("traffic", [MakeValue(state)]));

        var value = r.Find("[data-slot=statistic-value]");
        Assert.Equal("10", value.Text);

        state.Value = 12.3456;
        Assert.Equal("12.346", value.Text);

        state.Value = -2.5;
        Assert.Equal("-2.5", value.Text);
    }

    [Fact]
    public void Unit_is_a_span_with_its_own_slot_and_content()
    {
        using var r = TestRenderer.Render(Root("traffic", [MakeValue(12.4), MakeUnit("ms")]));

        var unit = r.Find("span[data-slot=statistic-unit]");
        Assert.Equal("ms", unit.Text);
        // The unit is content, not decoration: no aria-hidden.
        Assert.False(unit.HasAttribute("aria-hidden"));
    }

    [Fact]
    public void Trend_increase_publishes_the_direction_decorative_content_and_sentence()
    {
        using var r = TestRenderer.Render(Root("traffic", [MakeTrend(0.025)]));

        var trend = r.Find("div[data-slot=statistic-trend]");
        Assert.Equal("increase", trend.GetAttribute("data-direction"));

        var spans = trend.FindAll("span");
        Assert.Equal(2, spans.Count);

        // Decorative content is hidden from assistive technology.
        Assert.Equal("true", spans[0].GetAttribute("aria-hidden"));
        Assert.Equal("+2.5%", spans[0].Text);

        // The accessible sentence is visually hidden text.
        Assert.Equal(VisuallyHiddenStyle, spans[1].GetAttribute("style"));
        Assert.Equal("increased by 2.5%", spans[1].Text);
    }

    [Fact]
    public void Trend_decrease_publishes_the_direction_and_sentence()
    {
        using var r = TestRenderer.Render(Root("traffic", [MakeTrend(-0.025, "-2.5%")]));

        var trend = r.Find("[data-slot=statistic-trend]");
        Assert.Equal("decrease", trend.GetAttribute("data-direction"));
        Assert.Equal("true", trend.FindAll("span")[0].GetAttribute("aria-hidden"));
        Assert.Equal("decreased by 2.5%", trend.FindAll("span")[1].Text);
        Assert.Contains("decreased by 2.5%", trend.Text);
    }

    [Fact]
    public void Trend_zero_is_noChange_with_the_no_change_sentence()
    {
        using var r = TestRenderer.Render(Root("traffic", [MakeTrend(0, "-")]));

        var trend = r.Find("[data-slot=statistic-trend]");
        Assert.Equal("noChange", trend.GetAttribute("data-direction"));
        Assert.Equal("no change", trend.FindAll("span")[1].Text);
    }

    [Theory]
    // Up to one decimal place, trailing zero trimmed; the magnitude rounds at the tenth.
    [InlineData(0.02, "2%")]
    [InlineData(0.025, "2.5%")]
    [InlineData(0.0257, "2.6%")]
    [InlineData(0.0004, "0%")]
    [InlineData(1, "100%")]
    public void Trend_magnitude_formats_as_a_percent_with_up_to_one_decimal(double change, string magnitude)
    {
        using var r = TestRenderer.Render(Root("traffic", [MakeTrend(change)]));

        Assert.Equal("increased by " + magnitude, r.Find("[data-slot=statistic-trend]").FindAll("span")[1].Text);
    }

    [Fact]
    public void Trend_Format_receives_the_absolute_change_and_overrides_the_magnitude()
    {
        var seen = double.NaN;
        var trend = MakeTrend(-0.025, "-2.5%", format: absolute =>
        {
            seen = absolute;
            return "2.5 points";
        });
        using var r = TestRenderer.Render(Root("traffic", [trend]));

        Assert.Equal(0.025, seen);
        Assert.Equal("decreased by 2.5 points", r.Find("[data-slot=statistic-trend]").FindAll("span")[1].Text);
        // The decorative content still renders as given.
        Assert.Equal("-2.5%", r.Find("[data-slot=statistic-trend]").FindAll("span")[0].Text);
    }

    [Fact]
    public void Trend_AccessibleText_overrides_the_generated_sentence()
    {
        var trend = MakeTrend(0.025, format: _ => "unused", accessibleText: new Slot(() => Text("custom sentence")));
        using var r = TestRenderer.Render(Root("traffic", [trend]));

        var spans = r.Find("[data-slot=statistic-trend]").FindAll("span");
        Assert.Equal("custom sentence", spans[1].Text);
        Assert.Equal(VisuallyHiddenStyle, spans[1].GetAttribute("style"));
        Assert.Equal("increase", r.Find("[data-slot=statistic-trend]").GetAttribute("data-direction"));
        Assert.DoesNotContain("increased by", r.Find("[data-slot=statistic-trend]").Text);
    }

    [Fact]
    public void A_signal_change_updates_the_trend_direction_and_sentence_reactively()
    {
        var change = new Signal<double>(0.025);
        using var r = TestRenderer.Render(Root("traffic", [MakeTrend(change)]));

        var trend = r.Find("[data-slot=statistic-trend]");
        Assert.Equal("increase", trend.GetAttribute("data-direction"));
        Assert.Equal("increased by 2.5%", trend.FindAll("span")[1].Text);

        change.Value = -0.02;
        Assert.Equal("decrease", trend.GetAttribute("data-direction"));
        Assert.Equal("decreased by 2%", trend.FindAll("span")[1].Text);

        change.Value = 0;
        Assert.Equal("noChange", trend.GetAttribute("data-direction"));
        Assert.Equal("no change", trend.FindAll("span")[1].Text);
    }

    [Fact]
    public void The_callers_attributes_land_on_the_root_and_each_part()
    {
        var label = MakeLabel();
        label.Attributes = [Attr("data-testid", "the-label")];
        var value = MakeValue(40);
        value.Attributes = [Attr("data-testid", "the-value")];
        var unit = MakeUnit();
        unit.Attributes = [Attr("data-testid", "the-unit")];
        var trend = MakeTrend(0.025);
        trend.Attributes = [Attr("data-testid", "the-trend")];
        var description = MakeDescription();
        description.Attributes = [Attr("data-testid", "the-description")];
        var root = Root("traffic", [label, value, unit, trend, description]);
        root.Attributes = [Attr("data-testid", "the-statistic")];

        using var r = TestRenderer.Render(root);

        Assert.Equal("statistic", r.Find("[data-testid=the-statistic]").GetAttribute("data-slot"));
        Assert.Equal("statistic-label", r.Find("[data-testid=the-label]").GetAttribute("data-slot"));
        Assert.Equal("statistic-value", r.Find("[data-testid=the-value]").GetAttribute("data-slot"));
        Assert.Equal("statistic-unit", r.Find("[data-testid=the-unit]").GetAttribute("data-slot"));
        Assert.Equal("statistic-trend", r.Find("[data-testid=the-trend]").GetAttribute("data-slot"));
        Assert.Equal("statistic-description", r.Find("[data-testid=the-description]").GetAttribute("data-slot"));
    }

    [Fact]
    public void A_part_outside_a_Statistic_throws_the_context_error()
    {
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(MakeLabel()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(MakeValue(40)));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(MakeUnit()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(MakeDescription()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(MakeTrend(0.025)));
    }

    /// <summary>A statistic whose label and description presence is driven by signals.</summary>
    private sealed class DynamicStatistic : Component
    {
        public readonly Signal<bool> ShowLabel = new(true);
        public readonly Signal<bool> ShowDescription = new(true);

        protected override Node Build()
        {
            var statistic = new Statistic
            {
                Id = "traffic",
                ChildContent = new Slot(() => new Content[]
                {
                    When(() => ShowLabel.Value, () => Div(new StatisticLabel
                    {
                        ChildContent = new Slot(() => Text("Web traffic")),
                    })),
                    When(() => ShowDescription.Value, () => Div(new StatisticDescription
                    {
                        ChildContent = new Slot(() => Text("vs. last 24 hours")),
                    })),
                }),
            };
            return Div(statistic);
        }
    }
}
