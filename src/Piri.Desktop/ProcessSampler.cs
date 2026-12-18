using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Piri.Core;

namespace Piri.Desktop;

/// <summary>Misst, welche Programme wie viel RAM und CPU brauchen. Nur lesen.</summary>
internal sealed class ProcessSampler
{
    private readonly Dictionary<int, TimeSpan> _lastCpu = new();
    private DateTime _lastTime = DateTime.MinValue;

    public IReadOnlyList<ProgramUsage> Sample()
    {
        var now = DateTime.UtcNow;
        var elapsed = _lastTime == DateTime.MinValue ? 0 : (now - _lastTime).TotalMilliseconds;
        _lastTime = now;

        var byName = new Dictionary<string, (double ram, double cpu)>(StringComparer.OrdinalIgnoreCase);
        var seen = new HashSet<int>();

        foreach (var p in Process.GetProcesses())
        {
            using (p)
            {
                try
                {
                    seen.Add(p.Id);
                    var ram = p.WorkingSet64 / 1073741824.0;
                    double cpu = 0;
                    try
                    {
                        var total = p.TotalProcessorTime;
                        if (elapsed > 0 && _lastCpu.TryGetValue(p.Id, out var before))
                            cpu = (total - before).TotalMilliseconds / (elapsed * Environment.ProcessorCount) * 100;
                        _lastCpu[p.Id] = total;
                    }
                    catch
                    {
                        // Systemprozesse dürfen wir nicht auslesen – egal.
                    }

                    byName.TryGetValue(p.ProcessName, out var sum);
                    byName[p.ProcessName] = (sum.ram + ram, sum.cpu + cpu);
                }
                catch
                {
                    // Prozess ist zwischendurch beendet worden.
                }
            }
        }

        foreach (var gone in _lastCpu.Keys.Where(id => !seen.Contains(id)).ToList()) _lastCpu.Remove(gone);

        return byName.Select(kv => new ProgramUsage(kv.Key, kv.Value.ram, Math.Min(100, kv.Value.cpu)))
                     .OrderByDescending(p => p.RamGb)
                     .ToList();
    }
}
