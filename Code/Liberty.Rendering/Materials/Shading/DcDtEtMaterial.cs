using Liberty.Graphics;
using Liberty.Graphics.Textures;

namespace Liberty.Rendering.Materials.Shading;

public sealed class DcDtEtMaterial : MaterialBase
{
    private enum Option
    {
        DiffuseColor,
        DiffuseTextureName,
        DiffuseTextureWrapMode,
        DiffuseTextureAddressU,
        DiffuseTextureAddressV,
        EmissiveTextureName,
        EmissiveTextureWrapMode,
        EmissiveTextureAddressU,
        EmissiveTextureAddressV,
    }

    private const int DiffuseTexture = 0;

    private const int EmissiveTexture = 1;

    private static readonly MaterialOption[] s_optionTable =
    [
        FloatOption(MaterialOptionType.Float3, "Dc", "Diffuse Color", 1.0f, 0.0f, 1.0f),
        TextureNameOption("Dt_name", "Diffuse Texture Name"),
        WrapModeOption("Dt_flags", "Diffuse Texture Wrap Mode"),
        AddressUOption("Dt_flags", "Diffuse Texture U Address Mode"),
        AddressVOption("Dt_flags", "Diffuse Texture V Address Mode"),
        TextureNameOption("Et_name", "Emissive Texture Name"),
        WrapModeOption("Et_flags", "Emissive Texture Wrap Mode"),
        AddressUOption("Et_flags", "Emissive Texture U Address Mode"),
        AddressVOption("Et_flags", "Emissive Texture V Address Mode"),
    ];

    private static readonly (StageState State, StateValue Value)[] s_stageAddEmissive =
    [
        (StageState.ColorOperation, TextureOperation.Add),
        (StageState.ColorArgument1, TextureArgument.Texture),
        (StageState.ColorArgument2, TextureArgument.Current),
        (StageState.AlphaOperation, TextureOperation.Modulate),
        (StageState.AlphaArgument1, TextureArgument.Texture),
        (StageState.AlphaArgument2, TextureArgument.Current),
    ];

    private bool _useEmissiveTexture = true;

    public override string TypeName => "DcDtEt";

    protected override MaterialOption[] Options => s_optionTable;

    protected override OptionSlot GetOptionSlot(int index) => (Option)index switch
    {
        Option.DiffuseColor => new(ref Material.Diffuse),
        Option.DiffuseTextureName => new(ref Textures[DiffuseTexture].Name),
        Option.DiffuseTextureWrapMode => new(ref Textures[DiffuseTexture].WrapMode),
        Option.DiffuseTextureAddressU => new(ref Textures[DiffuseTexture].AddressU),
        Option.DiffuseTextureAddressV => new(ref Textures[DiffuseTexture].AddressV),
        Option.EmissiveTextureName => new(ref Textures[EmissiveTexture].Name),
        Option.EmissiveTextureWrapMode => new(ref Textures[EmissiveTexture].WrapMode),
        Option.EmissiveTextureAddressU => new(ref Textures[EmissiveTexture].AddressU),
        Option.EmissiveTextureAddressV => new(ref Textures[EmissiveTexture].AddressV),
        _ => default,
    };

    public override bool Verify(uint maxPasses, float maxDetailLevel)
    {
        UpdateUseEmissiveTexture();
        VerifyTextures();
        Apply(null);
        GraphicsResult result = Pipeline.VerifyState();
        if (result < GraphicsResult.Ok || !_useEmissiveTexture)
        {
            DisconnectTexture(Textures[EmissiveTexture]);
            if (_useEmissiveTexture)
            {
                Apply(null);
                result = Pipeline.VerifyState();
            }
        }
        Unapply(null);
        return result >= GraphicsResult.Ok;
    }

    public override bool Update(float seconds)
    {
        base.Update(seconds);
        UpdateUseEmissiveTexture();
        return true;
    }

    public override bool Apply(MaterialContext? context)
    {
        base.Apply(context);
        SetRenderStates(MaterialStates.RenderOpaque);
        SetStageTexture(0, Textures[DiffuseTexture]);
        SetStageStates(0, MaterialStates.StageModulate);
        uint nextStage = 1;
        if (_useEmissiveTexture && Textures[EmissiveTexture].Reference != TextureLibrary.InvalidId)
        {
            Pipeline.SetTextureCoordinateIndex(1, 0);
            SetStageTexture(1, Textures[EmissiveTexture]);
            SetStageStates(1, s_stageAddEmissive);
            nextStage = 2;
        }
        SetStageStates(nextStage, MaterialStates.StageDisable);
        return true;
    }

    private void UpdateUseEmissiveTexture() => _useEmissiveTexture = Services.Library.IsGlobalOptionSet(GlobalMaterialOption.EmissiveTexture);
}
