using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Piri.Core;

namespace Piri;

/// <summary>
/// Fragt DirectX (DXGI), welche Grafikchips es gibt. Damit findet Piri die "richtige" Grafikkarte
/// (die mit dem meisten eigenen Speicher, z. B. NVIDIA statt des Grafikchips im Prozessor). Nur lesen.
/// </summary>
internal static class GraphicsAdapters
{
    public sealed record Adapter(string Key, string Name, ulong DedicatedBytes, bool Software);

    /// <summary>Schlüssel der dedizierten Karte (siehe <see cref="GpuUsage.AdapterKey"/>) oder null.</summary>
    public static string? DedicatedKey(out string? name)
    {
        name = null;
        try
        {
            var list = List();
            var key = GpuUsage.ChooseDedicated(list.ConvertAll(a => (a.Key, a.DedicatedBytes, a.Software)));
            name = list.Find(a => a.Key == key)?.Name;
            return key;
        }
        catch
        {
            return null;   // dann nimmt Piri einfach die am stärksten ausgelastete Karte
        }
    }

    public static List<Adapter> List()
    {
        var result = new List<Adapter>();
        var iid = new Guid("770aae78-f26f-4dba-a829-253c83d1b387");   // IDXGIFactory1
        if (CreateDXGIFactory1(ref iid, out var factory) < 0 || factory == IntPtr.Zero) return result;
        try
        {
            var enumAdapters = Method<EnumAdapters1Fn>(factory, 12);   // IDXGIFactory1::EnumAdapters1
            for (uint i = 0; i < 16; i++)
            {
                if (enumAdapters(factory, i, out var adapter) < 0 || adapter == IntPtr.Zero) break;   // DXGI_ERROR_NOT_FOUND = fertig
                try
                {
                    var getDesc = Method<GetDesc1Fn>(adapter, 10);         // IDXGIAdapter1::GetDesc1
                    if (getDesc(adapter, out var d) < 0) continue;
                    result.Add(new Adapter(GpuUsage.AdapterKey(d.LuidHigh, d.LuidLow), d.Description ?? "",
                        d.DedicatedVideoMemory, (d.Flags & 2) != 0));        // 2 = DXGI_ADAPTER_FLAG_SOFTWARE
                }
                finally
                {
                    Marshal.Release(adapter);
                }
            }
        }
        finally
        {
            Marshal.Release(factory);
        }
        return result;
    }

    private static T Method<T>(IntPtr comObject, int slot) where T : Delegate =>
        Marshal.GetDelegateForFunctionPointer<T>(Marshal.ReadIntPtr(Marshal.ReadIntPtr(comObject), slot * IntPtr.Size));

    [DllImport("dxgi.dll")]
    private static extern int CreateDXGIFactory1(ref Guid riid, out IntPtr factory);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int EnumAdapters1Fn(IntPtr self, uint index, out IntPtr adapter);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int GetDesc1Fn(IntPtr self, out DxgiAdapterDesc1 desc);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DxgiAdapterDesc1
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Description;
        public uint VendorId, DeviceId, SubSysId, Revision;
        public nuint DedicatedVideoMemory, DedicatedSystemMemory, SharedSystemMemory;
        public uint LuidLow;
        public int LuidHigh;
        public uint Flags;
    }
}
