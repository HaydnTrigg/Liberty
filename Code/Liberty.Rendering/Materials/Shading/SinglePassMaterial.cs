using System;
using Liberty.Engine.Components;
using Liberty.Graphics;
using Liberty.Rendering.Interop;

namespace Liberty.Rendering.Materials.Shading;

public class SinglePassMaterial : MaterialBase
{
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

    private static readonly MaterialOption[] OptionTable =
    [
        FloatOption(MaterialOptionType.Float3, 0, "Ac", "Ambient Color", 1.0f, 0.0f, 1.0f),
        FloatOption(MaterialOptionType.Float3, 0, "Dc", "Diffuse Color", 1.0f, 0.0f, 1.0f),
        FloatOption(MaterialOptionType.Float3, 0, "Ec", "Emissive Color", 0.0f, 0.0f, 1.0f),
        FloatOption(MaterialOptionType.Float3, 0, "Sc", "Specular Color", 0.0f, 0.0f, 1.0f),
        FloatOption(MaterialOptionType.Float, 0, "Sp", "Specular Power", 0.0f, 0.0f, 1.0f),
        FloatOption(MaterialOptionType.Float, 0, "Oc", "Opacity ", 1.0f, 0.0f, 1.0f),
        TextureNameOption("Dt_name", "Texture Name"),
        WrapModeOption("Dt_flags", "Texture Wrap Mode"),
        AddressModeOption(MaterialOptionFlags.AddressU, "Dt_flags", "Texture U Address Mode"),
        AddressModeOption(MaterialOptionFlags.AddressV, "Dt_flags", "Texture V Address Mode"),
    ];

    private IMaterialAnimation? animation;

    public override string TypeName => "SinglePassMaterial";

    public override MaterialFlags Flags => (alphaBlend ? MaterialFlags.Translucent : 0) | MaterialFlags.OpacityPass;

    protected override MaterialOption[] Options => OptionTable;

    protected override OptionSlot GetOptionSlot(int index) => (Option)index switch
    {
        Option.AmbientColor => new(ref material.Ambient),
        Option.DiffuseColor => new(ref material.Diffuse),
        Option.EmissiveColor => new(ref material.Emissive),
        Option.SpecularColor => new(ref material.Specular),
        Option.SpecularPower => new(ref material.Power),
        Option.Opacity => new(ref material.Diffuse.W),
        Option.TextureName => new(ref textures[0].Name),
        Option.TextureWrapMode => new(ref textures[0].WrapMode),
        Option.TextureAddressU => new(ref textures[0].AddressU),
        Option.TextureAddressV => new(ref textures[0].AddressV),
        _ => default,
    };

    public override bool Verify(uint maxPasses, float maxDetailLevel)
    {
        if (services.Animations is IMaterialAnimations animations)
        {
            animation?.Release();
            animation = animations.CreateInstance(DacomCrc.Compute(Name));
        }
        return base.Verify(maxPasses, maxDetailLevel);
    }

    public override bool Apply(MaterialContext? context)
    {
        base.Apply(context);
        SetStageTexture(0, textures[0]);
        SetStageStates(0, MaterialStates.StageModulate);
        SetStageStates(1, MaterialStates.StageDisable);
        SetRenderStates(alphaBlend ? MaterialStates.RenderAlphaBlend : MaterialStates.RenderOpaque);
        Span<float> transform = new float[16];
        if (animation != null && animation.GetTransform(transform))
        {
            pipeline.SetStageState(0, StageState.TextureTransformFlags, D3D8Values.TextureTransformCount2);
            pipeline.SetTextureTransform(0, transform);
        }
        return true;
    }

    public override bool Unapply(MaterialContext? context)
    {
        if (animation != null)
        {
            pipeline.SetStageState(0, StageState.TextureTransformFlags, D3D8Values.TextureTransformDisable);
        }
        return base.Unapply(context);
    }

    public override bool Render(MaterialContext context, uint primitiveType, int startVertex, int vertexCount, int startIndex, int indexCount, MaterialRenderFlags flags) =>
        DrawAlphaTested(context, primitiveType, startVertex, vertexCount, startIndex, indexCount, flags) >= GraphicsResult.Ok;

    public override void Dispose()
    {
        animation?.Release();
        animation = null;
        base.Dispose();
    }
}

public sealed class SinglePassTwoMaterial : SinglePassMaterial
{
    public override string TypeName => "SinglePassTwoMaterial";

    public override MaterialFlags Flags => (alphaBlend ? MaterialFlags.Translucent : 0) | MaterialFlags.TwoSided;

    public override bool Render(MaterialContext context, uint primitiveType, int startVertex, int vertexCount, int startIndex, int indexCount, MaterialRenderFlags flags)
    {
        GraphicsResult result = DrawAlphaTested(context, primitiveType, startVertex, vertexCount, startIndex, indexCount, flags);
        if (result < GraphicsResult.Ok || context.Vertices == null)
        {
            return result >= GraphicsResult.Ok;
        }
        return DrawBackFaces(context, primitiveType, startVertex, vertexCount, startIndex, indexCount) >= GraphicsResult.Ok;
    }
}
