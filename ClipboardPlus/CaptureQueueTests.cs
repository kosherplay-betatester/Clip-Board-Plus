using System.Runtime.InteropServices;
using System.Windows;

namespace ClipboardPlus;

internal static class CaptureQueueTests
{
    [DllImport("user32.dll")] private static extern bool OpenClipboard(IntPtr owner);
    [DllImport("user32.dll")] private static extern bool CloseClipboard();
    [DllImport("user32.dll")] private static extern bool PostMessage(IntPtr hwnd, uint msg, IntPtr wp, IntPtr lp);
    internal static async Task RunAsync(Action<bool, string> check)
    {
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var saved = new System.Collections.Concurrent.ConcurrentQueue<string>();
        var errors = new System.Collections.Concurrent.ConcurrentQueue<string>();
        using var service = new ClipboardService(new(), async p => { await release.Task; saved.Enqueue(p.Text); }, errors.Enqueue);
        await service.Ready;
        try
        {
            for (int i = 0; i < 12; i++)
            {
                string text = $"Queued while disk busy {i}";
                await Write(text);
                for (int wait = 0; wait < 100 && service.AcceptedSnapshots < i + 1; wait++) await Task.Delay(5);
                if (service.AcceptedSnapshots != i + 1) throw new InvalidOperationException("Capture snapshot did not arrive before the next fixture update.");
            }
            check(saved.IsEmpty && service.AcceptedSnapshots == 12, "Twelve clipboard updates are snapshotted while the first disk save is blocked");
            release.SetResult();
            for (int wait = 0; wait < 100 && saved.Count < 12; wait++) await Task.Delay(10);
            check(saved.SequenceEqual(Enumerable.Range(0, 12).Select(i => $"Queued while disk busy {i}")) && errors.IsEmpty, "Queued snapshots persist in order after the clipboard has changed");
            service.Paused = true;
        }
        finally { release.TrySetResult(); }
        int attempts = 0;
        var failures = new System.Collections.Concurrent.ConcurrentQueue<string>();
        using var failing = new ClipboardService(new(), _ => { Interlocked.Increment(ref attempts); throw new IOException("Synthetic storage unavailable"); }, failures.Enqueue);
        await failing.Ready;
        await Write("Final failure fixture");
        for (int wait = 0; wait < 160 && failures.IsEmpty; wait++) await Task.Delay(25);
        check(attempts == 12 && failures.Count == 1, "Final storage failure retries twelve times and reports failure rather than success");
        failing.Paused = true;
        var captured = new System.Collections.Concurrent.ConcurrentQueue<ClipPayload>();
        using var reader = new ClipboardService(new(), p => { captured.Enqueue(p); return Task.CompletedTask; }, errors.Enqueue);
        await reader.Ready;
        var marked = new System.Windows.DataObject(); marked.SetText("External content retaining an old internal format"); marked.SetData("ClipboardPlus.Internal", new MemoryStream(Guid.NewGuid().ToByteArray()), false);
        System.Windows.Clipboard.SetDataObject(marked, true);
        for (int wait = 0; wait < 100 && captured.IsEmpty; wait++) await Task.Delay(10);
        check(captured.TryDequeue(out var external) && external.Text == "External content retaining an old internal format", "A foreign clipboard update carrying an internal-format marker is not suppressed");
        reader.Paused = true;
        await Write("Temporarily locked clipboard fixture");
        var locked = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var unlock = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var holder = Task.Run(() =>
        {
            for (int i = 0; !OpenClipboard(IntPtr.Zero); i++) { if (i > 100) throw new IOException("Could not acquire test clipboard lock."); Thread.Sleep(5); }
            locked.SetResult();
            try { unlock.Task.GetAwaiter().GetResult(); } finally { CloseClipboard(); }
        });
        await locked.Task; reader.Paused = false;
        // A real WM_CLIPBOARDUPDATE while a foreign thread owns the clipboard exercises the retry path deterministically.
        PostMessage(reader.ListenerHandle, 0x31D, IntPtr.Zero, IntPtr.Zero);
        await Task.Delay(220); check(captured.IsEmpty, "Locked clipboard is not treated as an empty successful capture");
        unlock.SetResult(); await holder;
        for (int wait = 0; wait < 150 && captured.IsEmpty; wait++) await Task.Delay(10);
        check(captured.TryDequeue(out var recovered) && recovered.Text == "Temporarily locked clipboard fixture", "Capture succeeds after a temporary native clipboard lock is released");
        reader.Paused = true;
    }
    private static async Task Write(string text)
    {
        for (int attempt = 0; ; attempt++)
        {
            try { System.Windows.Clipboard.SetText(text); return; }
            catch (ExternalException) when (attempt < 30) { await Task.Delay(25); }
        }
    }
}
