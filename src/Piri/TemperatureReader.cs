using System;
using System.IO.MemoryMappedFiles;
using System.Linq;
using Piri.Core;
using LibreHardwareMonitor.Hardware;

namespace Piri;

/// <summary>
/// Liest CPU- und GPU-Temperatur. CPU zuerst aus Core Temp (läuft ohne Admin, wenn Core Temp offen ist),
/// sonst über LibreHardwareMonitor (CPU dann meist nur als Administrator). GPU über LibreHardwareMonitor.
/// </summary>
internal sealed class TemperatureReader : IDisposable
{
    private Computer? _computer;
    private bool _failed;

    public (double? cpu, double? gpu) Read()
    {
        var (cpu, gpu) = ReadLibre();
        return (ReadCoreTemp() ?? cpu, gpu);
    }

    /// <summary>Liest bei Core Temp mit. Null, wenn Core Temp nicht läuft.</summary>
    private static double? ReadCoreTemp()
    {
        foreach (var name in new[] { CoreTempData.MappingName, CoreTempData.LegacyMappingName })
        {
            try
            {
                using var map = MemoryMappedFile.OpenExisting(name, MemoryMappedFileRights.Read);
                using var view = map.CreateViewAccessor(0, CoreTempData.MinSize, MemoryMappedFileAccess.Read);
                var buffer = new byte[CoreTempData.MinSize];
                view.ReadArray(0, buffer, 0, buffer.Length);
                if (CoreTempData.HottestCoreC(buffer) is { } t) return t;
            }
            catch
            {
                // Core Temp läuft nicht (oder ältere Version) – nächsten Namen probieren.
            }
        }
        return null;
    }

    private (double? cpu, double? gpu) ReadLibre()
    {
        if (_failed) return (null, null);
        try
        {
            if (_computer == null)
            {
                _computer = new Computer { IsCpuEnabled = true, IsGpuEnabled = true };
                _computer.Open();
            }

            double? cpu = null, gpu = null;
            foreach (var hw in _computer.Hardware)
            {
                hw.Update();
                var temps = hw.Sensors.Where(s => s.SensorType == SensorType.Temperature && s.Value is > 0 and < 150).ToList();
                if (temps.Count == 0) continue;

                if (hw.HardwareType == HardwareType.Cpu)
                {
                    var package = temps.FirstOrDefault(s => s.Name.Contains("Package", StringComparison.OrdinalIgnoreCase)
                                                         || s.Name.Contains("Tctl", StringComparison.OrdinalIgnoreCase));
                    cpu = package?.Value ?? temps.Max(s => s.Value);
                }
                else if (hw.HardwareType is HardwareType.GpuNvidia or HardwareType.GpuAmd or HardwareType.GpuIntel)
                {
                    var core = temps.FirstOrDefault(s => s.Name.Contains("Core", StringComparison.OrdinalIgnoreCase));
                    var value = core?.Value ?? temps.Max(s => s.Value);
                    gpu = gpu is null ? value : Math.Max(gpu.Value, value ?? 0);
                }
            }
            return (cpu, gpu);
        }
        catch
        {
            _failed = true;
            return (null, null);
        }
    }

    public void Dispose()
    {
        try { _computer?.Close(); } catch { /* egal */ }
    }
}
