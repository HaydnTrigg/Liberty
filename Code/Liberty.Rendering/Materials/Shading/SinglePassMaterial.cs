using System;
using Liberty.Engine.Components;
using Liberty.Graphics;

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
        AddressModeOption(MaterialOptionFlags.AddressU, "Dt_flags", "Texture U Address Mode"),
        AddressModeOption(MaterialOptionFlags.AddressV, "Dt_flags", "Texture V Address Mode"),
    ];

    private IMaterialAnimation? _animation;

    public override string TypeName => "SinglePassMaterial";

    public override MaterialFlags Flags => (AlphaBlend ? MaterialFlags.Translucent : 0) | MaterialFlags.OpacityPass;

    protected override MaterialOption[] Options => s_optionTable;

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

    public override bool Verify(uint maxPasses, float maxDetailLevel)
    {
        if (Services.Animations is IMaterialAnimations animations)
        {
            _animation?.Release();
            _animation = animations.CreateInstance(DacomCrc.Compute(Name));
        }
        return base.Verify(maxPasses, maxDetailLevel);
    }

    public override bool Apply(MaterialContext? context)
    {
        base.Apply(context);
        SetStageTexture(0, Textures[0]);
        SetStageStates(0, MaterialStates.StageModulate);
        SetStageStates(1, MaterialStates.StageDisable);
        SetRenderStates(AlphaBlend ? MaterialStates.RenderAlphaBlend : MaterialStates.RenderOpaque);
        Span<float> transform = new float[16];
        if (_animation != null && _animation.GetTransform(transform))
        {
            Pipeline.SetStageState(0, StageState.TextureTransformFlags, D3D8Values.TextureTransformCount2);
            Pipeline.SetTextureTransform(0, transform);
        }
        return true;
    }

    public override bool Unapply(MaterialContext? context)
    {
        if (_animation != null)
        {
            Pipeline.SetStageState(0, StageState.TextureTransformFlags, D3D8Values.TextureTransformDisable);
        }
        return base.Unapply(context);
    }

    public override bool Render(MaterialContext context, uint primitiveType, int startVertex, int vertexCount, int startIndex, int indexCount, MaterialRenderFlags flags) =>
        DrawAlphaTested(context, primitiveType, startVertex, vertexCount, startIndex, indexCount, flags) >= GraphicsResult.Ok;

    public override void Dispose()
    {
        _animation?.Release();
        _animation = null;
        base.Dispose();
    }
}
