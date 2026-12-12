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
        TextureNameOption("Bt_name", "DetailTexture Name"),
        WrapModeOption("Bt_flags", "DetailTexture Wrap Mode"),
        AddressModeOption(MaterialOptionFlags.AddressU, "Bt_flags", "DetailTexture U Address Mode"),
    ];

    private bool _detailEnabled = true;

    private bool _detailStage = true;

    public override string TypeName => "BtDetailMapMaterial";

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
        Option.TextureName => new(ref Textures[DiffuseTexture].Name),
        Option.TextureWrapMode => new(ref Textures[DiffuseTexture].WrapMode),
        Option.TextureAddressU => new(ref Textures[DiffuseTexture].AddressU),
        Option.TextureAddressV => new(ref Textures[DiffuseTexture].AddressV),
        Option.DetailTextureName => new(ref Textures[DetailTexture].Name),
        Option.DetailTextureWrapMode => new(ref Textures[DetailTexture].WrapMode),
        Option.DetailTextureAddressU => new(ref Textures[DetailTexture].AddressU),
        _ => default,
    };

    public override bool Verify(uint maxPasses, float maxDetailLevel)
    {
        _detailEnabled = Services.Library.IsGlobalOptionSet(MaterialLibrary.DetailTextureOption);
        VerifyTextures();
        _detailStage = true;
        Apply(null);
        GraphicsResult result = Pipeline.VerifyState();
        _detailStage = result >= GraphicsResult.Ok;
        if (!_detailStage || !_detailEnabled)
        {
            DisconnectTexture(Textures[DetailTexture]);
            Apply(null);
            _detailStage = false;
            _detailEnabled = false;
            result = Pipeline.VerifyState();
        }
        Unapply(null);
        return result >= GraphicsResult.Ok;
    }

    public override bool Apply(MaterialContext? context)
    {
        base.Apply(context);
        SetRenderStates(MaterialStates.RenderOpaque);
        SetStageTexture(0, Textures[DiffuseTexture]);
        SetStageStates(0, MaterialStates.StageModulate);
        uint nextStage = 1;
        if (_detailStage)
        {
            SetStageTexture(1, Textures[DetailTexture]);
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
