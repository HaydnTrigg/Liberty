using Liberty.Graphics;

namespace Liberty.Rendering.Materials.FL;

public sealed class GlassMaterial : StandardMaterial
{
    public const string Type = "GlassMaterial";

    public const float MinimumOpacity = 0.8f;

    public override string TypeName => Type;

    public override MaterialFlags Flags => MaterialFlags.OpacityPass;

    public override bool Apply(MaterialContext? context)
    {
        if (material.Diffuse.W < MinimumOpacity)
        {
            material.Diffuse.W = MinimumOpacity;
            material.Ambient.W = MinimumOpacity;
        }
        base.Apply(context);
        SetStageTexture(0, textures[0]);
        SetStageStates(0, MaterialStates.StageModulate);
        SetStageStates(1, MaterialStates.StageDisable);
        SetRenderStates(MaterialStates.RenderOpaque);
        return true;
    }

    public override bool Render(MaterialContext context, uint primitiveType, int startVertex, int vertexCount, int startIndex, int indexCount, MaterialRenderFlags flags)
    {
        pipeline.SetRenderState(RenderState.CullMode, D3D8Values.CullCounterClockwise);
        GraphicsResult result = Draw(context, primitiveType, startVertex, vertexCount, startIndex, indexCount, flags);
        pipeline.SetRenderState(RenderState.CullMode, D3D8Values.CullClockwise);
        if (result >= GraphicsResult.Ok)
        {
            SetRenderStates(MaterialStates.RenderAlphaBlend);
            result = Draw(context, primitiveType, startVertex, vertexCount, startIndex, indexCount, flags);
        }
        return result >= GraphicsResult.Ok;
    }
}
