using System;
using Liberty.Files.Profile;
using Liberty.Platform;

namespace Liberty.Graphics;

internal delegate uint StateRead<T>(in T states);

internal delegate void StateWrite<T>(ref T states, uint value);

internal readonly record struct StateKey<T>(string Key, StateRead<T> Read, StateWrite<T> Write);

internal static class StateTables
{
    public static readonly StateKey<RenderStates>[] Render =
    [
        new("ZENABLE", (in RenderStates s) => s.ZEnable ? 1u : 0u, (ref RenderStates s, uint v) => s.ZEnable = v != 0),
        new("FILLMODE", (in RenderStates s) => (uint)s.FillMode, (ref RenderStates s, uint v) => s.FillMode = (FillMode)v),
        new("ZWRITEENABLE", (in RenderStates s) => s.ZWriteEnable ? 1u : 0u, (ref RenderStates s, uint v) => s.ZWriteEnable = v != 0),
        new("ALPHATESTENABLE", (in RenderStates s) => s.AlphaTestEnable ? 1u : 0u, (ref RenderStates s, uint v) => s.AlphaTestEnable = v != 0),
        new("SRCBLEND", (in RenderStates s) => (uint)s.SourceBlend, (ref RenderStates s, uint v) => s.SourceBlend = (BlendFactor)v),
        new("DESTBLEND", (in RenderStates s) => (uint)s.DestinationBlend, (ref RenderStates s, uint v) => s.DestinationBlend = (BlendFactor)v),
        new("CULLMODE", (in RenderStates s) => (uint)s.CullMode, (ref RenderStates s, uint v) => s.CullMode = (CullMode)v),
        new("ZFUNC", (in RenderStates s) => (uint)s.ZFunction, (ref RenderStates s, uint v) => s.ZFunction = (CompareFunction)v),
        new("ALPHAREF", (in RenderStates s) => s.AlphaReference, (ref RenderStates s, uint v) => s.AlphaReference = v),
        new("ALPHAFUNC", (in RenderStates s) => (uint)s.AlphaFunction, (ref RenderStates s, uint v) => s.AlphaFunction = (CompareFunction)v),
        new("DITHERENABLE", (in RenderStates s) => s.DitherEnable ? 1u : 0u, (ref RenderStates s, uint v) => s.DitherEnable = v != 0),
        new("ALPHABLENDENABLE", (in RenderStates s) => s.AlphaBlendEnable ? 1u : 0u, (ref RenderStates s, uint v) => s.AlphaBlendEnable = v != 0),
        new("FOGENABLE", (in RenderStates s) => s.FogEnable ? 1u : 0u, (ref RenderStates s, uint v) => s.FogEnable = v != 0),
        new("SPECULARENABLE", (in RenderStates s) => s.SpecularEnable ? 1u : 0u, (ref RenderStates s, uint v) => s.SpecularEnable = v != 0),
        new("FOGCOLOR", (in RenderStates s) => s.FogColor, (ref RenderStates s, uint v) => s.FogColor = v),
        new("FOGTABLEMODE", (in RenderStates s) => (uint)s.FogTableMode, (ref RenderStates s, uint v) => s.FogTableMode = (FogMode)v),
        new("FOGSTART", (in RenderStates s) => BitConverter.SingleToUInt32Bits(s.FogStart), (ref RenderStates s, uint v) => s.FogStart = BitConverter.UInt32BitsToSingle(v)),
        new("FOGEND", (in RenderStates s) => BitConverter.SingleToUInt32Bits(s.FogEnd), (ref RenderStates s, uint v) => s.FogEnd = BitConverter.UInt32BitsToSingle(v)),
        new("FOGDENSITY", (in RenderStates s) => BitConverter.SingleToUInt32Bits(s.FogDensity), (ref RenderStates s, uint v) => s.FogDensity = BitConverter.UInt32BitsToSingle(v)),
        new("ZBIAS", (in RenderStates s) => s.ZBias, (ref RenderStates s, uint v) => s.ZBias = v),
        new("RANGEFOGENABLE", (in RenderStates s) => s.RangeFogEnable ? 1u : 0u, (ref RenderStates s, uint v) => s.RangeFogEnable = v != 0),
        new("STENCILENABLE", (in RenderStates s) => s.StencilEnable ? 1u : 0u, (ref RenderStates s, uint v) => s.StencilEnable = v != 0),
        new("STENCILFAIL", (in RenderStates s) => (uint)s.StencilFail, (ref RenderStates s, uint v) => s.StencilFail = (StencilOperation)v),
        new("STENCILZFAIL", (in RenderStates s) => (uint)s.StencilZFail, (ref RenderStates s, uint v) => s.StencilZFail = (StencilOperation)v),
        new("STENCILPASS", (in RenderStates s) => (uint)s.StencilPass, (ref RenderStates s, uint v) => s.StencilPass = (StencilOperation)v),
        new("STENCILFUNC", (in RenderStates s) => (uint)s.StencilFunction, (ref RenderStates s, uint v) => s.StencilFunction = (CompareFunction)v),
        new("STENCILREF", (in RenderStates s) => s.StencilReference, (ref RenderStates s, uint v) => s.StencilReference = v),
        new("STENCILMASK", (in RenderStates s) => s.StencilMask, (ref RenderStates s, uint v) => s.StencilMask = v),
        new("STENCILWRITEMASK", (in RenderStates s) => s.StencilWriteMask, (ref RenderStates s, uint v) => s.StencilWriteMask = v),
        new("TEXTUREFACTOR", (in RenderStates s) => s.TextureFactor, (ref RenderStates s, uint v) => s.TextureFactor = v),
        new("CLIPPING", (in RenderStates s) => s.Clipping ? 1u : 0u, (ref RenderStates s, uint v) => s.Clipping = v != 0),
        new("LIGHTING", (in RenderStates s) => s.Lighting ? 1u : 0u, (ref RenderStates s, uint v) => s.Lighting = v != 0),
        new("AMBIENT", (in RenderStates s) => s.Ambient, (ref RenderStates s, uint v) => s.Ambient = v),
        new("FOGVERTEXMODE", (in RenderStates s) => (uint)s.FogVertexMode, (ref RenderStates s, uint v) => s.FogVertexMode = (FogMode)v),
        new("COLORVERTEX", (in RenderStates s) => s.ColorVertex ? 1u : 0u, (ref RenderStates s, uint v) => s.ColorVertex = v != 0),
        new("LOCALVIEWER", (in RenderStates s) => s.LocalViewer ? 1u : 0u, (ref RenderStates s, uint v) => s.LocalViewer = v != 0),
        new("NORMALIZENORMALS", (in RenderStates s) => s.NormalizeNormals ? 1u : 0u, (ref RenderStates s, uint v) => s.NormalizeNormals = v != 0),
        new("DIFFUSEMATERIALSOURCE", (in RenderStates s) => (uint)s.DiffuseMaterialSource, (ref RenderStates s, uint v) => s.DiffuseMaterialSource = (MaterialColorSource)v),
        new("SPECULARMATERIALSOURCE", (in RenderStates s) => (uint)s.SpecularMaterialSource, (ref RenderStates s, uint v) => s.SpecularMaterialSource = (MaterialColorSource)v),
        new("AMBIENTMATERIALSOURCE", (in RenderStates s) => (uint)s.AmbientMaterialSource, (ref RenderStates s, uint v) => s.AmbientMaterialSource = (MaterialColorSource)v),
        new("EMISSIVEMATERIALSOURCE", (in RenderStates s) => (uint)s.EmissiveMaterialSource, (ref RenderStates s, uint v) => s.EmissiveMaterialSource = (MaterialColorSource)v),
        new("COLORWRITEENABLE", (in RenderStates s) => s.ColorWriteEnable, (ref RenderStates s, uint v) => s.ColorWriteEnable = v),
        new("BLENDOP", (in RenderStates s) => (uint)s.BlendOperation, (ref RenderStates s, uint v) => s.BlendOperation = (BlendOperation)v),
    ];

    public static readonly StateKey<StageStates>[] Stage =
    [
        new("COLOROP", (in StageStates s) => (uint)s.ColorOperation, (ref StageStates s, uint v) => s.ColorOperation = (TextureOperation)v),
        new("ALPHAOP", (in StageStates s) => (uint)s.AlphaOperation, (ref StageStates s, uint v) => s.AlphaOperation = (TextureOperation)v),
        new("COLORARG1", (in StageStates s) => (uint)s.ColorArgument1, (ref StageStates s, uint v) => s.ColorArgument1 = (TextureArgument)v),
        new("COLORARG2", (in StageStates s) => (uint)s.ColorArgument2, (ref StageStates s, uint v) => s.ColorArgument2 = (TextureArgument)v),
        new("ALPHAARG1", (in StageStates s) => (uint)s.AlphaArgument1, (ref StageStates s, uint v) => s.AlphaArgument1 = (TextureArgument)v),
        new("ALPHAARG2", (in StageStates s) => (uint)s.AlphaArgument2, (ref StageStates s, uint v) => s.AlphaArgument2 = (TextureArgument)v),
        new("TEXCOORDINDEX", (in StageStates s) => s.TextureCoordinateIndex, (ref StageStates s, uint v) => s.TextureCoordinateIndex = v),
        new("ADDRESSU", (in StageStates s) => (uint)s.AddressU, (ref StageStates s, uint v) => s.AddressU = (TextureAddress)v),
        new("ADDRESSV", (in StageStates s) => (uint)s.AddressV, (ref StageStates s, uint v) => s.AddressV = (TextureAddress)v),
        new("BORDERCOLOR", (in StageStates s) => s.BorderColor, (ref StageStates s, uint v) => s.BorderColor = v),
        new("MAGFILTER", (in StageStates s) => (uint)s.MagnificationFilter, (ref StageStates s, uint v) => s.MagnificationFilter = (TextureFilter)v),
        new("MINFILTER", (in StageStates s) => (uint)s.MinificationFilter, (ref StageStates s, uint v) => s.MinificationFilter = (TextureFilter)v),
        new("MIPFILTER", (in StageStates s) => (uint)s.MipFilter, (ref StageStates s, uint v) => s.MipFilter = (TextureFilter)v),
        new("MIPMAPLODBIAS", (in StageStates s) => BitConverter.SingleToUInt32Bits(s.MipMapLodBias), (ref StageStates s, uint v) => s.MipMapLodBias = BitConverter.UInt32BitsToSingle(v)),
        new("MAXMIPLEVEL", (in StageStates s) => s.MaxMipLevel, (ref StageStates s, uint v) => s.MaxMipLevel = v),
        new("MAXANISOTROPY", (in StageStates s) => s.MaxAnisotropy, (ref StageStates s, uint v) => s.MaxAnisotropy = v),
        new("TEXTURETRANSFORMFLAGS", (in StageStates s) => (uint)s.TextureTransformFlags, (ref StageStates s, uint v) => s.TextureTransformFlags = (TextureTransformFlags)v),
        new("ADDRESSW", (in StageStates s) => (uint)s.AddressW, (ref StageStates s, uint v) => s.AddressW = (TextureAddress)v),
        new("COLORARG0", (in StageStates s) => (uint)s.ColorArgument0, (ref StageStates s, uint v) => s.ColorArgument0 = (TextureArgument)v),
        new("ALPHAARG0", (in StageStates s) => (uint)s.AlphaArgument0, (ref StageStates s, uint v) => s.AlphaArgument0 = (TextureArgument)v),
        new("RESULTARG", (in StageStates s) => (uint)s.ResultArgument, (ref StageStates s, uint v) => s.ResultArgument = (TextureArgument)v),
    ];

    public static RenderStates WithProfile(ProfileSection profile)
    {
        RenderStates states = RenderStates.Default;
        foreach (StateKey<RenderStates> entry in Render)
        {
            if (profile.GetValue(entry.Key) is string value)
            {
                entry.Write(ref states, ProfileSection.ParseUnsigned(value));
            }
        }
        return states;
    }
}
