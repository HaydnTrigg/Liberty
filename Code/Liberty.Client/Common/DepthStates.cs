namespace Liberty.Client.Common;

public struct DepthStates : global::System.IDisposable
{
    public DepthStates()
    {
    }

    public DepthStates(bool depthTest)
    {
        RenderHost.Pipeline.GetRenderState(global::Liberty.Graphics.RenderState.ZFunction, out PreviousFunction);
        RenderHost.Pipeline.GetRenderState(global::Liberty.Graphics.RenderState.ZWriteEnable, out PreviousWrite);
        if (depthTest)
        {
            RenderHost.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.ZFunction, global::Liberty.Graphics.D3D8Values.CompareLessEqual);
            RenderHost.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.ZWriteEnable, 0u);
        }
        else
        {
            RenderHost.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.ZFunction, global::Liberty.Graphics.D3D8Values.CompareAlways);
            RenderHost.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.ZWriteEnable, 1u);
        }
    }

    public void Destruct()
    {
        RenderHost.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.ZFunction, PreviousFunction);
        RenderHost.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.ZWriteEnable, PreviousWrite);
    }

    public void Dispose() => Destruct();

    public uint PreviousFunction = 0;
    public uint PreviousWrite = 0;
}
