using System.Runtime.InteropServices;

namespace Liberty.Platform.Interop;

[StructLayout(LayoutKind.Sequential)]
public struct Rect
{
    public int Left;
    public int Top;
    public int Right;
    public int Bottom;
}
