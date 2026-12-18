using System;
using NetWasm.UI;
using NetWasm.UI.BareComponents.Internal;
using NetWasm.UI.Reactive;
using static NetWasm.UI.Html;

namespace NetWasm.UI.BareComponents;

/// <summary>
/// What the parts of a <see cref="DropdownMenu"/> share: the open signal the menu primitive
/// drives, the caller's change callback (deduplicated against the last reported value, like
/// <see cref="ContextMenuState"/>), and the coordinator of the submenus directly inside the
/// content. Internal: callers talk to the parts only, and a dropdown menu part used outside
/// a <see cref="DropdownMenu"/> throws when it reads this context.
/// </summary>
internal sealed class DropdownMenuState
{
    /// <summary>The context the <see cref="DropdownMenu"/> root provides and its parts read.</summary>
    public static readonly Context<DropdownMenuState> Context = new("NetWasm.UI.BareComponents.DropdownMenu");

    private readonly Signal<bool> open;
    private readonly Action<bool>? onOpenChange;
    private bool lastReported;

    /// <summary>Creates the shared dropdown-menu state.</summary>
    /// <param name="open">The open signal handed to the menu primitive (the caller's, or one seeded from <see cref="DropdownMenu.DefaultOpen"/>).</param>
    /// <param name="onOpenChange">The caller's change callback, fired only for user changes.</param>
    public DropdownMenuState(Signal<bool> open, Action<bool>? onOpenChange)
    {
        this.open = open;
        this.onOpenChange = onOpenChange;
        lastReported = open.Peek();
    }

    /// <summary>The open signal shared with the menu primitive.</summary>
    public Signal<bool> OpenSignal => open;

    /// <summary>The coordinator of the submenus directly inside the content.</summary>
    public SubmenuCoordinator Coordinator { get; } = new();

    /// <summary>
    /// A user change from inside the menu (a submenu item selection): closes every submenu
    /// and writes the shared signal closed, reporting through the caller's callback if it
    /// is a change. The primitive is not re-entered; it shares the signal, so its views follow.
    /// </summary>
    public void CloseTreeFromSubmenu() => SetOpen(false);

    /// <summary>
    /// A user change of the menu itself: closes every submenu first (on close), writes the
    /// shared signal and reports, if it is a change.
    /// </summary>
    /// <param name="value">The new open state.</param>
    public void SetOpen(bool value)
    {
        if (open.Peek() == value)
        {
            return;
        }

        if (!value)
        {
            Coordinator.Entered(null);
        }

        open.Value = value;
        Report(value);
    }

    /// <summary>
    /// Adopt a change the primitive already made and reported through its own callback
    /// (the trigger, Escape, Tab, a light dismiss, an item selection): the signal is
    /// already written, so this closes any open submenus on close and forwards the report
    /// to the caller once.
    /// </summary>
    /// <param name="value">The state the primitive just set.</param>
    public void PrimitiveChanged(bool value)
    {
        if (!value)
        {
            Coordinator.Entered(null);
        }

        Report(value);
    }

    private void Report(bool value)
    {
        if (value == lastReported)
        {
            return;
        }

        lastReported = value;
        onOpenChange?.Invoke(value);
    }
}

/// <summary>
/// The root of a compound dropdown menu (modeled on Kobalte's <c>DropdownMenu.Root</c> and the
/// WAI-ARIA menu-button pattern): a menu of actions opened from its trigger button, built on the
/// <c>NwUi.Primitives.Menu</c> root; it wraps that root, wires the open state through it and
/// renders the trigger and content around it. The content is a native <c>popover="auto"</c>
/// element in the top layer, placed next to the trigger from <see cref="DropdownMenuContent"/>'s
/// placement props; a click outside, Escape and Tab close it, an item selection closes it (unless
/// the item's <c>OnSelect</c> sets <c>KeepOpen</c>), and focus returns to the trigger on close.
/// The items use roving tabindex: ArrowUp/ArrowDown, Home and End move between them (wrapping,
/// skipping disabled items), typing moves through <c>TextValue</c> typeahead, and Enter/Space
/// select. Items can open a submenu (<see cref="DropdownMenuSub"/>): its trigger is a row of
/// this menu, and selecting inside the submenu closes the whole menu tree.
/// </summary>
/// <remarks>
/// <para>
/// Controlled and uncontrolled follow the library's ownable-state convention: <see cref="Open"/>
/// is the caller's signal when given one, otherwise the menu keeps its own state seeded from
/// <see cref="DefaultOpen"/>; <see cref="OnOpenChange"/> reports only changes the user made
/// (trigger, Escape, Tab, outside click, item selection), never one the caller made by writing
/// the signal. On a user change the primitive also writes the caller's signal, so
/// <c>@bind-Open</c> tracks both directions. State is published as <c>data-state</c> on the root,
/// trigger and content (not Kobalte's <c>data-expanded</c>/<c>data-closed</c> pair).
/// </para>
/// <para>
/// Deviations from Kobalte: submenu placement is computed locally next to the sub trigger
/// row (the primitive anchors its panel to its own trigger element, which a sub trigger
/// row is not; see <see cref="DropdownMenuSubContent"/>). Kobalte's pointer grace area for
/// submenus is ported (the pointer may cross parent items while travelling diagonally from a
/// sub trigger into its open panel for <see cref="SubmenuCoordinator.GraceMs"/>); the
/// sub trigger still omits <c>aria-controls</c> because the nested primitive generates the
/// panel id and the core cannot read or set it. There are likewise no <c>Portal</c>,
/// <c>Arrow</c>, <c>Icon</c>, <c>ItemLabel</c>,
/// <c>ItemDescription</c> or <c>GroupLabel</c> parts (the content is already in the top layer;
/// item text, icons and descriptions are plain content inside the item, and a group is named
/// with a <see cref="DropdownMenuLabel"/> given an <c>id</c> plus <c>aria-labelledby</c> on the
/// <see cref="DropdownMenuGroup"/>); there is no <c>modal</c>, <c>preventScroll</c>,
/// <c>forceMount</c> or <c>id</c> prop, and no <c>onOpenAutoFocus</c>/<c>onCloseAutoFocus</c>/
/// <c>onEscapeKeyDown</c>/outside-interaction handler props on the content (the primitive does
/// not expose them); the placement props live on <see cref="DropdownMenuContent"/> as separate
/// <c>Side</c>/<c>Align</c> strings from the primitive rather than one composite
/// <c>placement</c> on the root; checkbox and radio items close the menu on selection unless
/// their <c>OnSelect</c> sets <c>KeepOpen</c> (Kobalte defaults them to staying open, but the
/// primitive closes uniformly); there is no indeterminate checkbox state; typeahead needs an
/// explicit <c>TextValue</c> on each item (items without one are skipped until the primitive
/// reads rendered text), and there is no <c>as</c> polymorphism (library-wide v1 decision). A
/// part used outside a <see cref="DropdownMenu"/> throws (<c>No value provided for context
/// 'NetWasm.UI.BareComponents.DropdownMenu'</c>).
/// </para>
/// </remarks>
public sealed class DropdownMenu : Component
{
    /// <summary>The controlled open state, owned by the caller. Leave it null (the default) to let the menu keep its own.</summary>
    public Signal<bool>? Open { get; set; }

    /// <summary>The initial open state when <see cref="Open"/> is not set.</summary>
    public bool DefaultOpen { get; set; }

    /// <summary>Called with the new state when the user opens or closes the menu; never when the caller writes <see cref="Open"/>.</summary>
    public Action<bool>? OnOpenChange { get; set; }

    /// <summary>The menu's parts: a <see cref="DropdownMenuTrigger"/> and a <see cref="DropdownMenuContent"/>.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var state = new DropdownMenuState(Open ?? new Signal<bool>(DefaultOpen), OnOpenChange);
        Provide(DropdownMenuState.Context, state);
        return new NetWasm.UI.Primitives.Menu
        {
            // The shared signal is passed as Open, so DefaultOpen is already reflected in it;
            // the primitive's own callback re-enters through PrimitiveChanged (adopt and report once).
            Open = state.OpenSignal,
            OnOpenChange = state.PrimitiveChanged,
            Attributes = Part.WithSlot("dropdown-menu", Attributes),
            ChildContent = ChildContent,
        }.Render();
    }
}

/// <summary>
/// The button that opens and closes the <see cref="DropdownMenuContent"/>, and the anchor it is
/// placed next to: a native <c>&lt;button&gt;</c> from the primitive, with
/// <c>aria-haspopup="menu"</c>, a reactive <c>aria-expanded</c> and <c>aria-controls</c> pointing
/// at the content, plus <c>data-state</c>. Clicking toggles it; Enter and Space open it on the
/// first item, ArrowDown on the first and ArrowUp on the last; a pointer opens it with the menu
/// itself focused. The menu labels itself with the trigger, so the trigger keeps its own
/// <c>id</c>. Must be used inside a <see cref="DropdownMenu"/> (using it outside throws the
/// context error).
/// </summary>
public sealed class DropdownMenuTrigger : Component
{
    /// <summary>The trigger's content (its label).</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        _ = Use(DropdownMenuState.Context);
        return new NetWasm.UI.Primitives.MenuTrigger
        {
            Attributes = Part.WithSlot("dropdown-menu-trigger", Attributes),
            ChildContent = ChildContent,
        }.Render();
    }
}

/// <summary>
/// The menu (<c>role="menu"</c>), labelled by the <see cref="DropdownMenuTrigger"/>: a native
/// <c>popover="auto"</c> element placed next to the trigger according to the placement props
/// below, publishing <c>data-state="open"|"closed"</c> plus <c>data-side</c>/<c>data-align</c>
/// telling where it actually ended up after collision handling, and the primitive's CSS variables
/// (<c>--nwui-anchor-width</c>, <c>--nwui-anchor-height</c>, <c>--nwui-available-width</c>,
/// <c>--nwui-available-height</c>) for sizing it. It stays in the DOM while closed (hidden by the
/// browser as a closed popover). Must be used inside a <see cref="DropdownMenu"/> (using it
/// outside throws the context error).
/// </summary>
/// <remarks>
/// Deviations from Kobalte: the placement props are separate <c>Side</c>/<c>Align</c> strings
/// (the primitive's) instead of Kobalte's single composite <c>placement</c> plus
/// <c>gutter</c>/<c>shift</c>/<c>flip</c> options on the root; its <c>id</c> is generated by the
/// primitive so the trigger can point at it (select the menu by class or a <c>data-*</c>
/// attribute instead), and there are no <c>onOpenAutoFocus</c>/<c>onCloseAutoFocus</c>/
/// <c>onEscapeKeyDown</c> handler props.
/// </remarks>
public sealed class DropdownMenuContent : Component
{
    /// <summary>The side of the trigger to place the menu on: <c>top</c>, <c>right</c>, <c>bottom</c> (default) or <c>left</c>.</summary>
    public string Side { get; set; } = "bottom";

    /// <summary>How to line the menu up with the trigger along that side: <c>start</c> (default; left or top edges), <c>center</c> or <c>end</c> (right or bottom edges).</summary>
    public string Align { get; set; } = "start";

    /// <summary>The gap between the trigger and the menu, in pixels.</summary>
    public double SideOffset { get; set; }

    /// <summary>Moves the menu along the side, in pixels, away from the aligned edge.</summary>
    public double AlignOffset { get; set; }

    /// <summary>The distance to keep from the viewport edges when avoiding collisions, in pixels.</summary>
    public double CollisionPadding { get; set; }

    /// <summary>Flips the menu to the other side and shifts it to stay in the viewport. On by default.</summary>
    public bool AvoidCollisions { get; set; } = true;

    /// <summary>The menu's items: <see cref="DropdownMenuItem"/>s, <see cref="DropdownMenuSub"/>s, checkbox and radio items, labels, groups and separators.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var state = Use(DropdownMenuState.Context);
        Provide(MenuSubState.CoordinatorContext, state.Coordinator);
        OnCleanup(state.Coordinator.ClearGrace);
        var own = new Content[]
        {
            On("pointermove", e => state.Coordinator.TrackPointerMove(e)),
        };
        var merged = new Content[own.Length + Attributes.Length + 1];
        merged[0] = Part.Slot("dropdown-menu-content");
        Array.Copy(own, 0, merged, 1, own.Length);
        Array.Copy(Attributes, 0, merged, 1 + own.Length, Attributes.Length);
        return new NetWasm.UI.Primitives.MenuContent
        {
            Side = Side,
            Align = Align,
            SideOffset = SideOffset,
            AlignOffset = AlignOffset,
            CollisionPadding = CollisionPadding,
            AvoidCollisions = AvoidCollisions,
            Attributes = merged,
            ChildContent = ChildContent,
        }.Render();
    }
}

/// <summary>
/// A submenu of the dropdown menu (Kobalte's <c>DropdownMenu.Sub</c>, ported from its
/// <c>Menu.Sub</c>): it contains a <see cref="DropdownMenuSubTrigger"/> row of the parent
/// menu and a <see cref="DropdownMenuSubContent"/> panel that opens next to that row. Only
/// one submenu of a content is open at a time; closing the parent closes it; a selection
/// inside it closes the whole menu tree unless the item sets <c>KeepOpen</c>. Must be used
/// inside a <see cref="DropdownMenuContent"/> (using it outside throws).
/// </summary>
/// <remarks>
/// Controlled and uncontrolled follow the library's ownable-state convention: <see cref="Open"/>
/// is the caller's signal when given one, otherwise the submenu keeps its own state seeded
/// from <see cref="DefaultOpen"/>; <see cref="OnOpenChange"/> reports only user changes
/// (trigger, hover, keyboard, Escape, selection, sibling/parent closing), never one the
/// caller made by writing the signal. State is published as <c>data-state</c> plus
/// Kobalte's <c>data-expanded</c>/<c>data-closed</c> pair on the wrapper element.
/// </remarks>
public sealed class DropdownMenuSub : Component
{
    /// <summary>The controlled open state, owned by the caller. Leave it null (the default) to let the submenu keep its own.</summary>
    public Signal<bool>? Open { get; set; }

    /// <summary>The initial open state when <see cref="Open"/> is not set.</summary>
    public bool DefaultOpen { get; set; }

    /// <summary>Called with the new state when the user opens or closes the submenu; never when the caller writes <see cref="Open"/>.</summary>
    public Action<bool>? OnOpenChange { get; set; }

    /// <summary>The submenu's parts: a <see cref="DropdownMenuSubTrigger"/> and a <see cref="DropdownMenuSubContent"/>.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        var flavour = Use(DropdownMenuState.Context);
        var state = MenuSubmenu.CreateState(
            Open ?? new Signal<bool>(DefaultOpen),
            OnOpenChange,
            MenuSubState.CoordinatorContext.Use(),
            () => flavour.OpenSignal.Value,
            flavour.CloseTreeFromSubmenu);
        return Div(
            Part.Slot("dropdown-menu-sub"),
            DataState.State(() => state.OpenSignal.Value),
            DataState.Expanded(() => state.OpenSignal.Value),
            Splat(Attributes, baseStyle: "display:contents"),
            ChildContent is null ? Spread() : ChildContent);
    }
}

/// <summary>
/// The row of the parent menu that opens a <see cref="DropdownMenuSub"/> (Kobalte's
/// <c>DropdownMenu.SubTrigger</c>): the parent menu's primitive item, so it takes part in
/// the parent's arrow navigation, highlight and <see cref="TextValue"/> typeahead, carrying
/// <c>aria-haspopup="menu"</c>, reactive <c>aria-expanded</c> and <c>data-state="open"|"closed"</c>.
/// Click, Enter/Space and ArrowRight open the submenu on its first enabled item; hovering with
/// the mouse opens it after <see cref="MenuSubState.HoverOpenMs"/> without moving focus into
/// it; moving focus or the pointer to another parent item closes it unless the pointer is in
/// the grace area while travelling diagonally from this trigger to the open submenu panel
/// (Kobalte's pointer grace area, ported). Must be used inside a
/// <see cref="DropdownMenuSub"/> (using it outside throws).
/// </summary>
/// <remarks>
/// Deviations from Kobalte: the sub trigger omits <c>aria-controls</c> because the nested
/// primitive overwrites the content panel's generated id and the core cannot read or set it
/// (the panel's <c>aria-labelledby</c> at the trigger still names it); placement is local as
/// described on <see cref="DropdownMenuSubContent"/>.
/// </remarks>
public sealed class DropdownMenuSubTrigger : Component
{
    /// <summary>Disables the trigger: it cannot open the submenu, and the parent's arrow keys and typeahead skip it (<c>aria-disabled</c>, <c>data-disabled</c>).</summary>
    public Prop<bool> Disabled { get; set; } = false;

    /// <summary>The trigger's text for the parent menu's typeahead: typing moves to the next row whose text starts with what was typed. Items without it are skipped by typeahead.</summary>
    public string? TextValue { get; set; }

    /// <summary>The trigger's content (its label, and any chevron or shortcut hint as plain markup).</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        _ = Use(DropdownMenuState.Context);
        var state = Use(MenuSubState.Context);
        return MenuSubmenu.RenderTrigger(state, Disabled, TextValue, "dropdown-menu-sub-trigger", Attributes, ChildContent, registerTopItem: null);
    }
}

/// <summary>
/// The submenu panel (<c>role="menu"</c>, labelled by the <see cref="DropdownMenuSubTrigger"/>):
/// a nested menu primitive content placed next to the sub trigger row according to the
/// placement props (right/start by default, as in Kobalte), publishing
/// <c>data-state="open"|"closed"</c> plus <c>data-side</c>/<c>data-align</c>. It stays in
/// the DOM while closed (hidden by the browser as a closed popover). ArrowUp/ArrowDown,
/// Home/End, typeahead and selection run through the nested primitive; ArrowLeft and
/// Escape close it and return focus to the trigger (Escape again then closes the parent);
/// a selection closes the whole tree unless the item sets <c>KeepOpen</c>. Must be used
/// inside a <see cref="DropdownMenuSub"/> (using it outside throws).
/// </summary>
/// <remarks>
/// Deviations from Kobalte: placement is computed locally next to the trigger row rather
/// than by the primitive's popper (the primitive anchors its panel to its own trigger
/// element, which a sub trigger row is not), flipping to the other side on collision when
/// <see cref="AvoidCollisions"/> is on; the placement props are separate
/// <c>Side</c>/<c>Align</c> strings instead of Kobalte's single composite <c>placement</c>;
/// and the panel's <c>id</c> is generated by the primitive (overwriting the submenu's own
/// id), so the trigger omits <c>aria-controls</c> because the id cannot be read or set.
/// </remarks>
public sealed class DropdownMenuSubContent : Component
{
    /// <summary>The side of the sub trigger row to place the submenu on: <c>right</c> (default), <c>left</c>, <c>top</c> or <c>bottom</c>.</summary>
    public string Side { get; set; } = "right";

    /// <summary>How to line the submenu up with the row along that side: <c>start</c> (default), <c>center</c> or <c>end</c>.</summary>
    public string Align { get; set; } = "start";

    /// <summary>The gap between the row and the submenu, in pixels.</summary>
    public double SideOffset { get; set; }

    /// <summary>Moves the submenu along the side, in pixels, away from the aligned edge.</summary>
    public double AlignOffset { get; set; }

    /// <summary>The distance to keep from the viewport edges when avoiding collisions, in pixels.</summary>
    public double CollisionPadding { get; set; }

    /// <summary>Flips the submenu to the other side and shifts it to stay in the viewport. On by default.</summary>
    public bool AvoidCollisions { get; set; } = true;

    /// <summary>The submenu's items.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        _ = Use(DropdownMenuState.Context);
        var state = Use(MenuSubState.Context);
        return MenuSubmenu.RenderContent(state, "dropdown-menu-sub-content", Side, Align, SideOffset, AlignOffset, CollisionPadding, AvoidCollisions, Attributes, ChildContent, contentKeyDown: null);
    }
}

/// <summary>
/// An item of the menu (<c>role="menuitem"</c>). Selected with a click, Enter or Space: it calls
/// <see cref="OnSelect"/> and closes the menu, unless <see cref="OnSelect"/> sets
/// <c>KeepOpen</c> on its argument. A disabled item cannot be selected and is skipped by the
/// arrow keys and typeahead. Must be used inside a <see cref="DropdownMenu"/> (using it outside
/// throws the context error).
/// </summary>
/// <remarks>
/// Deviation from Kobalte: Kobalte's <c>closeOnSelect</c> prop is not exposed: the primitive
/// always closes on selection unless <c>KeepOpen</c> is set in <see cref="OnSelect"/>.
/// </remarks>
public sealed class DropdownMenuItem : Component
{
    /// <summary>Called when the user selects the item. Set <c>KeepOpen</c> on the argument to keep the menu open after this selection.</summary>
    public Action<NetWasm.UI.Primitives.MenuSelectEventArgs>? OnSelect { get; set; }

    /// <summary>Disables the item: it cannot be selected, and the arrow keys and typeahead skip it (<c>aria-disabled</c>, <c>data-disabled</c>).</summary>
    public Prop<bool> Disabled { get; set; } = false;

    /// <summary>The item's text for typeahead: typing moves to the next item whose text starts with what was typed (ASCII case and leading white space ignored). Items without it are skipped by typeahead.</summary>
    public string? TextValue { get; set; }

    /// <summary>The item's content (its label, an optional <see cref="DropdownMenuShortcut"/> and any icons or descriptions as plain markup).</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        _ = Use(DropdownMenuState.Context);
        var sub = MenuSubState.ItemRegistryContext.Use();
        var disabled = Disabled;
        var node = new NetWasm.UI.Primitives.MenuItem
        {
            OnSelect = MenuSubmenu.WrapSelect(OnSelect, sub),
            Disabled = Disabled,
            TextValue = TextValue,
            Attributes = MenuSubmenu.ItemAttributes("dropdown-menu-item", Attributes, MenuSubState.CoordinatorContext.Use()),
            ChildContent = ChildContent,
        }.Render();
        if (node is Element element)
        {
            MenuSubmenu.RegisterItem(sub, element, () => disabled.Value);
        }

        return node;
    }
}

/// <summary>
/// An item that toggles (<c>role="menuitemcheckbox"</c>, <c>aria-checked</c>,
/// <c>data-state="checked"</c> or <c>"unchecked"</c>). Selecting it toggles it and closes the
/// menu, unless <see cref="OnSelect"/> sets <c>KeepOpen</c>. Show the check with a
/// <see cref="DropdownMenuItemIndicator"/> or with the published state. Must be used inside a
/// <see cref="DropdownMenu"/> (using it outside throws the context error).
/// </summary>
/// <remarks>
/// Deviations from Kobalte: Kobalte's checkbox item stays open on selection by default
/// (<c>closeOnSelect={false}</c>); here the primitive closes it, so set <c>KeepOpen</c> in
/// <see cref="OnSelect"/> to keep the menu open, and there is no indeterminate state.
/// </remarks>
public sealed class DropdownMenuCheckboxItem : Component
{
    /// <summary>The checked state, owned by the caller. Leave it null (the default) to let the item keep its own.</summary>
    public Signal<bool>? Checked { get; set; }

    /// <summary>The initial checked state when <see cref="Checked"/> is not set.</summary>
    public bool DefaultChecked { get; set; }

    /// <summary>Called with the new state when the user toggles the item; never when the caller writes <see cref="Checked"/>.</summary>
    public Action<bool>? OnCheckedChange { get; set; }

    /// <summary>Called when the user selects the item, before it toggles. Set <c>KeepOpen</c> on the argument to keep the menu open after this selection.</summary>
    public Action<NetWasm.UI.Primitives.MenuSelectEventArgs>? OnSelect { get; set; }

    /// <summary>Disables the item: it cannot be selected, and the arrow keys and typeahead skip it (<c>aria-disabled</c>, <c>data-disabled</c>).</summary>
    public Prop<bool> Disabled { get; set; } = false;

    /// <summary>The item's text for typeahead: typing moves to the next item whose text starts with what was typed (ASCII case and leading white space ignored). Items without it are skipped by typeahead.</summary>
    public string? TextValue { get; set; }

    /// <summary>The item's content (label, a <see cref="DropdownMenuItemIndicator"/> and any icons as plain markup).</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        _ = Use(DropdownMenuState.Context);
        var sub = MenuSubState.ItemRegistryContext.Use();
        var disabled = Disabled;
        var node = new NetWasm.UI.Primitives.MenuCheckboxItem
        {
            Checked = Checked,
            DefaultChecked = DefaultChecked,
            OnCheckedChange = OnCheckedChange,
            OnSelect = MenuSubmenu.WrapSelect(OnSelect, sub),
            Disabled = Disabled,
            TextValue = TextValue,
            Attributes = MenuSubmenu.ItemAttributes("dropdown-menu-checkbox-item", Attributes, MenuSubState.CoordinatorContext.Use()),
            ChildContent = ChildContent,
        }.Render();
        if (node is Element element)
        {
            MenuSubmenu.RegisterItem(sub, element, () => disabled.Value);
        }

        return node;
    }
}

/// <summary>
/// A group of <see cref="DropdownMenuRadioItem"/>s (<c>role="group"</c>) of which one is checked.
/// Give it an accessible name with <c>aria-label</c> or <c>aria-labelledby</c> when the menu has
/// more than one group. Must be used inside a <see cref="DropdownMenu"/> (using it outside
/// throws the context error).
/// </summary>
/// <remarks>
/// Deviation from Kobalte: the group's <c>disabled</c> prop is not exposed; disable individual
/// items with <see cref="DropdownMenuRadioItem.Disabled"/> instead.
/// </remarks>
public sealed class DropdownMenuRadioGroup : Component
{
    /// <summary>The checked item's value, owned by the caller. Leave it null (the default) to let the group keep its own.</summary>
    public Signal<string>? Value { get; set; }

    /// <summary>The initially checked value when <see cref="Value"/> is not set. Empty for none.</summary>
    public string DefaultValue { get; set; } = "";

    /// <summary>Called with the new value when the user checks another item; never when the caller writes <see cref="Value"/>, and not when the already-checked item is selected again.</summary>
    public Action<string>? OnValueChange { get; set; }

    /// <summary>The group's radio items.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        _ = Use(DropdownMenuState.Context);
        return new NetWasm.UI.Primitives.MenuRadioGroup
        {
            Value = Value,
            DefaultValue = DefaultValue,
            OnValueChange = OnValueChange,
            Attributes = Part.WithSlot("dropdown-menu-radio-group", Attributes),
            ChildContent = ChildContent,
        }.Render();
    }
}

/// <summary>
/// An item of a <see cref="DropdownMenuRadioGroup"/> (<c>role="menuitemradio"</c>,
/// <c>aria-checked</c>, <c>data-state="checked"</c> or <c>"unchecked"</c>). Selecting it checks it
/// and closes the menu, unless <see cref="OnSelect"/> sets <c>KeepOpen</c>. Must be used inside
/// a <see cref="DropdownMenuRadioGroup"/> (using it outside one throws the primitive's context
/// error).
/// </summary>
/// <remarks>
/// Deviation from Kobalte: Kobalte's radio item stays open on selection by default; here the
/// primitive closes it, so set <c>KeepOpen</c> in <see cref="OnSelect"/> to keep the menu open.
/// </remarks>
public sealed class DropdownMenuRadioItem : Component
{
    /// <summary>The value the group gets when this item is checked.</summary>
    public string Value { get; set; } = "";

    /// <summary>Called when the user selects the item, before it is checked. Set <c>KeepOpen</c> on the argument to keep the menu open after this selection.</summary>
    public Action<NetWasm.UI.Primitives.MenuSelectEventArgs>? OnSelect { get; set; }

    /// <summary>Disables the item: it cannot be selected, and the arrow keys and typeahead skip it (<c>aria-disabled</c>, <c>data-disabled</c>).</summary>
    public Prop<bool> Disabled { get; set; } = false;

    /// <summary>The item's text for typeahead: typing moves to the next item whose text starts with what was typed (ASCII case and leading white space ignored). Items without it are skipped by typeahead.</summary>
    public string? TextValue { get; set; }

    /// <summary>The item's content (label and a <see cref="DropdownMenuItemIndicator"/>).</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        _ = Use(DropdownMenuState.Context);
        var sub = MenuSubState.ItemRegistryContext.Use();
        var disabled = Disabled;
        var node = new NetWasm.UI.Primitives.MenuRadioItem
        {
            Value = Value,
            OnSelect = MenuSubmenu.WrapSelect(OnSelect, sub),
            Disabled = Disabled,
            TextValue = TextValue,
            Attributes = MenuSubmenu.ItemAttributes("dropdown-menu-radio-item", Attributes, MenuSubState.CoordinatorContext.Use()),
            ChildContent = ChildContent,
        }.Render();
        if (node is Element element)
        {
            MenuSubmenu.RegisterItem(sub, element, () => disabled.Value);
        }

        return node;
    }
}

/// <summary>
/// Shows its content only while the <see cref="DropdownMenuCheckboxItem"/> or
/// <see cref="DropdownMenuRadioItem"/> it is in is checked: a <c>span</c> with
/// <c>aria-hidden="true"</c> (the item's <c>aria-checked</c> already tells assistive technology)
/// and <c>data-state</c>, hidden while unchecked. Must be used inside a checked-state item
/// (using it outside one throws the primitive's context error).
/// </summary>
public sealed class DropdownMenuItemIndicator : Component
{
    /// <summary>The indicator's content (the check mark glyph).</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        _ = Use(DropdownMenuState.Context);
        return new NetWasm.UI.Primitives.MenuItemIndicator
        {
            Attributes = Part.WithSlot("dropdown-menu-item-indicator", Attributes),
            ChildContent = ChildContent,
        }.Render();
    }
}

/// <summary>
/// A label for a part of the menu. Not focusable; to name a <see cref="DropdownMenuGroup"/>,
/// give the label an <c>id</c> attribute and the group <c>aria-labelledby</c>. Must be used
/// inside a <see cref="DropdownMenu"/> (using it outside throws the context error).
/// </summary>
public sealed class DropdownMenuLabel : Component
{
    /// <summary>The label's text/content.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        _ = Use(DropdownMenuState.Context);
        return new NetWasm.UI.Primitives.MenuLabel
        {
            Attributes = Part.WithSlot("dropdown-menu-label", Attributes),
            ChildContent = ChildContent,
        }.Render();
    }
}

/// <summary>
/// Groups related items (<c>role="group"</c>). Must be used inside a <see cref="DropdownMenu"/>
/// (using it outside throws the context error).
/// </summary>
public sealed class DropdownMenuGroup : Component
{
    /// <summary>The grouped items.</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        _ = Use(DropdownMenuState.Context);
        return new NetWasm.UI.Primitives.MenuGroup
        {
            Attributes = Part.WithSlot("dropdown-menu-group", Attributes),
            ChildContent = ChildContent,
        }.Render();
    }
}

/// <summary>
/// A line between items (<c>role="separator"</c>, <c>aria-orientation="horizontal"</c>). Must be
/// used inside a <see cref="DropdownMenu"/> (using it outside throws the context error).
/// </summary>
public sealed class DropdownMenuSeparator : Component
{
    protected override Node Build()
    {
        _ = Use(DropdownMenuState.Context);
        return new NetWasm.UI.Primitives.MenuSeparator
        {
            Attributes = Part.WithSlot("dropdown-menu-separator", Attributes),
        }.Render();
    }
}

/// <summary>
/// A keyboard-shortcut hint inside an item (Kobalte's shortcut part, as in Radix): a plain
/// <c>span</c> with <c>aria-hidden="true"</c>: the hint is visual only, and the item's own
/// label is what assistive technology reads. The primitive has no shortcut part, so this is
/// markup only, with no behavior. Must be used inside a <see cref="DropdownMenu"/> (using it
/// outside throws the context error).
/// </summary>
public sealed class DropdownMenuShortcut : Component
{
    /// <summary>The shortcut hint (for example <c>⌘N</c> or <c>Ctrl+S</c>).</summary>
    public Slot? ChildContent { get; set; }

    protected override Node Build()
    {
        _ = Use(DropdownMenuState.Context);
        return Span(
            Attr("aria-hidden", "true"),
            Part.Slot("dropdown-menu-shortcut"),
            Splat(Attributes),
            ChildContent is null ? Spread() : ChildContent);
    }
}
