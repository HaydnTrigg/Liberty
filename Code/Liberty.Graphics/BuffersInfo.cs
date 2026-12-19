using System.Runtime.InteropServices;

namespace Liberty.Graphics;

public enum ColorDepth : uint
{
    Any = 0,
    Bits16 = 16,
    Bits32 = 32,
}

[StructLayout(LayoutKind.Sequential)]
public struct BuffersInfo
{
    public uint Width;
    public uint Height;
    public ColorDepth ColorDepth;
    public uint DepthBits;
    public uint StencilBits;
    public uint PresentationInterval;
    public uint BufferCount;
    public bool Flip;
    public bool Fullscreen;
}
