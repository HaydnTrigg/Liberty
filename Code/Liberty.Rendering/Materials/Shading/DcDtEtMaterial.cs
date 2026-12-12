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
        FloatOption(MaterialOptionType.Float3, 0, "Dc", "Diffuse Color", 1.0f, 0.0f, 1.0f),
        TextureNameOption("Dt_name", "Diffuse Texture Name"),
        WrapModeOption("Dt_flags", "Diffuse Texture Wrap Mode"),
        AddressModeOption(MaterialOptionFlags.AddressU, "Dt_flags", "Diffuse Texture U Address Mode"),
        AddressModeOption(MaterialOptionFlags.AddressV, "Dt_flags", "Diffuse Texture V Address Mode"),
        TextureNameOption("Et_name", "Emissive Texture Name"),
        WrapModeOption("Et_flags", "Emissive Texture Wrap Mode"),
        AddressModeOption(MaterialOptionFlags.AddressU, "Et_flags", "Emissive Texture U Address Mode"),
        AddressModeOption(MaterialOptionFlags.AddressV, "Et_flags", "Emissive Texture V Address Mode"),
    ];

    private static readonly (StageState State, uint Value)[] s_stageAddEmissive =
    [
        (StageState.ColorOperation, (uint)TextureOperation.Add),
        (StageState.ColorArgument1, D3D8Values.ArgumentTexture),
        (StageState.ColorArgument2, D3D8Values.ArgumentCurrent),
        (StageState.AlphaOperation, (uint)TextureOperation.Modulate),
        (StageState.AlphaArgument1, D3D8Values.ArgumentTexture),
        (StageState.AlphaArgument2, D3D8Values.ArgumentCurrent),
    ];

    private bool _useEmissiveTexture = true;

    public override string TypeName => "DcDtEt";

    public override MaterialFlags Flags => (AlphaBlend ? MaterialFlags.Translucent : 0) | MaterialFlags.OpacityPass;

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
            Pipeline.SetStageState(1, StageState.TextureCoordinateIndex, 0);
            SetStageTexture(1, Textures[EmissiveTexture]);
            SetStageStates(1, s_stageAddEmissive);
            nextStage = 2;
        }
        SetStageStates(nextStage, MaterialStates.StageDisable);
        return true;
    }

    private void UpdateUseEmissiveTexture() => _useEmissiveTexture = Services.Library.IsGlobalOptionSet(MaterialLibrary.EmissiveTextureOption);
}
