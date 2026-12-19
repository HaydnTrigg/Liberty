using Liberty.Graphics;
using Liberty.Platform;

namespace Liberty.Rendering.Materials.Freelancer;

public sealed class GlassMaterial : StandardMaterial
{
    public const string Type = "GlassMaterial";

    public const float MinimumOpacity = 0.8f;

    public override string TypeName => Type;

    public override bool IsTranslucent => false;

    public override void Apply(MaterialContext? context)
    {
        if (Material.Diffuse.W < MinimumOpacity)
        {
            Material.Diffuse.W = MinimumOpacity;
            Material.Ambient.W = MinimumOpacity;
        }
        base.Apply(context);
        SetStageTexture(0, Textures[0]);
        MaterialStates.Modulate(ref Pipeline.Stage(0));
        MaterialStates.Disable(ref Pipeline.Stage(1));
        MaterialStates.Lit(ref Pipeline.States, false);
    }

    public override void Render(MaterialContext context, PrimitiveType primitiveType, int startVertex, int vertexCount, int startIndex, int indexCount, DrawOptions options)
    {
        Pipeline.States.CullMode = CullMode.CounterClockwise;
        bool drawn = Draw(context, primitiveType, startVertex, vertexCount, startIndex, indexCount, options);
        Pipeline.States.CullMode = CullMode.Clockwise;
        if (drawn)
        {
            MaterialStates.Lit(ref Pipeline.States, true);
            Draw(context, primitiveType, startVertex, vertexCount, startIndex, indexCount, options);
        }
    }
}
