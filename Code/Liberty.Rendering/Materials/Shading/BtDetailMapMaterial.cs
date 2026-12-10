using Liberty.Graphics;

namespace Liberty.Rendering.Materials.Shading;

public class BtDetailMapMaterial : MaterialBase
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
        DetailTextureName,
        DetailTextureWrapMode,
        DetailTextureAddressU,
    }

    private const int DiffuseTexture = 0;
    private const int DetailTexture = 1;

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
        TextureNameOption("Bt_name", "DetailTexture Name"),
        WrapModeOption("Bt_flags", "DetailTexture Wrap Mode"),
        AddressModeOption(MaterialOptionFlags.AddressU, "Bt_flags", "DetailTexture U Address Mode"),
    ];

    private bool detailEnabled = true;

    private bool detailStage = true;

    public override string TypeName => "BtDetailMapMaterial";

    public override uint Flags => (alphaBlend ? MaterialFlags.Translucent : 0) | MaterialFlags.Unknown40 | MaterialFlags.Unknown08;

    protected override MaterialOption[] Options => OptionTable;

    protected override OptionSlot GetOptionSlot(int index) => (Option)index switch
    {
        Option.AmbientColor => new(ref material.Ambient),
        Option.DiffuseColor => new(ref material.Diffuse),
        Option.EmissiveColor => new(ref material.Emissive),
        Option.SpecularColor => new(ref material.Specular),
        Option.SpecularPower => new(ref material.Power),
        Option.Opacity => new(ref material.Diffuse.W),
        Option.TextureName => new(ref textures[DiffuseTexture].Name),
        Option.TextureWrapMode => new(ref textures[DiffuseTexture].WrapMode),
        Option.TextureAddressU => new(ref textures[DiffuseTexture].AddressU),
        Option.TextureAddressV => new(ref textures[DiffuseTexture].AddressV),
        Option.DetailTextureName => new(ref textures[DetailTexture].Name),
        Option.DetailTextureWrapMode => new(ref textures[DetailTexture].WrapMode),
        Option.DetailTextureAddressU => new(ref textures[DetailTexture].AddressU),
        _ => default,
    };

    public override bool Verify(uint maxPasses, float maxDetailLevel)
    {
        detailEnabled = services.Library.IsGlobalOptionSet(MaterialLibrary.DetailTextureOption);
        VerifyTextures();
        detailStage = true;
        Apply(null);
        GraphicsResult result = pipeline.VerifyState();
        detailStage = result >= GraphicsResult.Ok;
        if (!detailStage || !detailEnabled)
        {
            DisconnectTexture(textures[DetailTexture]);
            Apply(null);
            detailStage = false;
            detailEnabled = false;
            result = pipeline.VerifyState();
        }
        Unapply(null);
        return result >= GraphicsResult.Ok;
    }

    public override bool Apply(MaterialContext? context)
    {
        base.Apply(context);
        SetRenderStates(MaterialStates.RenderOpaque);
        SetStageTexture(0, textures[DiffuseTexture]);
        SetStageStates(0, MaterialStates.StageModulate);
        uint nextStage = 1;
        if (detailStage)
        {
            SetStageTexture(1, textures[DetailTexture]);
            SetStageStates(1, MaterialStates.StageDetail);
            nextStage = 2;
        }
        SetStageStates(nextStage, MaterialStates.StageDisable);
        return true;
    }

    public override bool Unapply(MaterialContext? context)
    {
        SetStageStates(1, MaterialStates.StageDisable);
        return base.Unapply(context);
    }
}

public sealed class BtDetailMapTwoMaterial : BtDetailMapMaterial
{
    public override string TypeName => "BtDetailMapTwoMaterial";

    public override uint Flags => (alphaBlend ? MaterialFlags.Translucent : 0) | MaterialFlags.Unknown40 | MaterialFlags.TwoSided;

    public override bool Render(MaterialContext context, uint primitiveType, int startVertex, int vertexCount, int startIndex, int indexCount, uint flags) =>
        DrawTwoSided(context, primitiveType, startVertex, vertexCount, startIndex, indexCount, flags) >= GraphicsResult.Ok;
}
