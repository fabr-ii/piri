using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using Piri.Core;

namespace Piri;

/// <summary>Liest CPU, RAM, GPU und Festplatte direkt von Windows. Nur lesen, nie etwas ändern.</summary>
internal sealed class SystemMonitor : IDisposable
{
    private readonly CpuUsageCalculator _cpu = new();
    private PerformanceCounterCategory? _gpuCategory;
    private bool _gpuUnavailable;
    private bool _gpuAdapterChecked;
    private string? _gpuAdapter;
    private Dictionary<string, CounterSample> _gpuSamples = new();

    public SystemStats Read()
    {
        return new SystemStats(ReadCpu(), ReadRam(out var total), total, ReadGpu(), ReadDisk(out var diskTotal), diskTotal);
    }

    private double ReadCpu()
    {
        if (!GetSystemTimes(out var idle, out var kernel, out var user)) return 0;
        return _cpu.Next(idle, kernel, user);
    }

    private static double ReadRam(out double totalGb)
    {
        var mem = new MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf<MEMORYSTATUSEX>() };
        if (!GlobalMemoryStatusEx(ref mem)) { totalGb = 0; return 0; }
        totalGb = mem.ullTotalPhys / 1073741824.0;
        return (mem.ullTotalPhys - mem.ullAvailPhys) / 1073741824.0;
    }

    private static double ReadDisk(out double totalGb)
    {
        try
        {
            var drive = new DriveInfo(Path.GetPathRoot(Environment.SystemDirectory) ?? "C:\\");
            totalGb = drive.TotalSize / 1073741824.0;
            return (drive.TotalSize - drive.AvailableFreeSpace) / 1073741824.0;
        }
        catch
        {
            totalGb = 0;
            return 0;
        }
    }

    /// <summary>
    /// GPU-Auslastung wie im Task-Manager, aber nur für die richtige Grafikkarte (z. B. NVIDIA, nicht der
    /// Grafikchip im Prozessor). Ein Schnappschuss aller Zähler pro Sekunde; der Wert ergibt sich aus der
    /// Differenz zum letzten Schnappschuss (ein einzelner Messwert ist bei Windows immer 0).
    /// </summary>
    private double? ReadGpu()
    {
        if (_gpuUnavailable) return null;
        try
        {
            if (!_gpuAdapterChecked)
            {
                _gpuAdapterChecked = true;
                _gpuAdapter = GraphicsAdapters.DedicatedKey(out _);
            }
            _gpuCategory ??= new PerformanceCounterCategory("GPU Engine");
            var data = _gpuCategory.ReadCategory()["Utilization Percentage"];
            var now = new Dictionary<string, CounterSample>();
            var values = new List<(string, double)>();
            if (data != null)
            {
                foreach (InstanceData instance in data.Values)
                {
                    now[instance.InstanceName] = instance.Sample;
                    if (_gpuSamples.TryGetValue(instance.InstanceName, out var before))
                        values.Add((instance.InstanceName, CounterSample.Calculate(before, instance.Sample)));
                }
            }
            var first = _gpuSamples.Count == 0;
            _gpuSamples = now;
            if (first) return 0;   // erster Schnappschuss: noch kein Vergleich möglich
            return GpuUsage.Pick(GpuUsage.PerAdapter(values), _gpuAdapter) ?? 0;
        }
        catch
        {
            _gpuUnavailable = true; // z. B. alte Treiber: dann einfach "–" anzeigen
            return null;
        }
    }

    public void Dispose() { }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetSystemTimes(out ulong idle, out ulong kernel, out ulong user);

    [StructLayout(LayoutKind.Sequential)]
    private struct MEMORYSTATUSEX
    {
        public uint dwLength, dwMemoryLoad;
        public ulong ullTotalPhys, ullAvailPhys, ullTotalPageFile, ullAvailPageFile, ullTotalVirtual, ullAvailVirtual, ullAvailExtendedVirtual;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX buffer);
}
