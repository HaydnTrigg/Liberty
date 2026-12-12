using System.Runtime.InteropServices;

namespace Liberty.Graphics;

[StructLayout(LayoutKind.Sequential)]
public struct PixelRectangle
{
    public int Left;
    public int Top;
    public int Right;
    public int Bottom;
}
