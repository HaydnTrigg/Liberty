using System.Runtime.InteropServices;

namespace Liberty.Graphics;

[StructLayout(LayoutKind.Sequential)]
public struct DdsInfo
{
    public uint Width;
    public uint Height;
    public uint MipLevels;
    public uint Format;
    public uint ImageFileFormat;
}
