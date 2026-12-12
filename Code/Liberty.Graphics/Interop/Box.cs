using System.Runtime.InteropServices;

namespace Liberty.Graphics.Interop;

[StructLayout(LayoutKind.Sequential)]
public struct Box
{
    public uint Left;
    public uint Top;
    public uint Front;
    public uint Right;
    public uint Bottom;
    public uint Back;
}
