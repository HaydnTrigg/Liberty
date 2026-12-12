using System.Runtime.InteropServices;

namespace Liberty.Graphics;

[StructLayout(LayoutKind.Sequential)]
public struct DisplayMode
{
    public uint Width;
    public uint Height;
    public PixelFormat PixelFormat;
}
