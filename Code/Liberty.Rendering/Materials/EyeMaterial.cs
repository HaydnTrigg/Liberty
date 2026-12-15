using System;
using Liberty.Engine.Mathematics;
using Liberty.Engine.Scene;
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
        FloatOption(MaterialOptionType.Float3, "Ac", "Ambient Color", 1.0f, 0.0f, 1.0f),
        FloatOption(MaterialOptionType.Float3, "Dc", "Diffuse Color", 1.0f, 0.0f, 1.0f),
        FloatOption(MaterialOptionType.Float3, "Ec", "Emissive Color", 0.0f, 0.0f, 1.0f),
        FloatOption(MaterialOptionType.Float3, "Sc", "Specular Color", 0.0f, 0.0f, 1.0f),
        FloatOption(MaterialOptionType.Float, "Sp", "Specular Power", 0.0f, 0.0f, 1.0f),
        FloatOption(MaterialOptionType.Float, "Oc", "Opacity ", 1.0f, 0.0f, 1.0f),
        TextureNameOption("Dt_name", "Texture Name"),
        WrapModeOption("Dt_flags", "Texture Wrap Mode"),
        AddressUOption("Dt_flags", "Texture U Address Mode", TextureAddress.Clamp),
        AddressVOption("Dt_flags", "Texture V Address Mode", TextureAddress.Clamp),
    ];

    public override string TypeName => Type;

    protected override MaterialOption[] Options => s_optionTable;

    public override bool Apply(MaterialContext? context)
    {
        base.Apply(context);
        SetStageTexture(0, Textures[0]);
        SetStageStates(0, MaterialStates.StageModulate);
        SetStageStates(1, MaterialStates.StageDisable);
        SetRenderStates(AlphaBlend ? MaterialStates.RenderAlphaBlend : MaterialStates.RenderOpaque);
        if (context?.ComponentContext is UVBoneContext boneContext && boneContext.UVBone != null && GetUVOffset(boneContext, boneContext.UVBone, out float uOffset, out float vOffset))
        {
            Span<float> offset = new float[16];
            offset.Clear();
            offset[0] = 1.0f;
            offset[5] = 1.0f;
            offset[10] = 1.0f;
            offset[15] = 1.0f;
            offset[2] = uOffset;
            offset[6] = vOffset;
            Pipeline.SetTextureTransformFlags(0, TextureTransformFlags.Count2);
            Pipeline.SetTextureTransform(0, offset);
        }
        return true;
    }

    public override bool Unapply(MaterialContext? context)
    {
        if (context != null)
        {
            Pipeline.SetTextureTransformFlags(0, TextureTransformFlags.Disable);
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

    private static bool GetUVOffset(UVBoneContext boneContext, UVBone bone, out float uOffset, out float vOffset)
    {
        Vector look = boneContext.BoneTransform.Orientation.GetK();
        if (boneContext.Engine is IEngineServices engine && engine.GetParent(boneContext.BoneInstance) is var parent && parent != -1)
        {
            look = Matrix3.TransposeMultiply(engine.GetTransform(parent).Orientation, look);
        }
        return bone.GetUVOffset(look, out uOffset, out vOffset);
    }
}
