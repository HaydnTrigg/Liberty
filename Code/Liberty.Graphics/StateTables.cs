using Liberty.Files.Profile;

namespace Liberty.Graphics;

internal readonly record struct StateDefault(uint State, string Key, uint Value);

internal static class StateTables
{
    public static readonly StateDefault[] RenderStates =
    [
        new(7, "ZENABLE", 1),
        new(8, "FILLMODE", D3D8Values.FillSolid),
        new(14, "ZWRITEENABLE", 1),
        new(15, "ALPHATESTENABLE", 0),
        new(19, "SRCBLEND", D3D8Values.BlendOne),
        new(20, "DESTBLEND", D3D8Values.BlendZero),
        new(22, "CULLMODE", D3D8Values.CullNone),
        new(23, "ZFUNC", D3D8Values.CompareLess),
        new(24, "ALPHAREF", 0),
        new(25, "ALPHAFUNC", D3D8Values.CompareAlways),
        new(26, "DITHERENABLE", 0),
        new(27, "ALPHABLENDENABLE", 0),
        new(28, "FOGENABLE", 0),
        new(29, "SPECULARENABLE", 0),
        new(34, "FOGCOLOR", 0),
        new(35, "FOGTABLEMODE", D3D8Values.FogExponential),
        new(36, "FOGSTART", 0),
        new(37, "FOGEND", 0),
        new(38, "FOGDENSITY", 0),
        new(47, "ZBIAS", 0),
        new(48, "RANGEFOGENABLE", 0),
        new(52, "STENCILENABLE", 0),
        new(53, "STENCILFAIL", D3D8Values.StencilKeep),
        new(54, "STENCILZFAIL", D3D8Values.StencilKeep),
        new(55, "STENCILPASS", D3D8Values.StencilKeep),
        new(56, "STENCILFUNC", D3D8Values.CompareAlways),
        new(57, "STENCILREF", 0xFFFFFFFF),
        new(58, "STENCILMASK", 0xFFFFFFFF),
        new(59, "STENCILWRITEMASK", 0xFFFFFFFF),
        new(60, "TEXTUREFACTOR", 0),
        new(136, "CLIPPING", 1),
        new(137, "LIGHTING", 0),
        new(139, "AMBIENT", 0),
        new(140, "FOGVERTEXMODE", D3D8Values.FogNone),
        new(141, "COLORVERTEX", 0),
        new(142, "LOCALVIEWER", 0),
        new(143, "NORMALIZENORMALS", 0),
        new(145, "DIFFUSEMATERIALSOURCE", D3D8Values.MaterialSourceColor1),
        new(146, "SPECULARMATERIALSOURCE", D3D8Values.MaterialSourceColor2),
        new(147, "AMBIENTMATERIALSOURCE", D3D8Values.MaterialSourceColor2),
        new(148, "EMISSIVEMATERIALSOURCE", D3D8Values.MaterialSourceMaterial),
        new(168, "COLORWRITEENABLE", 0xF),
        new(171, "BLENDOP", D3D8Values.BlendOperationAdd),
    ];

    public static StateDefault[] StageStates(uint stage) =>
    [
        new(1, "COLOROP", stage == 0 ? (uint)TextureOperation.Modulate : (uint)TextureOperation.Disable),
        new(4, "ALPHAOP", stage == 0 ? (uint)TextureOperation.SelectArgument1 : (uint)TextureOperation.Disable),
        new(2, "COLORARG1", D3D8Values.ArgumentTexture),
        new(3, "COLORARG2", D3D8Values.ArgumentCurrent),
        new(5, "ALPHAARG1", D3D8Values.ArgumentTexture),
        new(6, "ALPHAARG2", D3D8Values.ArgumentCurrent),
        new(11, "TEXCOORDINDEX", 0),
        new(13, "ADDRESSU", D3D8Values.AddressWrap),
        new(14, "ADDRESSV", D3D8Values.AddressWrap),
        new(15, "BORDERCOLOR", 0),
        new(16, "MAGFILTER", D3D8Values.FilterLinear),
        new(17, "MINFILTER", D3D8Values.FilterLinear),
        new(18, "MIPFILTER", D3D8Values.FilterPoint),
        new(19, "MIPMAPLODBIAS", 0),
        new(20, "MAXMIPLEVEL", 0),
        new(21, "MAXANISOTROPY", 1),
        new(24, "TEXTURETRANSFORMFLAGS", D3D8Values.TextureTransformDisable),
        new(25, "ADDRESSW", D3D8Values.AddressWrap),
        new(26, "COLORARG0", D3D8Values.ArgumentCurrent),
        new(27, "ALPHAARG0", D3D8Values.ArgumentCurrent),
        new(28, "RESULTARG", D3D8Values.ArgumentCurrent),
    ];

    public static readonly StateDefault[] PipelineStates =
    [
        new((uint)PipelineState.Texture, "TEXTURE", 1),
        new((uint)PipelineState.TextureLod, "TEXTURE_LOD", 1),
        new((uint)PipelineState.TextureAllow32Bit, "TEXTURE_ALLOW_32BIT", 1),
        new((uint)PipelineState.BrokenMultitexture, "BROKEN_MULTITEXTURE", RenderPipeline.StageCount - 1),
        new((uint)PipelineState.ViewSpaceLights, "VIEWSPACE_LIGHTS", 1),
        new((uint)PipelineState.ClearColor, "CLEAR_COLOR", 0),
        new((uint)PipelineState.ClearZDepth, "CLEAR_ZDEPTH", D3D8Values.FloatOne),
        new((uint)PipelineState.ClearStencil, "CLEAR_STENCIL", 0xFFFFFFFF),
        new((uint)PipelineState.BrokenMod2X, "BROKEN_MOD2X", 0),
        new((uint)PipelineState.BrokenFlip, "BROKEN_FLIP", 0),
    ];

    public static readonly StateDefault[] Abilities =
    [
        new((uint)DeviceAbility.DeviceGamma, "", 1),
        new((uint)DeviceAbility.VertexShaderVersion, "", 0xC0000000),
        new((uint)DeviceAbility.DeviceGeometry, "DEVICE_GEOMETRY", 1),
        new((uint)DeviceAbility.TextureSquareOnly, "TEXTURE_SQUARE_ONLY", 0),
        new((uint)DeviceAbility.TextureMaxWidth, "TEXTURE_MAX_WIDTH", 8192),
        new((uint)DeviceAbility.TextureMaxHeight, "TEXTURE_MAX_HEIGHT", 8192),
        new((uint)DeviceAbility.TextureCubeMaps, "TEXTURE_CUBEMAPS", 1),
        new((uint)DeviceAbility.DepthBias, "DEPTH_BIAS", 1),
        new((uint)DeviceAbility.FogW, "FOG_W", 1),
        new((uint)DeviceAbility.DeviceSupportLevel, "DEVICE_SUPPORT_LEVEL", 0),
        new((uint)DeviceAbility.DeviceBadMode, "DEVICE_BAD_MODE", 0),
    ];

    public static StateDefault[] WithProfile(StateDefault[] table, ProfileSection profile)
    {
        StateDefault[] result = new StateDefault[table.Length];
        for (int index = 0; index < table.Length; index++)
        {
            StateDefault entry = table[index];
            result[index] = entry.Key.Length == 0 ? entry : entry with { Value = profile.GetUnsigned(entry.Key, entry.Value) };
        }
        return result;
    }
}
