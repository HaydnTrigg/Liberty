using Liberty.Files;
using Liberty.Graphics;

namespace Liberty.Rendering.Materials.Freelancer;

public sealed class GlassMaterial : StandardMaterial
{
    public const string Type = "GlassMaterial";

    public const float MinimumOpacity = 0.8f;

    public override string TypeName => Type;

    public override bool IsTranslucent => false;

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

    public override bool Render(MaterialContext context, PrimitiveType primitiveType, int startVertex, int vertexCount, int startIndex, int indexCount, DrawOptions options)
    {
        Pipeline.SetCullMode(CullMode.CounterClockwise);
        GraphicsResult result = Draw(context, primitiveType, startVertex, vertexCount, startIndex, indexCount, options);
        Pipeline.SetCullMode(CullMode.Clockwise);
        if (result >= GraphicsResult.Ok)
        {
            SetRenderStates(MaterialStates.RenderAlphaBlend);
            result = Draw(context, primitiveType, startVertex, vertexCount, startIndex, indexCount, options);
        }
        return result >= GraphicsResult.Ok;
    }
}
