using System.Numerics;
using Liberty.Graphics;

namespace Liberty.Rendering.Materials.FL;

public sealed class ExclusionZoneMaterial : StandardMaterial
{
    public override string TypeName => "ExclusionZoneMaterial";

    public override MaterialFlags Flags => (alphaBlend ? MaterialFlags.Translucent : 0) | MaterialFlags.OpacityPass | MaterialFlags.ApplyPerPrimitive;

    public override bool Apply(MaterialContext? context)
    {
        SetStageTexture(0, textures[0]);
        SetStageStates(0, MaterialStates.StageModulate);
        SetStageStates(1, MaterialStates.StageDisable);
        SetRenderStates(MaterialStates.RenderAlphaBlend);
        return true;
    }

    public override bool Render(MaterialContext context, uint primitiveType, int startVertex, int vertexCount, int startIndex, int indexCount, MaterialRenderFlags flags)
    {
        using ScopedRenderState ambient = new(pipeline, RenderState.Ambient, 0xFFFFFFFF);
        if (services.Instances?.TryGetAppearanceColor(context.Instance, out AppearanceColor color) == true)
        {
            material.Diffuse.W = color.Opacity;
            material.Ambient = new Vector4(color.Color.X, color.Color.Y, color.Color.Z, material.Ambient.W);
        }
        pipeline.SetMaterial(material);
        Draw(context, primitiveType, startVertex, vertexCount, startIndex, indexCount, flags);
        return true;
    }
}
