using System.Runtime.InteropServices;
using Liberty.Graphics.Resources;

namespace Liberty.Graphics;

[StructLayout(LayoutKind.Sequential)]
internal struct DdsInfo
{
    public uint Width;
    public uint Height;
    public uint MipLevels;
    public SurfaceFormat Format;
    public uint ImageFileFormat;
}
