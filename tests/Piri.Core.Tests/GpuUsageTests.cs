using Piri.Core;

namespace Piri.Core.Tests;

public class GpuUsageTests
{
    private const string Amd = "luid_0x00000000_0x0000d1a6_phys_0";
    private const string Nvidia = "luid_0x00000000_0x0000f0c3_phys_0";

    private static (string, double) E(string adapter, int pid, int eng, string type, double value) =>
        ($"pid_{pid}_{adapter}_eng_{eng}_engtype_{type}", value);

    [Fact]
    public void Sums_programs_per_engine_and_takes_the_busiest_engine_like_task_manager()
    {
        var per = GpuUsage.PerAdapter(new[]
        {
            E(Nvidia, 100, 0, "3D", 30), E(Nvidia, 200, 0, "3D", 25),       // zwei Programme auf 3D → 55
            E(Nvidia, 100, 3, "VideoDecode", 40),                           // Video 40
            E(Amd, 300, 0, "3D", 2),
        });
        Assert.Equal(55, per[Nvidia], 3);
        Assert.Equal(2, per[Amd], 3);
    }

    [Fact]
    public void Shows_the_dedicated_card_not_the_chip_in_the_processor()
    {
        var per = GpuUsage.PerAdapter(new[] { E(Amd, 1, 0, "3D", 0), E(Nvidia, 2, 0, "3D", 3) });
        Assert.Equal(3, GpuUsage.Pick(per, Nvidia)!.Value, 3);

        // Auch wenn gerade der Prozessor-Chip mehr zu tun hat, bleibt es die NVIDIA-Karte
        var busyIgpu = GpuUsage.PerAdapter(new[] { E(Amd, 1, 0, "3D", 20), E(Nvidia, 2, 0, "3D", 3) });
        Assert.Equal(3, GpuUsage.Pick(busyIgpu, Nvidia)!.Value, 3);
    }

    [Fact]
    public void Without_known_card_takes_the_busiest()
    {
        var per = GpuUsage.PerAdapter(new[] { E(Amd, 1, 0, "3D", 5), E(Nvidia, 2, 0, "3D", 60) });
        Assert.Equal(60, GpuUsage.Pick(per, null)!.Value, 3);
        Assert.Equal(60, GpuUsage.Pick(per, "luid_0x00000000_0x0000aaaa_phys_0")!.Value, 3);
        Assert.Null(GpuUsage.Pick(new Dictionary<string, double>(), Nvidia));
    }

    [Fact]
    public void Picks_the_card_with_the_most_own_memory()
    {
        var key = GpuUsage.ChooseDedicated(new[]
        {
            (Amd, 512UL << 20, false),          // Radeon im Prozessor: 512 MB
            (Nvidia, 8UL << 30, false),         // GeForce: 8 GB
            ("luid_0x00000000_0x0000bbbb_phys_0", 0UL, true),   // Microsoft Basic Render (Software)
        });
        Assert.Equal(Nvidia, key);
    }

    [Fact]
    public void Adapter_key_matches_counter_names()
    {
        Assert.Equal(Nvidia, GpuUsage.AdapterKey(0, 0xF0C3));
        var per = GpuUsage.PerAdapter(new[] { ("pid_9_luid_0x00000000_0x0000F0C3_phys_0_eng_0_engtype_3D", 7.0) });
        Assert.Equal(7, GpuUsage.Pick(per, GpuUsage.AdapterKey(0, 0xF0C3))!.Value, 3);
    }

    [Fact]
    public void Never_above_100_and_ignores_junk()
    {
        var per = GpuUsage.PerAdapter(new[] { E(Nvidia, 1, 0, "3D", 80), E(Nvidia, 2, 0, "3D", 70), ("irgendwas", 50.0), E(Amd, 3, 0, "3D", double.NaN) });
        Assert.Equal(100, per[Nvidia], 3);
        Assert.False(per.ContainsKey(Amd));
    }
}
