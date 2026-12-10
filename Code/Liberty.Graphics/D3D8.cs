namespace Liberty.Graphics;

public enum RenderState : uint
{
    ZEnable = 7,
    FillMode = 8,
    ZWriteEnable = 14,
    AlphaTestEnable = 15,
    SourceBlend = 19,
    DestinationBlend = 20,
    CullMode = 22,
    ZFunction = 23,
    AlphaReference = 24,
    AlphaFunction = 25,
    DitherEnable = 26,
    AlphaBlendEnable = 27,
    FogEnable = 28,
    SpecularEnable = 29,
    FogColor = 34,
    FogTableMode = 35,
    FogStart = 36,
    FogEnd = 37,
    FogDensity = 38,
    ZBias = 47,
    RangeFogEnable = 48,
    StencilEnable = 52,
    StencilFail = 53,
    StencilZFail = 54,
    StencilPass = 55,
    StencilFunction = 56,
    StencilReference = 57,
    StencilMask = 58,
    StencilWriteMask = 59,
    TextureFactor = 60,
    Clipping = 136,
    Lighting = 137,
    Ambient = 139,
    FogVertexMode = 140,
    ColorVertex = 141,
    LocalViewer = 142,
    NormalizeNormals = 143,
    DiffuseMaterialSource = 145,
    SpecularMaterialSource = 146,
    AmbientMaterialSource = 147,
    EmissiveMaterialSource = 148,
    ColorWriteEnable = 168,
    BlendOperation = 171,
}

public enum StageState : uint
{
    ColorOperation = 1,
    ColorArgument1 = 2,
    ColorArgument2 = 3,
    AlphaOperation = 4,
    AlphaArgument1 = 5,
    AlphaArgument2 = 6,
    TextureCoordinateIndex = 11,
    AddressU = 13,
    AddressV = 14,
    BorderColor = 15,
    MagnificationFilter = 16,
    MinificationFilter = 17,
    MipFilter = 18,
    MipMapLodBias = 19,
    MaxMipLevel = 20,
    MaxAnisotropy = 21,
    TextureTransformFlags = 24,
    AddressW = 25,
    ColorArgument0 = 26,
    AlphaArgument0 = 27,
    ResultArgument = 28,
}

public enum PipelineState : uint
{
    Texture,
    TextureLod,
    TextureAllow32Bit,
    BrokenMultitexture,
    ViewSpaceLights,
    ClearColor,
    ClearZDepth,
    ClearStencil,
    BrokenMod2X,
    BrokenFlip,
    Count,
}

public enum DeviceAbility : uint
{
    DeviceGamma,
    VertexShaderVersion,
    DeviceGeometry,
    TextureSquareOnly,
    TextureMaxWidth,
    TextureMaxHeight,
    TextureCubeMaps,
    DepthBias,
    FogW,
    DeviceSupportLevel,
    DeviceBadMode,
    Count,
}

[System.Flags]
public enum ClearFlags : uint
{
    Color = 1,
    Depth = 2,
    Stencil = 4,
}

public enum TextureOperation : uint
{
    Disable = 1,
    SelectArgument1 = 2,
    Modulate = 4,
    Modulate2X = 5,
    Add = 7,
}

public static class D3D8Values
{
    public const uint ArgumentCurrent = 1;

    public const uint ArgumentTexture = 2;

    public const uint ArgumentDiffuse = 0;

    public const uint PrimitivePointList = 1;

    public const uint PrimitiveLineList = 2;

    public const uint PrimitiveTriangleList = 4;

    public const uint PrimitiveLineStrip = 3;

    public const uint PrimitiveTriangleStrip = 5;

    public const uint PrimitiveTriangleFan = 6;

    public const uint BlendSourceColor = 3;

    public const uint BlendInverseSourceColor = 4;

    public const uint BlendSourceAlpha = 5;

    public const uint BlendInverseSourceAlpha = 6;

    public const uint FillWireframe = 2;

    public const uint AddressClamp = 3;

    public const uint CompareLess = 2;

    public const uint CompareLessEqual = 4;

    public const uint CompareAlways = 8;

    public const uint BlendOne = 2;

    public const uint BlendZero = 1;

    public const uint CullNone = 1;

    public const uint CullClockwise = 2;

    public const uint CullCounterClockwise = 3;

    public const uint CompareGreater = 5;

    public const uint BlendDestinationColor = 9;

    public const uint TextureTransformCount2 = 2;

    public const uint TextureTransformCount3 = 3;

    public const uint TextureTransformProjected = 256;

    public const uint TextureCoordinateCameraSpacePosition = 0x20000;

    public const uint TextureCoordinateCameraSpaceReflectionVector = 0x30000;

    public const uint FillSolid = 3;

    public const uint FogNone = 0;

    public const uint FogExponential = 1;

    public const uint FogLinear = 3;

    public const uint StencilKeep = 1;

    public const uint MaterialSourceMaterial = 0;

    public const uint MaterialSourceColor1 = 1;

    public const uint MaterialSourceColor2 = 2;

    public const uint AddressWrap = 1;

    public const uint FilterPoint = 1;

    public const uint FilterLinear = 2;

    public const uint BlendOperationAdd = 1;

    public const uint TextureTransformDisable = 0;

    public const uint FloatOne = 0x3F800000;
}
