using System.Runtime.InteropServices;

namespace LirinsWorkshop.Speech;

/// <summary>P/Invoke for Tolk (x64). SAPI is never enabled, so Tolk only talks to a running screen reader.</summary>
internal static class Tolk
{
    private const string Dll = "Tolk.dll";

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] public static extern void Tolk_Load();
    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] public static extern void Tolk_Unload();
    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] public static extern void Tolk_TrySAPI([MarshalAs(UnmanagedType.I1)] bool trySapi);
    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] public static extern void Tolk_PreferSAPI([MarshalAs(UnmanagedType.I1)] bool preferSapi);
    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)] public static extern IntPtr Tolk_DetectScreenReader();
    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.I1)]
    public static extern bool Tolk_Output(string str, [MarshalAs(UnmanagedType.I1)] bool interrupt);

    public static string? DetectScreenReader()
    {
        var p = Tolk_DetectScreenReader();
        return p == IntPtr.Zero ? null : Marshal.PtrToStringUni(p);
    }
}
