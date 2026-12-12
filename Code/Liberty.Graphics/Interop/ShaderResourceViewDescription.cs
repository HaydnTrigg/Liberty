using System.Runtime.InteropServices;

namespace Liberty.Graphics.Interop;

[StructLayout(LayoutKind.Sequential)]
public struct ShaderResourceViewDescription
{
    public DxgiFormat Format;
    public uint ViewDimension;
    public uint MostDetailedMip;
    public uint MipLevels;
    private uint FirstArraySlice;
    private uint ArraySize;

    public const uint Texture2D = 4;

    public const uint TextureCube = 9;
}
