using System;
using Liberty.Files;
using Liberty.Files.Profile;

namespace Liberty.Graphics;

internal static class StateTables
{
    public static readonly StateDefault<RenderState>[] RenderStates =
    [
        new(RenderState.ZEnable, "ZENABLE", true),
        new(RenderState.FillMode, "FILLMODE", FillMode.Solid),
        new(RenderState.ZWriteEnable, "ZWRITEENABLE", true),
        new(RenderState.AlphaTestEnable, "ALPHATESTENABLE", false),
        new(RenderState.SourceBlend, "SRCBLEND", BlendFactor.One),
        new(RenderState.DestinationBlend, "DESTBLEND", BlendFactor.Zero),
        new(RenderState.CullMode, "CULLMODE", CullMode.None),
        new(RenderState.ZFunction, "ZFUNC", CompareFunction.Less),
        new(RenderState.AlphaReference, "ALPHAREF", new(0)),
        new(RenderState.AlphaFunction, "ALPHAFUNC", CompareFunction.Always),
        new(RenderState.DitherEnable, "DITHERENABLE", false),
        new(RenderState.AlphaBlendEnable, "ALPHABLENDENABLE", false),
        new(RenderState.FogEnable, "FOGENABLE", false),
        new(RenderState.SpecularEnable, "SPECULARENABLE", false),
        new(RenderState.FogColor, "FOGCOLOR", new(0)),
        new(RenderState.FogTableMode, "FOGTABLEMODE", FogMode.Exponential),
        new(RenderState.FogStart, "FOGSTART", new(0)),
        new(RenderState.FogEnd, "FOGEND", new(0)),
        new(RenderState.FogDensity, "FOGDENSITY", new(0)),
        new(RenderState.ZBias, "ZBIAS", new(0)),
        new(RenderState.RangeFogEnable, "RANGEFOGENABLE", false),
        new(RenderState.StencilEnable, "STENCILENABLE", false),
        new(RenderState.StencilFail, "STENCILFAIL", StencilOperation.Keep),
        new(RenderState.StencilZFail, "STENCILZFAIL", StencilOperation.Keep),
        new(RenderState.StencilPass, "STENCILPASS", StencilOperation.Keep),
        new(RenderState.StencilFunction, "STENCILFUNC", CompareFunction.Always),
        new(RenderState.StencilReference, "STENCILREF", new(0xFFFFFFFF)),
        new(RenderState.StencilMask, "STENCILMASK", new(0xFFFFFFFF)),
        new(RenderState.StencilWriteMask, "STENCILWRITEMASK", new(0xFFFFFFFF)),
        new(RenderState.TextureFactor, "TEXTUREFACTOR", new(0)),
        new(RenderState.Clipping, "CLIPPING", true),
        new(RenderState.Lighting, "LIGHTING", false),
        new(RenderState.Ambient, "AMBIENT", new(0)),
        new(RenderState.FogVertexMode, "FOGVERTEXMODE", FogMode.None),
        new(RenderState.ColorVertex, "COLORVERTEX", false),
        new(RenderState.LocalViewer, "LOCALVIEWER", false),
        new(RenderState.NormalizeNormals, "NORMALIZENORMALS", false),
        new(RenderState.DiffuseMaterialSource, "DIFFUSEMATERIALSOURCE", MaterialColorSource.Diffuse),
        new(RenderState.SpecularMaterialSource, "SPECULARMATERIALSOURCE", MaterialColorSource.Specular),
        new(RenderState.AmbientMaterialSource, "AMBIENTMATERIALSOURCE", MaterialColorSource.Specular),
        new(RenderState.EmissiveMaterialSource, "EMISSIVEMATERIALSOURCE", MaterialColorSource.Material),
        new(RenderState.ColorWriteEnable, "COLORWRITEENABLE", new(0xF)),
        new(RenderState.BlendOperation, "BLENDOP", BlendOperation.Add),
    ];

    public static StateDefault<StageState>[] StageStates(uint stage) =>
    [
        new(StageState.ColorOperation, "COLOROP", stage == 0 ? TextureOperation.Modulate : TextureOperation.Disable),
        new(StageState.AlphaOperation, "ALPHAOP", stage == 0 ? TextureOperation.SelectArgument1 : TextureOperation.Disable),
        new(StageState.ColorArgument1, "COLORARG1", TextureArgument.Texture),
        new(StageState.ColorArgument2, "COLORARG2", TextureArgument.Current),
        new(StageState.AlphaArgument1, "ALPHAARG1", TextureArgument.Texture),
        new(StageState.AlphaArgument2, "ALPHAARG2", TextureArgument.Current),
        new(StageState.TextureCoordinateIndex, "TEXCOORDINDEX", new(0)),
        new(StageState.AddressU, "ADDRESSU", TextureAddress.Wrap),
        new(StageState.AddressV, "ADDRESSV", TextureAddress.Wrap),
        new(StageState.BorderColor, "BORDERCOLOR", new(0)),
        new(StageState.MagnificationFilter, "MAGFILTER", TextureFilter.Linear),
        new(StageState.MinificationFilter, "MINFILTER", TextureFilter.Linear),
        new(StageState.MipFilter, "MIPFILTER", TextureFilter.Point),
        new(StageState.MipMapLodBias, "MIPMAPLODBIAS", new(0)),
        new(StageState.MaxMipLevel, "MAXMIPLEVEL", new(0)),
        new(StageState.MaxAnisotropy, "MAXANISOTROPY", new(1)),
        new(StageState.TextureTransformFlags, "TEXTURETRANSFORMFLAGS", TextureTransformFlags.Disable),
        new(StageState.AddressW, "ADDRESSW", TextureAddress.Wrap),
        new(StageState.ColorArgument0, "COLORARG0", TextureArgument.Current),
        new(StageState.AlphaArgument0, "ALPHAARG0", TextureArgument.Current),
        new(StageState.ResultArgument, "RESULTARG", TextureArgument.Current),
    ];

    public static readonly StateDefault<PipelineState>[] PipelineStates =
    [
        new(PipelineState.Texture, "TEXTURE", true),
        new(PipelineState.TextureLod, "TEXTURE_LOD", true),
        new(PipelineState.TextureAllow32Bit, "TEXTURE_ALLOW_32BIT", true),
        new(PipelineState.BrokenMultitexture, "BROKEN_MULTITEXTURE", new(RenderPipeline.StageCount - 1)),
        new(PipelineState.ViewSpaceLights, "VIEWSPACE_LIGHTS", true),
        new(PipelineState.ClearColor, "CLEAR_COLOR", false),
        new(PipelineState.ClearZDepth, "CLEAR_ZDEPTH", new(BitConverter.SingleToUInt32Bits(1.0f))),
        new(PipelineState.BrokenMod2X, "BROKEN_MOD2X", false),
        new(PipelineState.BrokenFlip, "BROKEN_FLIP", false),
    ];

    public static readonly StateDefault<DeviceAbility>[] Abilities =
    [
        new(DeviceAbility.DeviceGamma, "", true),
        new(DeviceAbility.VertexShaderVersion, "", new(0xC0000000)),
        new(DeviceAbility.DeviceGeometry, "DEVICE_GEOMETRY", true),
        new(DeviceAbility.TextureSquareOnly, "TEXTURE_SQUARE_ONLY", false),
        new(DeviceAbility.TextureMaxWidth, "TEXTURE_MAX_WIDTH", new(8192)),
        new(DeviceAbility.TextureMaxHeight, "TEXTURE_MAX_HEIGHT", new(8192)),
        new(DeviceAbility.TextureCubeMaps, "TEXTURE_CUBEMAPS", true),
        new(DeviceAbility.DepthBias, "DEPTH_BIAS", true),
        new(DeviceAbility.FogW, "FOG_W", true),
        new(DeviceAbility.DeviceSupportLevel, "DEVICE_SUPPORT_LEVEL", false),
        new(DeviceAbility.DeviceBadMode, "DEVICE_BAD_MODE", false),
    ];

    public static StateDefault<TState>[] WithProfile<TState>(StateDefault<TState>[] table, ProfileSection profile) where TState : struct, Enum
    {
        StateDefault<TState>[] result = new StateDefault<TState>[table.Length];
        for (int index = 0; index < table.Length; index++)
        {
            StateDefault<TState> entry = table[index];
            result[index] = entry.Key.Length == 0 ? entry : entry with { Value = new(profile.GetUnsigned(entry.Key, entry.Value.Number)) };
        }
        return result;
    }
}
