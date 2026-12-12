using System.Runtime.InteropServices;

namespace Liberty.Graphics.Interop;

[StructLayout(LayoutKind.Sequential)]
public struct Texture2DDescription
{
    public uint Width;
    public uint Height;
    public uint MipLevels;
    public uint ArraySize;
    public DxgiFormat Format;
    public SampleDescription SampleDesc;
    public Usage Usage;
    public BindFlags BindFlags;
    public CpuAccessFlags CpuAccessFlags;
    public uint MiscFlags;

    public const uint MiscTextureCube = 0x4;
}
