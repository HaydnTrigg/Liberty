using Liberty.Graphics;

namespace Liberty.Rendering.Materials.Shading;

public abstract class DetailMapMaterialBase : MaterialBase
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

        DetailTextureName,

        DetailTextureWrapMode,

        DetailTextureAddressU,

        DetailTextureAddressV,

        TileRate,
    }

    protected const int DiffuseTexture = 0;

    protected const int DetailTexture = 1;

    protected float TileRate;

    protected uint FlipU;

    protected uint FlipV;

    protected static MaterialOption[] MakeOptions(string detailNameFile, string detailFlagsFile) =>
    [
        FloatOption(MaterialOptionType.Float3, 0, "Ac", "Ambient Color", 1.0f, 0.0f, 1.0f),
        FloatOption(MaterialOptionType.Float3, 0, "Dc", "Diffuse Color", 1.0f, 0.0f, ColorMax),
        TextureNameOption("Dt_name", "Diffuse Texture Name"),
        WrapModeOption("Dt_flags", "Diffuse Texture Wrap Mode"),
        AddressModeOption(MaterialOptionFlags.AddressU, "Dt_flags", "Diffuse Texture U Address Mode", AddressClamp),
        AddressModeOption(MaterialOptionFlags.AddressV, "Dt_flags", "Diffuse Texture V Address Mode", AddressClamp),
        UIntOption(MaterialOptionType.UInt32, 0, "flip u", "Flip U ", 0, 0, 1),
        UIntOption(MaterialOptionType.UInt32, 0, "flip v", "Flip V ", 0, 0, 1),
        TextureNameOption(detailNameFile, "Detail Texture Name"),
        WrapModeOption(detailFlagsFile, "Detail Texture Wrap Mode"),
        AddressModeOption(MaterialOptionFlags.AddressU, detailFlagsFile, "Detail Texture U Address Mode"),
        AddressModeOption(MaterialOptionFlags.AddressV, detailFlagsFile, "Detail Texture V Address Mode"),
        FloatOption(MaterialOptionType.Float, 0, "TileRate", "Tile Rate ", TileRateDefault, float.MinValue, float.MaxValue),
    ];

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
        Option.DetailTextureName => new(ref Textures[DetailTexture].Name),
        Option.DetailTextureWrapMode => new(ref Textures[DetailTexture].WrapMode),
        Option.DetailTextureAddressU => new(ref Textures[DetailTexture].AddressU),
        Option.DetailTextureAddressV => new(ref Textures[DetailTexture].AddressV),
        Option.TileRate => new(ref TileRate),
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

    public override bool Unapply(MaterialContext? context)
    {
        ResetDetailStage();
        return true;
    }
}
