using NetWasm.UI;
using NetWasm.UI.BareComponents.Forms;
using NetWasm.UI.BareComponents.Internal;
using NetWasm.UI.Reactive;
using NetWasm.UI.Testing;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents.Tests;

/// <summary>
/// Covers <see cref="FileField"/> and its parts: markup and ARIA wiring, the file list and
/// items (default name/size rendering and the item slot), size formatting, clear, the
/// controlled/uncontrolled files triple, the drop zone's dragging state and file delivery,
/// and the pick merge rules (single replaces, multiple appends and de-duplicates) through
/// the state path and through event delivery (<see cref="DomEvent.Files"/>).
/// </summary>
public class FileFieldTests
{
    private static readonly DateTimeOffset Modified = new(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);

    private static BrowserFile MakeFile(string name, long size) =>
        new(name, size, "text/plain", Modified);

    private static FileFieldLabel MakeLabel(string text = "Attachments") => new()
    {
        ChildContent = new Slot(() => Text(text)),
    };

    private static FileFieldDescription MakeDescription(string text = "PDF or PNG.") => new()
    {
        ChildContent = new Slot(() => Text(text)),
    };

    private static FileFieldError MakeError(string text = "Pick a file.") => new()
    {
        ChildContent = new Slot(() => Text(text)),
    };

    private static FileFieldInput MakeInput() => new();

    private static FileFieldTrigger MakeTrigger() => new();

    private static FileFieldDropZone MakeDropZone() => new()
    {
        ChildContent = new Slot(() => Text("Drop here")),
    };

    private static FileFieldList MakeList(Slot<BrowserFile>? item = null) => new() { Item = item };

    private static FileFieldClear MakeClear() => new();

    private static FileField Root(string? id, Content[] parts, Signal<IReadOnlyList<BrowserFile>>? files = null,
        IReadOnlyList<BrowserFile>? defaultFiles = null,
        Action<IReadOnlyList<BrowserFile>>? onFilesChange = null,
        bool multiple = false, string? accept = null, string? name = null,
        bool required = false, bool disabled = false) => new()
    {
        Id = id,
        Files = files,
        DefaultFiles = defaultFiles,
        OnFilesChange = onFilesChange,
        Multiple = multiple,
        Accept = accept,
        Name = name,
        Required = required,
        Disabled = disabled,
        ChildContent = new Slot(() => parts),
    };

    private static string[] Names(IReadOnlyList<BrowserFile> files)
    {
        var names = new string[files.Count];
        for (var i = 0; i < files.Count; i++) names[i] = files[i].Name;
        return names;
    }

    [Fact]
    public void Renders_root_label_input_trigger_dropzone_list_items_clear_description_and_error()
    {
        var notes = MakeFile("notes.txt", 2048);
        var photo = MakeFile("photo.png", 512);
        using var r = TestRenderer.Render(Root("files", new Content[]
        {
            MakeLabel(), MakeInput(), MakeTrigger(), MakeDropZone(), MakeList(), MakeClear(),
            MakeDescription(), MakeError(),
        }, defaultFiles: new[] { notes, photo }, multiple: true, accept: ".txt,.png",
            name: "attachments", required: true));

        var root = r.Find("[data-slot=file-field]");
        Assert.Equal("div", root.Tag);
        Assert.Equal("group", root.GetAttribute("role"));
        Assert.True(root.HasAttribute("data-required"));

        var label = r.Find("label[data-slot=file-field-label]");
        Assert.Equal("files-label", label.GetAttribute("id"));
        Assert.Equal("files", label.GetAttribute("for"));

        var input = r.Find("input[data-slot=file-field-input]");
        Assert.Equal("files", input.GetAttribute("id"));
        Assert.Equal("file", input.GetAttribute("type"));
        Assert.Equal(".txt,.png", input.GetAttribute("accept"));
        Assert.True(input.HasAttribute("multiple"));
        Assert.Equal("attachments", input.GetAttribute("name"));
        Assert.True(input.HasAttribute("required"));
        Assert.Equal("files-description files-error", input.GetAttribute("aria-describedby"));

        var trigger = r.Find("button[data-slot=file-field-trigger]");
        Assert.Equal("Choose files", trigger.Text);
        Assert.False(trigger.HasAttribute("disabled"));

        var dropzone = r.Find("[data-slot=file-field-dropzone]");
        Assert.Equal("button", dropzone.GetAttribute("role"));
        Assert.Equal("0", dropzone.GetAttribute("tabindex"));
        Assert.Equal("false", dropzone.GetAttribute("data-dragging"));

        var list = r.Find("ul[data-slot=file-field-list]");
        Assert.NotNull(list);
        var items = r.FindAll("[data-slot=file-field-item]");
        Assert.Equal(2, items.Count);
        Assert.Equal("notes.txt (2 KB)", items[0].Text);
        Assert.Equal("photo.png (512 B)", items[1].Text);
        Assert.Equal("notes.txt", r.Find("[data-slot=file-field-item-name]").Text);
        Assert.Equal("2 KB", r.Find("[data-slot=file-field-item-size]").Text);

        Assert.Equal("Clear", r.Find("[data-slot=file-field-clear]").Text);
    }

    [Fact]
    public void Single_mode_input_has_no_multiple_attribute_and_the_list_follows_the_files()
    {
        using var r = TestRenderer.Render(Root("files", new Content[] { MakeInput(), MakeList() },
            defaultFiles: new[] { MakeFile("a.txt", 1) }));

        Assert.False(r.Find("input").HasAttribute("multiple"));
        Assert.False(r.Find("input").HasAttribute("accept"));
        Assert.Single(r.FindAll("[data-slot=file-field-item]"));
    }

    [Fact]
    public void No_files_render_an_empty_list_and_no_clear_button()
    {
        using var r = TestRenderer.Render(Root("files", new Content[] { MakeList(), MakeClear() }));

        Assert.NotNull(r.Find("ul[data-slot=file-field-list]"));
        Assert.Empty(r.FindAll("[data-slot=file-field-item]"));
        Assert.Empty(r.FindAll("[data-slot=file-field-clear]"));
    }

    [Fact]
    public void The_item_slot_receives_each_file()
    {
        var slot = new Slot<BrowserFile>(file => Text("File: " + file.Name));
        using var r = TestRenderer.Render(Root("files", new Content[] { MakeList(slot) },
            defaultFiles: new[] { MakeFile("a.txt", 1), MakeFile("b.txt", 2) }));

        var items = r.FindAll("[data-slot=file-field-item]");
        Assert.Equal(2, items.Count);
        Assert.Equal("File: a.txt", items[0].Text);
        Assert.Equal("File: b.txt", items[1].Text);
        Assert.Empty(r.FindAll("[data-slot=file-field-item-name]"));
    }

    [Fact]
    public void Clear_empties_the_list_through_the_user_path_and_fires_the_callback()
    {
        var changes = new List<IReadOnlyList<BrowserFile>>();
        using var r = TestRenderer.Render(Root("files", new Content[] { MakeList(), MakeClear() },
            defaultFiles: new[] { MakeFile("a.txt", 1) }, onFilesChange: changes.Add));

        r.Click(r.Find("[data-slot=file-field-clear]"));

        Assert.Single(changes);
        Assert.Empty(changes[0]);
        Assert.Empty(r.FindAll("[data-slot=file-field-item]"));
        Assert.Empty(r.FindAll("[data-slot=file-field-clear]"));
    }

    [Fact]
    public void The_input_name_is_published_only_while_files_are_held_and_clear_removes_it()
    {
        // Clearing the list does not reset the native picker's own selection, so the
        // input's name is gated on a non-empty list: after Clear the input submits nothing.
        using var r = TestRenderer.Render(Root("files", new Content[] { MakeInput(), MakeClear() },
            defaultFiles: new[] { MakeFile("a.txt", 1) }, name: "attachments"));

        var input = r.Find("input[data-slot=file-field-input]");
        Assert.Equal("attachments", input.GetAttribute("name"));

        r.Click(r.Find("[data-slot=file-field-clear]"));
        Assert.False(input.HasAttribute("name"));
    }

    [Fact]
    public void Controlled_files_are_owned_by_the_caller_and_a_rejected_clear_resyncs()
    {
        var files = new Signal<IReadOnlyList<BrowserFile>>(new[] { MakeFile("a.txt", 1) });
        var changes = new List<IReadOnlyList<BrowserFile>>();
        var writeBack = false;
        using var r = TestRenderer.Render(Root("files", new Content[] { MakeList(), MakeClear() },
            files: files,
            onFilesChange: v =>
            {
                changes.Add(v);
                if (writeBack) files.Value = v;
            }));

        Assert.Single(r.FindAll("[data-slot=file-field-item]"));
        Assert.Empty(changes);

        // Rejected clear: callback fires, signal and list stay.
        r.Click(r.Find("[data-slot=file-field-clear]"));
        Assert.Single(changes);
        Assert.Empty(changes[0]);
        Assert.Single(r.FindAll("[data-slot=file-field-item]"));

        // Caller writes are not user changes.
        files.Value = new BrowserFile[0];
        Assert.Single(changes);
        Assert.Empty(r.FindAll("[data-slot=file-field-item]"));

        files.Value = new[] { MakeFile("b.txt", 2) };
        writeBack = true;
        r.Click(r.Find("[data-slot=file-field-clear]"));
        Assert.Empty(files.Peek());
    }

    [Fact]
    public void The_state_path_merges_picks_single_replaces_multiple_appends_and_dedupes()
    {
        var a = MakeFile("a.txt", 100);
        var b = MakeFile("b.txt", 200);
        var c = MakeFile("c.txt", 300);
        var aAgain = MakeFile("a.txt", 100); //_same name+size+date as a: dedupes.

        // Multiple mode.
        var multiForm = new FormControlState("files", false, false, false);
        var multiFiles = new Controllable<IReadOnlyList<BrowserFile>>(null, new BrowserFile[0]);
        var multiChanges = new List<IReadOnlyList<BrowserFile>>();
        var multi = new FileFieldState(multiForm, multiFiles, multiChanges.Add, true, null, null);

        multi.HandleFiles(new[] { a, b });
        Assert.Equal(new[] { "a.txt", "b.txt" }, Names(multiFiles.Signal.Peek()));

        multi.HandleFiles(new[] { aAgain, c });
        Assert.Equal(new[] { "a.txt", "b.txt", "c.txt" }, Names(multiFiles.Signal.Peek()));
        Assert.Equal(2, multiChanges.Count);

        // A pick containing only duplicates returns the existing list itself and
        // fires no files-change callback for the unchanged list.
        var held = multiFiles.Signal.Peek();
        Assert.Same(held, FileFieldState.MergeFiles(held, new[] { aAgain }, true));
        multi.HandleFiles(new[] { aAgain });
        Assert.Equal(2, multiChanges.Count);
        Assert.Equal(new[] { "a.txt", "b.txt", "c.txt" }, Names(multiFiles.Signal.Peek()));

        // An empty pick reports nothing.
        multi.HandleFiles(new BrowserFile[0]);
        Assert.Equal(2, multiChanges.Count);

        // Single mode replaces with the first file; empty keeps the current list.
        var singleForm = new FormControlState("files", false, false, false);
        var singleFiles = new Controllable<IReadOnlyList<BrowserFile>>(null, new BrowserFile[0]);
        var singleChanges = new List<IReadOnlyList<BrowserFile>>();
        var single = new FileFieldState(singleForm, singleFiles, singleChanges.Add, false, null, null);

        single.HandleFiles(new[] { a, b });
        Assert.Equal(new[] { "a.txt" }, Names(singleFiles.Signal.Peek()));

        single.HandleFiles(new BrowserFile[0]);
        Assert.Equal(new[] { "a.txt" }, Names(singleFiles.Signal.Peek()));
        Assert.Single(singleChanges);

        single.HandleFiles(new[] { c });
        Assert.Equal(new[] { "c.txt" }, Names(singleFiles.Signal.Peek()));
        Assert.Equal(2, singleChanges.Count);
    }

    [Fact]
    public void The_state_path_ignores_picks_and_clears_while_disabled()
    {
        var form = new FormControlState("files", false, true, false);
        var files = new Controllable<IReadOnlyList<BrowserFile>>(null, new[] { MakeFile("a.txt", 1) });
        var changes = new List<IReadOnlyList<BrowserFile>>();
        var state = new FileFieldState(form, files, changes.Add, true, null, null);

        state.HandleFiles(new[] { MakeFile("b.txt", 2) });
        state.Clear();

        Assert.Empty(changes);
        Assert.Equal(new[] { "a.txt" }, Names(files.Signal.Peek()));
    }

    [Fact]
    public void The_dropzone_publishes_dragging_state_across_enter_leave_and_drop()
    {
        var changes = new List<IReadOnlyList<BrowserFile>>();
        using var r = TestRenderer.Render(Root("files", new Content[] { MakeDropZone() },
            onFilesChange: changes.Add));

        var zone = r.Find("[data-slot=file-field-dropzone]");
        Assert.Equal("false", zone.GetAttribute("data-dragging"));

        r.Dispatch(zone, new DomEvent("dragenter"));
        Assert.Equal("true", zone.GetAttribute("data-dragging"));

        r.Dispatch(zone, new DomEvent("dragover"));
        Assert.Equal("true", zone.GetAttribute("data-dragging"));

        r.Dispatch(zone, new DomEvent("dragleave"));
        Assert.Equal("false", zone.GetAttribute("data-dragging"));

        r.Dispatch(zone, new DomEvent("dragenter"));
        Assert.Equal("true", zone.GetAttribute("data-dragging"));

        r.Dispatch(zone, new DomEvent("drop"));
        Assert.Equal("false", zone.GetAttribute("data-dragging"));
        // A drop that carries no files reports nothing.
        Assert.Empty(changes);

        var dropped = MakeFile("dropped.txt", 5);
        r.Dispatch(zone, new DomEvent("drop") { Files = new[] { dropped } });
        Assert.Single(changes);
        Assert.Equal("dropped.txt", changes[0][0].Name);
    }

    [Fact]
    public void A_change_event_with_no_files_reports_nothing_and_never_throws()
    {
        var changes = new List<IReadOnlyList<BrowserFile>>();
        using var r = TestRenderer.Render(Root("files", new Content[] { MakeInput(), MakeList() },
            onFilesChange: changes.Add));

        r.Dispatch(r.Find("input"), new DomEvent("change"));
        Assert.Empty(changes);
        Assert.Empty(r.FindAll("[data-slot=file-field-item]"));
    }

    [Fact]
    public void Input_change_and_drop_deliver_the_files_the_event_carries()
    {
        var changes = new List<IReadOnlyList<BrowserFile>>();
        using var r = TestRenderer.Render(Root("files",
            new Content[] { MakeInput(), MakeList(), MakeDropZone() },
            onFilesChange: changes.Add, multiple: true));

        var picked = MakeFile("picked.txt", 10);
        r.Dispatch(r.Find("input"), new DomEvent("change") { Files = new[] { picked } });
        Assert.Single(changes);
        Assert.Equal("picked.txt", changes[0][0].Name);
        Assert.Equal("picked.txt (10 B)", r.Find("[data-slot=file-field-item]").Text);

        var dropped = MakeFile("dropped.txt", 20);
        r.Dispatch(r.Find("[data-slot=file-field-dropzone]"), new DomEvent("drop") { Files = new[] { dropped } });
        Assert.Equal(2, changes.Count);
        Assert.Equal(new[] { "picked.txt", "dropped.txt" }, Names(changes[1]));
        Assert.Equal(2, r.FindAll("[data-slot=file-field-item]").Count);
    }

    [Fact]
    public void Trigger_and_clear_clicks_do_not_throw_without_an_input_part()
    {
        using var r = TestRenderer.Render(Root("files", new Content[] { MakeTrigger(), MakeClear() },
            defaultFiles: new[] { MakeFile("a.txt", 1) }));

        r.Click(r.Find("[data-slot=file-field-trigger]"));
        r.Click(r.Find("[data-slot=file-field-clear]"));
        Assert.Empty(r.FindAll("[data-slot=file-field-clear]"));
    }

    [Fact]
    public void Disabled_publishes_state_and_blocks_clear()
    {
        var changes = new List<IReadOnlyList<BrowserFile>>();
        using var r = TestRenderer.Render(Root("files", new Content[]
        {
            MakeInput(), MakeTrigger(), MakeDropZone(), MakeList(), MakeClear(),
        }, defaultFiles: new[] { MakeFile("a.txt", 1) }, disabled: true, onFilesChange: changes.Add));

        var input = r.Find("input[data-slot=file-field-input]");
        Assert.True(input.HasAttribute("disabled"));
        Assert.Equal("true", input.GetAttribute("aria-disabled"));
        Assert.True(r.Find("[data-slot=file-field]").HasAttribute("data-disabled"));
        Assert.True(r.Find("[data-slot=file-field-trigger]").HasAttribute("disabled"));

        var zone = r.Find("[data-slot=file-field-dropzone]");
        Assert.Equal("-1", zone.GetAttribute("tabindex"));
        Assert.Equal("true", zone.GetAttribute("aria-disabled"));

        var clear = r.Find("[data-slot=file-field-clear]");
        Assert.True(clear.HasAttribute("disabled"));
        r.Click(clear);
        Assert.Empty(changes);
        Assert.Single(r.FindAll("[data-slot=file-field-item]"));
    }

    [Fact]
    public void The_callers_attributes_land_on_the_root()
    {
        var root = Root("files", new Content[] { MakeList() });
        root.Attributes = new Content[] { Attr("data-testid", "the-root") };
        using var r = TestRenderer.Render(root);

        Assert.Equal("file-field", r.Find("[data-testid=the-root]").GetAttribute("data-slot"));
    }

    [Fact]
    public void A_part_outside_a_FileField_throws_the_context_error()
    {
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(MakeLabel()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(MakeInput()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(MakeTrigger()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(MakeDropZone()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(MakeList()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(new FileFieldItem()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(MakeClear()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(MakeDescription()));
        Assert.Throws<InvalidOperationException>(() => TestRenderer.Render(MakeError()));
    }

    [Fact]
    public void Size_formatting_is_invariant_ascii()
    {
        Assert.Equal("0 B", FileFieldState.FormatSize(0));
        Assert.Equal("512 B", FileFieldState.FormatSize(512));
        Assert.Equal("1023 B", FileFieldState.FormatSize(1023));
        Assert.Equal("1 KB", FileFieldState.FormatSize(1024));
        Assert.Equal("1.5 KB", FileFieldState.FormatSize(1536));
        Assert.Equal("1 MB", FileFieldState.FormatSize(1024 * 1024));
        Assert.Equal("2.5 MB", FileFieldState.FormatSize(1024 * 1024 * 5 / 2));
        Assert.Equal("1 GB", FileFieldState.FormatSize(1024L * 1024 * 1024));
    }

    [Fact]
    public void ReadEventFiles_returns_the_files_the_event_carries()
    {
        var file = MakeFile("a.txt", 3);
        var carried = FileFieldState.ReadEventFiles(new DomEvent("drop") { Files = new[] { file } });
        Assert.Single(carried);
        Assert.Same(file, carried[0]);

        Assert.Empty(FileFieldState.ReadEventFiles(new DomEvent("change")));
    }
}
