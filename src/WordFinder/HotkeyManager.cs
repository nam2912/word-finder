using System.Runtime.InteropServices;

namespace WordFinder;

/// <summary>Win32 interop: global hotkey registration and window focus.</summary>
public sealed class HotkeyManager : IDisposable
{
    public const int WmHotkey = 0x0312;

    private const int HotkeyId = 1;
    private const uint ModAlt = 0x0001;
    private const uint ModControl = 0x0002;
    private const uint VkSpace = 0x20;

    private readonly IntPtr _windowHandle;
    private bool _registered;

    public HotkeyManager(IntPtr windowHandle) => _windowHandle = windowHandle;

    /// <summary>
    /// Registers Ctrl+Space, falling back to Ctrl+Alt+Space if another app owns it.
    /// Returns the active combo, or null when both registrations fail.
    /// </summary>
    public string? Register()
    {
        if (RegisterHotKey(_windowHandle, HotkeyId, ModControl, VkSpace))
        {
            _registered = true;
            return "Ctrl+Space";
        }
        if (RegisterHotKey(_windowHandle, HotkeyId, ModControl | ModAlt, VkSpace))
        {
            _registered = true;
            return "Ctrl+Alt+Space";
        }
        return null;
    }

    public void Dispose()
    {
        if (_registered)
        {
            UnregisterHotKey(_windowHandle, HotkeyId);
            _registered = false;
        }
    }

    public static IntPtr ForegroundWindow() => GetForegroundWindow();

    public static bool IsLiveWindow(IntPtr handle) => handle != IntPtr.Zero && IsWindow(handle);

    public static void FocusWindow(IntPtr handle)
    {
        if (IsIconic(handle))
        {
            ShowWindow(handle, SwRestore);
        }
        SetForegroundWindow(handle);
    }

    private const int SwRestore = 9;

    [DllImport("user32.dll")]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll")]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool IsWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool IsIconic(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
}
