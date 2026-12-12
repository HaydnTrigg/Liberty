using System.Numerics;
using System.Runtime.InteropServices;

namespace Liberty.Graphics.FixedFunction;

[StructLayout(LayoutKind.Sequential)]
internal struct PixelConstants
{
    public StageArray Stages;
    public Vector4 TextureFactor;
    public Vector4 FogColor;
    public Vector4 FogParameters;
    public uint FogEnable;
    public uint FogTableMode;
    public uint FogVertexMode;
    public uint RangeFog;
    public uint AlphaTest;
    public uint AlphaFunction;
    public uint AlphaReference;
    public uint SpecularEnable;
    public Vector4 NoTexture;
}
