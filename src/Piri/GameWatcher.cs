using System;
using System.Runtime.InteropServices;
using System.Text;
using Piri.Core;

namespace Piri;

/// <summary>Schaut nach, ob das Fenster im Vordergrund ein Vollbild-Spiel ist. Sehr billig (ein paar Windows-Aufrufe).</summary>
internal static class GameWatcher
{
    public static bool IsGameRunning()
    {
        try
        {
            var d3d = SHQueryUserNotificationState(out var state) == 0 && state == 3; // QUNS_RUNNING_D3D_FULL_SCREEN
            var hwnd = GetForegroundWindow();
            if (hwnd == IntPtr.Zero) return d3d;

            GetWindowThreadProcessId(hwnd, out var pid);
            if (pid == Environment.ProcessId) return false;   // Piri selbst

            var cls = new StringBuilder(256);
            GetClassName(hwnd, cls, cls.Capacity);
            if (!GetWindowRect(hwnd, out var w)) return d3d;

            var mon = MonitorFromWindow(hwnd, 2 /* NEAREST */);
            var info = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
            if (!GetMonitorInfo(mon, ref info)) return d3d;

            return GameModeDetector.IsFullscreen(
                new(w.Left, w.Top, w.Right, w.Bottom),
                new(info.rcMonitor.Left, info.rcMonitor.Top, info.rcMonitor.Right, info.rcMonitor.Bottom),
                cls.ToString(), d3d);
        }
        catch
        {
            return false;
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential)]
    private struct MONITORINFO { public int cbSize; public RECT rcMonitor, rcWork; public uint dwFlags; }

    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr hWnd, StringBuilder name, int max);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out int pid);
    [DllImport("user32.dll")] private static extern IntPtr MonitorFromWindow(IntPtr hWnd, uint flags);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO info);
    [DllImport("shell32.dll")] private static extern int SHQueryUserNotificationState(out int state);
}
