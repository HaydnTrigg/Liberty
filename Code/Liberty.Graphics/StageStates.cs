namespace Liberty.Graphics;

public record struct StageStates
{
    public TextureOperation ColorOperation;
    public TextureArgument ColorArgument1;
    public TextureArgument ColorArgument2;
    public TextureOperation AlphaOperation;
    public TextureArgument AlphaArgument1;
    public TextureArgument AlphaArgument2;
    public uint TextureCoordinateIndex;
    public TextureAddress AddressU;
    public TextureAddress AddressV;
    public uint BorderColor;
    public TextureFilter MagnificationFilter;
    public TextureFilter MinificationFilter;
    public TextureFilter MipFilter;
    public float MipMapLodBias;
    public uint MaxMipLevel;
    public uint MaxAnisotropy;
    public TextureTransformFlags TextureTransformFlags;
    public TextureAddress AddressW;
    public TextureArgument ColorArgument0;
    public TextureArgument AlphaArgument0;
    public TextureArgument ResultArgument;

    public static StageStates Default(uint stage) => new()
    {
        ColorOperation = stage == 0 ? TextureOperation.Modulate : TextureOperation.Disable,
        ColorArgument1 = TextureArgument.Texture,
        ColorArgument2 = TextureArgument.Current,
        AlphaOperation = stage == 0 ? TextureOperation.SelectArgument1 : TextureOperation.Disable,
        AlphaArgument1 = TextureArgument.Texture,
        AlphaArgument2 = TextureArgument.Current,
        AddressU = TextureAddress.Wrap,
        AddressV = TextureAddress.Wrap,
        MagnificationFilter = TextureFilter.Linear,
        MinificationFilter = TextureFilter.Linear,
        MipFilter = TextureFilter.Point,
        MaxAnisotropy = 1,
        TextureTransformFlags = TextureTransformFlags.Disable,
        AddressW = TextureAddress.Wrap,
        ColorArgument0 = TextureArgument.Current,
        AlphaArgument0 = TextureArgument.Current,
        ResultArgument = TextureArgument.Current,
    };
}
