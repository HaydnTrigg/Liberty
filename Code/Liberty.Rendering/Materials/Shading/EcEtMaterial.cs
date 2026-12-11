using Liberty.Graphics;

namespace Liberty.Rendering.Materials.Shading;

public class EcEtMaterial : MaterialBase
{
    private enum Option
    {
        EmissiveColor,
        EmissiveTextureName,
        EmissiveTextureWrapMode,
        EmissiveTextureAddressU,
        EmissiveTextureAddressV,
    }

    private static readonly MaterialOption[] OptionTable =
    [
        FloatOption(MaterialOptionType.Float3, MaterialOptionFlags.Required, "Ec", "Emissive Color", 1.0f, 0.0f, 1.0f),
        TextureNameOption("Et_name", "Emissive Texture Name"),
        WrapModeOption("Et_flags", "Emissive Texture Wrap Mode"),
        AddressModeOption(MaterialOptionFlags.AddressU, "Et_flags", "Emissive Texture U Address Mode"),
        AddressModeOption(MaterialOptionFlags.AddressV, "Et_flags", "Emissive Texture V Address Mode"),
    ];

    private static readonly (RenderState State, uint Value)[] RenderAdditive =
    [
        (RenderState.Lighting, 1),
        (RenderState.SpecularEnable, 0),
        (RenderState.AlphaBlendEnable, 1),
        (RenderState.SourceBlend, D3D8Values.BlendOne),
        (RenderState.DestinationBlend, D3D8Values.BlendOne),
    ];

    public override string TypeName => "EcEt";

    public override MaterialFlags Flags => (alphaBlend ? MaterialFlags.Translucent : 0) | MaterialFlags.OpacityPass;

    protected override MaterialOption[] Options => OptionTable;

    protected override OptionSlot GetOptionSlot(int index) => (Option)index switch
    {
        Option.EmissiveColor => new(ref material.Emissive),
        Option.EmissiveTextureName => new(ref textures[0].Name),
        Option.EmissiveTextureWrapMode => new(ref textures[0].WrapMode),
        Option.EmissiveTextureAddressU => new(ref textures[0].AddressU),
        Option.EmissiveTextureAddressV => new(ref textures[0].AddressV),
        _ => default,
    };

    public override bool Apply(MaterialContext? context)
    {
        base.Apply(context);
        SetStageTexture(0, textures[0]);
        SetStageStates(0, MaterialStates.StageModulate);
        SetStageStates(1, MaterialStates.StageDisable);
        SetRenderStates(RenderAdditive);
        return true;
    }
}

public sealed class EcEtTwoMaterial : EcEtMaterial
{
    public override string TypeName => "EcEtTwo";

    public override MaterialFlags Flags => (alphaBlend ? MaterialFlags.Translucent : 0) | MaterialFlags.TwoSided;

    public override bool Render(MaterialContext context, uint primitiveType, int startVertex, int vertexCount, int startIndex, int indexCount, MaterialRenderFlags flags) =>
        DrawTwoSided(context, primitiveType, startVertex, vertexCount, startIndex, indexCount, flags) >= GraphicsResult.Ok;
}
