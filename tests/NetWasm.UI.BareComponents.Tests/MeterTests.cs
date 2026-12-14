using NetWasm.UI;
using NetWasm.UI.Reactive;
using NetWasm.UI.Testing;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents.Tests;

/// <summary>
/// Covers the <see cref="Meter"/> family: defaults and label wiring, clamping, custom
/// value labels, the fill's exact <c>data-value</c>/<c>data-percentage</c> (and no
/// published <c>style</c>), reactive value updates, caller attributes, parts throwing
/// outside a meter, and the
/// threshold extension — <c>data-low</c>/<c>data-high</c>/<c>data-optimum</c> in each of
/// the three optimum regions and at their boundaries.
/// </summary>
public class MeterTests
{
    private static MeterValueLabel MakeValueLabel(Slot? content = null) => new() { ChildContent = content };

    private static MeterLabel MakeLabel(string text = "Meter") => new()
    {
        ChildContent = new Slot(() => Text(text)),
    };

    private static MeterTrack MakeTrack() => new()
    {
        ChildContent = new Slot(() => new Content[] { new MeterFill() }),
    };

    private static Meter Root(Prop<double>? value = null, Prop<double>? minValue = null, Prop<double>? maxValue = null,
        Func<double, double, double, string>? getValueLabel = null,
        double? low = null, double? high = null, double? optimum = null,
        string? id = "meter", params Content[] parts) => new()
    {
        Id = id,
        Value = value ?? 0,
        MinValue = minValue ?? 0,
        MaxValue = maxValue ?? 100,
        GetValueLabel = getValueLabel,
        Low = low,
        High = high,
        Optimum = optimum,
        ChildContent = new Slot(() => parts),
    };

    private static Content[] FullParts() => [MakeLabel(), MakeValueLabel(), MakeTrack()];

    [Fact]
    public void Handles_defaults()
    {
        using var r = TestRenderer.Render(Root(parts: FullParts()));

        var meter = r.Find("div[data-slot=meter]");
        Assert.Equal("meter", meter.GetAttribute("id"));
        Assert.Equal("meter", meter.GetAttribute("role"));
        Assert.Equal("0", meter.GetAttribute("aria-valuemin"));
        Assert.Equal("100", meter.GetAttribute("aria-valuemax"));
        Assert.Equal("0", meter.GetAttribute("aria-valuenow"));
        Assert.Equal("0%", meter.GetAttribute("aria-valuetext"));
        Assert.False(meter.HasAttribute("data-low"));
        Assert.False(meter.HasAttribute("data-high"));
        Assert.False(meter.HasAttribute("data-optimum"));

        var label = r.Find("span[data-slot=meter-label]");
        Assert.Equal("meter-label", label.GetAttribute("id"));
        Assert.Equal("Meter", label.Text);
        Assert.Equal("meter-label", meter.GetAttribute("aria-labelledby"));

        Assert.Equal("div", r.Find("[data-slot=meter-value-label]").Tag);
        Assert.Equal("0%", r.Find("[data-slot=meter-value-label]").Text);
        Assert.Equal("div", r.Find("[data-slot=meter-track]").Tag);

        var fill = r.Find("div[data-slot=meter-fill]");
        Assert.Equal("0", fill.GetAttribute("data-value"));
        Assert.Equal("0%", fill.GetAttribute("data-percentage"));
        Assert.False(fill.HasAttribute("style"));
    }

    [Fact]
    public void Generates_the_id_and_derives_the_label_id_from_it()
    {
        using var r = TestRenderer.Render(Root(id: null, parts: [MakeLabel()]));

        var meter = r.Find("[data-slot=meter]");
        var id = meter.GetAttribute("id");
        Assert.NotNull(id);
        Assert.StartsWith("meter", id);
        Assert.Equal(id + "-label", r.Find("[data-slot=meter-label]").GetAttribute("id"));
        Assert.Equal(id + "-label", meter.GetAttribute("aria-labelledby"));
    }

    [Fact]
    public void No_aria_labelledby_without_a_label_part()
    {
        using var r = TestRenderer.Render(Root(parts: [MakeValueLabel(), MakeTrack()]));

        Assert.False(r.Find("[data-slot=meter]").HasAttribute("aria-labelledby"));
    }

    [Fact]
    public void Updates_all_fields_by_value()
    {
        using var r = TestRenderer.Render(Root(30, parts: FullParts()));

        var meter = r.Find("[data-slot=meter]");
        Assert.Equal("0", meter.GetAttribute("aria-valuemin"));
        Assert.Equal("100", meter.GetAttribute("aria-valuemax"));
        Assert.Equal("30", meter.GetAttribute("aria-valuenow"));
        Assert.Equal("30%", meter.GetAttribute("aria-valuetext"));
        Assert.Equal("30%", r.Find("[data-slot=meter-value-label]").Text);

        var fill = r.Find("[data-slot=meter-fill]");
        Assert.Equal("30", fill.GetAttribute("data-value"));
        Assert.Equal("30%", fill.GetAttribute("data-percentage"));
        Assert.False(fill.HasAttribute("style"));
    }

    [Fact]
    public void Fill_percentage_is_exact_not_the_whole_percent_aria_valuetext()
    {
        using var r = TestRenderer.Render(Root(1, 0, 3, parts: FullParts()));

        // aria-valuetext rounds to a whole percent; data-percentage keeps the exact value.
        Assert.Equal("33%", r.Find("[data-slot=meter]").GetAttribute("aria-valuetext"));
        Assert.Equal("33.333333%", r.Find("[data-slot=meter-fill]").GetAttribute("data-percentage"));
    }

    [Fact]
    public void Supports_a_custom_value_label()
    {
        using var r = TestRenderer.Render(Root(3, 0, 10,
            getValueLabel: (value, min, max) => value + " of " + max + " completed",
            parts: FullParts()));

        Assert.Equal("3 of 10 completed", r.Find("[data-slot=meter]").GetAttribute("aria-valuetext"));
        Assert.Equal("3 of 10 completed", r.Find("[data-slot=meter-value-label]").Text);
    }

    [Fact]
    public void Clamps_values_to_the_minimum_and_maximum()
    {
        using (var r = TestRenderer.Render(Root(-1, parts: FullParts())))
        {
            Assert.Equal("0", r.Find("[data-slot=meter]").GetAttribute("aria-valuenow"));
            Assert.Equal("0%", r.Find("[data-slot=meter]").GetAttribute("aria-valuetext"));
            Assert.Equal("0", r.Find("[data-slot=meter-fill]").GetAttribute("data-value"));
        }

        using (var r = TestRenderer.Render(Root(200, parts: FullParts())))
        {
            Assert.Equal("100", r.Find("[data-slot=meter]").GetAttribute("aria-valuenow"));
            Assert.Equal("100%", r.Find("[data-slot=meter]").GetAttribute("aria-valuetext"));
            Assert.Equal("100%", r.Find("[data-slot=meter-fill]").GetAttribute("data-percentage"));
        }
    }

    [Fact]
    public void Supports_negative_ranges()
    {
        using var r = TestRenderer.Render(Root(0, -5, 5, parts: FullParts()));

        var meter = r.Find("[data-slot=meter]");
        Assert.Equal("-5", meter.GetAttribute("aria-valuemin"));
        Assert.Equal("5", meter.GetAttribute("aria-valuemax"));
        Assert.Equal("0", meter.GetAttribute("aria-valuenow"));
        Assert.Equal("50%", meter.GetAttribute("aria-valuetext"));
    }

    [Fact]
    public void The_value_label_part_can_override_the_computed_label_with_its_content()
    {
        using var r = TestRenderer.Render(Root(30, parts: [MakeValueLabel(new Slot(() => Text("custom")))]));

        Assert.Equal("custom", r.Find("[data-slot=meter-value-label]").Text);
        Assert.Equal("30%", r.Find("[data-slot=meter]").GetAttribute("aria-valuetext"));
    }

    [Fact]
    public void Reactive_value_updates_the_root_fill_labels_and_thresholds()
    {
        var value = new Signal<double>(50);
        using var r = TestRenderer.Render(Root(value, low: 30, high: 70, optimum: 50, parts: FullParts()));

        var meter = r.Find("[data-slot=meter]");
        Assert.Equal("50", meter.GetAttribute("aria-valuenow"));
        Assert.True(meter.HasAttribute("data-optimum"));
        Assert.False(meter.HasAttribute("data-low"));
        Assert.False(meter.HasAttribute("data-high"));
        Assert.Equal("50%", r.Find("[data-slot=meter-value-label]").Text);

        value.Value = 10;
        Assert.Equal("10", meter.GetAttribute("aria-valuenow"));
        Assert.Equal("10%", meter.GetAttribute("aria-valuetext"));
        Assert.True(meter.HasAttribute("data-low"));
        Assert.False(meter.HasAttribute("data-optimum"));
        Assert.True(r.Find("[data-slot=meter-fill]").HasAttribute("data-low"));
        Assert.Equal("10%", r.Find("[data-slot=meter-fill]").GetAttribute("data-percentage"));
        Assert.False(r.Find("[data-slot=meter-fill]").HasAttribute("style"));

        value.Value = 90;
        Assert.True(meter.HasAttribute("data-high"));
        Assert.False(meter.HasAttribute("data-low"));
        Assert.False(meter.HasAttribute("data-optimum"));

        value.Value = 500;
        Assert.Equal("100", meter.GetAttribute("aria-valuenow"));
    }

    [Fact]
    public void Optimum_between_low_and_high_covers_the_whole_middle_region()
    {
        // Optimum (50) is between Low (30) and High (70): optimum region is [30, 70].
        using (var r = TestRenderer.Render(Root(10, low: 30, high: 70, optimum: 50, parts: FullParts())))
        {
            var meter = r.Find("[data-slot=meter]");
            Assert.True(meter.HasAttribute("data-low"));
            Assert.False(meter.HasAttribute("data-high"));
            Assert.False(meter.HasAttribute("data-optimum"));
        }

        using (var r = TestRenderer.Render(Root(50, low: 30, high: 70, optimum: 50, parts: FullParts())))
        {
            var meter = r.Find("[data-slot=meter]");
            Assert.False(meter.HasAttribute("data-low"));
            Assert.False(meter.HasAttribute("data-high"));
            Assert.True(meter.HasAttribute("data-optimum"));
        }

        using (var r = TestRenderer.Render(Root(90, low: 30, high: 70, optimum: 50, parts: FullParts())))
        {
            var meter = r.Find("[data-slot=meter]");
            Assert.False(meter.HasAttribute("data-low"));
            Assert.True(meter.HasAttribute("data-high"));
            Assert.False(meter.HasAttribute("data-optimum"));
        }

        // Boundaries: at Low the value is not below it (no data-low) but is in the optimum
        // region; at High it is not above it, and still optimum.
        using (var r = TestRenderer.Render(Root(30, low: 30, high: 70, optimum: 50, parts: FullParts())))
        {
            var meter = r.Find("[data-slot=meter]");
            Assert.False(meter.HasAttribute("data-low"));
            Assert.True(meter.HasAttribute("data-optimum"));
        }

        using (var r = TestRenderer.Render(Root(70, low: 30, high: 70, optimum: 50, parts: FullParts())))
        {
            var meter = r.Find("[data-slot=meter]");
            Assert.False(meter.HasAttribute("data-high"));
            Assert.True(meter.HasAttribute("data-optimum"));
        }
    }

    [Fact]
    public void Optimum_at_or_below_low_covers_everything_up_to_low()
    {
        // Optimum (10) <= Low (30): optimum region is at/below Low.
        using (var r = TestRenderer.Render(Root(20, low: 30, high: 70, optimum: 10, parts: FullParts())))
        {
            var meter = r.Find("[data-slot=meter]");
            Assert.True(meter.HasAttribute("data-low"));
            Assert.True(meter.HasAttribute("data-optimum"));
            Assert.False(meter.HasAttribute("data-high"));
        }

        using (var r = TestRenderer.Render(Root(30, low: 30, high: 70, optimum: 10, parts: FullParts())))
        {
            var meter = r.Find("[data-slot=meter]");
            Assert.False(meter.HasAttribute("data-low"));
            Assert.True(meter.HasAttribute("data-optimum"));
        }

        using (var r = TestRenderer.Render(Root(50, low: 30, high: 70, optimum: 10, parts: FullParts())))
        {
            var meter = r.Find("[data-slot=meter]");
            Assert.False(meter.HasAttribute("data-optimum"));
        }
    }

    [Fact]
    public void Optimum_at_or_above_high_covers_everything_from_high_up()
    {
        // Optimum (90) >= High (70): optimum region is at/above High.
        using (var r = TestRenderer.Render(Root(80, low: 30, high: 70, optimum: 90, parts: FullParts())))
        {
            var meter = r.Find("[data-slot=meter]");
            Assert.True(meter.HasAttribute("data-high"));
            Assert.True(meter.HasAttribute("data-optimum"));
            Assert.False(meter.HasAttribute("data-low"));
        }

        using (var r = TestRenderer.Render(Root(70, low: 30, high: 70, optimum: 90, parts: FullParts())))
        {
            var meter = r.Find("[data-slot=meter]");
            Assert.False(meter.HasAttribute("data-high"));
            Assert.True(meter.HasAttribute("data-optimum"));
        }

        using (var r = TestRenderer.Render(Root(50, low: 30, high: 70, optimum: 90, parts: FullParts())))
        {
            var meter = r.Find("[data-slot=meter]");
            Assert.False(meter.HasAttribute("data-optimum"));
        }
    }

    [Fact]
    public void Threshold_flags_are_published_on_every_part()
    {
        using var r = TestRenderer.Render(Root(10, low: 30, high: 70, optimum: 50, parts: FullParts()));

        foreach (var selector in new[]
        {
            "[data-slot=meter]",
            "[data-slot=meter-label]",
            "[data-slot=meter-value-label]",
            "[data-slot=meter-track]",
            "[data-slot=meter-fill]",
        })
        {
            Assert.True(r.Find(selector).HasAttribute("data-low"), selector);
            Assert.False(r.Find(selector).HasAttribute("data-high"), selector);
            Assert.False(r.Find(selector).HasAttribute("data-optimum"), selector);
        }
    }

    [Fact]
    public void Unset_thresholds_publish_no_flags_and_optimum_falls_back_to_the_range_ends()
    {
        // No Low/High: no data-low/data-high ever; Optimum (0) <= MinValue (0) makes the
        // optimum region "at the minimum".
        using (var r = TestRenderer.Render(Root(0, optimum: 0, parts: FullParts())))
        {
            var meter = r.Find("[data-slot=meter]");
            Assert.False(meter.HasAttribute("data-low"));
            Assert.False(meter.HasAttribute("data-high"));
            Assert.True(meter.HasAttribute("data-optimum"));
        }

        using (var r = TestRenderer.Render(Root(10, optimum: 0, parts: FullParts())))
        {
            Assert.False(r.Find("[data-slot=meter]").HasAttribute("data-optimum"));
        }
    }

    [Fact]
    public void The_callers_style_lands_on_the_fill_verbatim()
    {
        var fill = new MeterFill();
        fill.Attributes = [Attr("style", "width: 30%")];
        var track = new MeterTrack { ChildContent = new Slot(() => new Content[] { fill }) };
        using var r = TestRenderer.Render(Root(30, parts: [track]));

        // The library publishes no style of its own on the fill; a caller style (how a
        // consumer sizes the fill from its own value) lands exactly as given.
        var el = r.Find("[data-slot=meter-fill]");
        Assert.Equal("width: 30%", el.GetAttribute("style"));
        Assert.Equal("30", el.GetAttribute("data-value"));
        Assert.Equal("30%", el.GetAttribute("data-percentage"));
    }

    [Fact]
    public void The_callers_attributes_land_on_the_root_and_each_part()
    {
        var label = MakeLabel();
        label.Attributes = [Attr("data-testid", "the-label")];
        var valueLabel = MakeValueLabel();
        valueLabel.Attributes = [Attr("data-testid", "the-value-label")];
        var fill = new MeterFill();
        fill.Attributes = [Attr("data-testid", "the-fill")];
        var track = new MeterTrack { ChildContent = new Slot(() => new Content[] { fill }) };
        track.Attributes = [Attr("data-testid", "the-track")];
        var root = Root(parts: [label, valueLabel, track]);
        root.Attributes = [Attr("data-testid", "the-meter")];

        using var r = TestRenderer.Render(root);

        Assert.Equal("meter", r.Find("[data-testid=the-meter]").GetAttribute("data-slot"));
        Assert.Equal("meter-label", r.Find("[data-testid=the-label]").GetAttribute("data-slot"));
        Assert.Equal("meter-value-label", r.Find("[data-testid=the-value-label]").GetAttribute("data-slot"));
        Assert.Equal("meter-track", r.Find("[data-testid=the-track]").GetAttribute("data-slot"));
        Assert.Equal("meter-fill", r.Find("[data-testid=the-fill]").GetAttribute("data-slot"));
    }

    [Fact]
    public void A_part_outside_a_Meter_throws_the_context_error()
    {
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(MakeLabel()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(MakeValueLabel()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(MakeTrack()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new MeterFill()));
    }
}
