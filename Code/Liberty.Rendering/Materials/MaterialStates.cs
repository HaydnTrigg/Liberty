using System;
using Liberty.Graphics;

namespace Liberty.Rendering.Materials;

internal static class MaterialStates
{
    public static bool ViewSpaceLights(RenderPipeline pipeline) =>
        pipeline.GetPipelineState(PipelineState.ViewSpaceLights, out uint value) != GraphicsResult.Ok || value != 0;

    public static readonly (StageState State, StateValue Value)[] StageModulate =
    [
        (StageState.ColorOperation, TextureOperation.Modulate),
        (StageState.ColorArgument1, TextureArgument.Texture),
        (StageState.ColorArgument2, TextureArgument.Diffuse),
        (StageState.AlphaOperation, TextureOperation.Modulate),
        (StageState.AlphaArgument1, TextureArgument.Texture),
        (StageState.AlphaArgument2, TextureArgument.Diffuse),
    ];

    public static readonly (StageState State, StateValue Value)[] StageSelectTexture =
    [
        (StageState.ColorOperation, TextureOperation.SelectArgument1),
        (StageState.ColorArgument1, TextureArgument.Texture),
        (StageState.ColorArgument2, TextureArgument.Diffuse),
        (StageState.AlphaOperation, TextureOperation.SelectArgument1),
        (StageState.AlphaArgument1, TextureArgument.Texture),
        (StageState.AlphaArgument2, TextureArgument.Diffuse),
    ];

    public static readonly (StageState State, StateValue Value)[] StageDetail =
    [
        (StageState.ColorOperation, TextureOperation.Modulate2X),
        (StageState.ColorArgument1, TextureArgument.Texture),
        (StageState.ColorArgument2, TextureArgument.Current),
        (StageState.AlphaOperation, TextureOperation.Modulate),
        (StageState.AlphaArgument1, TextureArgument.Texture),
        (StageState.AlphaArgument2, TextureArgument.Current),
    ];

    public static readonly (StageState State, StateValue Value)[] StageDisable =
    [
        (StageState.ColorOperation, TextureOperation.Disable),
        (StageState.ColorArgument1, TextureArgument.Texture),
        (StageState.ColorArgument2, TextureArgument.Current),
        (StageState.AlphaOperation, TextureOperation.Disable),
        (StageState.AlphaArgument1, TextureArgument.Texture),
        (StageState.AlphaArgument2, TextureArgument.Current),
    ];

    public static readonly (StageState State, StateValue Value)[] StageModulateCurrent =
    [
        (StageState.ColorOperation, TextureOperation.Modulate),
        (StageState.ColorArgument1, TextureArgument.Texture),
        (StageState.ColorArgument2, TextureArgument.Current),
        (StageState.AlphaOperation, TextureOperation.Modulate),
        (StageState.AlphaArgument1, TextureArgument.Texture),
        (StageState.AlphaArgument2, TextureArgument.Current),
    ];

    public static readonly (RenderState State, StateValue Value)[] RenderOpaque =
    [
        (RenderState.Lighting, true),
        (RenderState.SpecularEnable, false),
        (RenderState.AlphaBlendEnable, false),
    ];

    public static readonly (RenderState State, StateValue Value)[] RenderAlphaBlend =
    [
        (RenderState.Lighting, true),
        (RenderState.SpecularEnable, false),
        (RenderState.AlphaBlendEnable, true),
        (RenderState.SourceBlend, BlendFactor.SourceAlpha),
        (RenderState.DestinationBlend, BlendFactor.InverseSourceAlpha),
    ];

    public static readonly (RenderState State, StateValue Value)[] RenderUnlitOpaque =
    [
        (RenderState.Lighting, false),
        (RenderState.SpecularEnable, false),
        (RenderState.AlphaBlendEnable, false),
    ];

    public static readonly (RenderState State, StateValue Value)[] RenderUnlitAlphaBlend =
    [
        (RenderState.Lighting, false),
        (RenderState.SpecularEnable, false),
        (RenderState.AlphaBlendEnable, true),
        (RenderState.SourceBlend, BlendFactor.SourceAlpha),
        (RenderState.DestinationBlend, BlendFactor.InverseSourceAlpha),
    ];

    public static readonly (RenderState State, StateValue Value)[] RenderNoColorVertex =
    [
        (RenderState.ColorVertex, false),
    ];

    public static void SetRenderStates(RenderPipeline pipeline, ReadOnlySpan<(RenderState State, StateValue Value)> states)
    {
        foreach ((RenderState state, StateValue value) in states)
        {
            pipeline.SetRenderState(state, value);
        }
    }

    public static void SetStageStates(RenderPipeline pipeline, uint stage, ReadOnlySpan<(StageState State, StateValue Value)> states)
    {
        foreach ((StageState state, StateValue value) in states)
        {
            pipeline.SetStageState(stage, state, value);
        }
    }
}
