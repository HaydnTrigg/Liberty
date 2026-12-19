using Liberty.Platform;

namespace Liberty.Graphics;

public record struct RenderStates
{
    public bool ZEnable;
    public FillMode FillMode;
    public bool ZWriteEnable;
    public bool AlphaTestEnable;
    public BlendFactor SourceBlend;
    public BlendFactor DestinationBlend;
    public CullMode CullMode;
    public CompareFunction ZFunction;
    public uint AlphaReference;
    public CompareFunction AlphaFunction;
    public bool DitherEnable;
    public bool AlphaBlendEnable;
    public bool FogEnable;
    public bool SpecularEnable;
    public uint FogColor;
    public FogMode FogTableMode;
    public float FogStart;
    public float FogEnd;
    public float FogDensity;
    public uint ZBias;
    public bool RangeFogEnable;
    public bool StencilEnable;
    public StencilOperation StencilFail;
    public StencilOperation StencilZFail;
    public StencilOperation StencilPass;
    public CompareFunction StencilFunction;
    public uint StencilReference;
    public uint StencilMask;
    public uint StencilWriteMask;
    public uint TextureFactor;
    public bool Clipping;
    public bool Lighting;
    public uint Ambient;
    public FogMode FogVertexMode;
    public bool ColorVertex;
    public bool LocalViewer;
    public bool NormalizeNormals;
    public MaterialColorSource DiffuseMaterialSource;
    public MaterialColorSource SpecularMaterialSource;
    public MaterialColorSource AmbientMaterialSource;
    public MaterialColorSource EmissiveMaterialSource;
    public uint ColorWriteEnable;
    public BlendOperation BlendOperation;

    public static RenderStates Default => new()
    {
        ZEnable = true,
        FillMode = FillMode.Solid,
        ZWriteEnable = true,
        SourceBlend = BlendFactor.One,
        DestinationBlend = BlendFactor.Zero,
        CullMode = CullMode.None,
        ZFunction = CompareFunction.Less,
        AlphaFunction = CompareFunction.Always,
        FogTableMode = FogMode.Exponential,
        StencilFail = StencilOperation.Keep,
        StencilZFail = StencilOperation.Keep,
        StencilPass = StencilOperation.Keep,
        StencilFunction = CompareFunction.Always,
        StencilReference = 0xFFFFFFFF,
        StencilMask = 0xFFFFFFFF,
        StencilWriteMask = 0xFFFFFFFF,
        Clipping = true,
        FogVertexMode = FogMode.None,
        DiffuseMaterialSource = MaterialColorSource.Diffuse,
        SpecularMaterialSource = MaterialColorSource.Specular,
        AmbientMaterialSource = MaterialColorSource.Specular,
        EmissiveMaterialSource = MaterialColorSource.Material,
        ColorWriteEnable = 0xF,
        BlendOperation = BlendOperation.Add,
    };
}
