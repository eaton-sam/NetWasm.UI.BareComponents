using System;
using System.Collections.Generic;
using NetWasm.UI;
using NetWasm.UI.Dom;
using NetWasm.UI.BareComponents.Internal;
using NetWasm.UI.Reactive;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents.Forms;

/// <summary>
/// What the parts of a <see cref="FileField"/> share: the <see cref="FormControlState"/>
/// every field part hangs off (input id, required/disabled flags, rendered
/// description/error registrations), the ownable file list (see
/// <see cref="Internal.Controllable{T}"/>), the multiple/accept/name settings, and the
/// rendered file input element (so the trigger and drop zone can open the picker).
/// Internal: callers talk to the parts only, and a part used outside its root throws when
/// it reads this context.
/// </summary>
/// <remarks>
/// Modeled on Kobalte's <c>file-field-context</c> merged with its form-control context,
/// simplified to this library's ownable-value triple: Kobalte validates files (accept
/// patterns, size limits, rejected-file lists, previews and per-item delete triggers) and
/// carries object URLs; here the value is the caller's <see cref="BrowserFile"/> list and
/// validation is the caller's (the file input's <c>accept</c> still hints the picker).
/// </remarks>
internal sealed class FileFieldState
{
    /// <summary>The context the <see cref="FileField"/> root provides and its parts read.</summary>
    public static readonly Context<FileFieldState> Context = new("NetWasm.UI.BareComponents.FileField");

    private static readonly IReadOnlyList<BrowserFile> Empty = new BrowserFile[0];

    /// <summary>
    /// Creates the shared state for one file field.
    /// </summary>
    /// <param name="form">The shared form-control wiring (input id and the required/disabled flags).</param>
    /// <param name="files">The ownable file list.</param>
    /// <param name="onFilesChange">Called with the new list on user picks/drops/clears only, or <see langword="null"/>.</param>
    /// <param name="multiple">Whether several files may be held at once (the input's <c>multiple</c>).</param>
    /// <param name="accept">The input's <c>accept</c> hint, as given to the root.</param>
    /// <param name="name">The input's <c>name</c> for form submission, as given to the root.</param>
    public FileFieldState(
        FormControlState form,
        Controllable<IReadOnlyList<BrowserFile>> files,
        Action<IReadOnlyList<BrowserFile>>? onFilesChange,
        bool multiple,
        string? accept,
        string? name)
    {
        Form = form;
        FilesState = files;
        OnFilesChange = onFilesChange;
        Multiple = multiple;
        Accept = accept;
        Name = name;
    }

    /// <summary>The shared form-control wiring: input id, flags and description/error registrations.</summary>
    public FormControlState Form { get; }

    /// <summary>The ownable file list (controlled signal or one seeded from the default).</summary>
    public Controllable<IReadOnlyList<BrowserFile>> FilesState { get; }

    /// <summary>The files-change callback, fired only for user picks, drops and clears.</summary>
    public Action<IReadOnlyList<BrowserFile>>? OnFilesChange { get; }

    /// <summary>Whether several files may be held at once.</summary>
    public bool Multiple { get; }

    /// <summary>The input's <c>accept</c> hint, as given to the root.</summary>
    public string? Accept { get; }

    /// <summary>The input's <c>name</c> for form submission, as given to the root.</summary>
    public string? Name { get; }

    /// <summary>The rendered native file input element, kept so the trigger and drop zone can click it.</summary>
    public Element? InputElement { get; set; }

    /// <summary>The current file list (tracked), empty when there is none. Read inside reactive lambdas.</summary>
    public IReadOnlyList<BrowserFile> CurrentFiles() => FilesState.Value ?? Empty;

    /// <summary>The current file list without tracking (for event handlers).</summary>
    public IReadOnlyList<BrowserFile> CurrentPeek() => FilesState.Signal.Peek() ?? Empty;

    /// <summary>Whether any file is currently held (tracked).</summary>
    public bool HasFiles() => CurrentFiles().Count > 0;

    /// <summary>
    /// The user-pick path shared by the file input's change and the drop zone's drop: ignored
    /// while disabled, otherwise merges <paramref name="incoming"/> into the current list
    /// (see <see cref="MergeFiles"/>) and reports the result through
    /// <see cref="Internal.Controllable{T}.Set(T, Action{T})"/>.
    /// </summary>
    /// <param name="incoming">The files the user just picked or dropped.</param>
    public void HandleFiles(IReadOnlyList<BrowserFile> incoming)
    {
        if (Form.Disabled.Value) return;
        // An empty pick/drop (a cancelled picker, or the 0.21 event limitation) changes
        // nothing and reports nothing.
        if (incoming.Count == 0) return;
        FilesState.Set(MergeFiles(CurrentPeek(), incoming, Multiple), OnFilesChange);
    }

    /// <summary>The user-clear path (<see cref="FileFieldClear"/>): empties the list through the user-change path. Ignored while disabled.</summary>
    public void Clear()
    {
        if (Form.Disabled.Value) return;
        FilesState.Set(Empty, OnFilesChange);
    }

    /// <summary>
    /// Merges newly picked/dropped files into the held list. Single mode replaces the list
    /// with the first incoming file (an empty incoming list, as when the picker is
    /// cancelled, keeps the current list). Multiple mode appends, skipping files whose dedupe key
    /// (<see cref="KeyFor"/>) is already held; when every incoming file is a duplicate it
    /// returns <paramref name="existing"/> itself, so the user-change path sees an unchanged
    /// list and fires no files-change callback.
    /// </summary>
    /// <param name="existing">The currently held files.</param>
    /// <param name="incoming">The files just picked or dropped.</param>
    /// <param name="multiple">Whether several files may be held.</param>
    public static IReadOnlyList<BrowserFile> MergeFiles(
        IReadOnlyList<BrowserFile> existing, IReadOnlyList<BrowserFile> incoming, bool multiple)
    {
        if (!multiple)
        {
            return incoming.Count > 0 ? new BrowserFile[] { incoming[0] } : existing;
        }

        var result = new List<BrowserFile>(existing.Count + incoming.Count);
        var keys = new HashSet<string>();
        for (var i = 0; i < existing.Count; i++)
        {
            result.Add(existing[i]);
            keys.Add(KeyFor(existing[i]));
        }

        for (var i = 0; i < incoming.Count; i++)
        {
            if (keys.Add(KeyFor(incoming[i]))) result.Add(incoming[i]);
        }

        // Nothing new was added (every incoming file was a duplicate): hand back the
        // existing list itself so the change callback does not fire for an unchanged list.
        return result.Count == existing.Count ? existing : result.ToArray();
    }

    /// <summary>
    /// The dedupe (and list-row) key of a file: its name, size and last-modified ticks.
    /// Two picks of the same file on disk produce the same key and count once.
    /// </summary>
    /// <param name="file">The file to key.</param>
    public static string KeyFor(BrowserFile file) =>
        file.Name + "|" + NumberFieldState.FormatLong(file.Size) + "|" +
        NumberFieldState.FormatLong(file.LastModified.HasValue ? file.LastModified.Value.UtcTicks : 0);

    /// <summary>
    /// Formats a byte count as <c>B</c>/<c>KB</c>/<c>MB</c>/<c>GB</c> (base 1024) with
    /// invariant ASCII digits and at most a few fraction digits, trailing zeros trimmed
    /// (<c>"512 B"</c>, <c>"1.5 KB"</c>, <c>"2 MB"</c>). Sizes at or above a terabyte stay in
    /// GB. Negative sizes count as 0.
    /// </summary>
    /// <param name="bytes">The size in bytes.</param>
    public static string FormatSize(long bytes)
    {
        if (bytes < 0) bytes = 0;
        var units = new[] { "B", "KB", "MB", "GB" };
        var value = (double)bytes;
        var unit = 0;
        while (value >= 1024 && unit < units.Length - 1)
        {
            value /= 1024;
            unit++;
        }

        if (unit == 0) return NumberFieldState.FormatLong(bytes) + " B";
        return RatingState.Format(value) + " " + units[unit];
    }

    /// <summary>
    /// Reads the files an event carries. On the pinned NwUi 0.21.0 there is no
    /// <c>DomEvent.Files</c> (upstream carries it unreleased, with <see cref="BrowserFile"/>),
    /// so this returns empty and the input/drop handlers are inert until the framework ships
    /// it: the one-line wiring point is here:
    /// <c>return e.Files;</c> once available. Files still flow through
    /// <see cref="HandleFiles"/> in tests and through the root's default/controlled list.
    /// </summary>
    /// <param name="e">The change/drop event.</param>
    public static IReadOnlyList<BrowserFile> ReadEventFiles(DomEvent e) => Empty;
}

/// <summary>
/// The <c>data-*</c> state every file-field part publishes: the form-control dataset
/// (<c>data-disabled</c>, <c>data-invalid</c>, <c>data-required</c>). Placed before the
/// caller's splat, so a caller attribute of the same name wins.
/// </summary>
internal static class FileFieldData
{
    /// <summary>The part's state attributes for <paramref name="state"/> (reactive).</summary>
    /// <param name="state">The shared file-field state.</param>
    public static Content Dataset(FileFieldState state) => FormControlData.Dataset(state.Form);

    /// <summary>
    /// The attributes a file-field label/description/error part forwards to the shared
    /// form-control part it renders: its own <c>data-slot</c> marker first (the inner part's
    /// splat applies it after its own, so the slot wins over <c>form-control-*</c>), then the
    /// caller's attributes (which in turn win).
    /// </summary>
    /// <param name="slot">The part's slot name, for example <c>"file-field-label"</c>.</param>
    /// <param name="caller">The part's own caller attributes.</param>
    public static Content[] LabelAttributes(string slot, Content[]? caller = null)
    {
        var attributes = new Content[1 + (caller?.Length ?? 0)];
        attributes[0] = Part.Slot(slot);
        if (caller is not null) Array.Copy(caller, 0, attributes, 1, caller.Length);
        return attributes;
    }
}

/// <summary>
/// A file picker with drag-and-drop and a file list (modeled on Kobalte's
/// <c>FileField.Root</c>): a <c>&lt;div role="group"&gt;</c> that provides the state its
/// parts share (a <see cref="FormControlState"/> with input id, required/disabled flags
/// and description/error registration, plus the ownable file list) and renders
/// <see cref="FileFieldLabel"/>, <see cref="FileFieldInput"/>, <see cref="FileFieldTrigger"/>,
/// <see cref="FileFieldDropZone"/>, <see cref="FileFieldList"/>/
/// <see cref="FileFieldItem"/>, <see cref="FileFieldClear"/>,
/// <see cref="FileFieldDescription"/> and <see cref="FileFieldError"/> around it.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="Id"/> is the <em>file input's</em> id, not the wrapper's (as in
/// <see cref="FormControl"/>): the label's <c>for</c> and the derived
/// <c>&lt;id&gt;-label</c> / <c>&lt;id&gt;-description</c> / <c>&lt;id&gt;-error</c> ids hang off
/// it, and the wrapper element itself gets no <c>id</c> from this prop. When <see cref="Id"/>
/// is null the root generates one with <c>UseId("file-field")</c>.
/// </para>
/// <para>
/// The file list is an ownable triple (<see cref="Files"/>/<see cref="DefaultFiles"/>/
/// <see cref="OnFilesChange"/>). Picking or dropping files reports through the user-change
/// path: single mode replaces the list with the first file, multiple mode appends,
/// de-duplicated by name+size+last-modified (see
/// <see cref="FileFieldState.KeyFor"/>). <see cref="FileFieldClear"/> empties the list the
/// same way. Every part publishes <c>data-disabled</c> and <c>data-required</c>.
/// </para>
/// <para>
/// Form submission: the native picker's value cannot be reset on the pinned NwUi 0.21.0
/// (there is no way to clear a file input's selection through the framework), so clearing
/// the list alone would leave the browser's selection in place and the form would still
/// submit the file. To stop that, the input's <c>name</c> is published only while the list
/// is non-empty: a cleared (or still empty) list therefore stops contributing to form
/// submission. A caller-provided <c>name</c> attribute on <see cref="FileFieldInput"/>
/// still wins through the splat, as usual.
/// </para>
/// <para>
/// Deviations from Kobalte: no <c>as</c> polymorphism (library-wide v1 decision): the root is
/// always a <c>&lt;div&gt;</c> and the input always a native <c>&lt;input type="file"&gt;</c>.
/// There is no accept/size validation and no rejected-file list (validation is the caller's;
/// <see cref="Accept"/> is passed to the picker as a hint), no per-item preview/delete parts
/// (the list items have one <see cref="FileFieldItem.Item"/> slot and <see cref="FileFieldClear"/>
/// empties the list), no <c>readOnly</c> or <c>validationState</c> (there is no
/// <see cref="FileField.Invalid"/> prop, so no <c>data-invalid</c> is published by the field;
/// every part still publishes the absent attribute for parity), the error part is named
/// <see cref="FileFieldError"/> (Kobalte's <c>ErrorMessage</c>), and the files callback
/// follows the library convention (<see cref="OnFilesChange"/>). Most importantly, on the
/// pinned NwUi 0.21.0 events carry no files (<c>DomEvent.Files</c> and the framework's
/// <see cref="BrowserFile"/> are upstream-unreleased; this library ships a mirroring
/// <see cref="BrowserFile"/> shim; see its remarks), so the input/drop handlers cannot yet
/// read a browser pick: they call the same state path with what the event carries (empty on
/// 0.21) and the documented one-line wiring point is
/// <see cref="FileFieldState.ReadEventFiles"/>. A part used outside a <see cref="FileField"/>
/// throws the context error (<c>No value provided for context
/// 'NetWasm.UI.BareComponents.FileField'</c>).
/// </para>
/// </remarks>
public sealed class FileField : Component
{
    /// <summary>
    /// The file input's id. Null (the default) generates one with
    /// <c>UseId("file-field")</c>; the label, description and error ids derive from it as
    /// <c>&lt;id&gt;-label</c>, <c>&lt;id&gt;-description</c> and <c>&lt;id&gt;-error</c>.
    /// </summary>
    /// <remarks>
    /// Deviation from Kobalte, whose root <c>id</c> belongs to the wrapper element (the input id
    /// is that same id): here, as in <see cref="FormControl"/>, the id belongs to the input, so
    /// a label's <c>for</c> needs no separate input id.
    /// </remarks>
    public string? Id { get; set; }

    /// <summary>The controlled file list. When given, the caller owns the signal and writes it back (typically from <see cref="OnFilesChange"/>); the component never writes it.</summary>
    public Signal<IReadOnlyList<BrowserFile>>? Files { get; set; }

    /// <summary>The initial file list when uncontrolled (<see cref="Files"/> is null). Defaults to empty.</summary>
    public IReadOnlyList<BrowserFile>? DefaultFiles { get; set; }

    /// <summary>Called with the new file list on user picks, drops and clears only; never when the caller writes <see cref="Files"/>.</summary>
    public Action<IReadOnlyList<BrowserFile>>? OnFilesChange { get; set; }

    /// <summary>Whether the field is disabled. Publishes <c>data-disabled</c> on the root and every part, disables the input, trigger and clear button, and blocks picks, drops and clears.</summary>
    public Prop<bool> Disabled { get; set; } = false;

    /// <summary>Whether at least one file must be picked before the owning form can be submitted. Publishes <c>data-required</c> on the root and every part and marks the input required.</summary>
    public Prop<bool> Required { get; set; } = false;

    /// <summary>Whether several files may be held at once (the input's <c>multiple</c>). False (the default) keeps only the first picked/dropped file. Read once at build (a plain prop).</summary>
    public bool Multiple { get; set; }

    /// <summary>The input's <c>accept</c> hint for the picker (for example <c>"image/*"</c> or <c>".pdf,.png"</c>). Null publishes no <c>accept</c>. This is a hint only; files are not validated against it.</summary>
    public string? Accept { get; set; }

    /// <summary>The input's <c>name</c>, used when submitting an HTML form; published only while files are held (see the class remarks on clearing). Null publishes no <c>name</c>.</summary>
    public string? Name { get; set; }

    /// <summary>The field's parts: label, input, trigger, drop zone, list, clear button, description and error, in any order.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var explicitId = Id;
        var inputId = string.IsNullOrEmpty(explicitId) ? UseId("file-field") : explicitId!;
        var form = new FormControlState(inputId, Required, Disabled, false);
        var state = new FileFieldState(
            form,
            new Controllable<IReadOnlyList<BrowserFile>>(Files, DefaultFiles ?? new BrowserFile[0]),
            OnFilesChange,
            Multiple,
            Accept,
            Name);
        Provide(FormControlState.Context, form);
        Provide(FileFieldState.Context, state);
        return Div(
            Part.Slot("file-field"),
            Attr("role", "group"),
            FileFieldData.Dataset(state),
            Splat(Attributes),
            ChildContent is null ? Spread() : ChildContent);
    }
}

/// <summary>
/// The label that names the field: the shared <see cref="FormControlLabel"/> (native
/// <c>&lt;label&gt;</c>, <c>for</c> at the file input, own id <c>&lt;id&gt;-label</c>, required
/// indicator) re-marked as <c>data-slot="file-field-label"</c>. Must be used inside a
/// <see cref="FileField"/> (using it outside throws the context error).
/// </summary>
public sealed class FileFieldLabel : Component
{
    /// <summary>The label's text/content.</summary>
    public Slot? ChildContent { get; set; }

    /// <summary>
    /// Optional content for the required indicator (for example <c>*</c>), forwarded to
    /// <see cref="FormControlLabel.RequiredIndicator"/>.
    /// </summary>
    public Slot? RequiredIndicator { get; set; }

    protected override Node Build()
    {
        _ = Use(FileFieldState.Context);
        return new FormControlLabel
        {
            ChildContent = ChildContent,
            RequiredIndicator = RequiredIndicator,
            Attributes = FileFieldData.LabelAttributes("file-field-label", Attributes),
        }.Render();
    }
}

/// <summary>
/// The description that gives the user more information on the field: the shared
/// <see cref="FormControlDescription"/> (id <c>&lt;id&gt;-description</c>) re-marked as
/// <c>data-slot="file-field-description"</c>. While rendered it registers itself, so the
/// input's <c>aria-describedby</c> references it. Must be used inside a <see cref="FileField"/>
/// (using it outside throws the context error).
/// </summary>
public sealed class FileFieldDescription : Component
{
    /// <summary>The description's text/content.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        _ = Use(FileFieldState.Context);
        return new FormControlDescription
        {
            ChildContent = ChildContent,
            Attributes = FileFieldData.LabelAttributes("file-field-description", Attributes),
        }.Render();
    }
}

/// <summary>
/// The error message that tells the user how to fix the field: the shared
/// <see cref="FormControlError"/> (id <c>&lt;id&gt;-error</c>, <c>role="alert"</c>) re-marked as
/// <c>data-slot="file-field-error"</c>. While rendered it registers itself, so the input's
/// <c>aria-describedby</c> references it; the caller controls its presence (typically
/// <c>@if</c> on a validation failure). Must be used inside a <see cref="FileField"/> (using
/// it outside throws the context error).
/// </summary>
/// <remarks>
/// Deviation from Kobalte's naming: Kobalte calls this part <c>ErrorMessage</c>; this library
/// uses <see cref="FileFieldError"/> to match <see cref="FormControlError"/>.
/// </remarks>
public sealed class FileFieldError : Component
{
    /// <summary>The error message's text/content.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        _ = Use(FileFieldState.Context);
        return new FormControlError
        {
            ChildContent = ChildContent,
            Attributes = FileFieldData.LabelAttributes("file-field-error", Attributes),
        }.Render();
    }
}

/// <summary>
/// The native <c>&lt;input type="file"&gt;</c> of a <see cref="FileField"/>: id, <c>name</c>,
/// <c>accept</c>, <c>multiple</c>, <c>disabled</c>/<c>required</c> and
/// <c>aria-invalid</c>/<c>aria-required</c>/<c>aria-disabled</c>/<c>aria-describedby</c> all
/// follow the root reactively, and a <c>change</c> (a picker selection) reports the picked
/// files through the user-change path. The input is visually hidden with the functional
/// inline style (see <see cref="SwitchState.VisuallyHiddenStyle"/>), out of the tab order
/// (<c>tabindex="-1"</c>) and hidden from assistive technology (<c>aria-hidden="true"</c>),
/// so AT users meet only the trigger or the drop zone as the intended controls; keyboard
/// users reach the picker through those parts too, so keep at least one of them in the
/// normal tab order when composing a field.
/// (Kobalte's hidden file input stays tabbable; taking it out of the tab order here is a
/// deliberate deviation, because the trigger/drop zone are this library's keyboard path.)
/// Must be used inside a <see cref="FileField"/> (using it outside throws the context error).
/// </summary>
/// <remarks>
/// Deviation forced by the pinned framework (see <see cref="FileField"/>): on NwUi 0.21.0 the
/// change event carries no files, so the handler reads empty through
/// <see cref="FileFieldState.ReadEventFiles"/> (the documented wiring point) until upstream
/// ships <c>DomEvent.Files</c>. Extra input attributes (<c>webkitdirectory</c>, …) go through
/// the caller's attributes, splatted after the component's own, so a caller-provided
/// <c>name</c> attribute wins over the gated one below.
/// <para>
/// The native picker's value cannot be reset on NwUi 0.21.0, so clearing the file list
/// cannot empty this input's own selection: a form would still submit the picked file.
/// The input's <c>name</c> is therefore published only while the list is non-empty
/// (<c>state.CurrentFiles().Count &gt; 0 ? state.Name : null</c>): after a clear the input
/// has no <c>name</c> and stops contributing to form submission (unless the caller splats
/// its own <c>name</c>, which wins). See <see cref="FileField"/>.
/// </para>
/// </remarks>
public sealed class FileFieldInput : Component
{
    protected override Node Build()
    {
        var state = Use(FileFieldState.Context);
        var form = state.Form;
        var element = Input(
            Id(form.InputId),
            Attr("type", "file"),
            Part.Slot("file-field-input"),
            Attr("aria-hidden", "true"),
            Attr("tabindex", "-1"),
            Style(SwitchState.VisuallyHiddenStyle),
            Attr("name", () => state.CurrentFiles().Count > 0 ? state.Name : null),
            Attr("accept", () => state.Accept),
            Attr("multiple", () => state.Multiple ? "" : null),
            Attr("disabled", () => form.Disabled.Value ? "" : null),
            Attr("required", () => form.Required.Value ? "" : null),
            Attr("aria-invalid", () => form.AriaInvalid()),
            Attr("aria-required", () => form.AriaRequired()),
            Attr("aria-disabled", () => form.Disabled.Value ? "true" : null),
            Attr("aria-describedby", () => form.DescribedBy()),
            FileFieldData.Dataset(state),
            Splat(Attributes),
            OnChange(e => state.HandleFiles(FileFieldState.ReadEventFiles(e))));
        state.InputElement = element;
        OnCleanup(() =>
        {
            if (ReferenceEquals(state.InputElement, element)) state.InputElement = null;
        });
        return element;
    }
}

/// <summary>
/// The button that opens the picker: a native <c>&lt;button type="button"&gt;</c> that clicks
/// the hidden <see cref="FileFieldInput"/> (through <c>Element.Call("click")</c>), disabled
/// while the field is disabled. Without content it shows <c>Choose files</c> (resolved
/// through the nearest <see cref="I18nProvider"/> under <see cref="I18nKeys.FileFieldChooseFiles"/>).
/// Must be used inside a <see cref="FileField"/> (using it
/// outside throws the context error).
/// </summary>
public sealed class FileFieldTrigger : Component
{
    /// <summary>The button's content. Without it the button shows <c>Choose files</c>.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var state = Use(FileFieldState.Context);
        var form = state.Form;
        return Html.Button(
            Attr("type", "button"),
            Part.Slot("file-field-trigger"),
            Attr("disabled", () => form.Disabled.Value ? "" : null),
            FileFieldData.Dataset(state),
            Splat(Attributes),
            OnClick(() =>
            {
                if (!form.Disabled.Value) state.InputElement?.Call("click");
            }),
            ChildContent is null ? (Content)Text(I18n.Translate(I18nKeys.FileFieldChooseFiles, "Choose files")) : ChildContent);
    }
}

/// <summary>
/// The drop zone: a <c>&lt;div role="button" tabindex="0"&gt;</c> that publishes
/// <c>data-dragging="true|false"</c> while files are dragged over it (dragenter/dragover set
/// it, dragleave/drop clear it; enter/leave between children are counted so moving over a
/// child does not flicker), opens the picker on click or Enter/Space, and reports dropped
/// files through the user-change path. While disabled it is <c>aria-disabled</c>, leaves the
/// tab order, and ignores drags, drops and activation. Without content it shows
/// <c>Drop files here</c> (resolved through the nearest <see cref="I18nProvider"/> under
/// <see cref="I18nKeys.FileFieldDropFiles"/>). Must be used inside a
/// <see cref="FileField"/> (using it outside throws the context error).
/// </summary>
/// <remarks>
/// Deviations from Kobalte: the default drag/drop behavior is prevented with the plain
/// <c>PreventDefault</c> listener flag on dragenter/dragover/drop, because the pinned NwUi
/// 0.21.0 has no files-only <c>PreventDefaultFiles</c> flag (upstream carries it unreleased);
/// the drop itself reads files through <see cref="FileFieldState.ReadEventFiles"/> (empty on
/// 0.21; see <see cref="FileField"/>). There is no <c>aria-label="dropzone"</c> (Kobalte
/// hard-codes one): give the zone its accessible name through its content or a caller
/// <c>aria-label</c> attribute. When the zone wraps a <see cref="FileFieldTrigger"/>, both
/// open the picker (Kobalte stop-propagates); place them side by side to avoid a double open
/// attempt, which is harmless (the second click lands on an already-opening dialog).
/// Deferred accessibility item: Space on the focused zone opens the picker but does not
/// prevent the page scroll Space causes on a focused non-button element, because preventing
/// the default only for Space/Enter needs per-key <c>preventDefault</c> support from the
/// framework (<c>ListenerFlags</c> prevent-default is unconditional for a listener).
/// </remarks>
public sealed class FileFieldDropZone : Component
{
    /// <summary>The zone's content (an instruction, typically with a <see cref="FileFieldTrigger"/> beside or inside it). Without it the zone shows <c>Drop files here</c>.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var state = Use(FileFieldState.Context);
        var form = state.Form;
        var dragging = new Signal<bool>(false);
        var depth = 0;

        void OpenPicker()
        {
            if (!form.Disabled.Value) state.InputElement?.Call("click");
        }

        return Div(
            Attr("role", "button"),
            Part.Slot("file-field-dropzone"),
            Attr("tabindex", () => form.Disabled.Value ? "-1" : "0"),
            Attr("aria-disabled", () => form.Disabled.Value ? "true" : null),
            Attr("data-dragging", () => dragging.Value ? "true" : "false"),
            FileFieldData.Dataset(state),
            Splat(Attributes),
            OnClick(() => OpenPicker()),
            OnKeyDown(e =>
            {
                if (e.Key == "Enter" || e.Key == " ")
                {
                    OpenPicker();
                }
            }),
            On("dragenter", () =>
            {
                if (form.Disabled.Value) return;
                depth++;
                dragging.Value = true;
            }, ListenerFlags.PreventDefault),
            On("dragover", () =>
            {
                if (form.Disabled.Value) return;
                dragging.Value = true;
            }, ListenerFlags.PreventDefault),
            On("dragleave", () =>
            {
                if (depth > 0) depth--;
                if (depth == 0) dragging.Value = false;
            }),
            On("drop", e =>
            {
                depth = 0;
                dragging.Value = false;
                if (form.Disabled.Value) return;
                state.HandleFiles(FileFieldState.ReadEventFiles(e));
            }, ListenerFlags.PreventDefault),
            ChildContent is null ? (Content)Text(I18n.Translate(I18nKeys.FileFieldDropFiles, "Drop files here")) : ChildContent);
    }
}

/// <summary>
/// The list of held files: a <c>&lt;ul&gt;</c> rendering one <see cref="FileFieldItem"/> per
/// held file, keyed by the file's dedupe key (name+size+last-modified; see
/// <see cref="FileFieldState.KeyFor"/>), following the root's file list reactively. The
/// <see cref="Item"/> slot is forwarded to every item. Must be used inside a
/// <see cref="FileField"/> (using it outside throws the context error).
/// </summary>
/// <remarks>
/// Deviation from Kobalte, whose <c>ItemList</c> takes a render function for its children and
/// provides a per-item context to <c>ItemName</c>/<c>ItemSize</c>/delete parts: here the list
/// renders the items itself and customization is the one <see cref="Item"/> slot on each
/// <see cref="FileFieldItem"/>.
/// </remarks>
public sealed class FileFieldList : Component
{
    /// <summary>
    /// The item content, receiving each held file. Forwarded to every rendered
    /// <see cref="FileFieldItem"/>; without it each item shows the file's name and
    /// human-readable size.
    /// </summary>
    public Slot<BrowserFile>? Item { get; set; }

    protected override Node Build()
    {
        var state = Use(FileFieldState.Context);
        var itemSlot = Item;
        return Ul(
            Part.Slot("file-field-list"),
            FileFieldData.Dataset(state),
            Splat(Attributes),
            Each(
                () => state.CurrentFiles(),
                file => FileFieldState.KeyFor(file),
                file => new FileFieldItem
                {
                    File = file,
                    Item = itemSlot,
                }.Render()));
    }
}

/// <summary>
/// One held file: an <c>&lt;li&gt;</c> whose content is the <see cref="Item"/> slot rendered
/// for its <see cref="File"/>, or (without a slot) the file's name
/// (<c>data-slot="file-field-item-name"</c>) and human-readable size
/// (<c>data-slot="file-field-item-size"</c>, see <see cref="FileFieldState.FormatSize"/>).
/// Normally rendered by <see cref="FileFieldList"/>, which sets <see cref="File"/>; used
/// directly it renders its own <see cref="File"/>. Must be used inside a
/// <see cref="FileField"/> (using it outside throws the context error).
/// </summary>
public sealed class FileFieldItem : Component
{
    /// <summary>The file this item shows. Set by <see cref="FileFieldList"/>; used directly, this is the item's file. Null renders an empty item.</summary>
    public BrowserFile? File { get; set; }

    /// <summary>The item content, receiving <see cref="File"/>. Without it the item shows the file's name and size.</summary>
    public Slot<BrowserFile>? Item { get; set; }

    protected override Node Build()
    {
        var state = Use(FileFieldState.Context);
        var file = File;
        Content content;
        if (file is not null && Item is not null)
        {
            content = Item.With(file);
        }
        else if (file is not null)
        {
            content = Span(
                Span(
                    Part.Slot("file-field-item-name"),
                    Text(file.Name)),
                Text(" ("),
                Span(
                    Part.Slot("file-field-item-size"),
                    Text(FileFieldState.FormatSize(file.Size))),
                Text(")"));
        }
        else
        {
            content = Spread();
        }

        return Li(
            Part.Slot("file-field-item"),
            FileFieldData.Dataset(state),
            Splat(Attributes),
            content);
    }
}

/// <summary>
/// The clear button: a native <c>&lt;button type="button"&gt;</c> rendered only while files
/// are held. Clicking empties the list through the user-change path and fires the root's
/// <see cref="FileField.OnFilesChange"/>. Without content it shows <c>Clear</c> (resolved
/// through the nearest <see cref="I18nProvider"/> under <see cref="I18nKeys.FileFieldClear"/>). Must be
/// used inside a <see cref="FileField"/> (using it outside throws the context error).
/// </summary>
/// <remarks>
/// A component builds exactly one root node, so the button sits in a bare wrapper
/// <c>&lt;span&gt;</c> (no slot, no attributes of its own) that is always present; the button
/// (the part consumers style) appears and leaves with the file list. The caller's
/// attributes land on the button.
/// </remarks>
public sealed class FileFieldClear : Component
{
    /// <summary>The button's accessible name. Null (the default) resolves through the nearest <see cref="I18nProvider"/> under <see cref="I18nKeys.FileFieldClearFiles"/> (English <c>"Clear files"</c>); a caller <c>aria-label</c> attribute wins over it.</summary>
    public string? Label { get; set; }

    /// <summary>The button's content. Without it the button shows <c>Clear</c>.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var state = Use(FileFieldState.Context);
        var form = state.Form;
        var label = Label ?? I18n.Translate(I18nKeys.FileFieldClearFiles, "Clear files");
        return Span(
            When(
                () => state.HasFiles(),
                () => Html.Button(
                    Attr("type", "button"),
                    Part.Slot("file-field-clear"),
                    Attr("aria-label", label),
                    Attr("disabled", () => form.Disabled.Value ? "" : null),
                    FileFieldData.Dataset(state),
                    Splat(Attributes),
                    OnClick(() => state.Clear()),
                    ChildContent is null ? (Content)Text(I18n.Translate(I18nKeys.FileFieldClear, "Clear")) : ChildContent)));
    }
}
