using System.Runtime.InteropServices;

namespace Liberty.Graphics;

[StructLayout(LayoutKind.Sequential)]
public struct BuffersInfo
{
    public uint Adapter;
    public uint Width;
    public uint Height;

    public uint Format;

    public uint DepthBits;
    public uint StencilBits;

    public uint PresentationInterval;
    public uint BufferCount;
    public bool Flip;
    public bool Fullscreen;
}
