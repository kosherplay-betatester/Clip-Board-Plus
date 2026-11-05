using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using System.Windows.Interop;

namespace ClipboardPlus;

internal static class InterfaceSizing
{
    private static readonly Dictionary<Window, FrameworkElement> roots = [];
    internal static int Percent { get; private set; } = 100;
    internal static double SliderToPercent(double value) => value <= 50 ? 25 + value * 1.5 : 100 + (value - 50) * 3;
    internal static double PercentToSlider(double value) => value <= 100 ? (value - 25) / 1.5 : 50 + (value - 100) / 3;
    internal static void Initialize()
    {
        EventManager.RegisterClassHandler(typeof(Window), FrameworkElement.LoadedEvent, new RoutedEventHandler((sender, e) =>
        {
            if (sender is not Window window || !ReferenceEquals(e.OriginalSource, window) || roots.ContainsKey(window)) return;
            if (window.Content is not FrameworkElement root) return;
            window.Content = null;
            if (!Equals(window.Tag, "ResponsiveDialog")) root.MinWidth = Math.Max(root.MinWidth, Math.Min(480, Math.Max(240, window.MinWidth - root.Margin.Left - root.Margin.Right)));
            root.MinHeight = Math.Max(root.MinHeight, window is MainWindow ? 400 : 0);
            var scroll = new ScrollViewer { Content = root, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto };
            if (Equals(window.Tag, "ResponsiveDialog")) { scroll.Content = null; window.Content = root; }
            else window.Content = scroll;
            roots[window] = root;
            scroll.SizeChanged += (_, _) => ConstrainHistory(window, root);
            window.Closed += (_, _) => roots.Remove(window);
            window.DpiChanged += (_, _) => window.Dispatcher.BeginInvoke(() => Clamp(window));
            window.LocationChanged += (_, _) => Clamp(window);
            window.SizeChanged += (_, _) => ConstrainHistory(window, root);
            Apply(window, root);
        }));
        EventManager.RegisterClassHandler(typeof(ContextMenu), FrameworkElement.LoadedEvent, new RoutedEventHandler((s, _) =>
        { if (s is ContextMenu menu) menu.LayoutTransform = new ScaleTransform(Percent / 100d, Percent / 100d); }));
        EventManager.RegisterClassHandler(typeof(ToolTip), FrameworkElement.LoadedEvent, new RoutedEventHandler((s, _) =>
        { if (s is ToolTip tip) tip.LayoutTransform = new ScaleTransform(Percent / 100d, Percent / 100d); }));
    }
    internal static void Set(int percent)
    {
        if (percent is < 25 or > 250) throw new ArgumentOutOfRangeException(nameof(percent));
        Percent = percent;
        foreach (var (window, root) in roots.ToArray()) Apply(window, root);
    }
    private static void Apply(Window window, FrameworkElement root)
    {
        root.LayoutTransform = new ScaleTransform(Percent / 100d, Percent / 100d);
        if (window is MainWindow main) main.ScaleSplitter();
        Clamp(window); ConstrainHistory(window, root);
    }
    private static void ConstrainHistory(Window window, FrameworkElement root)
    {
        if (!window.IsLoaded || Equals(window.Tag, "ResponsiveDialog")) return;
        double scale = Percent / 100d;
        var host = window.Content as FrameworkElement;
        double width = host?.ActualWidth > 0 ? host.ActualWidth : window.ActualWidth;
        double height = host?.ActualHeight > 0 ? host.ActualHeight : window.ActualHeight;
        root.Width = Math.Max(root.MinWidth, (width - 18) / scale - root.Margin.Left - root.Margin.Right);
        if (window is MainWindow or SettingsWindow || root is Grid or DockPanel)
            root.Height = Math.Max(window is MainWindow ? 400 : 240, (height - 18) / scale - root.Margin.Top - root.Margin.Bottom);
    }
    internal static void Clamp(Window window)
    {
        if (!window.IsLoaded) return;
        var dpi = VisualTreeHelper.GetDpi(window);
        var area = System.Windows.Forms.Screen.FromHandle(new WindowInteropHelper(window).Handle).WorkingArea;
        double width = area.Width / dpi.DpiScaleX, height = area.Height / dpi.DpiScaleY;
        window.MinWidth = Math.Min(window.MinWidth, width); window.MinHeight = Math.Min(window.MinHeight, height);
        window.MaxWidth = width; window.MaxHeight = height;
        if (window.WindowState != WindowState.Normal) return;
        if (window.Width > width) window.Width = width;
        if (window.Height > height) window.Height = height;
        double left = Math.Clamp(window.Left, area.Left / dpi.DpiScaleX, area.Right / dpi.DpiScaleX - Math.Min(width, window.ActualWidth));
        double top = Math.Clamp(window.Top, area.Top / dpi.DpiScaleY, area.Bottom / dpi.DpiScaleY - Math.Min(height, window.ActualHeight));
        if (double.IsFinite(left) && Math.Abs(window.Left - left) > .5) window.Left = left;
        if (double.IsFinite(top) && Math.Abs(window.Top - top) > .5) window.Top = top;
    }
    internal static bool Confirm(Window owner, int percent)
    {
        int previous = Percent; Set(percent);
        try { return AppDialog.ShowTimed(owner, "Does this interface size work for you?", "Interface scale", 15) == MessageBoxResult.Yes; }
        finally { Set(previous); }
    }
}

// WPF dialogs participate in application scale and theme, unlike native MessageBox.
internal static class AppDialog
{
    internal static MessageBoxResult Show(string text, string title = "Clipboard Plus", MessageBoxButton buttons = MessageBoxButton.OK, MessageBoxImage image = MessageBoxImage.None)
        => ShowCore(null, text, title, buttons, 0);
    internal static MessageBoxResult Show(Window owner, string text, string title = "Clipboard Plus", MessageBoxButton buttons = MessageBoxButton.OK, MessageBoxImage image = MessageBoxImage.None)
        => ShowCore(owner, text, title, buttons, 0);
    internal static MessageBoxResult ShowTimed(Window owner, string text, string title, int seconds) => ShowCore(owner, text, title, MessageBoxButton.YesNo, seconds);
    private static MessageBoxResult ShowCore(Window? owner, string text, string title, MessageBoxButton buttons, int seconds)
    {
        var result = MessageBoxResult.Cancel;
        var panel = new DockPanel { Margin = new Thickness(16) };
        var actions = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Center };
        DockPanel.SetDock(actions, Dock.Bottom); panel.Children.Add(actions);
        var countdown = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 8) };
        DockPanel.SetDock(countdown, Dock.Bottom); panel.Children.Add(countdown);
        panel.Children.Add(new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Content = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 8, 8) } });
        double scale = InterfaceSizing.Percent / 100d;
        var window = new Window { Title = title, Tag = "ResponsiveDialog", Width = Math.Max(480, 480 * scale), Height = Math.Max(300, 280 * scale), Content = panel, WindowStartupLocation = owner is null ? WindowStartupLocation.CenterScreen : WindowStartupLocation.CenterOwner };
        if (owner?.IsVisible == true) window.Owner = owner;
        void Add(string label, MessageBoxResult value) { var button = new Button { Content = label, Margin = new Thickness(4), MinWidth = 70 }; button.Click += (_, _) => { result = value; window.Close(); }; actions.Children.Add(button); }
        if (buttons is MessageBoxButton.YesNo or MessageBoxButton.YesNoCancel) { Add("Yes", MessageBoxResult.Yes); Add("No", MessageBoxResult.No); }
        else Add("OK", MessageBoxResult.OK);
        if (buttons is MessageBoxButton.OKCancel or MessageBoxButton.YesNoCancel) Add("Cancel", MessageBoxResult.Cancel);
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
        var elapsed = Stopwatch.StartNew();
        void Tick() { int remaining = Math.Max(0, seconds - (int)elapsed.Elapsed.TotalSeconds); countdown.Text = $"Reverting in {remaining} seconds"; if (elapsed.Elapsed.TotalSeconds >= seconds) window.Close(); }
        timer.Tick += (_, _) => Tick();
        if (seconds > 0) { Tick(); timer.Start(); }
        try { window.ShowDialog(); } finally { timer.Stop(); }
        return result;
    }
}
