using System.Numerics;
using System.Runtime.InteropServices;

namespace Liberty.Graphics.FixedFunction;

[StructLayout(LayoutKind.Sequential)]
internal struct LightingConstants
{
    public const uint LightingEnable = 1;

    public const uint Specular = 2;

    public const uint LocalViewer = 4;

    public const uint NormalizeNormals = 8;

    public const uint ColorVertex = 16;

    public LightArray Lights;
    public Vector4 MaterialDiffuse;
    public Vector4 MaterialAmbient;
    public Vector4 MaterialSpecular;
    public Vector4 MaterialEmissive;
    public Vector4 GlobalAmbient;
    public float MaterialPower;
    public uint LightCount;
    public uint Flags;
    public uint MaterialSources;
}
