using System;

namespace NetWasm.UI;

/// <summary>
/// A file the user picked, dropped or pasted: its name, relative path, size, MIME type and
/// last-modified date. It is the value type of <c>FileField</c>'s ownable file list
/// (<c>NetWasm.UI.BareComponents.Forms.FileField</c>).
/// </summary>
/// <remarks>
/// <para>
/// Deviation forced by the pinned framework version: upstream NetWasm.UI carries this type
/// (in <c>NetWasm.UI</c>) together with <c>DomEvent.Files</c>, but neither is present in the
/// NwUi 0.21.0 packages this library targets (checked in the 0.21.0
/// <c>NetWasm.UI.xml</c> API docs). This type therefore mirrors upstream's public surface
/// exactly — the same constructor, properties and <see cref="Release"/> method — so
/// <c>FileField</c>'s API needs no change
/// when the framework ships it: delete this file and add <c>using NetWasm.UI;</c> (already the
/// namespace) references. The differences that remain are the ones FileField cannot hide: a
/// file made with this constructor is not one a browser holds, and on 0.21 the file input and
/// drop zone cannot yet read the files a browser event carries (see
/// <c>FileField</c>'s remarks); files arrive through the root's
/// <c>DefaultFiles</c>/controlled signal and the state path until upstream lands.
/// </para>
/// </remarks>
public sealed class BrowserFile
{
    /// <summary>Makes a file with the given details. The browser holds no file for it.</summary>
    /// <param name="name">The file name, without a path.</param>
    /// <param name="size">The size in bytes.</param>
    /// <param name="contentType">The MIME type, e.g. <c>image/png</c>, or null when it isn't known (null, or only ASCII spaces/tabs/newlines, counts as unknown).</param>
    /// <param name="lastModified">When the file was last changed, or null when that isn't known.</param>
    /// <param name="relativePath">The file's path inside a picked or dropped folder; the name when null or empty.</param>
    public BrowserFile(
        string name, long size, string? contentType = null, DateTimeOffset? lastModified = null, string? relativePath = null)
    {
        Name = name ?? string.Empty;
        RelativePath = string.IsNullOrEmpty(relativePath) ? Name : relativePath!;
        Size = size;
        ContentType = IsBlankAscii(contentType) ? null : contentType;
        LastModified = lastModified;
    }

    /// <summary>The file name, without a path.</summary>
    public string Name { get; }

    /// <summary>
    /// The file's path inside the folder it came in, with <c>/</c> between folders, or the
    /// same as <see cref="Name"/> for a file picked, dropped or pasted on its own.
    /// </summary>
    public string RelativePath { get; }

    /// <summary>The size in bytes.</summary>
    public long Size { get; }

    /// <summary>The MIME type, e.g. <c>image/png</c>, or null when it isn't known.</summary>
    public string? ContentType { get; }

    /// <summary>When the file was last changed, or null when that isn't known.</summary>
    public DateTimeOffset? LastModified { get; }

    /// <summary>
    /// Lets the browser drop the file now, instead of when the scope that received it is
    /// disposed (upstream's contract; see the class remarks). Here it is an honest no-op:
    /// no browser holds the file — a file made with this constructor carries only the
    /// details it was given — so there is nothing to release. Calling it any number of
    /// times, on any file made in code, does nothing and never throws.
    /// </summary>
    public void Release()
    {
    }

    // ASCII-only blank check (null, or only spaces/tabs/newlines): string.IsNullOrWhiteSpace
    // would pull the framework's whitespace/culture tables into the Wasm for one check.
    private static bool IsBlankAscii(string? value)
    {
        if (value is null) return true;
        for (var i = 0; i < value.Length; i++)
        {
            var c = value[i];
            if (c != ' ' && c != '\t' && c != '\r' && c != '\n') return false;
        }

        return true;
    }
}
