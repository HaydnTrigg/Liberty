using Liberty.Graphics;

namespace Liberty.Rendering.Materials;

internal readonly ref struct ScopedRenderState
{
    private readonly RenderPipeline _pipeline;
    private readonly RenderState _state;
    private readonly uint _oldValue;

    public ScopedRenderState(RenderPipeline pipeline, RenderState state, uint value)
    {
        _pipeline = pipeline;
        _state = state;
        pipeline.GetRenderState(state, out _oldValue);
        pipeline.SetRenderState(state, value);
    }

    public void Dispose() => _pipeline.SetRenderState(_state, _oldValue);
}
