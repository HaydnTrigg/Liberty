namespace Liberty.Client.Common;

public static class RenderStateLists
{
    public static readonly RenderStateValue[] LitOpaque =
    {
        new() { State = global::Liberty.Graphics.RenderState.Lighting, Value = true },
        new() { State = global::Liberty.Graphics.RenderState.SpecularEnable, Value = false },
        new() { State = global::Liberty.Graphics.RenderState.AlphaBlendEnable, Value = false },
        new() { State = 0 },
    };

    public static readonly RenderStateValue[] LitTranslucent =
    {
        new() { State = global::Liberty.Graphics.RenderState.Lighting, Value = true },
        new() { State = global::Liberty.Graphics.RenderState.SpecularEnable, Value = false },
        new() { State = global::Liberty.Graphics.RenderState.AlphaBlendEnable, Value = true },
        new() { State = global::Liberty.Graphics.RenderState.SourceBlend, Value = global::Liberty.Graphics.BlendFactor.SourceAlpha },
        new() { State = global::Liberty.Graphics.RenderState.DestinationBlend, Value = global::Liberty.Graphics.BlendFactor.InverseSourceAlpha },
        new() { State = 0 },
    };

    public static readonly RenderStateValue[] UnlitOpaque =
    {
        new() { State = global::Liberty.Graphics.RenderState.Lighting, Value = false },
        new() { State = global::Liberty.Graphics.RenderState.SpecularEnable, Value = false },
        new() { State = global::Liberty.Graphics.RenderState.AlphaBlendEnable, Value = false },
        new() { State = 0 },
    };

    public static readonly RenderStateValue[] UnlitTranslucent =
    {
        new() { State = global::Liberty.Graphics.RenderState.Lighting, Value = false },
        new() { State = global::Liberty.Graphics.RenderState.SpecularEnable, Value = false },
        new() { State = global::Liberty.Graphics.RenderState.AlphaBlendEnable, Value = true },
        new() { State = global::Liberty.Graphics.RenderState.SourceBlend, Value = global::Liberty.Graphics.BlendFactor.SourceAlpha },
        new() { State = global::Liberty.Graphics.RenderState.DestinationBlend, Value = global::Liberty.Graphics.BlendFactor.InverseSourceAlpha },
        new() { State = 0 },
    };

    public static readonly RenderStateValue[] VertexColor =
    {
        new() { State = global::Liberty.Graphics.RenderState.ColorVertex, Value = true },
        new() { State = global::Liberty.Graphics.RenderState.DiffuseMaterialSource, Value = global::Liberty.Graphics.MaterialColorSource.Diffuse },
        new() { State = 0 },
    };

    public static readonly RenderStateValue[] NoVertexColor =
    {
        new() { State = global::Liberty.Graphics.RenderState.ColorVertex, Value = false },
        new() { State = 0 },
    };

    public static readonly RenderStateValue[] FlatBlend =
    {
        new() { State = global::Liberty.Graphics.RenderState.ZEnable, Value = false },
        new() { State = global::Liberty.Graphics.RenderState.ZWriteEnable, Value = false },
        new() { State = global::Liberty.Graphics.RenderState.CullMode, Value = global::Liberty.Graphics.CullMode.None },
        new() { State = global::Liberty.Graphics.RenderState.Lighting, Value = false },
        new() { State = global::Liberty.Graphics.RenderState.SourceBlend, Value = global::Liberty.Graphics.BlendFactor.SourceAlpha },
        new() { State = global::Liberty.Graphics.RenderState.DestinationBlend, Value = global::Liberty.Graphics.BlendFactor.InverseSourceAlpha },
        new() { State = global::Liberty.Graphics.RenderState.AlphaBlendEnable, Value = true },
        new() { State = 0 },
    };

    public static readonly StageStateValue[] ModulateStage =
    {
        new() { State = global::Liberty.Graphics.StageState.ColorOperation, Value = global::Liberty.Graphics.TextureOperation.Modulate },
        new() { State = global::Liberty.Graphics.StageState.ColorArgument1, Value = global::Liberty.Graphics.TextureArgument.Texture },
        new() { State = global::Liberty.Graphics.StageState.ColorArgument2, Value = global::Liberty.Graphics.TextureArgument.Diffuse },
        new() { State = global::Liberty.Graphics.StageState.AlphaOperation, Value = global::Liberty.Graphics.TextureOperation.Modulate },
        new() { State = global::Liberty.Graphics.StageState.AlphaArgument1, Value = global::Liberty.Graphics.TextureArgument.Texture },
        new() { State = global::Liberty.Graphics.StageState.AlphaArgument2, Value = global::Liberty.Graphics.TextureArgument.Diffuse },
        new() { State = 0 },
    };

    public static readonly StageStateValue[] Modulate2xStage =
    {
        new() { State = global::Liberty.Graphics.StageState.ColorOperation, Value = global::Liberty.Graphics.TextureOperation.Modulate2X },
        new() { State = global::Liberty.Graphics.StageState.ColorArgument1, Value = global::Liberty.Graphics.TextureArgument.Texture },
        new() { State = global::Liberty.Graphics.StageState.ColorArgument2, Value = global::Liberty.Graphics.TextureArgument.Current },
        new() { State = global::Liberty.Graphics.StageState.AlphaOperation, Value = global::Liberty.Graphics.TextureOperation.Modulate },
        new() { State = global::Liberty.Graphics.StageState.AlphaArgument1, Value = global::Liberty.Graphics.TextureArgument.Texture },
        new() { State = global::Liberty.Graphics.StageState.AlphaArgument2, Value = global::Liberty.Graphics.TextureArgument.Current },
        new() { State = 0 },
    };

    public static readonly StageStateValue[] DisabledStage =
    {
        new() { State = global::Liberty.Graphics.StageState.ColorOperation, Value = global::Liberty.Graphics.TextureOperation.Disable },
        new() { State = global::Liberty.Graphics.StageState.ColorArgument1, Value = global::Liberty.Graphics.TextureArgument.Texture },
        new() { State = global::Liberty.Graphics.StageState.ColorArgument2, Value = global::Liberty.Graphics.TextureArgument.Current },
        new() { State = global::Liberty.Graphics.StageState.AlphaOperation, Value = global::Liberty.Graphics.TextureOperation.Disable },
        new() { State = global::Liberty.Graphics.StageState.AlphaArgument1, Value = global::Liberty.Graphics.TextureArgument.Texture },
        new() { State = global::Liberty.Graphics.StageState.AlphaArgument2, Value = global::Liberty.Graphics.TextureArgument.Current },
        new() { State = 0 },
    };

    public static void Apply(global::Liberty.Graphics.RenderPipeline pipeline, RenderStateValue[] states)
    {
        for (int stateIndex = 0; states[stateIndex].State != 0; stateIndex++)
        {
            pipeline.SetRenderState(states[stateIndex].State, states[stateIndex].Value);
        }
    }

    public static void ApplyToStage(global::Liberty.Graphics.RenderPipeline pipeline, uint stage, StageStateValue[] states)
    {
        for (int stateIndex = 0; states[stateIndex].State != 0; stateIndex++)
        {
            pipeline.SetStageState(stage, states[stateIndex].State, states[stateIndex].Value);
        }
    }
}
