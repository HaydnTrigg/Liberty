using System;

namespace Liberty.Graphics.Interop;

[Flags]
public enum BindFlags : uint
{
    VertexBuffer = 0x1,
    IndexBuffer = 0x2,
    ConstantBuffer = 0x4,
    ShaderResource = 0x8,
    RenderTarget = 0x20,
    DepthStencil = 0x40,
}
