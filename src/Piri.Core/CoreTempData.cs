namespace Piri.Core;

/// <summary>
/// Liest die CPU-Temperatur aus dem Shared Memory von Core Temp (alcpu.com/CoreTemp/developers.html).
/// Core Temp läuft bei dir sowieso mit Treiber – Piri liest nur mit und braucht dafür keine Admin-Rechte.
/// </summary>
public static class CoreTempData
{
    public const string MappingName = "CoreTempMappingObjectEx";
    public const string LegacyMappingName = "CoreTempMappingObject";

    // Feld-Offsets (4-Byte-Ausrichtung), siehe Core-Temp-Entwicklerseite
    private const int TjMaxOffset = 256 * 4;               // uiLoad[256]
    private const int CoreCntOffset = TjMaxOffset + 128 * 4; // uiTjMax[128]
    private const int CpuCntOffset = CoreCntOffset + 4;
    private const int TempOffset = CpuCntOffset + 4;        // fTemp[256]
    private const int NameOffset = TempOffset + 256 * 4 + 4 * 4; // nach fVID, fCPUSpeed, fFSBSpeed, fMultiplier
    private const int FahrenheitOffset = NameOffset + 100;
    private const int DeltaOffset = FahrenheitOffset + 1;

    /// <summary>Mindestgröße, die gelesen werden muss.</summary>
    public const int MinSize = DeltaOffset + 1;

    /// <summary>Heißester Kern in °C, oder null wenn die Daten unbrauchbar sind.</summary>
    public static double? HottestCoreC(ReadOnlySpan<byte> data)
    {
        if (data.Length < MinSize) return null;
        var coreCnt = BitConverter.ToUInt32(data[CoreCntOffset..]);
        var cpuCnt = BitConverter.ToUInt32(data[CpuCntOffset..]);
        if (coreCnt == 0 || cpuCnt == 0 || coreCnt * cpuCnt > 256) return null;

        var fahrenheit = data[FahrenheitOffset] != 0;
        var delta = data[DeltaOffset] != 0;
        double? max = null;

        for (var i = 0; i < coreCnt * cpuCnt; i++)
        {
            double t = BitConverter.ToSingle(data[(TempOffset + i * 4)..]);
            if (delta)
            {
                var cpu = (int)(i / coreCnt);
                t = BitConverter.ToUInt32(data[(TjMaxOffset + cpu * 4)..]) - t;
            }
            if (fahrenheit) t = (t - 32) * 5 / 9;
            if (t is > 0 and < 150) max = max is null ? t : Math.Max(max.Value, t);
        }
        return max;
    }

    /// <summary>Nur für Tests: baut einen Speicherblock wie Core Temp ihn schreibt.</summary>
    public static byte[] BuildForTest(float[] temps, uint coreCnt, uint cpuCnt, uint tjMax, bool fahrenheit = false, bool delta = false)
    {
        var data = new byte[MinSize];
        BitConverter.GetBytes(coreCnt).CopyTo(data, CoreCntOffset);
        BitConverter.GetBytes(cpuCnt).CopyTo(data, CpuCntOffset);
        for (var c = 0; c < cpuCnt; c++) BitConverter.GetBytes(tjMax).CopyTo(data, TjMaxOffset + c * 4);
        for (var i = 0; i < temps.Length; i++) BitConverter.GetBytes(temps[i]).CopyTo(data, TempOffset + i * 4);
        data[FahrenheitOffset] = (byte)(fahrenheit ? 1 : 0);
        data[DeltaOffset] = (byte)(delta ? 1 : 0);
        return data;
    }
}
