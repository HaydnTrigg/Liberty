using System.Runtime.InteropServices;

namespace Liberty.Platform.Interop;

[StructLayout(LayoutKind.Sequential)]
public struct Message
{
    public nint Window;
    public uint Id;
    public nuint WParam;
    public nint LParam;
    public uint Time;
    public Point Point;
    public uint Private;
}
