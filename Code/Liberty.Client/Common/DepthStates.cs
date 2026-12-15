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
            RenderHost.Pipeline.SetZFunction(global::Liberty.Graphics.CompareFunction.LessEqual);
            RenderHost.Pipeline.SetZWriteEnable(false);
        }
        else
        {
            RenderHost.Pipeline.SetZFunction(global::Liberty.Graphics.CompareFunction.Always);
            RenderHost.Pipeline.SetZWriteEnable(true);
        }
    }

    public void Destruct()
    {
        RenderHost.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.ZFunction, PreviousFunction);
        RenderHost.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.ZWriteEnable, PreviousWrite);
    }

    public void Dispose() => Destruct();

    public global::Liberty.Graphics.StateValue PreviousFunction;
    public global::Liberty.Graphics.StateValue PreviousWrite;
}
