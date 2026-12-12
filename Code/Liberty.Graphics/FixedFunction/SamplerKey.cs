namespace Liberty.Graphics.FixedFunction;

internal readonly record struct SamplerKey(uint MinFilter, uint MagFilter, uint MipFilter, uint AddressU, uint AddressV, uint AddressW,
    uint BorderColor, uint MaxMipLevel, uint LodBias, uint MaxAnisotropy);
