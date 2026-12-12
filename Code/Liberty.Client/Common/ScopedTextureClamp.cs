namespace Liberty.Client.Common;

public struct ScopedTextureClamp : global::System.IDisposable
{
    public void Dispose() => Destruct();

    public ScopedTextureClamp()
    {
        RenderHost.Pipeline.SetStageState(0, global::Liberty.Graphics.StageState.AddressU, global::Liberty.Graphics.D3D8Values.AddressClamp);
        RenderHost.Pipeline.SetStageState(0, global::Liberty.Graphics.StageState.AddressV, global::Liberty.Graphics.D3D8Values.AddressClamp);
    }

    public void Destruct()
    {
        RenderHost.Pipeline.SetStageState(0, global::Liberty.Graphics.StageState.AddressU, global::Liberty.Graphics.D3D8Values.AddressWrap);
        RenderHost.Pipeline.SetStageState(0, global::Liberty.Graphics.StageState.AddressV, global::Liberty.Graphics.D3D8Values.AddressWrap);
    }
}
