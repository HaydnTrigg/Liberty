using Liberty.Graphics;

namespace Liberty.Rendering.Materials.Shading;

public abstract class TwoPassDetailMapMaterial : MaterialBase
{
    protected enum Option
    {
        AmbientColor,

        DiffuseColor,

        DiffuseTextureName,

        DiffuseTextureWrapMode,

        DiffuseTextureAddressU,

        DiffuseTextureAddressV,

        FlipU,

        FlipV,

        Detail0TextureName,

        Detail0TextureWrapMode,

        Detail0TextureAddressU,

        Detail0TextureAddressV,

        TileRate0,

        Detail1TextureName,

        Detail1TextureWrapMode,

        Detail1TextureAddressU,

        Detail1TextureAddressV,

        TileRate1,
    }

    protected const int DiffuseTexture = 0;

    protected const int Detail0Texture = 1;

    protected const int Detail1Texture = 2;

    private static readonly MaterialOption[] s_optionTable =
    [
        FloatOption(MaterialOptionType.Float3, 0, "Ac", "Ambient Color", 1.0f, 0.0f, 1.0f),
        FloatOption(MaterialOptionType.Float3, 0, "Dc", "Diffuse Color", 1.0f, 0.0f, 1.0f),
        TextureNameOption("Dt_name", "Diffuse Texture Name"),
        WrapModeOption("Dt_flags", "Diffuse Texture Wrap Mode"),
        AddressModeOption(MaterialOptionFlags.AddressU, "Dt_flags", "Diffuse Texture U Address Mode", AddressClamp),
        AddressModeOption(MaterialOptionFlags.AddressV, "Dt_flags", "Diffuse Texture V Address Mode", AddressClamp),
        UIntOption(MaterialOptionType.UInt32, 0, "flip u", "Flip U ", 0, 0, 1),
        UIntOption(MaterialOptionType.UInt32, 0, "flip v", "Flip V ", 0, 0, 1),
        TextureNameOption("Dm0_name", "Detail Texture Alpha0 Name"),
        WrapModeOption("Dm0_flags", "Detail Texture Alpha0 Wrap Mode"),
        AddressModeOption(MaterialOptionFlags.AddressU, "Dm0_flags", "Detail Texture Alpha0 U Address Mode"),
        AddressModeOption(MaterialOptionFlags.AddressV, "Dm0_flags", "Detail Texture Alpha0 V Address Mode"),
        FloatOption(MaterialOptionType.Float, 0, "TileRate0", "Tile Rate Alpha0", TileRateDefault, float.MinValue, float.MaxValue),
        TextureNameOption("Dm1_name", "Detail Texture Alpha1 Name"),
        WrapModeOption("Dm1_flags", "Detail Texture Alpha1 Wrap Mode"),
        AddressModeOption(MaterialOptionFlags.AddressU, "Dm1_flags", "Detail Texture Alpha1 U Address Mode"),
        AddressModeOption(MaterialOptionFlags.AddressV, "Dm1_flags", "Detail Texture Alpha1 V Address Mode"),
        FloatOption(MaterialOptionType.Float, 0, "TileRate1", "Tile Rate Alpha1", TileRateDefault, float.MinValue, float.MaxValue),
    ];

    protected float TileRate0;

    protected float TileRate1;

    protected uint FlipU;

    protected uint FlipV;

    protected uint CurrentPassCount = 2;

    protected bool UseDetailMaps = true;

    protected bool UseDetailStage = true;

    public override uint PassCount => CurrentPassCount;

    public override MaterialFlags Flags => MaterialFlags.OpacityPass;

    protected override MaterialOption[] Options => s_optionTable;

    protected override OptionSlot GetOptionSlot(int index) => (Option)index switch
    {
        Option.AmbientColor => new(ref Material.Ambient),
        Option.DiffuseColor => new(ref Material.Diffuse),
        Option.DiffuseTextureName => new(ref Textures[DiffuseTexture].Name),
        Option.DiffuseTextureWrapMode => new(ref Textures[DiffuseTexture].WrapMode),
        Option.DiffuseTextureAddressU => new(ref Textures[DiffuseTexture].AddressU),
        Option.DiffuseTextureAddressV => new(ref Textures[DiffuseTexture].AddressV),
        Option.FlipU => new(ref FlipU),
        Option.FlipV => new(ref FlipV),
        Option.Detail0TextureName => new(ref Textures[Detail0Texture].Name),
        Option.Detail0TextureWrapMode => new(ref Textures[Detail0Texture].WrapMode),
        Option.Detail0TextureAddressU => new(ref Textures[Detail0Texture].AddressU),
        Option.Detail0TextureAddressV => new(ref Textures[Detail0Texture].AddressV),
        Option.TileRate0 => new(ref TileRate0),
        Option.Detail1TextureName => new(ref Textures[Detail1Texture].Name),
        Option.Detail1TextureWrapMode => new(ref Textures[Detail1Texture].WrapMode),
        Option.Detail1TextureAddressU => new(ref Textures[Detail1Texture].AddressU),
        Option.Detail1TextureAddressV => new(ref Textures[Detail1Texture].AddressV),
        Option.TileRate1 => new(ref TileRate1),
        _ => default,
    };

    protected override bool SetMaterialOption(int index, in MaterialOption option, in MaterialOptionValue value)
    {
        bool result = base.SetMaterialOption(index, option, value);
        if (index == (int)Option.FlipU)
        {
            FlipU = (int)FlipU > 0 ? 1u : 0u;
        }
        else if (index == (int)Option.FlipV)
        {
            FlipV = (int)FlipV > 0 ? 1u : 0u;
        }
        return result;
    }

    public override bool Apply(MaterialContext? context) => true;

    public override bool Unapply(MaterialContext? context)
    {
        ResetDetailStage();
        return true;
    }

    protected void UpdateUseDetailMaps() => UseDetailMaps = Services.Library.IsGlobalOptionSet(MaterialLibrary.DetailTextureOption);
}
