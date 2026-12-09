using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace ClipboardPlus;

internal static class HandoffTests
{
    internal static async Task RunAsync(string root, Action<bool, string> check, bool interactive = true)
    {
        foreach (int scale in new[] { 25, 100, 250 })
        {
            var settings = new AppSettings { InterfaceScale = scale, SidebarWidth = 64, SidebarExpanded = true };
            string directory = Path.Combine(root, "preferences-" + scale); settings.Save(directory);
            check(AppSettings.Load(directory) == settings, $"Scale {scale}% and sidebar preferences survive restart");
            check(Math.Abs(InterfaceSizing.SliderToPercent(InterfaceSizing.PercentToSlider(scale)) - scale) < .001, $"Scale {scale}% maps correctly to slider");
        }
        check(InterfaceSizing.SliderToPercent(50) == 100, "Interface scale slider places 100% at center");
        foreach (int invalid in new[] { 24, 251 })
        {
            bool rejected = false; try { (new AppSettings { InterfaceScale = invalid }).Validate(); } catch (ArgumentException) { rejected = true; }
            check(rejected, $"Reject interface scale {invalid}%");
        }
        var config = new AppSettings();
        foreach (int level in new[] { 90, 95, 99 })
        {
            long used = (long)Math.Ceiling(config.DiskBudgetMb * 1048576d * level / 100);
            var observation = StoragePolicy.Observe(config, used); config = observation.Settings;
            check(observation.Notify == level && StoragePolicy.Observe(config, used).Notify == 0, $"Storage {level}% warns once per crossing");
        }
        var fluctuation = StoragePolicy.Observe(config, (long)(512 * 1048576d * .96)).Settings;
        check(StoragePolicy.Observe(fluctuation, 512 * 1048576L).Notify == 0, "Quota pruning fluctuations do not repeat a previously shown 99% warning");
        check(StoragePolicy.Observe(config with { StorageRemindersDisabled = true }, 512 * 1048576L).Notify == 0, "Don't remind again suppresses storage warnings");
        config = StoragePolicy.Observe(config, 0).Settings;
        check(StoragePolicy.Observe(config, 512 * 1048576L).Notify == 99, "Clearing storage rearms thresholds");
        config = config with { DiskBudgetMb = 1024 };
        check(StoragePolicy.Observe(config, 512 * 1048576L).Notify == 0, "Quota increase recomputes utilization");
        bool insufficient = false; try { StoragePolicy.ValidateGrowth(512, 1024, 1); } catch (IOException) { insufficient = true; }
        check(insufficient, "Quota increase rejects insufficient drive space");
        bool shrink = false; try { StoragePolicy.ValidateGrowth(512, 511, long.MaxValue); } catch (ArgumentException) { shrink = true; }
        check(shrink, "Expansion cannot reduce existing quota");
        if (!interactive) return;
        using var store = new HistoryStore(Path.Combine(root, "selection-clear"), new());
        for (int i = 0; i < 90; i++) await store.AddAsync(new() { Text = "Selection regression " + i });
        check(await MainWindow.VerifyClearSelectionAsync(store), "Clear selection removes offscreen items, remains empty after refresh and search, disables stale actions");
        await VerifyScaleDialogsAsync(root, check);
        await VerifyQuotaDialogsAsync(root, check);
        check(await MainWindow.VerifyNarrowWindowAsync(store), "Window narrows to 480 DIPs with a compact rail, and the rail labels return when widened or dragged wide");
        check(await MainWindow.VerifySidebarAsync(store), "Sidebar toggles and independent compact/expanded drag widths persist without overwriting each other");
    }
    private static async Task VerifyScaleDialogsAsync(string root, Action<bool, string> check)
    {
        var owner = new Window { Width = 420, Height = 220, Content = new TextBlock { Text = "Scale test owner" }, ShowActivated = false }; owner.Show();
        string path = Path.Combine(root, "trial-settings"); new AppSettings { InterfaceScale = 125 }.Save(path);
        try
        {
            InterfaceSizing.Set(125);
            foreach (string action in new[] { "Yes", "No", "Close" })
            {
                var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(150) };
                timer.Tick += (_, _) =>
                {
                    var dialog = System.Windows.Application.Current.Windows.Cast<Window>().FirstOrDefault(w => w.Title == "Interface scale");
                    if (dialog is null) return;
                    timer.Stop();
                    if (action == "Close") dialog.Close();
                    else FindButtons(dialog).Single(b => Equals(b.Content, action)).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                };
                timer.Start(); bool confirmed;
                try { confirmed = InterfaceSizing.Confirm(owner, action == "Yes" ? 25 : 250); } finally { timer.Stop(); }
                check(confirmed == (action == "Yes") && InterfaceSizing.Percent == 125, $"Scale trial {action} returns correct result and preserves previous 125% until save");
                check(AppSettings.Load(path).InterfaceScale == 125, $"Restart during {action} trial sees last confirmed setting");
            }
            var unattended = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(20) };
            unattended.Tick += (_, _) =>
            {
                var dialog = System.Windows.Application.Current.Windows.Cast<Window>().FirstOrDefault(w => w.Title == "Interface scale");
                if (dialog is null) return;
                dialog.Title = "Automatic rollback test — please wait";
                foreach (var button in FindButtons(dialog)) button.IsEnabled = false;
                unattended.Stop();
            };
            unattended.Start();
            var watch = Stopwatch.StartNew(); bool expired;
            try { expired = InterfaceSizing.Confirm(owner, 250); } finally { unattended.Stop(); }
            check(!expired && watch.Elapsed.TotalSeconds >= 15 && watch.Elapsed.TotalSeconds < 30 && InterfaceSizing.Percent == 125, $"Scale trial automatically rolls back after 15 seconds (elapsed {watch.Elapsed.TotalSeconds:F2}s, confirmed {expired}, scale {InterfaceSizing.Percent})");
        }
        finally { InterfaceSizing.Set(100); owner.Close(); }
        await Task.CompletedTask;
    }
    private static async Task VerifyQuotaDialogsAsync(string root, Action<bool, string> check)
    {
        using var store = new HistoryStore(Path.Combine(root, "quota-dialogs"), new());
        var initial = new AppSettings(); initial.Save(store.Root);
        foreach (bool accept in new[] { false, true })
        {
            int saves = 0; bool savedBeforeConfirmation = false;
            var dialog = new StorageWindow(store, initial, value => { saves++; value.Save(store.Root); return Task.CompletedTask; });
            var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(50) };
            bool applied = false;
            timer.Tick += (_, _) =>
            {
                var confirm = System.Windows.Application.Current.Windows.Cast<Window>().FirstOrDefault(w => w.Title == "Confirm quota");
                if (confirm is not null)
                {
                    savedBeforeConfirmation = saves != 0 || AppSettings.Load(store.Root).DiskBudgetMb != 512;
                    FindButtons(confirm).Single(b => Equals(b.Content, accept ? "Yes" : "Cancel")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    timer.Stop();
                    if (!accept) dialog.Dispatcher.BeginInvoke(dialog.Close);
                }
                else if (!applied && dialog.IsLoaded)
                {
                    applied = true;
                    FindTextBoxes(dialog).Single().Text = "513";
                    dialog.Dispatcher.BeginInvoke(() => FindButtons(dialog).Single(b => Equals(b.Content, "Apply")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent)));
                }
            };
            timer.Start(); try { dialog.ShowDialog(); } finally { timer.Stop(); }
            check(!savedBeforeConfirmation && saves == (accept ? 1 : 0) && AppSettings.Load(store.Root).DiskBudgetMb == (accept ? 513 : 512), $"Quota dialog {(accept ? "confirmation saves" : "cancellation preserves")} the quota only after approval");
        }
        await Task.CompletedTask;
    }
    private static IEnumerable<TextBox> FindTextBoxes(DependencyObject root)
    {
        if (root is TextBox box) yield return box;
        foreach (var child in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>()) foreach (var found in FindTextBoxes(child)) yield return found;
    }
    private static IEnumerable<Button> FindButtons(DependencyObject root)
    {
        if (root is Button button) yield return button;
        foreach (var child in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>()) foreach (var found in FindButtons(child)) yield return found;
    }
}
