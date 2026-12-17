using System;
using System.Linq;
using LibreHardwareMonitor.Hardware;

namespace Piri;

/// <summary>
/// Liest CPU- und GPU-Temperatur über LibreHardwareMonitor.
/// Die CPU-Temperatur gibt es meist nur, wenn Piri als Administrator läuft; sonst bleibt sie leer.
/// </summary>
internal sealed class TemperatureReader : IDisposable
{
    private Computer? _computer;
    private bool _failed;

    public (double? cpu, double? gpu) Read()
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
