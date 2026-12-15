namespace Liberty.Graphics;

public readonly ref struct ScopedRenderState
{
    private readonly RenderPipeline _pipeline;
    private readonly RenderState _state;
    private readonly StateValue _oldValue;

    private ScopedRenderState(RenderPipeline pipeline, RenderState state, StateValue value)
    {
        _pipeline = pipeline;
        _state = state;
        pipeline.GetRenderState(state, out _oldValue);
        pipeline.SetRenderState(state, value);
    }

    public static ScopedRenderState SetAlphaBlendEnable(RenderPipeline pipeline, bool enable) => new(pipeline, RenderState.AlphaBlendEnable, enable);

    public static ScopedRenderState SetAlphaFunction(RenderPipeline pipeline, CompareFunction function) => new(pipeline, RenderState.AlphaFunction, function);

    public static ScopedRenderState SetAlphaReference(RenderPipeline pipeline, uint reference) => new(pipeline, RenderState.AlphaReference, new StateValue(reference));

    public static ScopedRenderState SetAlphaTestEnable(RenderPipeline pipeline, bool enable) => new(pipeline, RenderState.AlphaTestEnable, enable);

    public static ScopedRenderState SetAmbient(RenderPipeline pipeline, uint color) => new(pipeline, RenderState.Ambient, new StateValue(color));

    public static ScopedRenderState SetClipping(RenderPipeline pipeline, bool enable) => new(pipeline, RenderState.Clipping, enable);

    public static ScopedRenderState SetCullMode(RenderPipeline pipeline, CullMode mode) => new(pipeline, RenderState.CullMode, mode);

    public static ScopedRenderState SetDestinationBlend(RenderPipeline pipeline, BlendFactor factor) => new(pipeline, RenderState.DestinationBlend, factor);

    public static ScopedRenderState SetDitherEnable(RenderPipeline pipeline, bool enable) => new(pipeline, RenderState.DitherEnable, enable);

    public static ScopedRenderState SetLighting(RenderPipeline pipeline, bool enable) => new(pipeline, RenderState.Lighting, enable);

    public static ScopedRenderState SetSourceBlend(RenderPipeline pipeline, BlendFactor factor) => new(pipeline, RenderState.SourceBlend, factor);

    public static ScopedRenderState SetZBias(RenderPipeline pipeline, uint bias) => new(pipeline, RenderState.ZBias, new StateValue(bias));

    public static ScopedRenderState SetZEnable(RenderPipeline pipeline, bool enable) => new(pipeline, RenderState.ZEnable, enable);

    public static ScopedRenderState SetZFunction(RenderPipeline pipeline, CompareFunction function) => new(pipeline, RenderState.ZFunction, function);

    public static ScopedRenderState SetZWriteEnable(RenderPipeline pipeline, bool enable) => new(pipeline, RenderState.ZWriteEnable, enable);

    public void Dispose() => _pipeline.SetRenderState(_state, _oldValue);
}
