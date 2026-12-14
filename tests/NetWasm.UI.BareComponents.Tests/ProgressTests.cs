using NetWasm.UI;
using NetWasm.UI.Reactive;
using NetWasm.UI.Testing;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents.Tests;

/// <summary>
/// Covers the <see cref="Progress"/> family: defaults and the label wiring (including
/// <c>aria-labelledby</c> only while a label part exists, following it as it leaves and
/// returns), clamping, custom value labels, the indeterminate contract (no
/// <c>aria-valuenow</c>/<c>aria-valuetext</c>/<c>data-progress</c>), the fill's exact
/// <c>data-value</c>/<c>data-percentage</c> (and no published <c>style</c>), reactive
/// value updates, caller attributes, and every part throwing outside a progress.
/// </summary>
public class ProgressTests
{
    private static ProgressValueLabel MakeValueLabel(Slot? content = null) => new() { ChildContent = content };

    private static ProgressLabel MakeLabel(string text = "Progress") => new()
    {
        ChildContent = new Slot(() => Text(text)),
    };

    private static ProgressTrack MakeTrack() => new()
    {
        ChildContent = new Slot(() => new Content[] { new ProgressFill() }),
    };

    private static Progress Root(Prop<double>? value = null, Prop<double>? minValue = null, Prop<double>? maxValue = null,
        Prop<bool>? indeterminate = null, Func<double, double, double, string>? getValueLabel = null,
        string? id = "progress", params Content[] parts) => new()
    {
        Id = id,
        Value = value ?? 0,
        MinValue = minValue ?? 0,
        MaxValue = maxValue ?? 100,
        Indeterminate = indeterminate ?? false,
        GetValueLabel = getValueLabel,
        ChildContent = new Slot(() => parts),
    };

    [Fact]
    public void Handles_defaults()
    {
        using var r = TestRenderer.Render(Root(parts: [MakeLabel(), MakeValueLabel(), MakeTrack()]));

        var progress = r.Find("div[data-slot=progress]");
        Assert.Equal("progress", progress.GetAttribute("id"));
        Assert.Equal("progressbar", progress.GetAttribute("role"));
        Assert.Equal("0", progress.GetAttribute("aria-valuemin"));
        Assert.Equal("100", progress.GetAttribute("aria-valuemax"));
        Assert.Equal("0", progress.GetAttribute("aria-valuenow"));
        Assert.Equal("0%", progress.GetAttribute("aria-valuetext"));
        Assert.Equal("loading", progress.GetAttribute("data-progress"));
        Assert.False(progress.HasAttribute("data-indeterminate"));

        var label = r.Find("span[data-slot=progress-label]");
        Assert.Equal("progress-label", label.GetAttribute("id"));
        Assert.Equal("Progress", label.Text);
        Assert.Equal("progress-label", progress.GetAttribute("aria-labelledby"));

        Assert.Equal("div", r.Find("[data-slot=progress-value-label]").Tag);
        Assert.Equal("0%", r.Find("[data-slot=progress-value-label]").Text);
        Assert.Equal("div", r.Find("[data-slot=progress-track]").Tag);

        var fill = r.Find("div[data-slot=progress-fill]");
        Assert.Equal("0", fill.GetAttribute("data-value"));
        Assert.Equal("0%", fill.GetAttribute("data-percentage"));
        Assert.False(fill.HasAttribute("style"));
    }

    [Fact]
    public void Generates_the_id_and_derives_the_label_id_from_it()
    {
        using var r = TestRenderer.Render(Root(id: null, parts: [MakeLabel()]));

        var progress = r.Find("[data-slot=progress]");
        var id = progress.GetAttribute("id");
        Assert.NotNull(id);
        Assert.StartsWith("progress", id);
        Assert.Equal(id + "-label", r.Find("[data-slot=progress-label]").GetAttribute("id"));
        Assert.Equal(id + "-label", progress.GetAttribute("aria-labelledby"));
    }

    [Fact]
    public void No_aria_labelledby_without_a_label_part()
    {
        using var r = TestRenderer.Render(Root(parts: [MakeValueLabel(), MakeTrack()]));

        Assert.False(r.Find("[data-slot=progress]").HasAttribute("aria-labelledby"));
    }

    [Fact]
    public void Aria_labelledby_follows_the_label_as_it_leaves_and_returns()
    {
        var progress = new DynamicProgress();
        using var r = TestRenderer.Render(progress);

        var root = r.Find("[data-slot=progress]");
        Assert.Equal("progress-label", root.GetAttribute("aria-labelledby"));

        progress.ShowLabel.Value = false;
        Assert.False(root.HasAttribute("aria-labelledby"));
        Assert.Empty(r.FindAll("[data-slot=progress-label]"));

        progress.ShowLabel.Value = true;
        Assert.Equal("progress-label", root.GetAttribute("aria-labelledby"));
    }

    [Fact]
    public void Updates_all_fields_by_value()
    {
        using var r = TestRenderer.Render(Root(30, parts: [MakeLabel(), MakeValueLabel(), MakeTrack()]));

        var progress = r.Find("[data-slot=progress]");
        Assert.Equal("0", progress.GetAttribute("aria-valuemin"));
        Assert.Equal("100", progress.GetAttribute("aria-valuemax"));
        Assert.Equal("30", progress.GetAttribute("aria-valuenow"));
        Assert.Equal("30%", progress.GetAttribute("aria-valuetext"));
        Assert.Equal("30%", r.Find("[data-slot=progress-value-label]").Text);

        var fill = r.Find("[data-slot=progress-fill]");
        Assert.Equal("30", fill.GetAttribute("data-value"));
        Assert.Equal("30%", fill.GetAttribute("data-percentage"));
        Assert.False(fill.HasAttribute("style"));
    }

    [Fact]
    public void Fill_percentage_is_exact_not_the_whole_percent_aria_valuetext()
    {
        using var r = TestRenderer.Render(Root(1, 0, 3, parts: [MakeLabel(), MakeValueLabel(), MakeTrack()]));

        // aria-valuetext rounds to a whole percent; data-percentage keeps the exact value.
        Assert.Equal("33%", r.Find("[data-slot=progress]").GetAttribute("aria-valuetext"));
        Assert.Equal("33.333333%", r.Find("[data-slot=progress-fill]").GetAttribute("data-percentage"));
    }

    [Fact]
    public void Supports_a_custom_value_label()
    {
        using var r = TestRenderer.Render(Root(3, 0, 10,
            getValueLabel: (value, min, max) => value + " of " + max + " completed",
            parts: [MakeLabel(), MakeValueLabel(), MakeTrack()]));

        Assert.Equal("3 of 10 completed", r.Find("[data-slot=progress]").GetAttribute("aria-valuetext"));
        Assert.Equal("3 of 10 completed", r.Find("[data-slot=progress-value-label]").Text);
    }

    [Fact]
    public void Clamps_values_to_the_minimum_and_maximum()
    {
        using (var r = TestRenderer.Render(Root(-1, parts: [MakeLabel(), MakeValueLabel(), MakeTrack()])))
        {
            Assert.Equal("0", r.Find("[data-slot=progress]").GetAttribute("aria-valuenow"));
            Assert.Equal("0%", r.Find("[data-slot=progress]").GetAttribute("aria-valuetext"));
            Assert.Equal("0", r.Find("[data-slot=progress-fill]").GetAttribute("data-value"));
        }

        using (var r = TestRenderer.Render(Root(200, parts: [MakeLabel(), MakeValueLabel(), MakeTrack()])))
        {
            Assert.Equal("100", r.Find("[data-slot=progress]").GetAttribute("aria-valuenow"));
            Assert.Equal("100%", r.Find("[data-slot=progress]").GetAttribute("aria-valuetext"));
            Assert.Equal("100", r.Find("[data-slot=progress-fill]").GetAttribute("data-value"));
            Assert.Equal("100%", r.Find("[data-slot=progress-fill]").GetAttribute("data-percentage"));
        }
    }

    [Fact]
    public void Supports_negative_ranges()
    {
        using var r = TestRenderer.Render(Root(0, -5, 5, parts: [MakeLabel(), MakeValueLabel(), MakeTrack()]));

        var progress = r.Find("[data-slot=progress]");
        Assert.Equal("-5", progress.GetAttribute("aria-valuemin"));
        Assert.Equal("5", progress.GetAttribute("aria-valuemax"));
        Assert.Equal("0", progress.GetAttribute("aria-valuenow"));
        Assert.Equal("50%", progress.GetAttribute("aria-valuetext"));
        Assert.Equal("50%", r.Find("[data-slot=progress-fill]").GetAttribute("data-percentage"));
    }

    [Fact]
    public void Supports_the_indeterminate_state()
    {
        using var r = TestRenderer.Render(Root(indeterminate: true, parts: [MakeLabel(), MakeValueLabel(), MakeTrack()]));

        var progress = r.Find("[data-slot=progress]");
        Assert.Equal("progressbar", progress.GetAttribute("role"));
        Assert.Equal("0", progress.GetAttribute("aria-valuemin"));
        Assert.Equal("100", progress.GetAttribute("aria-valuemax"));
        Assert.False(progress.HasAttribute("aria-valuenow"));
        Assert.False(progress.HasAttribute("aria-valuetext"));
        Assert.False(progress.HasAttribute("data-progress"));
        Assert.True(progress.HasAttribute("data-indeterminate"));

        foreach (var selector in new[]
        {
            "[data-slot=progress-label]",
            "[data-slot=progress-value-label]",
            "[data-slot=progress-track]",
            "[data-slot=progress-fill]",
        })
        {
            var el = r.Find(selector);
            Assert.True(el.HasAttribute("data-indeterminate"), selector);
            Assert.False(el.HasAttribute("data-progress"), selector);
        }

        Assert.Equal("", r.Find("[data-slot=progress-value-label]").Text);

        var fill = r.Find("[data-slot=progress-fill]");
        Assert.False(fill.HasAttribute("data-value"));
        Assert.False(fill.HasAttribute("data-percentage"));
        Assert.False(fill.HasAttribute("style"));
    }

    [Fact]
    public void Publishes_loading_or_complete_on_the_root_and_every_part()
    {
        using (var r = TestRenderer.Render(Root(30, parts: [MakeLabel(), MakeValueLabel(), MakeTrack()])))
        {
            foreach (var selector in new[]
            {
                "[data-slot=progress]",
                "[data-slot=progress-label]",
                "[data-slot=progress-value-label]",
                "[data-slot=progress-track]",
                "[data-slot=progress-fill]",
            })
            {
                Assert.Equal("loading", r.Find(selector).GetAttribute("data-progress"));
                Assert.False(r.Find(selector).HasAttribute("data-indeterminate"), selector);
            }
        }

        using (var r = TestRenderer.Render(Root(100, parts: [MakeLabel(), MakeValueLabel(), MakeTrack()])))
        {
            foreach (var selector in new[]
            {
                "[data-slot=progress]",
                "[data-slot=progress-label]",
                "[data-slot=progress-value-label]",
                "[data-slot=progress-track]",
                "[data-slot=progress-fill]",
            })
            {
                Assert.Equal("complete", r.Find(selector).GetAttribute("data-progress"));
            }
        }
    }

    [Fact]
    public void Fractional_values_format_without_culture()
    {
        using var r = TestRenderer.Render(Root(3.5, parts: [MakeLabel(), MakeValueLabel(), MakeTrack()]));

        Assert.Equal("3.5", r.Find("[data-slot=progress]").GetAttribute("aria-valuenow"));
        Assert.Equal("3.5", r.Find("[data-slot=progress-fill]").GetAttribute("data-value"));
    }

    [Fact]
    public void The_value_label_part_can_override_the_computed_label_with_its_content()
    {
        using var r = TestRenderer.Render(Root(30, parts: [MakeValueLabel(new Slot(() => Text("custom"))) ]));

        Assert.Equal("custom", r.Find("[data-slot=progress-value-label]").Text);
        // The root still publishes the computed aria-valuetext.
        Assert.Equal("30%", r.Find("[data-slot=progress]").GetAttribute("aria-valuetext"));
    }

    [Fact]
    public void Reactive_value_updates_the_root_fill_and_labels()
    {
        var progress = new DynamicProgress();
        using var r = TestRenderer.Render(progress);

        var root = r.Find("[data-slot=progress]");
        Assert.Equal("10", root.GetAttribute("aria-valuenow"));
        Assert.Equal("10%", root.GetAttribute("aria-valuetext"));
        Assert.Equal("loading", root.GetAttribute("data-progress"));

        progress.ValueState.Value = 100;

        Assert.Equal("100", root.GetAttribute("aria-valuenow"));
        Assert.Equal("100%", root.GetAttribute("aria-valuetext"));
        Assert.Equal("complete", root.GetAttribute("data-progress"));
        Assert.Equal("100%", r.Find("[data-slot=progress-value-label]").Text);

        var fill = r.Find("[data-slot=progress-fill]");
        Assert.Equal("100", fill.GetAttribute("data-value"));
        Assert.Equal("100%", fill.GetAttribute("data-percentage"));
        Assert.False(fill.HasAttribute("style"));

        progress.ValueState.Value = 250;
        Assert.Equal("100", root.GetAttribute("aria-valuenow"));
    }

    [Fact]
    public void The_callers_style_lands_on_the_fill_verbatim()
    {
        var fill = new ProgressFill();
        fill.Attributes = [Attr("style", "width: 30%")];
        var track = new ProgressTrack { ChildContent = new Slot(() => new Content[] { fill }) };
        using var r = TestRenderer.Render(Root(30, parts: [track]));

        // The library publishes no style of its own on the fill; a caller style (how a
        // consumer sizes the fill from its own value) lands exactly as given.
        var el = r.Find("[data-slot=progress-fill]");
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
        var fill = new ProgressFill();
        fill.Attributes = [Attr("data-testid", "the-fill")];
        var track = new ProgressTrack { ChildContent = new Slot(() => new Content[] { fill }) };
        track.Attributes = [Attr("data-testid", "the-track")];
        var root = Root(parts: [label, valueLabel, track]);
        root.Attributes = [Attr("data-testid", "the-progress")];

        using var r = TestRenderer.Render(root);

        Assert.Equal("progress", r.Find("[data-testid=the-progress]").GetAttribute("data-slot"));
        Assert.Equal("progress-label", r.Find("[data-testid=the-label]").GetAttribute("data-slot"));
        Assert.Equal("progress-value-label", r.Find("[data-testid=the-value-label]").GetAttribute("data-slot"));
        Assert.Equal("progress-track", r.Find("[data-testid=the-track]").GetAttribute("data-slot"));
        Assert.Equal("progress-fill", r.Find("[data-testid=the-fill]").GetAttribute("data-slot"));
    }

    [Fact]
    public void A_part_outside_a_Progress_throws_the_context_error()
    {
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(MakeLabel()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(MakeValueLabel()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(MakeTrack()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new ProgressFill()));
    }

    /// <summary>A progress whose label presence and value are driven by signals.</summary>
    private sealed class DynamicProgress : Component
    {
        public readonly Signal<bool> ShowLabel = new(true);
        public readonly Signal<double> ValueState = new(10);

        protected override Node Build()
        {
            var progress = new Progress
            {
                Id = "progress",
                Value = ValueState,
                ChildContent = new Slot(() => new Content[]
                {
                    When(() => ShowLabel.Value, () => Div(new ProgressLabel
                    {
                        ChildContent = new Slot(() => Text("Progress")),
                    })),
                    new ProgressValueLabel(),
                    new ProgressTrack
                    {
                        ChildContent = new Slot(() => new Content[] { new ProgressFill() }),
                    },
                }),
            };
            return Div(progress);
        }
    }
}
