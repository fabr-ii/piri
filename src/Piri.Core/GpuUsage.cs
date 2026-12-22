using System.Globalization;
using System.Text.RegularExpressions;

namespace Piri.Core;

/// <summary>
/// Rechnet die Werte aus dem Windows-Zähler "GPU Engine" so zusammen wie der Task-Manager:
/// pro Grafikkarte und Engine (3D, Video, Compute …) alle Programme addieren, dann die höchste Engine nehmen.
/// Bei zwei Grafikchips (z. B. AMD im Prozessor + NVIDIA-Karte) zählt nur die gewünschte Karte.
/// </summary>
public static partial class GpuUsage
{
    // z. B. "pid_1234_luid_0x00000000_0x0000D1A6_phys_0_eng_3_engtype_VideoDecode"
    [GeneratedRegex(@"luid_(0x[0-9a-f]+)_(0x[0-9a-f]+)_phys_(\d+)_eng_(\d+)", RegexOptions.IgnoreCase)]
    private static partial Regex InstancePattern();

    /// <summary>Schreibweise der Karte wie in den Zähler-Namen: "luid_0x00000000_0x0000D1A6_phys_0".</summary>
    public static string AdapterKey(int luidHigh, uint luidLow, int phys = 0) =>
        string.Create(CultureInfo.InvariantCulture, $"luid_0x{luidHigh:X8}_0x{luidLow:X8}_phys_{phys}").ToLowerInvariant();

    /// <summary>Auslastung pro Karte (Schlüssel siehe <see cref="AdapterKey"/>).</summary>
    public static Dictionary<string, double> PerAdapter(IEnumerable<(string Instance, double Percent)> engines)
    {
        var perEngine = new Dictionary<(string adapter, string engine), double>();
        foreach (var (instance, percent) in engines)
        {
            var m = InstancePattern().Match(instance);
            if (!m.Success || double.IsNaN(percent)) continue;
            var adapter = $"luid_{m.Groups[1].Value}_{m.Groups[2].Value}_phys_{m.Groups[3].Value}".ToLowerInvariant();
            var key = (adapter, m.Groups[4].Value);
            perEngine[key] = perEngine.GetValueOrDefault(key) + Math.Max(0, percent);
        }
        var result = new Dictionary<string, double>();
        foreach (var ((adapter, _), value) in perEngine)
            result[adapter] = Math.Max(result.GetValueOrDefault(adapter), Math.Min(100, value));
        return result;
    }

    /// <summary>
    /// Wert für die Anzeige: die gewünschte Karte (meist die mit dem meisten eigenen Grafikspeicher),
    /// sonst die am stärksten ausgelastete. Null, wenn es gar keine Werte gibt.
    /// </summary>
    public static double? Pick(IReadOnlyDictionary<string, double> perAdapter, string? preferredAdapter)
    {
        if (perAdapter.Count == 0) return null;
        if (preferredAdapter != null)
        {
            // phys-Nummer kann abweichen → nur über die LUID vergleichen
            var luid = preferredAdapter.Split("_phys_")[0];
            var match = perAdapter.Where(kv => kv.Key.StartsWith(luid, StringComparison.OrdinalIgnoreCase)).ToList();
            if (match.Count > 0) return match.Max(kv => kv.Value);
        }
        return perAdapter.Values.Max();
    }

    /// <summary>Welche Karte ist die "richtige"? Die mit dem meisten eigenen Grafikspeicher (keine Software-Karte).</summary>
    public static string? ChooseDedicated(IEnumerable<(string Adapter, ulong DedicatedBytes, bool Software)> adapters) =>
        adapters.Where(a => !a.Software).OrderByDescending(a => a.DedicatedBytes).Select(a => a.Adapter).FirstOrDefault();
}
