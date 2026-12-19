using System.Numerics;
using Liberty.Graphics;
using Liberty.Platform;

namespace Liberty.Rendering.Materials.Freelancer;

public sealed class ExclusionZoneMaterial : StandardMaterial
{
    public override string TypeName => "ExclusionZoneMaterial";

    public override bool AppliesPerPrimitive => true;

    public override void Apply(MaterialContext? context)
    {
        SetStageTexture(0, Textures[0]);
        MaterialStates.Modulate(ref Pipeline.Stage(0));
        MaterialStates.Disable(ref Pipeline.Stage(1));
        MaterialStates.Lit(ref Pipeline.States, true);
    }

    public override void Render(MaterialContext context, PrimitiveType primitiveType, int startVertex, int vertexCount, int startIndex, int indexCount, DrawOptions options)
    {
        using ScopedState<uint> ambient = new(ref Pipeline.States.Ambient, 0xFFFFFFFF);
        if (Services.Instances?.TryGetAppearanceColor(context.Instance, out AppearanceColor color) == true)
        {
            Material.Diffuse.W = color.Opacity;
            Material.Ambient = new Vector4(color.Color.X, color.Color.Y, color.Color.Z, Material.Ambient.W);
        }
        Pipeline.SetMaterial(Material);
        Draw(context, primitiveType, startVertex, vertexCount, startIndex, indexCount, options);
    }
}
