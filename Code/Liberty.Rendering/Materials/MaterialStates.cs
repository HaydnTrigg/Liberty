using System;
using Liberty.Graphics;

namespace Liberty.Rendering.Materials;

internal static class MaterialStates
{
    public static bool ViewSpaceLights(RenderPipeline pipeline) =>
        pipeline.GetPipelineState(PipelineState.ViewSpaceLights, out uint value) != GraphicsResult.Ok || value != 0;

    public static readonly (StageState State, uint Value)[] StageModulate =
    [
        (StageState.ColorOperation, (uint)TextureOperation.Modulate),
        (StageState.ColorArgument1, D3D8Values.ArgumentTexture),
        (StageState.ColorArgument2, D3D8Values.ArgumentDiffuse),
        (StageState.AlphaOperation, (uint)TextureOperation.Modulate),
        (StageState.AlphaArgument1, D3D8Values.ArgumentTexture),
        (StageState.AlphaArgument2, D3D8Values.ArgumentDiffuse),
    ];

    public static readonly (StageState State, uint Value)[] StageSelectTexture =
    [
        (StageState.ColorOperation, (uint)TextureOperation.SelectArgument1),
        (StageState.ColorArgument1, D3D8Values.ArgumentTexture),
        (StageState.ColorArgument2, D3D8Values.ArgumentDiffuse),
        (StageState.AlphaOperation, (uint)TextureOperation.SelectArgument1),
        (StageState.AlphaArgument1, D3D8Values.ArgumentTexture),
        (StageState.AlphaArgument2, D3D8Values.ArgumentDiffuse),
    ];

    public static readonly (StageState State, uint Value)[] StageDetail =
    [
        (StageState.ColorOperation, (uint)TextureOperation.Modulate2X),
        (StageState.ColorArgument1, D3D8Values.ArgumentTexture),
        (StageState.ColorArgument2, D3D8Values.ArgumentCurrent),
        (StageState.AlphaOperation, (uint)TextureOperation.Modulate),
        (StageState.AlphaArgument1, D3D8Values.ArgumentTexture),
        (StageState.AlphaArgument2, D3D8Values.ArgumentCurrent),
    ];

    public static readonly (StageState State, uint Value)[] StageDisable =
    [
        (StageState.ColorOperation, (uint)TextureOperation.Disable),
        (StageState.ColorArgument1, D3D8Values.ArgumentTexture),
        (StageState.ColorArgument2, D3D8Values.ArgumentCurrent),
        (StageState.AlphaOperation, (uint)TextureOperation.Disable),
        (StageState.AlphaArgument1, D3D8Values.ArgumentTexture),
        (StageState.AlphaArgument2, D3D8Values.ArgumentCurrent),
    ];

    public static readonly (StageState State, uint Value)[] StageModulateCurrent =
    [
        (StageState.ColorOperation, (uint)TextureOperation.Modulate),
        (StageState.ColorArgument1, D3D8Values.ArgumentTexture),
        (StageState.ColorArgument2, D3D8Values.ArgumentCurrent),
        (StageState.AlphaOperation, (uint)TextureOperation.Modulate),
        (StageState.AlphaArgument1, D3D8Values.ArgumentTexture),
        (StageState.AlphaArgument2, D3D8Values.ArgumentCurrent),
    ];

    public static readonly (RenderState State, uint Value)[] RenderOpaque =
    [
        (RenderState.Lighting, 1),
        (RenderState.SpecularEnable, 0),
        (RenderState.AlphaBlendEnable, 0),
    ];

    public static readonly (RenderState State, uint Value)[] RenderAlphaBlend =
    [
        (RenderState.Lighting, 1),
        (RenderState.SpecularEnable, 0),
        (RenderState.AlphaBlendEnable, 1),
        (RenderState.SourceBlend, D3D8Values.BlendSourceAlpha),
        (RenderState.DestinationBlend, D3D8Values.BlendInverseSourceAlpha),
    ];

    public static readonly (RenderState State, uint Value)[] RenderUnlitOpaque =
    [
        (RenderState.Lighting, 0),
        (RenderState.SpecularEnable, 0),
        (RenderState.AlphaBlendEnable, 0),
    ];

    public static readonly (RenderState State, uint Value)[] RenderUnlitAlphaBlend =
    [
        (RenderState.Lighting, 0),
        (RenderState.SpecularEnable, 0),
        (RenderState.AlphaBlendEnable, 1),
        (RenderState.SourceBlend, D3D8Values.BlendSourceAlpha),
        (RenderState.DestinationBlend, D3D8Values.BlendInverseSourceAlpha),
    ];

    public static readonly (RenderState State, uint Value)[] RenderNoColorVertex =
    [
        (RenderState.ColorVertex, 0),
    ];

    public static void SetRenderStates(RenderPipeline pipeline, ReadOnlySpan<(RenderState State, uint Value)> states)
    {
        foreach ((RenderState state, uint value) in states)
        {
            pipeline.SetRenderState(state, value);
        }
    }

    public static void SetStageStates(RenderPipeline pipeline, uint stage, ReadOnlySpan<(StageState State, uint Value)> states)
    {
        foreach ((StageState state, uint value) in states)
        {
            pipeline.SetStageState(stage, state, value);
        }
    }
}

internal readonly ref struct ScopedRenderState
{
    private readonly RenderPipeline pipeline;
    private readonly RenderState state;
    private readonly uint oldValue;

    public ScopedRenderState(RenderPipeline pipeline, RenderState state, uint value)
    {
        this.pipeline = pipeline;
        this.state = state;
        pipeline.GetRenderState(state, out oldValue);
        pipeline.SetRenderState(state, value);
    }

    public void Dispose() => pipeline.SetRenderState(state, oldValue);
}

internal static class MaterialVertexFormat
{
    public static int SizeOfTexCoords(VertexFormat format)
    {
        int size = 0;
        int count = format.TextureSets();
        for (int set = 0; set < count; set++)
        {
            size += (((uint)format >> (16 + 2 * set)) & 3) switch
            {
                0 => 8,
                1 => 12,
                2 => 16,
                _ => 4,
            };
        }
        return size;
    }

    public static int SizeOf(VertexFormat format)
    {
        int size = 0;
        if ((format & VertexFormat.XyzB4) == VertexFormat.XyzB4)
        {
            size = 28;
        }
        else if ((format & VertexFormat.XyzRhw) == VertexFormat.XyzRhw)
        {
            size = 16;
        }
        else if ((format & VertexFormat.Xyz) == VertexFormat.Xyz)
        {
            size = 12;
        }
        if ((format & VertexFormat.Normal) != 0)
        {
            size += 12;
        }
        if ((format & VertexFormat.Diffuse) != 0)
        {
            size += 4;
        }
        if ((format & VertexFormat.Specular) != 0)
        {
            size += 4;
        }
        return size + SizeOfTexCoords(format);
    }

    public static int ColorOffset(VertexFormat format) => SizeOf(format & (VertexFormat.PositionMask | VertexFormat.Normal));

    public static int TexCoordOffset(VertexFormat format) =>
        SizeOf(format & (VertexFormat.PositionMask | VertexFormat.Normal | VertexFormat.Diffuse | VertexFormat.Specular));
}
