using System.Runtime.InteropServices;

namespace Liberty.Graphics.Interop;

[StructLayout(LayoutKind.Sequential)]
public struct SamplerDescription
{
    public const uint FilterPoint = 0;

    public const uint FilterMipLinear = 0x1;

    public const uint FilterMagLinear = 0x4;

    public const uint FilterMinLinear = 0x10;

    public const uint FilterLinear = FilterMinLinear | FilterMagLinear | FilterMipLinear;

    public const uint FilterAnisotropic = 0x55;

    public uint Filter;
    public TextureAddress AddressU;
    public TextureAddress AddressV;
    public TextureAddress AddressW;
    public float MipLodBias;
    public uint MaxAnisotropy;
    public CompareFunction ComparisonFunction;
    public float BorderRed;
    public float BorderGreen;
    public float BorderBlue;
    public float BorderAlpha;
    public float MinLod;
    public float MaxLod;
}
