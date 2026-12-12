using System.Runtime.InteropServices;

namespace Liberty.Graphics.Interop;

[StructLayout(LayoutKind.Sequential)]
public struct RenderTargetBlendDescription
{
    public int BlendEnable;
    public uint SourceBlend;
    public uint DestinationBlend;
    public uint BlendOperation;
    public uint SourceBlendAlpha;
    public uint DestinationBlendAlpha;
    public uint BlendOperationAlpha;
    public byte RenderTargetWriteMask;
}
