namespace Liberty.Rendering.Materials.Freelancer;

public abstract class StandardMaterial : MaterialBase
{
    protected enum StandardOption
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

        Count,
    }

    private static readonly MaterialOption[] s_optionTable = StandardOptions(MaterialOptionType.Float3);

    protected override MaterialOption[] Options => s_optionTable;

    protected static MaterialOption[] StandardOptions(MaterialOptionType ambientType, params MaterialOption[] typeOptions) =>
    [
        FloatOption(ambientType, 0, "Ac", "Ambient Color", 1.0f, 0.0f, 1.0f),
        FloatOption(MaterialOptionType.Float3, 0, "Dc", "Diffuse Color", 1.0f, 0.0f, 1.0f),
        FloatOption(MaterialOptionType.Float3, 0, "Ec", "Emissive Color", 0.0f, 0.0f, 1.0f),
        FloatOption(MaterialOptionType.Float3, 0, "Sc", "Specular Color", 0.0f, 0.0f, 1.0f),
        FloatOption(MaterialOptionType.Float, 0, "Sp", "Specular Power", 0.0f, 0.0f, 1.0f),
        FloatOption(MaterialOptionType.Float, 0, "Oc", "Opacity ", 1.0f, 0.0f, 1.0f),
        TextureNameOption("Dt_name", "Texture Name"),
        WrapModeOption("Dt_flags", "Texture Wrap Mode"),
        AddressModeOption(MaterialOptionFlags.AddressU, "Dt_flags", "Texture U Address Mode"),
        AddressModeOption(MaterialOptionFlags.AddressV, "Dt_flags", "Texture V Address Mode"),
        .. typeOptions,
    ];

    protected override OptionSlot GetOptionSlot(int index) => (StandardOption)index switch
    {
        StandardOption.AmbientColor => new(ref Material.Ambient),
        StandardOption.DiffuseColor => new(ref Material.Diffuse),
        StandardOption.EmissiveColor => new(ref Material.Emissive),
        StandardOption.SpecularColor => new(ref Material.Specular),
        StandardOption.SpecularPower => new(ref Material.Power),
        StandardOption.Opacity => new(ref Material.Diffuse.W),
        StandardOption.TextureName => new(ref Textures[0].Name),
        StandardOption.TextureWrapMode => new(ref Textures[0].WrapMode),
        StandardOption.TextureAddressU => new(ref Textures[0].AddressU),
        StandardOption.TextureAddressV => new(ref Textures[0].AddressV),
        _ => default,
    };

    protected void SetDisabledTexture()
    {
        SetStageTexture(0, Textures[0]);
        SetStageStates(0, MaterialStates.StageDisable);
        SetStageStates(1, MaterialStates.StageDisable);
    }
}
