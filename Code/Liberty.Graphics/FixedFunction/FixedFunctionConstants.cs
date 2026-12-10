using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Liberty.Graphics.FixedFunction;

[StructLayout(LayoutKind.Sequential)]
internal struct Bone
{
    public Matrix4x4 WorldView;
    public Matrix4x4 Normal;
}

[InlineArray(FixedFunctionConstants.Bones)]
internal struct BoneArray
{
    private Bone element;
}

[StructLayout(LayoutKind.Sequential)]
internal struct TransformConstants
{
    public Matrix4x4 Projection;
    public BoneArray Bones;
}

[StructLayout(LayoutKind.Sequential)]
internal struct LightConstants
{
    public Vector4 Position;
    public Vector4 Direction;
    public Vector4 Diffuse;
    public Vector4 Specular;
    public Vector4 Ambient;
    public Vector4 Attenuation;
    public Vector4 Spot;
}

[InlineArray(FixedFunctionConstants.Lights)]
internal struct LightArray
{
    private LightConstants element;
}

[StructLayout(LayoutKind.Sequential)]
internal struct LightingConstants
{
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

[StructLayout(LayoutKind.Sequential)]
internal struct StageConstants
{
    public uint ColorOperation;
    public uint ColorArgument1;
    public uint ColorArgument2;
    public uint ColorArgument0;
    public uint AlphaOperation;
    public uint AlphaArgument1;
    public uint AlphaArgument2;
    public uint AlphaArgument0;
    public uint ResultArgument;
    public uint CoordinateIndex;
    public uint TransformFlags;
    public uint TextureKind;
    public Matrix4x4 Transform;
}

[InlineArray(FixedFunctionConstants.Stages)]
internal struct StageArray
{
    private StageConstants element;
}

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

[StructLayout(LayoutKind.Sequential)]
internal struct DrawConstants
{
    public uint VertexFormat;
    public uint BlendMatrices;
    public uint IndexedBlending;
    public uint FogFromW;
    public uint TextureSize0;
    public uint TextureSize1;
    public uint TextureSize2;
    public uint TextureSize3;
    public uint TextureSize4;
    public uint TextureSize5;
    public uint TextureSize6;
    public uint TextureSize7;
    public Vector4 Screen;
    public Vector4 DepthRange;
}

internal static class FixedFunctionConstants
{
    public const int Bones = 64;

    public const int Lights = 8;

    public const int Stages = 8;

    public static readonly Vector4 NoTexture = new(1, 1, 1, 1);
}
