namespace Liberty.Client.Common;

public static class RenderStateLists
{
    public static readonly RenderStateValue[] LitOpaque =
    {
        new() { State = (uint)global::Liberty.Graphics.RenderState.Lighting, Value = 1 },
        new() { State = (uint)global::Liberty.Graphics.RenderState.SpecularEnable, Value = 0 },
        new() { State = (uint)global::Liberty.Graphics.RenderState.AlphaBlendEnable, Value = 0 },
        new() { State = 0, Value = 0 },
    };

    public static readonly RenderStateValue[] LitTranslucent =
    {
        new() { State = (uint)global::Liberty.Graphics.RenderState.Lighting, Value = 1 },
        new() { State = (uint)global::Liberty.Graphics.RenderState.SpecularEnable, Value = 0 },
        new() { State = (uint)global::Liberty.Graphics.RenderState.AlphaBlendEnable, Value = 1 },
        new() { State = (uint)global::Liberty.Graphics.RenderState.SourceBlend, Value = global::Liberty.Graphics.D3D8Values.BlendSourceAlpha },
        new() { State = (uint)global::Liberty.Graphics.RenderState.DestinationBlend, Value = global::Liberty.Graphics.D3D8Values.BlendInverseSourceAlpha },
        new() { State = 0, Value = 0 },
    };

    public static readonly RenderStateValue[] UnlitOpaque =
    {
        new() { State = (uint)global::Liberty.Graphics.RenderState.Lighting, Value = 0 },
        new() { State = (uint)global::Liberty.Graphics.RenderState.SpecularEnable, Value = 0 },
        new() { State = (uint)global::Liberty.Graphics.RenderState.AlphaBlendEnable, Value = 0 },
        new() { State = 0, Value = 0 },
    };

    public static readonly RenderStateValue[] UnlitTranslucent =
    {
        new() { State = (uint)global::Liberty.Graphics.RenderState.Lighting, Value = 0 },
        new() { State = (uint)global::Liberty.Graphics.RenderState.SpecularEnable, Value = 0 },
        new() { State = (uint)global::Liberty.Graphics.RenderState.AlphaBlendEnable, Value = 1 },
        new() { State = (uint)global::Liberty.Graphics.RenderState.SourceBlend, Value = global::Liberty.Graphics.D3D8Values.BlendSourceAlpha },
        new() { State = (uint)global::Liberty.Graphics.RenderState.DestinationBlend, Value = global::Liberty.Graphics.D3D8Values.BlendInverseSourceAlpha },
        new() { State = 0, Value = 0 },
    };

    public static readonly RenderStateValue[] VertexColor =
    {
        new() { State = (uint)global::Liberty.Graphics.RenderState.ColorVertex, Value = 1 },
        new() { State = (uint)global::Liberty.Graphics.RenderState.DiffuseMaterialSource, Value = global::Liberty.Graphics.D3D8Values.MaterialSourceDiffuse },
        new() { State = 0, Value = 0 },
    };

    public static readonly RenderStateValue[] NoVertexColor =
    {
        new() { State = (uint)global::Liberty.Graphics.RenderState.ColorVertex, Value = 0 },
        new() { State = 0, Value = 0 },
    };

    public static readonly RenderStateValue[] FlatBlend =
    {
        new() { State = (uint)global::Liberty.Graphics.RenderState.ZEnable, Value = 0 },
        new() { State = (uint)global::Liberty.Graphics.RenderState.ZWriteEnable, Value = 0 },
        new() { State = (uint)global::Liberty.Graphics.RenderState.CullMode, Value = global::Liberty.Graphics.D3D8Values.CullNone },
        new() { State = (uint)global::Liberty.Graphics.RenderState.Lighting, Value = 0 },
        new() { State = (uint)global::Liberty.Graphics.RenderState.SourceBlend, Value = global::Liberty.Graphics.D3D8Values.BlendSourceAlpha },
        new() { State = (uint)global::Liberty.Graphics.RenderState.DestinationBlend, Value = global::Liberty.Graphics.D3D8Values.BlendInverseSourceAlpha },
        new() { State = (uint)global::Liberty.Graphics.RenderState.AlphaBlendEnable, Value = 1 },
        new() { State = 0, Value = 0 },
    };

    public static readonly RenderStateValue[] ModulateStage =
    {
        new() { State = (uint)global::Liberty.Graphics.StageState.ColorOperation, Value = (uint)global::Liberty.Graphics.TextureOperation.Modulate },
        new() { State = (uint)global::Liberty.Graphics.StageState.ColorArgument1, Value = global::Liberty.Graphics.D3D8Values.ArgumentTexture },
        new() { State = (uint)global::Liberty.Graphics.StageState.ColorArgument2, Value = global::Liberty.Graphics.D3D8Values.ArgumentDiffuse },
        new() { State = (uint)global::Liberty.Graphics.StageState.AlphaOperation, Value = (uint)global::Liberty.Graphics.TextureOperation.Modulate },
        new() { State = (uint)global::Liberty.Graphics.StageState.AlphaArgument1, Value = global::Liberty.Graphics.D3D8Values.ArgumentTexture },
        new() { State = (uint)global::Liberty.Graphics.StageState.AlphaArgument2, Value = global::Liberty.Graphics.D3D8Values.ArgumentDiffuse },
        new() { State = 0, Value = 0 },
    };

    public static readonly RenderStateValue[] Modulate2xStage =
    {
        new() { State = (uint)global::Liberty.Graphics.StageState.ColorOperation, Value = (uint)global::Liberty.Graphics.TextureOperation.Modulate2X },
        new() { State = (uint)global::Liberty.Graphics.StageState.ColorArgument1, Value = global::Liberty.Graphics.D3D8Values.ArgumentTexture },
        new() { State = (uint)global::Liberty.Graphics.StageState.ColorArgument2, Value = global::Liberty.Graphics.D3D8Values.ArgumentCurrent },
        new() { State = (uint)global::Liberty.Graphics.StageState.AlphaOperation, Value = (uint)global::Liberty.Graphics.TextureOperation.Modulate },
        new() { State = (uint)global::Liberty.Graphics.StageState.AlphaArgument1, Value = global::Liberty.Graphics.D3D8Values.ArgumentTexture },
        new() { State = (uint)global::Liberty.Graphics.StageState.AlphaArgument2, Value = global::Liberty.Graphics.D3D8Values.ArgumentCurrent },
        new() { State = 0, Value = 0 },
    };

    public static readonly RenderStateValue[] DisabledStage =
    {
        new() { State = (uint)global::Liberty.Graphics.StageState.ColorOperation, Value = (uint)global::Liberty.Graphics.TextureOperation.Disable },
        new() { State = (uint)global::Liberty.Graphics.StageState.ColorArgument1, Value = global::Liberty.Graphics.D3D8Values.ArgumentTexture },
        new() { State = (uint)global::Liberty.Graphics.StageState.ColorArgument2, Value = global::Liberty.Graphics.D3D8Values.ArgumentCurrent },
        new() { State = (uint)global::Liberty.Graphics.StageState.AlphaOperation, Value = (uint)global::Liberty.Graphics.TextureOperation.Disable },
        new() { State = (uint)global::Liberty.Graphics.StageState.AlphaArgument1, Value = global::Liberty.Graphics.D3D8Values.ArgumentTexture },
        new() { State = (uint)global::Liberty.Graphics.StageState.AlphaArgument2, Value = global::Liberty.Graphics.D3D8Values.ArgumentCurrent },
        new() { State = 0, Value = 0 },
    };

    public static void Apply(global::Liberty.Graphics.RenderPipeline? pipeline, RenderStateValue[] states)
    {
        for (int stateIndex = 0; states[stateIndex].State != 0; stateIndex++)
        {
            pipeline.SetRenderState((global::Liberty.Graphics.RenderState)states[stateIndex].State, states[stateIndex].Value);
        }
    }

    public static void ApplyToStage(global::Liberty.Graphics.RenderPipeline? pipeline, uint stage, RenderStateValue[] states)
    {
        for (int stateIndex = 0; states[stateIndex].State != 0; stateIndex++)
        {
            pipeline.SetStageState(stage, (global::Liberty.Graphics.StageState)states[stateIndex].State, states[stateIndex].Value);
        }
    }
}
