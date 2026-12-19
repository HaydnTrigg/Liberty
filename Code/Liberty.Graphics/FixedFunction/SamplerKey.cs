namespace Liberty.Graphics.FixedFunction;

internal readonly record struct SamplerKey(TextureFilter MinFilter, TextureFilter MagFilter, TextureFilter MipFilter, TextureAddress AddressU,
    TextureAddress AddressV, TextureAddress AddressW,
    uint BorderColor, uint MaxMipLevel, float LodBias, uint MaxAnisotropy);
