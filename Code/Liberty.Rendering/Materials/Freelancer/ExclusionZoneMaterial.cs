using System.Numerics;
using Liberty.Files;
using Liberty.Graphics;

namespace Liberty.Rendering.Materials.Freelancer;

public sealed class ExclusionZoneMaterial : StandardMaterial
{
    public override string TypeName => "ExclusionZoneMaterial";

    public override bool AppliesPerPrimitive => true;

    public override bool Apply(MaterialContext? context)
    {
        SetStageTexture(0, Textures[0]);
        SetStageStates(0, MaterialStates.StageModulate);
        SetStageStates(1, MaterialStates.StageDisable);
        SetRenderStates(MaterialStates.RenderAlphaBlend);
        return true;
    }

    public override bool Render(MaterialContext context, PrimitiveType primitiveType, int startVertex, int vertexCount, int startIndex, int indexCount, DrawOptions options)
    {
        using ScopedRenderState ambient = ScopedRenderState.SetAmbient(Pipeline, 0xFFFFFFFF);
        if (Services.Instances?.TryGetAppearanceColor(context.Instance, out AppearanceColor color) == true)
        {
            Material.Diffuse.W = color.Opacity;
            Material.Ambient = new Vector4(color.Color.X, color.Color.Y, color.Color.Z, Material.Ambient.W);
        }
        Pipeline.SetMaterial(Material);
        Draw(context, primitiveType, startVertex, vertexCount, startIndex, indexCount, options);
        return true;
    }
}
