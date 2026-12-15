using System.Runtime.InteropServices;

namespace Liberty.Graphics.Interop;

[StructLayout(LayoutKind.Sequential)]
public struct RenderTargetBlendDescription
{
    public int BlendEnable;
    public BlendFactor SourceBlend;
    public BlendFactor DestinationBlend;
    public BlendOperation BlendOperation;
    public BlendFactor SourceBlendAlpha;
    public BlendFactor DestinationBlendAlpha;
    public BlendOperation BlendOperationAlpha;
    public byte RenderTargetWriteMask;
}
