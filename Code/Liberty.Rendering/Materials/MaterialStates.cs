using Liberty.Graphics;

namespace Liberty.Rendering.Materials;

public static class MaterialStates
{
    public static void Lit(ref RenderStates states, bool blend) => Shade(ref states, true, blend);

    public static void Unlit(ref RenderStates states, bool blend) => Shade(ref states, false, blend);

    private static void Shade(ref RenderStates states, bool lighting, bool blend)
    {
        if (blend)
        {
            Blend(ref states, lighting, BlendFactor.SourceAlpha, BlendFactor.InverseSourceAlpha);
            return;
        }
        states.Lighting = lighting;
        states.SpecularEnable = false;
        states.AlphaBlendEnable = false;
    }

    public static void Blend(ref RenderStates states, bool lighting, BlendFactor source, BlendFactor destination)
    {
        states.Lighting = lighting;
        states.SpecularEnable = false;
        states.AlphaBlendEnable = true;
        states.SourceBlend = source;
        states.DestinationBlend = destination;
    }

    public static void VertexColor(ref RenderStates states)
    {
        states.ColorVertex = true;
        states.DiffuseMaterialSource = MaterialColorSource.Diffuse;
    }

    public static void FlatBlend(ref RenderStates states)
    {
        Blend(ref states, false, BlendFactor.SourceAlpha, BlendFactor.InverseSourceAlpha);
        states.ZEnable = false;
        states.ZWriteEnable = false;
        states.CullMode = CullMode.None;
    }

    public static void Modulate(ref StageStates stage) => Combine(ref stage, TextureOperation.Modulate, TextureOperation.Modulate, TextureArgument.Diffuse);

    public static void SelectTexture(ref StageStates stage) =>
        Combine(ref stage, TextureOperation.SelectArgument1, TextureOperation.SelectArgument1, TextureArgument.Diffuse);

    public static void Detail(ref StageStates stage) => Combine(ref stage, TextureOperation.Modulate2X, TextureOperation.Modulate, TextureArgument.Current);

    public static void Disable(ref StageStates stage) => Combine(ref stage, TextureOperation.Disable, TextureOperation.Disable, TextureArgument.Current);

    public static void ModulateCurrent(ref StageStates stage) => Combine(ref stage, TextureOperation.Modulate, TextureOperation.Modulate, TextureArgument.Current);

    public static void Combine(ref StageStates stage, TextureOperation color, TextureOperation alpha, TextureArgument second)
    {
        stage.ColorOperation = color;
        stage.ColorArgument1 = TextureArgument.Texture;
        stage.ColorArgument2 = second;
        stage.AlphaOperation = alpha;
        stage.AlphaArgument1 = TextureArgument.Texture;
        stage.AlphaArgument2 = second;
    }
}
