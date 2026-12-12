namespace Liberty.Graphics;

public enum StageState : uint
{
    ColorOperation = 1,
    ColorArgument1 = 2,
    ColorArgument2 = 3,
    AlphaOperation = 4,
    AlphaArgument1 = 5,
    AlphaArgument2 = 6,
    TextureCoordinateIndex = 11,
    AddressU = 13,
    AddressV = 14,
    BorderColor = 15,
    MagnificationFilter = 16,
    MinificationFilter = 17,
    MipFilter = 18,
    MipMapLodBias = 19,
    MaxMipLevel = 20,
    MaxAnisotropy = 21,
    TextureTransformFlags = 24,
    AddressW = 25,
    ColorArgument0 = 26,
    AlphaArgument0 = 27,
    ResultArgument = 28,
}
