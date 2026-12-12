namespace Liberty.Client.Common;

public class ScopedRenderState : global::System.IDisposable
{
    public ScopedRenderState(global::Liberty.Graphics.RenderPipeline? pipeline, global::Liberty.Graphics.RenderState state, uint value)
    {
        this.Pipeline = pipeline;
        this.State = state;
        pipeline.GetRenderState(state, out OldValue);
        pipeline.SetRenderState(state, value);
    }

    protected virtual void Destruct()
    {
        Pipeline.SetRenderState(State, OldValue);
    }

    public void Delete() => Destruct();

    public void Dispose() => Delete();

    public global::Liberty.Graphics.RenderPipeline? Pipeline;
    public global::Liberty.Graphics.RenderState State;
    public uint OldValue;
}
