namespace Liberty.Client.Common;

public struct ScopedTextureClamp : global::System.IDisposable
{
    public void Dispose() => Destruct();

    public ScopedTextureClamp()
    {
        RenderHost.Pipeline.SetTextureAddressU(0, global::Liberty.Graphics.TextureAddress.Clamp);
        RenderHost.Pipeline.SetTextureAddressV(0, global::Liberty.Graphics.TextureAddress.Clamp);
    }

    public void Destruct()
    {
        RenderHost.Pipeline.SetTextureAddressU(0, global::Liberty.Graphics.TextureAddress.Wrap);
        RenderHost.Pipeline.SetTextureAddressV(0, global::Liberty.Graphics.TextureAddress.Wrap);
    }
}
