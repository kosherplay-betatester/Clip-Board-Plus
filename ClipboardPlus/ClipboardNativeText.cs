using System.Runtime.InteropServices;

namespace ClipboardPlus;

// Read the authoritative CF_UNICODETEXT bytes. OLE/WPF auto-conversion can fall back to
// a lossy ANSI representation even when the native Unicode format remains intact.
internal static class ClipboardNativeText
{
    [DllImport("user32.dll")] private static extern bool OpenClipboard(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern bool CloseClipboard();
    [DllImport("user32.dll")] private static extern bool IsClipboardFormatAvailable(uint format);
    [DllImport("user32.dll")] private static extern IntPtr GetClipboardData(uint format);
    [DllImport("kernel32.dll")] private static extern IntPtr GlobalLock(IntPtr memory);
    [DllImport("kernel32.dll")] private static extern bool GlobalUnlock(IntPtr memory);
    [DllImport("kernel32.dll")] private static extern UIntPtr GlobalSize(IntPtr memory);
    internal static async Task<string?> ReadAsync(long limit = 128 * 1048576L)
    {
        for (int attempt = 0; ; attempt++)
        {
            try { return Read(limit); }
            catch (ExternalException) when (attempt < 19) { await Task.Delay(25); }
        }
    }
    internal static string? Read(long limit = 128 * 1048576L)
    {
        if (!OpenClipboard(IntPtr.Zero)) throw new ExternalException("Clipboard is temporarily locked.");
        try
        {
            if (!IsClipboardFormatAvailable(13)) return null;
            var memory = GetClipboardData(13);
            if (memory == IntPtr.Zero) throw new ExternalException("Unicode clipboard data is not ready.");
            ulong size = GlobalSize(memory).ToUInt64();
            if (size > (ulong)limit + 64 || size > int.MaxValue) throw new InvalidOperationException("Text exceeds Maximum single clip in Settings. Nothing was truncated.");
            if (size < 2) throw new InvalidOperationException("Unicode clipboard data is incomplete.");
            var pointer = GlobalLock(memory);
            if (pointer == IntPtr.Zero) throw new ExternalException("Unicode clipboard data is temporarily unavailable.");
            try
            {
                var characters = new char[(int)(size / 2)]; Marshal.Copy(pointer, characters, 0, characters.Length);
                int length = Array.IndexOf(characters, '\0');
                if (length < 0) throw new InvalidOperationException("Unicode clipboard text is not terminated correctly.");
                if ((long)length * 2 > limit) throw new InvalidOperationException("Text exceeds Maximum single clip in Settings. Nothing was truncated.");
                return new string(characters, 0, length);
            }
            finally { GlobalUnlock(memory); }
        }
        finally { CloseClipboard(); }
    }
}
