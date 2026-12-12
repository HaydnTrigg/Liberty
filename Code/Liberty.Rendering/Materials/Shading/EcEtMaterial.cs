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

    private static readonly MaterialOption[] s_optionTable =
    [
        FloatOption(MaterialOptionType.Float3, MaterialOptionFlags.Required, "Ec", "Emissive Color", 1.0f, 0.0f, 1.0f),
        TextureNameOption("Et_name", "Emissive Texture Name"),
        WrapModeOption("Et_flags", "Emissive Texture Wrap Mode"),
        AddressModeOption(MaterialOptionFlags.AddressU, "Et_flags", "Emissive Texture U Address Mode"),
        AddressModeOption(MaterialOptionFlags.AddressV, "Et_flags", "Emissive Texture V Address Mode"),
    ];

    private static readonly (RenderState State, uint Value)[] s_renderAdditive =
    [
        (RenderState.Lighting, 1),
        (RenderState.SpecularEnable, 0),
        (RenderState.AlphaBlendEnable, 1),
        (RenderState.SourceBlend, D3D8Values.BlendOne),
        (RenderState.DestinationBlend, D3D8Values.BlendOne),
    ];

    public override string TypeName => "EcEt";

    public override MaterialFlags Flags => (AlphaBlend ? MaterialFlags.Translucent : 0) | MaterialFlags.OpacityPass;

    protected override MaterialOption[] Options => s_optionTable;

    protected override OptionSlot GetOptionSlot(int index) => (Option)index switch
    {
        Option.EmissiveColor => new(ref Material.Emissive),
        Option.EmissiveTextureName => new(ref Textures[0].Name),
        Option.EmissiveTextureWrapMode => new(ref Textures[0].WrapMode),
        Option.EmissiveTextureAddressU => new(ref Textures[0].AddressU),
        Option.EmissiveTextureAddressV => new(ref Textures[0].AddressV),
        _ => default,
    };

    public override bool Apply(MaterialContext? context)
    {
        base.Apply(context);
        SetStageTexture(0, Textures[0]);
        SetStageStates(0, MaterialStates.StageModulate);
        SetStageStates(1, MaterialStates.StageDisable);
        SetRenderStates(s_renderAdditive);
        return true;
    }
}
