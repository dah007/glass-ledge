using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using GlassLedge.App.Interop;
using GlassLedge.Core.Models;
using GlassLedge.Core.Services;

namespace GlassLedge.App;

/// <summary>
/// The window for one plugin widget. GlassLedge draws all of it (the glass, the colour and Glossy choices,
/// dragging, the saved position, the right-click menu); the plugin supplies only the element in the middle.
/// <para>
/// Like the folder widgets it sits on the desktop layer and never takes focus on its own. The exception is
/// text entry: clicking a text box in the body makes the window take keyboard focus until the person
/// presses Esc or clicks another window.
/// </para>
/// </summary>
internal partial class PluginWidgetWindow : Window, ILayeredWidget
{
    /// <summary>The card's border (2) and padding (10) on each side, added only when the widget actually has a card.</summary>
    private const double GlassInset = 24;

    /// <summary>
    /// Invisible, but not <see cref="Brushes.Transparent"/>: on a per-pixel-alpha window (<c>AllowsTransparency</c>),
    /// Windows sends mouse input through an alpha-0 pixel to whatever is beneath it, so a fully transparent
    /// card background would make dragging and right-clicking a chrome:none widget fall through to the
    /// desktop almost everywhere except the text glyphs themselves. Alpha 1 of 255 is visually identical but
    /// still hit-tested.
    /// </summary>
    private static readonly Brush HitTestableTransparent = CreateHitTestableTransparent();

    private readonly App _host;
    private readonly PluginWidgetContext _context;
    private readonly FrameworkElement _body;

    /// <summary>The items the plugin added to the top of the menu the last time it opened (see <see cref="GlassLedge.PluginApi.IWidgetMenu"/>).</summary>
    private readonly List<Control> _pluginMenuItems = [];

    /// <summary>
    /// Whether this widget was built with no card at all. Decided once, from <see cref="IsChromeless"/> at
    /// construction, and never re-read afterward — the card's geometry doesn't change for the life of this
    /// window. Colour and gloss react to this fixed value together with the *current* High Contrast state
    /// (see <see cref="PluginChromeExtensions.UsesFixedTextNow"/>), never to a live re-check of this property.
    /// </summary>
    private readonly bool _cardRemoved;

    private bool _typing;
    private bool _closedByHost;
    private IntPtr _previousForeground;

    public static readonly DependencyProperty CornerRadiusProperty = DependencyProperty.Register(
        nameof(CornerRadius), typeof(CornerRadius), typeof(PluginWidgetWindow), new PropertyMetadata(new CornerRadius(22)));

    public static readonly DependencyProperty InnerCornerRadiusProperty = DependencyProperty.Register(
        nameof(InnerCornerRadius), typeof(CornerRadius), typeof(PluginWidgetWindow), new PropertyMetadata(new CornerRadius(20)));

    internal PluginWidgetWindow(
        PluginWidgetSettings settings,
        PluginManifest manifest,
        FrameworkElement body,
        PluginWidgetContext context,
        App host)
    {
        InitializeComponent();
        Settings = settings;
        Manifest = manifest;
        _context = context;
        _host = host;
        _cardRemoved = IsChromeless;

        Title = manifest.Name;
        ApplySize();
        _body = body;
        BodyHost.Child = body;

        KeepOnScreen();
        ApplyChrome();
        SizeMenuItem.Visibility = Manifest.Sizes is not null ? Visibility.Visible : Visibility.Collapsed;
        ApplyColor(SavedColor);
        ApplyGloss();
        ApplyCornerRadius(_host.Settings.PaneCornerRadius);
    }

    internal PluginWidgetSettings Settings { get; }

    internal PluginManifest Manifest { get; }

    public CornerRadius CornerRadius
    {
        get => (CornerRadius)GetValue(CornerRadiusProperty);
        set => SetValue(CornerRadiusProperty, value);
    }

    public CornerRadius InnerCornerRadius
    {
        get => (CornerRadius)GetValue(InnerCornerRadiusProperty);
        set => SetValue(InnerCornerRadiusProperty, value);
    }

    private uint? SavedColor =>
        ColorMath.TryParseHex(Settings.BackgroundColor, out var argb, out _) ? argb : null;

    /// <summary>
    /// True only for <see cref="PluginChrome.None"/> while Windows High Contrast is off at the moment this
    /// is read; HC always wins. Read exactly once, at construction, into <see cref="_cardRemoved"/> — see
    /// that field's doc comment for why nothing downstream re-reads this property directly.
    /// </summary>
    private bool IsChromeless => Manifest.Chrome.IsChromeless(SystemParameters.HighContrast);

    private IntPtr Handle => new WindowInteropHelper(this).Handle;

    Guid ILayeredWidget.WidgetId => Settings.Id;

    ScreenRect ILayeredWidget.Bounds => new(Left, Top, ActualWidth, ActualHeight);

    IntPtr ILayeredWidget.LayerHandle => Handle;

    bool ILayeredWidget.AlwaysOnTop
    {
        get => Settings.AlwaysOnTop;
        set => Settings.AlwaysOnTop = value;
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        DesktopAttachment.Attach(Handle);
    }

    protected override void OnContentRendered(EventArgs e)
    {
        base.OnContentRendered(e);
        _host.RestackWidgets();
    }

    protected override void OnClosed(EventArgs e)
    {
        base.OnClosed(e);
        _context.RaiseClosed();
    }

    /// <summary>Closes the window because the widget was removed or plugins were turned off.</summary>
    internal void ClosePluginWindow()
    {
        _closedByHost = true;
        Close();
    }

    private void KeepOnScreen()
    {
        var desktop = new ScreenRect(
            SystemParameters.VirtualScreenLeft,
            SystemParameters.VirtualScreenTop,
            SystemParameters.VirtualScreenWidth,
            SystemParameters.VirtualScreenHeight);
        (Left, Top) = WindowPlacement.EnsureVisible(Settings.Left, Settings.Top, Width, Height, desktop);
    }

    /// <summary>
    /// Sizes the window from the manifest's <c>sizes</c> tiers (keyed by the context's current
    /// <see cref="PluginWidgetContext.Size"/>) when the plugin declares them, or its single fixed
    /// <c>size</c> otherwise — exactly as before this capability existed.
    /// </summary>
    private void ApplySize()
    {
        var size = Manifest.Sizes is { } sizes ? sizes[_context.HostSize ?? WidgetSize.Medium]
            : Manifest.Size ?? new PluginSize(320, 40);
        BodyHost.Width = size.Width;
        BodyHost.Height = size.Height;
        var chromeInset = _cardRemoved ? 0 : GlassInset;
        Width = size.Width + chromeInset;
        Height = size.Height + chromeInset;
    }

    /// <summary>Shows the widget again after "Hide all", back on the desktop layer.</summary>
    internal void ShowOnDesktop()
    {
        Show();
        _host.RestackWidgets();
    }

    // ---- Chrome, colour and gloss: the same choices, and the same code path, as a folder widget,
    // except for a chrome:none plugin outside High Contrast, which gets no card at all ----

    /// <summary>
    /// Decided once, at construction. A chrome:none plugin's Color/Glossy menu items are hidden either
    /// way — both are no-ops for it, in or out of High Contrast. The card itself (Transparent background,
    /// no border, no padding) is removed only when built with no card at all (<see cref="_cardRemoved"/>);
    /// built under High Contrast, the card is left exactly as a glass widget's.
    /// </summary>
    private void ApplyChrome()
    {
        if (Manifest.Chrome == PluginChrome.None)
        {
            ColorMenuItem.Visibility = Visibility.Collapsed;
            GlossItem.Visibility = Visibility.Collapsed;
        }

        if (!_cardRemoved)
        {
            return;
        }

        Card.Background = HitTestableTransparent;
        Card.BorderThickness = new Thickness(0);
        Card.Padding = new Thickness(0);
    }

    private static Brush CreateHitTestableTransparent()
    {
        var brush = new SolidColorBrush(Color.FromArgb(1, 0, 0, 0));
        brush.Freeze();
        return brush;
    }

    private void ApplyColor(uint? argb)
    {
        // A widget built with no card keeps a fixed white text colour (the "white for now" default every
        // such plugin's PluginTheme.Text binding gets) only while High Contrast stays off. Once HC turns
        // on, fall through to the normal body below, which is already HC-aware — the card's own geometry
        // stays fixed either way (see _cardRemoved's doc comment).
        if (PluginChromeExtensions.UsesFixedTextNow(_cardRemoved, SystemParameters.HighContrast))
        {
            Resources[WidgetTheme.TextBrushKey] = WidgetTheme.ToBrush(0xFFFFFFFFu);
            Resources[WidgetTheme.SecondaryTextBrushKey] = WidgetTheme.ToBrush(0xCCFFFFFFu);
            return;
        }

        // In High Contrast the system colours win, whatever colour was chosen.
        if (argb is { } color && !SystemParameters.HighContrast)
        {
            // With Windows transparency effects off the card is solid, so text is chosen against the colour itself.
            var solid = WidgetTheme.IsTransparencyEnabled() ? color : color | 0xFF000000;
            WidgetTheme.Apply(Resources, WidgetPalette.ForBackground(solid, _host.WallpaperColor));
        }
        else
        {
            WidgetTheme.Clear(Resources);
        }
    }

    private void ApplyGloss() =>
        Gloss.Visibility = Settings.GlossEnabled && !SystemParameters.HighContrast && !_cardRemoved
            ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>Sets the card's corner radius and the matching inset radius its inner glass layers use.</summary>
    internal void ApplyCornerRadius(double radius)
    {
        CornerRadius = new CornerRadius(radius);
        InnerCornerRadius = new CornerRadius(PaneRoundness.Inset(radius, PaneRoundness.BorderInset));
    }

    /// <summary>Re-works out colour and gloss after the wallpaper or a Windows setting changed.</summary>
    internal void RefreshColor()
    {
        ApplyColor(SavedColor);
        ApplyGloss();
    }

    private void Color_Click(object sender, RoutedEventArgs e) => ChooseColor();

    /// <summary>Opens the colour picker with a live preview on the widget; OK keeps the colour, Cancel puts the saved one back.</summary>
    internal void ChooseColor()
    {
        var picker = new ColorPickerWindow(SavedColor);
        picker.ColorChanged += (_, _) => ApplyColor(picker.SelectedColor); // live preview

        if (picker.ShowDialog() == true)
        {
            Settings.BackgroundColor = picker.SelectedColor is { } argb ? ColorMath.ToArgbHex(argb) : null;
            _host.SaveSettings();
        }

        ApplyColor(SavedColor); // the saved choice, or back to it after Cancel
        _host.RestackWidgets();
    }

    /// <summary>Drops the custom colour, so the widget follows the Windows light or dark glass again.</summary>
    internal void ResetColor()
    {
        Settings.BackgroundColor = null;
        ApplyColor(null);
        _host.SaveSettings();
    }

    private void Gloss_Click(object sender, RoutedEventArgs e) => SetGloss(!Settings.GlossEnabled);

    /// <summary>Turns the glossy sheen on or off and saves the choice.</summary>
    internal void SetGloss(bool enabled)
    {
        Settings.GlossEnabled = enabled;
        ApplyGloss();
        _host.SaveSettings();
    }

    private void Size_Click(object sender, RoutedEventArgs e)
    {
        if (sender is MenuItem { Tag: string tag } && Enum.TryParse<WidgetSize>(tag, out var size))
        {
            SetSize(size);
        }
    }

    /// <summary>True when the plugin declares sizes in plugin.json, so the widget has a Size menu.</summary>
    internal bool HasSizes => Manifest.Sizes is not null;

    /// <summary>False for a chrome:none plugin, whose Color and Glossy choices do nothing (see <see cref="ApplyChrome"/>).</summary>
    internal bool HasGlass => Manifest.Chrome != PluginChrome.None;

    /// <summary>Changes the widget's size (only for a plugin that has sizes), keeps it on screen, and saves where it ended up.</summary>
    internal void SetSize(WidgetSize size)
    {
        if (!HasSizes)
        {
            return;
        }

        Settings.Size = size;
        _context.UpdateSize(size); // before ApplySize(), which reads _context.HostSize to pick the tier
        ApplySize();
        KeepOnScreen(); // a bigger size may push the widget past the screen edge, same as FolderWindow
        Settings.Left = Left;
        Settings.Top = Top;
        _host.SaveSettings();
    }

    // ---- Keyboard focus: only while someone is typing ----

    /// <summary>Brings the widget forward and moves focus into its contents (the tray's "Go to pane").</summary>
    internal void FocusFromKeyboard()
    {
        if (!IsVisible)
        {
            ShowOnDesktop();
        }

        BeginTyping();
        BodyHost.UpdateLayout();
        BodyHost.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
    }

    private void BeginTyping()
    {
        if (_typing)
        {
            return;
        }

        var previous = NativeMethods.GetForegroundWindow();
        if (previous != Handle)
        {
            _previousForeground = previous;
        }

        _typing = true;
        DesktopAttachment.SetActivatable(Handle, true);
        Activate();
    }

    private void EndTyping(bool restoreForeground)
    {
        if (!_typing)
        {
            return;
        }

        _typing = false;
        Keyboard.ClearFocus();
        DesktopAttachment.SetActivatable(Handle, false);
        _host.RestackWidgets();

        if (restoreForeground && _previousForeground != IntPtr.Zero)
        {
            NativeMethods.SetForegroundWindow(_previousForeground);
        }

        _previousForeground = IntPtr.Zero;
    }

    protected override void OnDeactivated(EventArgs e)
    {
        base.OnDeactivated(e);

        // Switched to another window: back to the desktop layer, without pulling focus back.
        if (!_closedByHost)
        {
            EndTyping(restoreForeground: false);
        }
    }

    private void Window_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        // A click in a text box is the one click that needs the window to take focus.
        if (AncestorOf<TextBoxBase>(e.OriginalSource) is { } box)
        {
            BeginTyping();
            Keyboard.Focus(box);
        }
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && _typing && Card.ContextMenu is not { IsOpen: true })
        {
            EndTyping(restoreForeground: true);
            e.Handled = true;
        }
    }

    // ---- Moving: a click on a control is the plugin's; a click on anything else drags the widget ----

    private void Card_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        // Only controls inside the card count: the window itself is a Control too, so an unbounded walk would
        // always find it and the widget could never be dragged.
        if (AncestorOf<Control>(e.OriginalSource, stopAt: Card) is not null)
        {
            return;
        }

        var (left, top) = (Left, Top);
        DragMove(); // blocks until the button is released, so this saves once, when dragging is complete
        _host.RestackWidgets();
        if (Left != left || Top != top)
        {
            Settings.Left = Left;
            Settings.Top = Top;
            _host.SaveSettings();
        }
    }

    /// <summary>The closest element of this type at or above the clicked one (text runs have no visual, so the logical tree is used for them).</summary>
    private static T? AncestorOf<T>(object source, DependencyObject? stopAt = null)
        where T : DependencyObject
    {
        for (var current = source as DependencyObject; current is not null && current != stopAt; current = ParentOf(current))
        {
            if (current is T match)
            {
                return match;
            }
        }

        return null;
    }

    private static DependencyObject? ParentOf(DependencyObject element) =>
        element is Visual ? VisualTreeHelper.GetParent(element) : LogicalTreeHelper.GetParent(element);

    // ---- Menu ----

    // Showing the right-click menu can lift the widget above its neighbours. Put the saved order back as the
    // menu opens and again as it closes, so looking at the menu never changes which widget is on top.
    private void RestackSoon() =>
        Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background, new Action(_host.RestackWidgets));

    private void ContextMenu_Closed(object sender, RoutedEventArgs e) => RestackSoon();

    private void ContextMenu_Opened(object sender, RoutedEventArgs e)
    {
        RestackSoon();
        GlossItem.IsChecked = Settings.GlossEnabled;
        SizeSmallItem.IsChecked = _context.HostSize == WidgetSize.Small;
        SizeMediumItem.IsChecked = _context.HostSize == WidgetSize.Medium;
        SizeLargeItem.IsChecked = _context.HostSize == WidgetSize.Large;
        SizeExtraLargeItem.IsChecked = _context.HostSize == WidgetSize.ExtraLarge;
        PluginMenu.Fill(AddPaneMenu, _host);
        LayerMenu.Fill(LayerItem, _host, this);
        if (sender is ContextMenu menu)
        {
            FillPluginMenuItems(menu);
        }
    }

    /// <summary>
    /// Replaces the plugin's own items at the top of the menu with fresh ones, when its body implements
    /// <see cref="GlassLedge.PluginApi.IWidgetMenu"/>. A plugin that throws just gets no items: its menu must
    /// never take the app's items (Remove pane, Exit) away with it.
    /// </summary>
    private void FillPluginMenuItems(ContextMenu menu)
    {
        foreach (var old in _pluginMenuItems)
        {
            menu.Items.Remove(old);
        }

        _pluginMenuItems.Clear();
        if (_body is not GlassLedge.PluginApi.IWidgetMenu provider)
        {
            return;
        }

        List<MenuItem> items;
        try
        {
            items = provider.CreateMenuItems()?.Where(item => item is not null && item.Parent is null).ToList() ?? [];
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Plugin {Manifest.Id} failed to build its menu items: {ex}");
            return;
        }

        if (items.Count == 0)
        {
            return;
        }

        _pluginMenuItems.AddRange(items);
        _pluginMenuItems.Add(new Separator());
        for (var i = 0; i < _pluginMenuItems.Count; i++)
        {
            menu.Items.Insert(i, _pluginMenuItems[i]);
        }
    }

    private void Remove_Click(object sender, RoutedEventArgs e) => _host.Plugins.Remove(this);

    private void OpenManager_Click(object sender, RoutedEventArgs e) => _host.ShowManager(this);

    private void About_Click(object sender, RoutedEventArgs e) => _host.ShowAbout();

    private void Exit_Click(object sender, RoutedEventArgs e) => Application.Current.Shutdown();
}
