using System.Runtime.InteropServices;

namespace Liberty.Graphics.Interop;

[StructLayout(LayoutKind.Sequential)]
public struct DepthStencilOperationDescription
{
    public StencilOperation StencilFailOperation;
    public StencilOperation StencilDepthFailOperation;
    public StencilOperation StencilPassOperation;
    public CompareFunction StencilFunction;
}
