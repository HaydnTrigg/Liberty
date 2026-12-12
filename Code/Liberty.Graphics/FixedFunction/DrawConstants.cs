using System.Numerics;
using System.Runtime.InteropServices;

namespace Liberty.Graphics.FixedFunction;

[StructLayout(LayoutKind.Sequential, Size = 80)]
internal struct DrawConstants
{
    public TextureSizeArray TextureSizes;
    public Vector4 Screen;
    public Vector4 DepthRange;
    public uint VertexFormat;
    public uint FogFromW;
}
