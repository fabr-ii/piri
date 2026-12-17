using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using Piri.Core;

namespace Piri;

/// <summary>Listet die sichtbaren Fenster von oben nach unten auf (für das Klettern auf Fenster).</summary>
internal static class WindowScanner
{
    public static List<WindowBox> Scan()
    {
        var list = new List<WindowBox>();
        var ownPid = Environment.ProcessId;
        EnumWindows((h, _) =>
        {
            try
            {
                if (!IsWindowVisible(h) || IsIconic(h)) return true;
                GetWindowThreadProcessId(h, out var pid);
                if (pid == ownPid || IsCloaked(h)) return true;

                var ex = GetWindowLong(h, GWL_EXSTYLE);
                // Klickdurchlässige Overlays (z. B. vom Grafiktreiber) und Menüs/Tooltips zählen nicht.
                if ((ex & (WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW)) != 0) return true;

                var cls = ClassName(h);
                if (cls is "Progman" or "WorkerW" or "Shell_TrayWnd" or "Shell_SecondaryTrayWnd") return true;

                if (!Bounds(h, out var r) || r.Right - r.Left < 50 || r.Bottom - r.Top < 50) return true;

                var mainWindow = GetWindow(h, GW_OWNER) == IntPtr.Zero || (ex & WS_EX_APPWINDOW) != 0;
                var canSit = mainWindow && GetWindowTextLength(h) > 0
                             && r.Right - r.Left >= 200 && r.Bottom - r.Top >= 150;
                list.Add(new WindowBox(h, r.Left, r.Top, r.Right, r.Bottom, IsZoomed(h), canSit));
            }
            catch
            {
                // einzelnes kaputtes Fenster überspringen
            }
            return true;
        }, IntPtr.Zero);
        return list;
    }

    private static bool Bounds(IntPtr h, out RECT r)
    {
        // Sichtbarer Rahmen ohne den unsichtbaren Schatten-Rand von Windows 10/11
        if (DwmGetWindowAttribute(h, DWMWA_EXTENDED_FRAME_BOUNDS, out r, Marshal.SizeOf<RECT>()) == 0) return true;
        return GetWindowRect(h, out r);
    }

    private static bool IsCloaked(IntPtr h) =>
        DwmGetWindowAttribute(h, DWMWA_CLOAKED, out int cloaked, sizeof(int)) == 0 && cloaked != 0;

    private static string ClassName(IntPtr h)
    {
        var sb = new StringBuilder(64);
        GetClassName(h, sb, sb.Capacity);
        return sb.ToString();
    }

    private const int GWL_EXSTYLE = -20;
    private const int WS_EX_TRANSPARENT = 0x20, WS_EX_TOOLWINDOW = 0x80, WS_EX_APPWINDOW = 0x40000;
    private const uint GW_OWNER = 4;
    private const int DWMWA_EXTENDED_FRAME_BOUNDS = 9, DWMWA_CLOAKED = 14;

    [StructLayout(LayoutKind.Sequential)]
    public struct RECT { public int Left, Top, Right, Bottom; }

    private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumWindowsProc proc, IntPtr lParam);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern bool IsZoomed(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern int GetWindowLong(IntPtr hWnd, int index);
    [DllImport("user32.dll")] private static extern IntPtr GetWindow(IntPtr hWnd, uint cmd);
    [DllImport("user32.dll")] private static extern int GetWindowTextLength(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out int pid);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr hWnd, StringBuilder name, int max);
    [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr hWnd, int attr, out RECT value, int size);
    [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr hWnd, int attr, out int value, int size);
}
