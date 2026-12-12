using Liberty.Graphics;

namespace Liberty.Rendering.Materials.Freelancer;

public sealed class GlassMaterial : StandardMaterial
{
    public const string Type = "GlassMaterial";

    public const float MinimumOpacity = 0.8f;

    public override string TypeName => Type;

    public override MaterialFlags Flags => MaterialFlags.OpacityPass;

    public override bool Apply(MaterialContext? context)
    {
        if (Material.Diffuse.W < MinimumOpacity)
        {
            Material.Diffuse.W = MinimumOpacity;
            Material.Ambient.W = MinimumOpacity;
        }
        base.Apply(context);
        SetStageTexture(0, Textures[0]);
        SetStageStates(0, MaterialStates.StageModulate);
        SetStageStates(1, MaterialStates.StageDisable);
        SetRenderStates(MaterialStates.RenderOpaque);
        return true;
    }

    public override bool Render(MaterialContext context, uint primitiveType, int startVertex, int vertexCount, int startIndex, int indexCount, MaterialRenderFlags flags)
    {
        Pipeline.SetRenderState(RenderState.CullMode, D3D8Values.CullCounterClockwise);
        GraphicsResult result = Draw(context, primitiveType, startVertex, vertexCount, startIndex, indexCount, flags);
        Pipeline.SetRenderState(RenderState.CullMode, D3D8Values.CullClockwise);
        if (result >= GraphicsResult.Ok)
        {
            SetRenderStates(MaterialStates.RenderAlphaBlend);
            result = Draw(context, primitiveType, startVertex, vertexCount, startIndex, indexCount, flags);
        }
        return result >= GraphicsResult.Ok;
    }
}
