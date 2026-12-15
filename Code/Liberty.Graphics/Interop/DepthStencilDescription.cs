using System.Runtime.InteropServices;

namespace Liberty.Graphics.Interop;

[StructLayout(LayoutKind.Sequential)]
public struct DepthStencilDescription
{
    public int DepthEnable;
    public uint DepthWriteMask;
    public CompareFunction DepthFunction;
    public int StencilEnable;
    public byte StencilReadMask;
    public byte StencilWriteMask;
    public DepthStencilOperationDescription FrontFace;
    public DepthStencilOperationDescription BackFace;
}
