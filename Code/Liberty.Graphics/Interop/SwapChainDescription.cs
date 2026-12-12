using System.Runtime.InteropServices;

namespace Liberty.Graphics.Interop;

[StructLayout(LayoutKind.Sequential)]
public struct SwapChainDescription
{
    public uint Width;
    public uint Height;
    public DxgiFormat Format;
    public int Stereo;
    public SampleDescription SampleDesc;
    public uint BufferUsage;
    public uint BufferCount;
    public uint Scaling;
    public uint SwapEffect;
    public uint AlphaMode;
    public uint Flags;

    public const uint UsageRenderTargetOutput = 0x20;

    public const uint ScalingNone = 1;

    public const uint SwapEffectFlipDiscard = 4;
}
