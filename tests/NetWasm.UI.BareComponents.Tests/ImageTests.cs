using System.Collections.Generic;
using NetWasm.UI;
using NetWasm.UI.Reactive;
using NetWasm.UI.Testing;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents.Tests;

/// <summary>
/// Covers the <see cref="Image"/> family: the root <c>&lt;span&gt;</c>, the real
/// <c>&lt;img&gt;</c> rendering its source/alt hidden until loaded with <c>data-status</c>
/// published on the root and the img, status transitions driven by dispatched
/// <c>load</c>/<c>error</c> events (empty source is an error), the fallback
/// (immediately, after a delay via the fake clock, and again on error), the
/// <c>OnLoadingStatusChange</c> callback sequence, reactive sources, caller attributes, and
/// every part throwing outside an image.
/// </summary>
public class ImageTests
{
    private static ImageImg MakeImg(Prop<string?>? src = null, Prop<string?>? alt = null) => new()
    {
        Src = src ?? "/test.jpg",
        Alt = alt ?? "Fake Image",
    };

    private static ImageFallback MakeFallback(string text = "AB") => new()
    {
        ChildContent = new Slot(() => Text(text)),
    };

    private static Image Root(int? fallbackDelay = null, Action<ImageLoadingStatus>? onLoadingStatusChange = null, params Content[] parts) => new()
    {
        FallbackDelay = fallbackDelay,
        OnLoadingStatusChange = onLoadingStatusChange,
        ChildContent = new Slot(() => parts),
    };

    private static void Load(TestRenderer r, TestElement img) => r.Dispatch(img, new DomEvent("load"));

    private static void Error(TestRenderer r, TestElement img) => r.Dispatch(img, new DomEvent("error"));

    [Fact]
    public void Root_is_a_span_publishing_idle_until_an_img_starts_loading()
    {
        using var r = TestRenderer.Render(Root(parts: [MakeFallback()]));

        var root = r.Find("span[data-slot=image]");
        Assert.Equal("idle", root.GetAttribute("data-status"));
        // No img yet: the fallback (not loaded) shows.
        var fallback = r.Find("span[data-slot=image-fallback]");
        Assert.False(fallback.HasAttribute("hidden"));
        Assert.Equal("AB", fallback.Text);
    }

    [Fact]
    public void Img_renders_a_real_hidden_img_with_src_alt_and_loading_status()
    {
        var statuses = new List<ImageLoadingStatus>();
        using var r = TestRenderer.Render(Root(onLoadingStatusChange: statuses.Add, parts: [MakeFallback(), MakeImg()]));

        var img = r.Find("img[data-slot=image-img]");
        Assert.Equal("/test.jpg", img.GetAttribute("src"));
        Assert.Equal("Fake Image", img.GetAttribute("alt"));
        // Hidden until loaded, so the fallback shows without CSS.
        Assert.True(img.HasAttribute("hidden"));
        Assert.Equal("loading", img.GetAttribute("data-status"));
        Assert.Equal("loading", r.Find("[data-slot=image]").GetAttribute("data-status"));

        Assert.Equal(new[] { ImageLoadingStatus.Loading }, statuses);

        // The fallback shows while loading.
        var fallback = r.Find("[data-slot=image-fallback]");
        Assert.False(fallback.HasAttribute("hidden"));
        Assert.Equal("AB", fallback.Text);
    }

    [Fact]
    public void A_load_event_unhides_the_img_publishes_loaded_and_hides_the_fallback()
    {
        var statuses = new List<ImageLoadingStatus>();
        using var r = TestRenderer.Render(Root(onLoadingStatusChange: statuses.Add, parts: [MakeFallback(), MakeImg()]));

        var img = r.Find("img[data-slot=image-img]");
        Load(r, img);

        img = r.Find("img[data-slot=image-img]");
        Assert.False(img.HasAttribute("hidden"));
        Assert.Equal("loaded", img.GetAttribute("data-status"));
        Assert.Equal("loaded", r.Find("[data-slot=image]").GetAttribute("data-status"));
        Assert.Equal(
            new[] { ImageLoadingStatus.Loading, ImageLoadingStatus.Loaded },
            statuses);

        var fallback = r.Find("[data-slot=image-fallback]");
        Assert.True(fallback.HasAttribute("hidden"));
        Assert.Equal("", fallback.Text);
    }

    [Fact]
    public void An_error_event_keeps_the_img_hidden_shows_the_fallback_and_reports_error()
    {
        var statuses = new List<ImageLoadingStatus>();
        using var r = TestRenderer.Render(Root(onLoadingStatusChange: statuses.Add, parts: [MakeFallback(), MakeImg()]));

        var img = r.Find("img[data-slot=image-img]");
        Error(r, img);

        Assert.True(img.HasAttribute("hidden"));
        Assert.Equal("error", img.GetAttribute("data-status"));
        Assert.Equal("error", r.Find("[data-slot=image]").GetAttribute("data-status"));
        Assert.Equal(
            new[] { ImageLoadingStatus.Loading, ImageLoadingStatus.Error },
            statuses);

        var fallback = r.Find("[data-slot=image-fallback]");
        Assert.False(fallback.HasAttribute("hidden"));
        Assert.Equal("AB", fallback.Text);
    }

    [Fact]
    public void Repeated_load_and_error_events_fire_the_callback_only_for_changes()
    {
        var statuses = new List<ImageLoadingStatus>();
        using var r = TestRenderer.Render(Root(onLoadingStatusChange: statuses.Add, parts: [MakeImg()]));

        var img = r.Find("img[data-slot=image-img]");
        Load(r, img);
        Load(r, img);
        Assert.Equal(
            new[] { ImageLoadingStatus.Loading, ImageLoadingStatus.Loaded },
            statuses);

        Error(r, img);
        Error(r, img);
        Assert.Equal(
            new[] { ImageLoadingStatus.Loading, ImageLoadingStatus.Loaded, ImageLoadingStatus.Error },
            statuses);
        Assert.True(img.HasAttribute("hidden"));
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    public void An_empty_or_missing_src_is_an_error(string? src)
    {
        var statuses = new List<ImageLoadingStatus>();
        var imgPart = new ImageImg { Src = src, Alt = "Fake Image" };
        using var r = TestRenderer.Render(Root(onLoadingStatusChange: statuses.Add, parts: [MakeFallback(), imgPart]));

        var img = r.Find("img[data-slot=image-img]");
        Assert.False(img.HasAttribute("src"));
        Assert.True(img.HasAttribute("hidden"));
        Assert.Equal("error", img.GetAttribute("data-status"));
        Assert.Equal("error", r.Find("[data-slot=image]").GetAttribute("data-status"));
        Assert.Equal(new[] { ImageLoadingStatus.Error }, statuses);

        var fallback = r.Find("[data-slot=image-fallback]");
        Assert.False(fallback.HasAttribute("hidden"));
        Assert.Equal("AB", fallback.Text);
    }

    [Fact]
    public void The_fallback_waits_for_the_fallback_delay_before_showing()
    {
        using var r = TestRenderer.Render(Root(fallbackDelay: 300, parts: [MakeFallback(), MakeImg()]));

        var fallback = r.Find("[data-slot=image-fallback]");
        Assert.True(fallback.HasAttribute("hidden"));
        Assert.Equal("", fallback.Text);

        r.AdvanceTime(299);
        Assert.True(fallback.HasAttribute("hidden"));
        Assert.Equal("", fallback.Text);

        r.AdvanceTime(1);
        fallback = r.Find("[data-slot=image-fallback]");
        Assert.False(fallback.HasAttribute("hidden"));
        Assert.Equal("AB", fallback.Text);
    }

    [Fact]
    public void The_delayed_fallback_still_shows_when_there_is_no_img_yet()
    {
        using var r = TestRenderer.Render(Root(fallbackDelay: 300, parts: [MakeFallback()]));

        var fallback = r.Find("[data-slot=image-fallback]");
        Assert.True(fallback.HasAttribute("hidden"));
        Assert.Equal("", fallback.Text);
        Assert.Equal("idle", r.Find("[data-slot=image]").GetAttribute("data-status"));

        r.AdvanceTime(300);

        Assert.False(fallback.HasAttribute("hidden"));
        Assert.Equal("AB", fallback.Text);
    }

    [Fact]
    public void A_load_before_the_delay_elapses_never_shows_the_fallback()
    {
        using var r = TestRenderer.Render(Root(fallbackDelay: 300, parts: [MakeFallback(), MakeImg()]));

        Load(r, r.Find("img[data-slot=image-img]"));
        r.AdvanceTime(300);

        var fallback = r.Find("[data-slot=image-fallback]");
        Assert.True(fallback.HasAttribute("hidden"));
        Assert.Equal("", fallback.Text);
        Assert.False(r.Find("img[data-slot=image-img]").HasAttribute("hidden"));
    }

    [Fact]
    public void The_fallback_hides_again_once_the_delayed_image_loads()
    {
        using var r = TestRenderer.Render(Root(fallbackDelay: 300, parts: [MakeFallback(), MakeImg()]));

        r.AdvanceTime(300);
        Assert.Equal("AB", r.Find("[data-slot=image-fallback]").Text);

        Load(r, r.Find("img[data-slot=image-img]"));

        var fallback = r.Find("[data-slot=image-fallback]");
        Assert.True(fallback.HasAttribute("hidden"));
        Assert.Equal("", fallback.Text);
    }

    [Fact]
    public void A_signal_src_reenters_loading_and_publishes_the_new_source()
    {
        var statuses = new List<ImageLoadingStatus>();
        var src = new Signal<string?>("/first.jpg");
        using var r = TestRenderer.Render(Root(onLoadingStatusChange: statuses.Add, parts: [MakeFallback(), MakeImg(src)]));

        var img = r.Find("img[data-slot=image-img]");
        Assert.Equal("/first.jpg", img.GetAttribute("src"));
        Load(r, img);
        Assert.Equal("loaded", img.GetAttribute("data-status"));

        src.Value = "/second.jpg";

        img = r.Find("img[data-slot=image-img]");
        Assert.Equal("/second.jpg", img.GetAttribute("src"));
        Assert.True(img.HasAttribute("hidden"));
        Assert.Equal("loading", img.GetAttribute("data-status"));
        Assert.Equal("loading", r.Find("[data-slot=image]").GetAttribute("data-status"));
        Assert.Equal("AB", r.Find("[data-slot=image-fallback]").Text);
        Assert.Equal(
            new[] { ImageLoadingStatus.Loading, ImageLoadingStatus.Loaded, ImageLoadingStatus.Loading },
            statuses);

        Error(r, img);
        Assert.Equal(ImageLoadingStatus.Error, statuses[statuses.Count - 1]);

        // Clearing the source is an error again (no duplicate callback for the same status).
        src.Value = "/third.jpg";
        Assert.Equal("loading", r.Find("[data-slot=image]").GetAttribute("data-status"));
        src.Value = "";
        Assert.Equal("error", r.Find("[data-slot=image]").GetAttribute("data-status"));
        Assert.False(r.Find("img[data-slot=image-img]").HasAttribute("src"));
    }

    [Fact]
    public void The_callers_attributes_land_on_the_root_and_each_part()
    {
        var fallback = MakeFallback();
        fallback.Attributes = [Attr("data-testid", "the-fallback")];
        var img = MakeImg();
        img.Attributes = [Attr("data-testid", "the-img")];
        var root = Root(parts: [fallback, img]);
        root.Attributes = [Attr("data-testid", "the-image")];

        using var r = TestRenderer.Render(root);

        Assert.Equal("image", r.Find("[data-testid=the-image]").GetAttribute("data-slot"));
        Assert.Equal("image-fallback", r.Find("[data-testid=the-fallback]").GetAttribute("data-slot"));
        Assert.Equal("image-img", r.Find("[data-testid=the-img]").GetAttribute("data-slot"));
    }

    [Fact]
    public void A_caller_alt_attribute_wins_over_the_Alt_prop_through_the_splat()
    {
        var img = MakeImg();
        img.Attributes = [Attr("alt", "Caller alt")];
        using var r = TestRenderer.Render(Root(parts: [img]));

        Assert.Equal("Caller alt", r.Find("img[data-slot=image-img]").GetAttribute("alt"));
    }

    [Fact]
    public void A_part_outside_an_Image_throws_the_context_error()
    {
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(MakeImg()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(MakeFallback()));
    }
}
