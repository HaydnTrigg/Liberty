using System.Runtime.InteropServices;

namespace Liberty.Graphics.Interop;

[StructLayout(LayoutKind.Sequential)]
public struct DepthStencilOperationDescription
{
    public uint StencilFailOperation;
    public uint StencilDepthFailOperation;
    public uint StencilPassOperation;
    public uint StencilFunction;
}
