using WxKit;

namespace Oire.PlanCake.Ui;

/// <summary>
/// A menu as data: its items in order, each with its text, the shortcut it shows and what it does.
/// <see cref="CreateMenu"/> makes the real menu of it. Building the data needs no window, so the
/// tests check the mnemonics of every menu level in every catalog on it.
/// </summary>
internal sealed class MenuSpec {
    private readonly List<MenuItemSpec> _items = [];

    public IReadOnlyList<MenuItemSpec> Items => _items;

    /// <summary>Adds a command item.</summary>
    /// <param name="text">Its text, with an <c>&amp;</c> before the mnemonic.</param>
    /// <param name="shortcut">The key it shows, if any (see <see cref="MenuItemSpec.Shortcut"/>).</param>
    /// <param name="onClick">What it does.</param>
    /// <returns>The item, whose enabled state the owner may change later.</returns>
    public MenuItemSpec AddItem(string text, string? shortcut, Action onClick) =>
        Add(new MenuItemSpec(MenuItemKind.Normal) { Text = text, Shortcut = shortcut, OnClick = onClick });

    /// <summary>Adds an on/off item.</summary>
    public MenuItemSpec AddCheckableItem(string text, bool isChecked, string? shortcut, Action onClick) =>
        Add(new MenuItemSpec(MenuItemKind.Check) {
            Text = text,
            Shortcut = shortcut,
            OnClick = onClick,
            IsChecked = isChecked,
        });

    /// <summary>
    /// Adds one choice of a group of which exactly one is checked: the radio items next to each
    /// other are one group.
    /// </summary>
    public MenuItemSpec AddRadioItem(string text, bool isChecked, Action onClick) =>
        Add(new MenuItemSpec(MenuItemKind.Radio) { Text = text, OnClick = onClick, IsChecked = isChecked });

    /// <summary>Adds a submenu, filled by <paramref name="build"/>.</summary>
    public MenuItemSpec AddSubmenu(string text, Action<MenuSpec> build) {
        ArgumentNullException.ThrowIfNull(build);
        var children = new MenuSpec();
        build(children);

        return Add(new MenuItemSpec(MenuItemKind.Normal) { Text = text, Submenu = children });
    }

    public void AddSeparator() => Add(new MenuItemSpec(MenuItemKind.Separator));

    /// <summary>
    /// Makes the menu, for a menu bar or a context menu. From then on a change to an item's
    /// enabled or checked state shows in it.
    /// </summary>
    public Menu CreateMenu() {
        var menu = new Menu();

        foreach (var item in _items) {
            item.AddTo(menu);
        }

        return menu;
    }

    /// <summary>Makes a menu bar of the items, each of which must be a submenu.</summary>
    public MenuBar CreateMenuBar() {
        var menuBar = new MenuBar();

        foreach (var item in _items) {
            menuBar.Append(item.Submenu!.CreateMenu(), item.Text);
        }

        return menuBar;
    }

    private MenuItemSpec Add(MenuItemSpec item) {
        _items.Add(item);
        return item;
    }
}

/// <summary>An item of a <see cref="MenuSpec"/>.</summary>
internal sealed class MenuItemSpec(MenuItemKind kind) {
    private MenuItem? _item;
    private bool _isEnabled = true;
    private bool _isChecked;

    public MenuItemKind Kind { get; } = kind;

    public bool IsSeparator => Kind == MenuItemKind.Separator;

    public string Text { get; init; } = String.Empty;

    /// <summary>
    /// The key the item shows. It only names the key: <see cref="HostCommands"/> runs it, from the
    /// document too, and the window looks a key up there before wxWidgets looks for one in the
    /// menus, so no command runs twice.
    /// </summary>
    public string? Shortcut { get; init; }

    public Action? OnClick { get; init; }

    /// <summary>The items of the submenu this item opens; <see langword="null"/> for a command.</summary>
    public MenuSpec? Submenu { get; init; }

    public bool IsEnabled {
        get => _isEnabled;
        set {
            _isEnabled = value;

            if (_item is not null) {
                _item.IsEnabled = value;
            }
        }
    }

    public bool IsChecked {
        get => _isChecked;
        set {
            _isChecked = value;

            // A radio item is unchecked by checking another one of its group.
            if (_item is not null && (value || Kind == MenuItemKind.Check)) {
                _item.IsChecked = value;
            }
        }
    }

    internal void AddTo(Menu menu) {
        if (IsSeparator) {
            menu.AppendSeparator();
            return;
        }

        if (Submenu is not null) {
            _item = menu.AppendSubMenu(Submenu.CreateMenu(), Text);
        } else {
            var text = Shortcut is null ? Text : $"{Text}\t{Shortcut}";
            _item = menu.Append(StandardId.Any, text, kind: Kind);
            _item.Click += (_, _) => OnClick?.Invoke();
        }

        IsEnabled = _isEnabled;

        if (Kind is MenuItemKind.Check or MenuItemKind.Radio) {
            IsChecked = _isChecked;
        }
    }
}
