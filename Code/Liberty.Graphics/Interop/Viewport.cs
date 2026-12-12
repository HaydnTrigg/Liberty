using System.Runtime.InteropServices;

namespace Liberty.Graphics.Interop;

[StructLayout(LayoutKind.Sequential)]
public struct Viewport
{
    public float TopLeftX;
    public float TopLeftY;
    public float Width;
    public float Height;
    public float MinDepth;
    public float MaxDepth;
}
