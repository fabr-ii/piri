using System.Globalization;

namespace Piri.Core;

/// <summary>Ein Messwert-Paket, das über Piri angezeigt wird.</summary>
public sealed record SystemStats(
    double CpuPercent,
    double RamUsedGb,
    double RamTotalGb,
    double? GpuPercent,
    double DiskUsedGb,
    double DiskTotalGb)
{
    public double RamPercent => RamTotalGb <= 0 ? 0 : RamUsedGb / RamTotalGb * 100;
    public double DiskPercent => DiskTotalGb <= 0 ? 0 : DiskUsedGb / DiskTotalGb * 100;

    private static readonly CultureInfo De = CultureInfo.GetCultureInfo("de-DE");

    public string CpuText => $"{CpuPercent:0}%";
    public string RamText => string.Create(De, $"{RamUsedGb:0.0}/{RamTotalGb:0} GB");
    public string GpuText => GpuPercent is { } g ? $"{g:0}%" : "–";
    public string DiskText => $"{DiskTotalGb - DiskUsedGb:0} GB frei";
}

/// <summary>Berechnet die CPU-Auslastung aus zwei Messungen der System-Zeitzähler.</summary>
public sealed class CpuUsageCalculator
{
    private ulong _idle, _kernel, _user;
    private bool _hasPrevious;

    /// <param name="kernel">Kernel-Zeit inkl. Leerlauf (so liefert es Windows).</param>
    public double Next(ulong idle, ulong kernel, ulong user)
    {
        double result = 0;
        if (_hasPrevious)
        {
            var idleDelta = idle - _idle;
            var total = (kernel - _kernel) + (user - _user);
            if (total > 0) result = Math.Clamp((1.0 - (double)idleDelta / total) * 100, 0, 100);
        }
        (_idle, _kernel, _user, _hasPrevious) = (idle, kernel, user, true);
        return result;
    }
}
