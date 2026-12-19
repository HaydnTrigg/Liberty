using Liberty.Graphics;
using Liberty.Platform;

namespace Liberty.Rendering.Materials.Shading;

public sealed class LightMapMaterial() : MaterialBase(new MaterialTexture())
{
    public override string TypeName => "LightMap";

    public override bool IsTranslucent => true;

    public override MaterialTexture? DiffuseTexture => Textures[0];

    protected override void Load(MaterialReader reader) => reader.Texture("Dt", Textures[0]);

    public override void Apply(MaterialContext? context)
    {
        base.Apply(context);
        Pipeline.States.ColorVertex = false;
        SetStageTexture(0, Textures[0]);
        MaterialStates.SelectTexture(ref Pipeline.Stage(0));
        MaterialStates.Disable(ref Pipeline.Stage(1));
        MaterialStates.Blend(ref Pipeline.States, false, BlendFactor.DestinationColor, BlendFactor.Zero);
    }

    public override void Render(MaterialContext context, PrimitiveType primitiveType, int startVertex, int vertexCount, int startIndex, int indexCount, DrawOptions options)
    {
        using ScopedState<CompareFunction> zFunction = new(ref Pipeline.States.ZFunction, CompareFunction.LessEqual);
        Draw(context, primitiveType, startVertex, vertexCount, startIndex, indexCount, options);
    }
}
