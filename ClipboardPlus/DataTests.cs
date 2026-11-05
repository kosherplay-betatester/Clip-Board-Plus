namespace ClipboardPlus;

internal static class DataTests
{
    internal static async Task<int> RoutingAsync(string reportPath)
    {
        var previous = System.Windows.Clipboard.GetDataObject();
        try
        {
            for (int run = 0; run < 10; run++)
            {
                using var store = new HistoryStore(Path.Combine(Path.GetTempPath(), "ClipboardPlus-RoutingSoak-" + Guid.NewGuid().ToString("N")), new());
                if (!await MainWindow.VerifyClipboardRoutingAsync(store)) throw new InvalidOperationException("Routing verification failed.");
            }
            await File.WriteAllTextAsync(reportPath, "240 routing checks passed"); return 0;
        }
        catch (Exception error) { await File.WriteAllTextAsync(reportPath, error.ToString()); return 1; }
        finally { if (previous is not null) System.Windows.Clipboard.SetDataObject(previous, true); }
    }
    internal static async Task<int> RunAsync(string reportPath)
    {
        string root = Path.Combine(Path.GetTempPath(), "ClipboardPlus-DataTests-" + Guid.NewGuid().ToString("N"));
        var report = new List<object>(); int passed = 0; var elapsed = Stopwatch.StartNew();
        void Check(bool ok, string name) { if (!ok) throw new InvalidOperationException(name); passed++; report.Add(new { test = name, result = "passed" }); }
        try
        {
            await ReliabilityTests.RunAsync(root, Check);
            await ImageTests.RunAsync(root, Check);
            await CodeTests.CoreAsync(root, Check);
            await HandoffTests.RunAsync(root, Check, interactive: false);
            using var store = new HistoryStore(Path.Combine(root, "protected-pruning"), new AppSettings { MaxItems = 100, SensitiveMode = "Lock" });
            store.Vault.Create("Synthetic test password", "Synthetic test password");
            long protectedId = await store.AddAsync(new() { Text = "Card 4111 1111 1111 1111" });
            long pin = await store.AddAsync(new() { Text = "Pinned fixture" }, true);
            for (int i = 0; i < 110; i++) await store.AddAsync(new() { Text = "Unprotected fixture " + i });
            Check(await store.LockedCountAsync() == 1 && (await store.StatsAsync()).Count == 100, "Capacity pruning preserves both locked and pinned clips");
            await store.ClearAsync(false);
            var stats = await store.StatsAsync();
            Check(stats.Count == 2 && await store.LockedCountAsync() == 1 && await store.GetAsync(pin) is not null, "Clear unpinned preserves password-protected clips and pins");
            Check(stats.UsedBytes > 0 && stats.DiskBytes >= stats.UsedBytes, "Storage usage reports active pages separately from physical files");
            bool rejected = false;
            try { ClipboardService.CreateManyData([new() { Text = "Caption" }, new() { Kind = ClipKind.Image }], Path.Combine(root, "exports")); }
            catch (InvalidOperationException) { rejected = true; }
            Check(rejected, "Missing image pixels cancel an entire mixed clipboard publication");
            report.Add(new { summary = "passed", passed, elapsedMs = elapsed.ElapsedMilliseconds });
            await File.WriteAllTextAsync(reportPath, JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true })); return 0;
        }
        catch (Exception error)
        {
            report.Add(new { summary = "failed", passed, error = error.ToString() });
            await File.WriteAllTextAsync(reportPath, JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true })); return 1;
        }
    }
}
