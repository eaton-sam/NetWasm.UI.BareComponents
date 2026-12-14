using System;
using NetWasm.UI;
using NetWasm.UI.BareComponents.Internal;
using NetWasm.UI.Reactive;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents;

/// <summary>
/// What the parts of an <see cref="Image"/> share: the reactive loading status, the fallback
/// delay, and the status-change callback. Internal: callers talk to the parts only, and a
/// part used outside an <see cref="Image"/> throws when it reads this context. Modeled on
/// Kobalte's <c>image-context</c>.
/// </summary>
internal sealed class ImageState
{
    /// <summary>The context the <see cref="Image"/> root provides and its parts read.</summary>
    public static readonly Context<ImageState> Context = new("NetWasm.UI.BareComponents.Image");

    private readonly Action<ImageLoadingStatus>? onLoadingStatusChange;

    /// <summary>Creates the shared state for one image.</summary>
    /// <param name="fallbackDelay">The delay (in ms) before the fallback may show, or <see langword="null"/> for no delay.</param>
    /// <param name="onLoadingStatusChange">Called with each new status (never for <see cref="ImageLoadingStatus.Idle"/>), or <see langword="null"/>.</param>
    public ImageState(int? fallbackDelay, Action<ImageLoadingStatus>? onLoadingStatusChange)
    {
        FallbackDelay = fallbackDelay;
        this.onLoadingStatusChange = onLoadingStatusChange;
    }

    /// <summary>The delay (in ms) before the fallback may show, or <see langword="null"/> (no delay).</summary>
    public int? FallbackDelay { get; }

    /// <summary>The current loading status (tracked).</summary>
    public Signal<ImageLoadingStatus> Status { get; } = new(ImageLoadingStatus.Idle);

    /// <summary>
    /// Moves to <paramref name="status"/>: writes the status signal, then invokes the
    /// caller's <see cref="Image.OnLoadingStatusChange"/> — but only when the status actually
    /// changed, and never for <see cref="ImageLoadingStatus.Idle"/>. A write of the status the
    /// image already has (for example a repeated <c>load</c> event) is a no-op.
    /// </summary>
    /// <param name="status">The new status.</param>
    public void SetStatus(ImageLoadingStatus status)
    {
        if (Status.Peek() == status) return;
        Status.Value = status;
        if (status != ImageLoadingStatus.Idle) onLoadingStatusChange?.Invoke(status);
    }

    /// <summary>The <c>data-status</c> string for <paramref name="status"/>: <c>"idle"</c>, <c>"loading"</c>, <c>"loaded"</c> or <c>"error"</c>.</summary>
    /// <param name="status">The status to publish.</param>
    public static string StatusString(ImageLoadingStatus status) => status switch
    {
        ImageLoadingStatus.Loading => "loading",
        ImageLoadingStatus.Loaded => "loaded",
        ImageLoadingStatus.Error => "error",
        _ => "idle",
    };
}

/// <summary>
/// An image element with an optional fallback for the loading and error states: a
/// <c>&lt;span&gt;</c>. Modeled on Kobalte's <c>Image.Root</c> (from Radix UI's Avatar).
/// </summary>
/// <remarks>
/// <para>
/// The root, the <see cref="ImageImg"/> part and the <see cref="ImageFallback"/> part
/// publish the shared loading status as
/// <c>data-status="idle"|"loading"|"loaded"|"error"</c>. The status starts
/// <see cref="ImageLoadingStatus.Idle"/>; an <see cref="ImageImg"/> with a source moves it
/// to <see cref="ImageLoadingStatus.Loading"/>, its <c>load</c> event to
/// <see cref="ImageLoadingStatus.Loaded"/> and its <c>error</c> event (or an empty source)
/// to <see cref="ImageLoadingStatus.Error"/>. <see cref="OnLoadingStatusChange"/> fires for
/// each such change, never for idle.
/// </para>
/// <para>
/// Deviations from Kobalte: Kobalte preloads with a throwaway <c>new window.Image()</c> and
/// renders the real <c>&lt;img&gt;</c> only once loaded; this library has no JS module for
/// that, so <see cref="ImageImg"/> renders a real <c>&lt;img&gt;</c> from the start — hidden
/// (the <c>hidden</c> attribute) until the status is loaded, so the fallback shows without
/// any CSS — and learns the outcome from the element's own <c>load</c>/<c>error</c> DOM
/// events. There is therefore no preload <c>crossOrigin</c>/<c>referrerPolicy</c> handling:
/// pass those through the caller's attributes on <see cref="ImageImg"/> and they land on the
/// real element. <see cref="FallbackDelay"/> is a plain <see langword="int"/>? read once
/// while the root builds (the callbacks carry the reactive state). No <c>as</c>
/// polymorphism (library-wide v1 decision) — the root is always a <c>&lt;span&gt;</c>.
/// </para>
/// </remarks>
public sealed class Image : Component
{
    /// <summary>
    /// The delay (in ms) before displaying the image fallback, so the fallback does not flash
    /// for fast loads (only slower connections see it). Null (the default), zero or a negative
    /// value means no delay: the fallback may show as soon as the status is not loaded.
    /// </summary>
    public int? FallbackDelay { get; set; }

    /// <summary>
    /// Called with the new status whenever the image's loading status changes (never for
    /// <see cref="ImageLoadingStatus.Idle"/>, and not when the status is re-set to the value
    /// it already has).
    /// </summary>
    public Action<ImageLoadingStatus>? OnLoadingStatusChange { get; set; }

    /// <summary>The image's parts: an <see cref="ImageImg"/> and an optional <see cref="ImageFallback"/>, in any order.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var state = new ImageState(FallbackDelay, OnLoadingStatusChange);
        Provide(ImageState.Context, state);
        return Span(
            Part.Slot("image"),
            Attr("data-status", () => ImageState.StatusString(state.Status.Value)),
            Splat(Attributes),
            ChildContent is null ? Spread() : ChildContent);
    }
}

/// <summary>
/// The image to render: a real <c>&lt;img&gt;</c> publishing <c>data-status</c> and hidden
/// (the <c>hidden</c> attribute) while its status is not
/// <see cref="ImageLoadingStatus.Loaded"/>, so the fallback shows without CSS. Modeled on
/// Kobalte's <c>Image.Img</c>. Must be used inside an <see cref="Image"/> (using it outside
/// throws the context error).
/// </summary>
/// <remarks>
/// Deviations from Kobalte: instead of Kobalte's JS <c>new window.Image()</c> preload (this
/// library has no JS module), the shared status is driven by this element's <c>load</c> /
/// <c>error</c> DOM events (see <see cref="Image"/>). The <c>&lt;img&gt;</c> therefore always
/// renders — hidden until loaded — where Kobalte mounts it only after loading. While hidden
/// the browser still downloads the image, as Kobalte's preload did. An empty
/// <see cref="Src"/> is an error, matching Kobalte. <see cref="Src"/> and <see cref="Alt"/>
/// are <see cref="Prop{T}"/>s so they can follow signals: changing <see cref="Src"/>
/// re-enters <see cref="ImageLoadingStatus.Loading"/> (or <see
/// cref="ImageLoadingStatus.Error"/> for an empty source) and hides the image again until
/// the new source loads. As a void element the <c>&lt;img&gt;</c> takes no children, so this
/// part has no content slot; extra attributes (<c>crossOrigin</c>, <c>referrerPolicy</c>,
/// sizing attributes, …) go through the caller's attributes.
/// </remarks>
public sealed class ImageImg : Component
{
    /// <summary>
    /// The image source, published as <c>src</c>. A <see cref="Prop{T}"/> so it can be a
    /// constant or follow a signal; null or empty publishes no <c>src</c> and is an error.
    /// </summary>
    public Prop<string?> Src { get; set; }

    /// <summary>The image's alternative text, published as <c>alt</c>. A <see cref="Prop{T}"/> so it can follow a signal.</summary>
    public Prop<string?> Alt { get; set; }

    protected override Node Build()
    {
        var state = Use(ImageState.Context);

        // Follows Src: present -> loading, empty -> error. Runs once while building and again
        // whenever the source expression changes; the element's load/error events below then
        // settle loading into loaded/error. Peek-based dedupe in SetStatus keeps the callback
        // from firing for a re-set to the status already held.
        _ = new Effect(() =>
        {
            if (string.IsNullOrEmpty(Src.Value)) state.SetStatus(ImageLoadingStatus.Error);
            else state.SetStatus(ImageLoadingStatus.Loading);
        });

        // The load/error listeners are applied before the src attribute, so a cached image
        // cannot finish loading before its handlers exist.
        return Img(
            Part.Slot("image-img"),
            Attr("data-status", () => ImageState.StatusString(state.Status.Value)),
            Attr("hidden", () => state.Status.Value == ImageLoadingStatus.Loaded ? null : ""),
            Html.On("load", () => state.SetStatus(ImageLoadingStatus.Loaded)),
            Html.On("error", () => state.SetStatus(ImageLoadingStatus.Error)),
            Attr("src", () => string.IsNullOrEmpty(Src.Value) ? null : Src.Value),
            Attr("alt", () => Alt.Value),
            Splat(Attributes));
    }
}

/// <summary>
/// An element that renders while the image has not loaded — whilst it is loading, or if
/// there was an error: a <c>&lt;span&gt;</c>. Modeled on Kobalte's <c>Image.Fallback</c>.
/// Must be used inside an <see cref="Image"/> (using it outside throws the context error).
/// </summary>
/// <remarks>
/// <para>
/// Shown while the status is not <see cref="ImageLoadingStatus.Loaded"/> and either the root
/// has no <see cref="Image.FallbackDelay"/> (or a non-positive one) or the delay has elapsed
/// (<c>Html.After</c>, disposed on cleanup). While not shown the fallback is
/// <c>hidden</c> and its content is not built; once the image loads the content leaves again.
/// </para>
/// <para>
/// Deviation from Kobalte: Kobalte unmounts the fallback span entirely while not shown. A
/// NetWasm.UI component's root node is built once, so the span stays mounted here — hidden,
/// with its content built only while shown (via <c>When</c>, not an exit-animated presence,
/// so it leaves at once when the image loads, as in Kobalte). The <c>hidden</c> attribute
/// keeps the empty span invisible and out of the accessibility tree without any CSS.
/// </para>
/// </remarks>
public sealed class ImageFallback : Component
{
    /// <summary>The fallback's content (for example initials or a placeholder shape).</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var state = Use(ImageState.Context);

        var delay = state.FallbackDelay;
        var canRender = new Signal<bool>(delay is null || delay.Value <= 0);
        if (delay.HasValue && delay.Value > 0)
        {
            var timer = After(delay.Value, () => canRender.Value = true);
            OnCleanup(() => timer.Dispose());
        }

        bool Shown() => canRender.Value && state.Status.Value != ImageLoadingStatus.Loaded;

        return Span(
            Part.Slot("image-fallback"),
            Attr("data-status", () => ImageState.StatusString(state.Status.Value)),
            Attr("hidden", () => Shown() ? null : ""),
            Splat(Attributes),
            When(
                () => Shown(),
                () => Span(ChildContent is null ? Spread() : ChildContent)));
    }
}
