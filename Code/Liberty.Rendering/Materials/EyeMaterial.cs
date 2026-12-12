using System;
using Liberty.Engine.Mathematics;
using Liberty.Graphics;

namespace Liberty.Rendering.Materials;

public sealed class EyeMaterial : MaterialBase
{
    public const string Type = "EyeMaterial";

    private enum Option
    {
        AmbientColor,
        DiffuseColor,
        EmissiveColor,
        SpecularColor,
        SpecularPower,
        Opacity,
        TextureName,
        TextureWrapMode,
        TextureAddressU,
        TextureAddressV,
    }

    private static readonly MaterialOption[] s_optionTable =
    [
        FloatOption(MaterialOptionType.Float3, 0, "Ac", "Ambient Color", 1.0f, 0.0f, 1.0f),
        FloatOption(MaterialOptionType.Float3, 0, "Dc", "Diffuse Color", 1.0f, 0.0f, 1.0f),
        FloatOption(MaterialOptionType.Float3, 0, "Ec", "Emissive Color", 0.0f, 0.0f, 1.0f),
        FloatOption(MaterialOptionType.Float3, 0, "Sc", "Specular Color", 0.0f, 0.0f, 1.0f),
        FloatOption(MaterialOptionType.Float, 0, "Sp", "Specular Power", 0.0f, 0.0f, 1.0f),
        FloatOption(MaterialOptionType.Float, 0, "Oc", "Opacity ", 1.0f, 0.0f, 1.0f),
        TextureNameOption("Dt_name", "Texture Name"),
        WrapModeOption("Dt_flags", "Texture Wrap Mode"),
        AddressModeOption(MaterialOptionFlags.AddressU, "Dt_flags", "Texture U Address Mode", AddressClamp),
        AddressModeOption(MaterialOptionFlags.AddressV, "Dt_flags", "Texture V Address Mode", AddressClamp),
    ];

    public override string TypeName => Type;

    public override MaterialFlags Flags => (AlphaBlend ? MaterialFlags.Translucent : 0) | MaterialFlags.OpacityPass;

    protected override MaterialOption[] Options => s_optionTable;

    public override bool Apply(MaterialContext? context)
    {
        base.Apply(context);
        SetStageTexture(0, Textures[0]);
        SetStageStates(0, MaterialStates.StageModulate);
        SetStageStates(1, MaterialStates.StageDisable);
        SetRenderStates(AlphaBlend ? MaterialStates.RenderAlphaBlend : MaterialStates.RenderOpaque);
        if (context?.ComponentContext is UVBoneContext boneContext && boneContext.UVBone != null && GetUVOffset(boneContext, out float uOffset, out float vOffset))
        {
            Span<float> offset = new float[16];
            offset.Clear();
            offset[0] = 1.0f;
            offset[5] = 1.0f;
            offset[10] = 1.0f;
            offset[15] = 1.0f;
            offset[2] = uOffset;
            offset[6] = vOffset;
            Pipeline.SetStageState(0, StageState.TextureTransformFlags, D3D8Values.TextureTransformCount2);
            Pipeline.SetTextureTransform(0, offset);
        }
        return true;
    }

    public override bool Unapply(MaterialContext? context)
    {
        if (context != null)
        {
            Pipeline.SetStageState(0, StageState.TextureTransformFlags, D3D8Values.TextureTransformDisable);
            SetColorVertex(context, false);
        }
        return true;
    }

    protected override OptionSlot GetOptionSlot(int index) => (Option)index switch
    {
        Option.AmbientColor => new(ref Material.Ambient),
        Option.DiffuseColor => new(ref Material.Diffuse),
        Option.EmissiveColor => new(ref Material.Emissive),
        Option.SpecularColor => new(ref Material.Specular),
        Option.SpecularPower => new(ref Material.Power),
        Option.Opacity => new(ref Material.Diffuse.W),
        Option.TextureName => new(ref Textures[0].Name),
        Option.TextureWrapMode => new(ref Textures[0].WrapMode),
        Option.TextureAddressU => new(ref Textures[0].AddressU),
        Option.TextureAddressV => new(ref Textures[0].AddressV),
        _ => default,
    };

    private static bool GetUVOffset(UVBoneContext boneContext, out float uOffset, out float vOffset)
    {
        Vector look = boneContext.BoneTransform.Orientation.GetK();
        nint parent = boneContext.Engine?.GetParent(boneContext.BoneInstance) ?? -1;
        if (parent != -1)
        {
            look = Matrix3.TransposeMultiply(boneContext.Engine!.GetTransform(parent).Orientation, look);
        }
        return boneContext.UVBone!.GetUVOffset(look, out uOffset, out vOffset);
    }
}
