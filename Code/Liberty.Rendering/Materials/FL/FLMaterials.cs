using System;

namespace Liberty.Rendering.Materials.FL;

internal static class GroupMaterial
{
    public static bool IsBatched(IMaterial material) => material is BatchedMaterial;

    public static void Apply(MaterialContext context)
    {
        if (context.Material is BatchedMaterial batched)
        {
            batched.SuperApply(context);
        }
        else
        {
            context.Material!.Apply(context);
        }
    }

    public static bool Unapply(MaterialContext context) =>
        context.Material is BatchedMaterial batched ? batched.SuperUnapply(context) : context.Material!.Unapply(context);

    public static bool Render(MaterialContext context, uint primitiveType, int startVertex, int vertexCount, int startIndex, int indexCount, MaterialRenderFlags flags) =>
        context.Material is BatchedMaterial batched
            ? batched.SuperRender(context, primitiveType, startVertex, vertexCount, startIndex, indexCount, flags)
            : context.Material!.Render(context, primitiveType, startVertex, vertexCount, startIndex, indexCount, flags);
}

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

    private static readonly MaterialOption[] OptionTable = StandardOptions(MaterialOptionType.Float3);

    protected override MaterialOption[] Options => OptionTable;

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
        StandardOption.AmbientColor => new(ref material.Ambient),
        StandardOption.DiffuseColor => new(ref material.Diffuse),
        StandardOption.EmissiveColor => new(ref material.Emissive),
        StandardOption.SpecularColor => new(ref material.Specular),
        StandardOption.SpecularPower => new(ref material.Power),
        StandardOption.Opacity => new(ref material.Diffuse.W),
        StandardOption.TextureName => new(ref textures[0].Name),
        StandardOption.TextureWrapMode => new(ref textures[0].WrapMode),
        StandardOption.TextureAddressU => new(ref textures[0].AddressU),
        StandardOption.TextureAddressV => new(ref textures[0].AddressV),
        _ => default,
    };

    protected void SetDisabledTexture()
    {
        SetStageTexture(0, textures[0]);
        SetStageStates(0, MaterialStates.StageDisable);
        SetStageStates(1, MaterialStates.StageDisable);
    }
}

internal static class RootValue
{
    public static bool TryGetFloat(MaterialServices services, nint instance, out float value)
    {
        value = 0;
        if (services.Instances?.TryGetRootValue(instance, out Appearance.AppearanceValue root) != true)
        {
            return false;
        }
        value = BitConverter.UInt32BitsToSingle((uint)root.Bits);
        return true;
    }
}
