using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;

namespace GlassLedge.PluginSdk;

/// <summary>
/// A plugin widget's window, with GlassLedge's glass look: the tinted card, its rim, the gloss and the colours
/// the person chose. Put your contents in it with <see cref="SetBody"/>; <see cref="PluginApp.Run"/> does this for you.
/// <para>
/// GlassLedge stays in charge of the widget: it decides where the window sits (this window reports drags and
/// moves where GlassLedge says), keeps it on the desktop layer and in order with the other widgets once it is
/// registered, and shows the right-click menu itself. Like a folder widget it never takes focus on its own,
/// except while someone types in a text box in it.
/// </para>
/// </summary>
public sealed class GlassWidgetWindow : Window
{
    /// <summary>The card's border (2) and padding (10) on each side, added only when the widget has a card.</summary>
    private const double GlassInset = 24;

    /// <summary>
    /// Invisible but still hit-tested: on a per-pixel-alpha window, Windows sends the mouse through fully
    /// transparent pixels, so a card-less widget would be impossible to drag or right-click.
    /// </summary>
    private static readonly Brush HitTestableTransparent = CreateHitTestableTransparent();

    private readonly WidgetSession _session;
    private readonly Border _card;
    private readonly Grid _gloss;
    private readonly Border _bodyHost;

    private bool _typing;
    private bool _closing;
    private IntPtr _previousForeground;

    internal GlassWidgetWindow(WidgetSession session)
    {
        _session = session;

        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        ShowActivated = false;
        Title = session.Info.Name;
        FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI");

        _bodyHost = new Border { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };

        _gloss = new Grid { Margin = new Thickness(-10), IsHitTestVisible = false, Focusable = false };
        _gloss.Children.Add(GlossLayer(GlassBrushes.GlossVeilKey));
        _gloss.Children.Add(GlossLayer(GlassBrushes.GlossKey));
        _gloss.Children.Add(GlossLayer(GlassBrushes.GlossStreakKey));

        var layers = new Grid();
        layers.Children.Add(_gloss);
        layers.Children.Add(_bodyHost);

        _card = new Border { CornerRadius = new CornerRadius(22), Child = layers };
        _card.SetResourceReference(Border.BackgroundProperty, GlassBrushes.TintKey);
        _card.SetResourceReference(Border.BorderBrushProperty, PluginTheme.Border);
        _card.MouseLeftButtonDown += Card_MouseLeftButtonDown;
        _card.MouseRightButtonUp += Card_MouseRightButtonUp;
        Content = _card;

        PreviewMouseLeftButtonDown += Window_PreviewMouseLeftButtonDown;
        PreviewKeyDown += Window_PreviewKeyDown;

        _session.ThemeChanged += (_, _) => ApplyTheme();
        _session.SizeChanged += (_, _) => ApplySize();
        _session.PositionChanged += (_, _) => ApplyPosition();
        _session.VisibilityChanged += (_, _) => ApplyVisibility();
        _session.FocusRequested += (_, _) => FocusFromKeyboard();
        _session.Closed += (_, _) => CloseForGood();
        _session.Disconnected += (_, _) => CloseForGood();

        ApplyTheme();
        ApplySize();
        ApplyPosition();
    }

    /// <summary>Puts the plugin's contents in the middle of the card. It is sized to the widget's current size.</summary>
    public void SetBody(FrameworkElement body) => _bodyHost.Child = body;

    private IntPtr Handle => new WindowInteropHelper(this).Handle;

    /// <summary>Creates the window handle, registers it with GlassLedge, and shows the window unless widgets are hidden.</summary>
    internal async Task StartAsync()
    {
        var hwnd = new WindowInteropHelper(this).EnsureHandle();
        await _session.RegisterWindowAsync(hwnd);
        ApplyTheme();
        ApplySize();
        ApplyPosition();
        ApplyVisibility();
        _session.StartListening();
    }

    private void CloseForGood()
    {
        if (_closing)
        {
            return;
        }

        _closing = true;
        Close();
        Application.Current.Shutdown();
    }

    // ---- What GlassLedge decides: theme, size, position, visibility ----

    private void ApplyTheme()
    {
        var theme = _session.Info.Theme;
        GlassBrushes.Apply(Resources, theme);

        if (theme.Card)
        {
            _card.ClearValue(Border.BackgroundProperty);
            _card.SetResourceReference(Border.BackgroundProperty, GlassBrushes.TintKey);
            _card.BorderThickness = new Thickness(2);
            _card.Padding = new Thickness(10);
        }
        else
        {
            _card.Background = HitTestableTransparent;
            _card.BorderThickness = new Thickness(0);
            _card.Padding = new Thickness(0);
        }

        _gloss.Visibility = theme.Glossy && theme.Card ? Visibility.Visible : Visibility.Collapsed;
        ApplySize(); // the card's inset depends on whether there is a card
    }

    private void ApplySize()
    {
        var size = _session.Info.Sizes.CurrentSize;
        var inset = _session.Info.Theme.Card ? GlassInset : 0;
        _bodyHost.Width = size.Width;
        _bodyHost.Height = size.Height;
        Width = size.Width + inset;
        Height = size.Height + inset;
    }

    private void ApplyPosition()
    {
        Left = _session.Info.Position.X;
        Top = _session.Info.Position.Y;
    }

    private async void ApplyVisibility()
    {
        if (_session.Info.Visible && !IsVisible)
        {
            Show();
            await TryAsync(_session.RestackAsync); // shown windows land on top; put the order back
        }
        else if (!_session.Info.Visible && IsVisible)
        {
            Hide();
        }
    }

    // ---- Moving: a click on a control is the plugin's; a click on anything else drags the widget ----

    private async void Card_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (AncestorOf<Control>(e.OriginalSource, stopAt: _card) is not null)
        {
            return;
        }

        var (left, top) = (Left, Top);
        DragMove(); // blocks until the button is released
        if (Left != left || Top != top)
        {
            await TryAsync(async () =>
            {
                var placed = await _session.ReportMoveAsync(Left, Top);
                (Left, Top) = (placed.X, placed.Y); // GlassLedge may have nudged it back on screen
            });
        }

        await TryAsync(_session.RestackAsync);
    }

    private async void Card_MouseRightButtonUp(object sender, MouseButtonEventArgs e)
    {
        // A text box keeps its own Cut/Copy/Paste menu.
        if (AncestorOf<TextBoxBase>(e.OriginalSource) is not null)
        {
            return;
        }

        e.Handled = true;

        // GlassLedge shows the menu from its own process; let it come to the foreground so the menu works.
        NativeMethods.AllowSetForegroundWindow(NativeMethods.AsfwAny);
        await TryAsync(_session.OpenMenuAsync);
    }

    // ---- Keyboard focus: only while someone is typing ----

    private void FocusFromKeyboard()
    {
        if (!IsVisible)
        {
            return;
        }

        BeginTyping();
        _bodyHost.UpdateLayout();
        _bodyHost.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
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
        NativeMethods.SetActivatable(Handle, true);
        Activate();
    }

    private async void EndTyping(bool restoreForeground)
    {
        if (!_typing)
        {
            return;
        }

        _typing = false;
        Keyboard.ClearFocus();
        NativeMethods.SetActivatable(Handle, false);

        if (restoreForeground && _previousForeground != IntPtr.Zero)
        {
            NativeMethods.SetForegroundWindow(_previousForeground);
        }

        _previousForeground = IntPtr.Zero;
        await TryAsync(_session.RestackAsync);
    }

    /// <inheritdoc />
    protected override void OnDeactivated(EventArgs e)
    {
        base.OnDeactivated(e);
        if (!_closing)
        {
            EndTyping(restoreForeground: false);
        }
    }

    private void Window_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (AncestorOf<TextBoxBase>(e.OriginalSource) is { } box)
        {
            BeginTyping();
            Keyboard.Focus(box);
        }
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && _typing)
        {
            EndTyping(restoreForeground: true);
            e.Handled = true;
        }
    }

    // ---- Helpers ----

    /// <summary>Runs an API call from an event handler. A failed call is skipped: the window carries on as it was.</summary>
    private static async Task TryAsync(Func<Task> call)
    {
        try
        {
            await call();
        }
        catch (Exception ex) when (ex is GlassLedgeApiException or System.Net.Http.HttpRequestException or TaskCanceledException)
        {
            // GlassLedge refused or is gone; if it's gone, the event connection notices and closes the window.
        }
    }

    private static Border GlossLayer(string brushKey)
    {
        var layer = new Border { CornerRadius = new CornerRadius(20) };
        layer.SetResourceReference(Border.BackgroundProperty, brushKey);
        return layer;
    }

    private static Brush CreateHitTestableTransparent()
    {
        var brush = new SolidColorBrush(Color.FromArgb(1, 0, 0, 0));
        brush.Freeze();
        return brush;
    }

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
}
