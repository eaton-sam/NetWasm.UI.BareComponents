namespace NetWasm.UI.BareComponents;

/// <summary>
/// The loading status of an <see cref="Image"/>'s image (Kobalte's
/// <c>ImageLoadingStatus</c>). Published as <c>data-status</c> on the image root and the
/// <see cref="ImageImg"/> part with the strings <c>"idle"</c>, <c>"loading"</c>,
/// <c>"loaded"</c> and <c>"error"</c>.
/// </summary>
public enum ImageLoadingStatus
{
    /// <summary>No image has started loading yet (the initial status).</summary>
    Idle,

    /// <summary>An image source is present and the image has not loaded yet.</summary>
    Loading,

    /// <summary>The image loaded successfully.</summary>
    Loaded,

    /// <summary>The image failed to load, or its source was empty.</summary>
    Error,
}
