using System;
using Liberty.Graphics;

namespace Liberty.Client.Common;

public struct ScopedTextureClamp : IDisposable
{
    public void Dispose() => Destruct();

    public ScopedTextureClamp()
    {
        RenderHost.Pipeline.Stage(0).AddressU = TextureAddress.Clamp;
        RenderHost.Pipeline.Stage(0).AddressV = TextureAddress.Clamp;
    }

    public void Destruct()
    {
        RenderHost.Pipeline.Stage(0).AddressU = TextureAddress.Wrap;
        RenderHost.Pipeline.Stage(0).AddressV = TextureAddress.Wrap;
    }
}
