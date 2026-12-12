using System.Runtime.InteropServices;

namespace Liberty.Platform.Interop;

[StructLayout(LayoutKind.Sequential)]
public struct MonitorInfo
{
    public uint Size;
    public Rect Monitor;
    public Rect Work;
    public uint Flags;
}
