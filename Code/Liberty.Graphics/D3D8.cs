namespace Liberty.Graphics;

public enum RenderState : uint
{
    ZEnable = 7,
    FillMode = 8,
    ShadeMode = 9,
    LinePattern = 10,
    ZWriteEnable = 14,
    AlphaTestEnable = 15,
    LastPixel = 16,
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
    ZVisible = 30,
    FogColor = 34,
    FogTableMode = 35,
    FogStart = 36,
    FogEnd = 37,
    FogDensity = 38,
    EdgeAntialias = 40,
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
    Wrap0 = 128,
    Wrap1 = 129,
    Wrap2 = 130,
    Wrap3 = 131,
    Wrap4 = 132,
    Wrap5 = 133,
    Wrap6 = 134,
    Wrap7 = 135,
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
    VertexBlend = 151,
    ClipPlaneEnable = 152,
    SoftwareVertexProcessing = 153,
    PointSize = 154,
    PointSizeMin = 155,
    PointSpriteEnable = 156,
    PointScaleEnable = 157,
    PointScaleA = 158,
    PointScaleB = 159,
    PointScaleC = 160,
    MultisampleAntialias = 161,
    MultisampleMask = 162,
    PatchEdgeStyle = 163,
    PatchSegments = 164,
    DebugMonitorToken = 165,
    PointSizeMax = 166,
    IndexedVertexBlendEnable = 167,
    ColorWriteEnable = 168,
    TweenFactor = 170,
    BlendOperation = 171,
    PositionOrder = 172,
    NormalOrder = 173,
}

public enum StageState : uint
{
    ColorOperation = 1,
    ColorArgument1 = 2,
    ColorArgument2 = 3,
    AlphaOperation = 4,
    AlphaArgument1 = 5,
    AlphaArgument2 = 6,
    BumpEnvironmentMatrix00 = 7,
    BumpEnvironmentMatrix01 = 8,
    BumpEnvironmentMatrix10 = 9,
    BumpEnvironmentMatrix11 = 10,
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
    BumpEnvironmentLuminanceScale = 22,
    BumpEnvironmentLuminanceOffset = 23,
    TextureTransformFlags = 24,
    AddressW = 25,
    ColorArgument0 = 26,
    AlphaArgument0 = 27,
    ResultArgument = 28,
}

public enum PipelineState : uint
{
    Texture,
    Lighting,
    TextureLod,
    TextureAllow8Bit,
    TextureAllow32Bit,
    TextureAllowDxt,
    BrokenMultitexture,
    ViewSpaceLights,
    ClearColor,
    ClearZDepth,
    ClearStencil,
    StateCache,
    BrokenMod2X,
    BrokenFlip,
    Count,
}

public enum DeviceAbility : uint
{
    Ability0,
    DeviceGamma,
    Ability2,
    Ability3,
    DeviceGeometry,
    TextureSquareOnly,
    TextureMaxWidth,
    TextureMaxHeight,
    TextureCubeMaps,
    DepthBias,
    FogVertex,
    FogPixel,
    FogRange,
    FogW,
    RasterAntialiasEdges,
    DeviceSupportLevel,
    TextureTrilinear,
    DeviceBadMode,
    DeviceBad4444,
    DeviceNoParallelism,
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
    SelectArgument2 = 3,
    Modulate = 4,
    Modulate2X = 5,
    Modulate4X = 6,
    Add = 7,
    AddSigned = 8,
    AddSigned2X = 9,
    Subtract = 10,
    AddSmooth = 11,
    BlendDiffuseAlpha = 12,
    BlendTextureAlpha = 13,
    BlendFactorAlpha = 14,
    BlendTextureAlphaPremultiplied = 15,
    BlendCurrentAlpha = 16,
    Premodulate = 17,
    ModulateAlphaAddColor = 18,
    ModulateColorAddAlpha = 19,
    ModulateInverseAlphaAddColor = 20,
    ModulateInverseColorAddAlpha = 21,
    BumpEnvironmentMap = 22,
    BumpEnvironmentMapLuminance = 23,
    DotProduct3 = 24,
    MultiplyAdd = 25,
    Lerp = 26,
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

    public const uint ShadeGouraud = 2;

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

    public const uint PatchEdgeDiscrete = 0;

    public const uint DebugMonitorEnable = 0;

    public const uint DegreeLinear = 1;

    public const uint TextureTransformDisable = 0;

    public const uint VertexBlendDisable = 0;

    public const uint FloatOne = 0x3F800000;
}
