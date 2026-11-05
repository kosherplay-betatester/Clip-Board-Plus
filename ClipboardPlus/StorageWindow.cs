using System.Windows;
using System.Windows.Controls;

namespace ClipboardPlus;

internal static class StoragePolicy
{
    internal static int Level(long used, long budget) => budget <= 0 ? 0 : used >= budget * .99 ? 99 : used >= budget * .95 ? 95 : used >= budget * .90 ? 90 : 0;
    internal static (AppSettings Settings, int Notify) Observe(AppSettings settings, long used)
    {
        int level = Level(used, settings.DiskBudgetMb * 1048576L);
        int previous = settings.StorageWarningBudgetMb == settings.DiskBudgetMb ? settings.StorageWarningLevel : 0;
        int notify = !settings.StorageRemindersDisabled && level > previous ? level : 0;
        // Retain the highest warning until usage drops below 90%, avoiding repeated 99% alerts during quota pruning.
        int remembered = level == 0 ? 0 : Math.Max(previous, level);
        return (settings with { StorageWarningLevel = remembered, StorageWarningBudgetMb = settings.DiskBudgetMb }, notify);
    }
    internal static long FreeBytes(string root) => new DriveInfo(Path.GetPathRoot(Path.GetFullPath(root))!).AvailableFreeSpace;
    internal static void ValidateGrowth(int current, int proposed, long free)
    {
        if (proposed < current || proposed > 102400) throw new ArgumentException("Choose a quota between the current limit and 102,400 MB.");
        if ((proposed - (long)current) * 1048576L > free) throw new IOException("The selected increase exceeds the free space on the history drive. Free disk space or choose a smaller increase.");
    }
}

internal sealed class StorageWindow : Window
{
    private readonly HistoryStore store;
    private readonly AppSettings settings;
    private readonly Func<AppSettings, Task> save;
    private readonly TextBlock usage = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 12, 0, 12) };
    private readonly TextBlock error = new() { TextWrapping = TextWrapping.Wrap };
    private readonly TextBox total = new();
    private readonly Slider slider = new();
    internal StorageWindow(HistoryStore store, AppSettings settings, Func<AppSettings, Task> save)
    {
        this.store = store; this.settings = settings; this.save = save;
        Style = (Style)System.Windows.Application.Current.FindResource(typeof(Window));
        Title = "Expand history storage"; Width = 540; Height = 510; WindowStartupLocation = WindowStartupLocation.CenterOwner;
        var panel = new StackPanel { Margin = new Thickness(24) }; Content = panel;
        panel.Children.Add(new TextBlock { Text = "History storage quota", FontSize = 22 }); panel.Children.Add(usage);
        panel.Children.Add(new TextBlock { Text = "New total quota (MB, 1 MB = 1,048,576 bytes)" }); panel.Children.Add(total);
        total.Text = settings.DiskBudgetMb.ToString();
        slider.Minimum = settings.DiskBudgetMb; slider.Maximum = 102400; slider.Value = settings.DiskBudgetMb;
        slider.Margin = new Thickness(0, 14, 0, 14); panel.Children.Add(slider);
        slider.ValueChanged += (_, _) => total.Text = ((int)slider.Value).ToString();
        total.TextChanged += async (_, _) => await RefreshUsage();
        panel.Children.Add(new TextBlock { Text = "The quota counts active database pages, including indexes. Physical files can be larger because of the write-ahead log and reusable free pages. Oldest unpinned, unlocked clips are removed automatically at the quota. Pins and password-locked clips are preserved; if they fill the quota, new captures may be rejected. Increasing the quota does not preallocate disk space.", TextWrapping = TextWrapping.Wrap });
        var actions = new WrapPanel { Margin = new Thickness(0, 16, 0, 8) }; panel.Children.Add(actions);
        void Button(string label, RoutedEventHandler handler) { var b = new Button { Content = label, Margin = new Thickness(3) }; b.Click += handler; actions.Children.Add(b); }
        Button("Clear history…", async (_, _) =>
        {
            if (AppDialog.Show(this, "Delete unpinned history? Pins, snippets, and password-locked clips will stay. Original files and folders will not be deleted.", "Clear history", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
            try { await store.ClearAsync(false); await RefreshUsage(); } catch (Exception e) { error.Text = e.Message; }
        });
        Button("Apply", async (_, _) =>
        {
            try
            {
                if (!int.TryParse(total.Text, out int proposed)) throw new ArgumentException("Enter a whole number of MB.");
                StoragePolicy.ValidateGrowth(settings.DiskBudgetMb, proposed, StoragePolicy.FreeBytes(store.Root));
                if (AppDialog.Show(this, $"Increase the quota from {settings.DiskBudgetMb:N0} MB to {proposed:N0} MB, an addition of {proposed - settings.DiskBudgetMb:N0} MB?", "Confirm quota", MessageBoxButton.YesNoCancel) != MessageBoxResult.Yes) return;
                StoragePolicy.ValidateGrowth(settings.DiskBudgetMb, proposed, StoragePolicy.FreeBytes(store.Root));
                await save(settings with { DiskBudgetMb = proposed, StorageWarningLevel = 0, StorageWarningBudgetMb = proposed }); DialogResult = true;
            }
            catch (Exception e) { error.Text = e.Message; }
        });
        Button("Cancel", (_, _) => Close()); panel.Children.Add(error);
        Loaded += async (_, _) => await RefreshUsage();
    }
    private async Task RefreshUsage()
    {
        try
        {
            var stats = await store.StatsAsync(); int.TryParse(total.Text, out int proposed);
            usage.Text = $"Current quota: {settings.DiskBudgetMb:N0} MB\nActive usage: {stats.UsedBytes.SizeLabel()} · Files on disk: {stats.DiskBytes.SizeLabel()}\nAddition: {proposed - settings.DiskBudgetMb:N0} MB · New total: {proposed:N0} MB\nFree space on history drive: {StoragePolicy.FreeBytes(store.Root).SizeLabel()}";
        }
        catch (Exception e) { error.Text = e.Message; }
    }
    internal static (bool Expand, bool Disable) Warn(Window owner, int level)
    {
        bool expand = false;
        var panel = new StackPanel { Margin = new Thickness(22) };
        string next = level == 90 ? "Next reminders: 95% and 99%." : level == 95 ? "Next reminder: 99%." : "This is the last threshold before the quota.";
        panel.Children.Add(new TextBlock { Text = $"History storage is {level}% full. Expand the quota now?\n\n{next}\nAt the quota, oldest unpinned, unlocked clips are removed automatically. Pins and password-locked clips are preserved; if they fill the quota, new clips cannot be saved.", TextWrapping = TextWrapping.Wrap });
        var disable = new CheckBox { Content = "Don't remind me again", Margin = new Thickness(0, 15, 0, 10) }; panel.Children.Add(disable);
        var window = new Window { Title = "History storage reminder", Width = 480, Height = 330, Content = panel, WindowStartupLocation = WindowStartupLocation.CenterOwner, Owner = owner };
        var actions = new WrapPanel(); panel.Children.Add(actions);
        var yes = new Button { Content = "Expand now", Margin = new Thickness(4) }; yes.Click += (_, _) => { expand = true; window.Close(); }; actions.Children.Add(yes);
        var no = new Button { Content = "Later", Margin = new Thickness(4) }; no.Click += (_, _) => window.Close(); actions.Children.Add(no);
        window.ShowDialog(); return (expand, disable.IsChecked == true);
    }
}
