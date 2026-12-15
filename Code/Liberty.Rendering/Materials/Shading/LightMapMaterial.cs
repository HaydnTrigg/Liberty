using Liberty.Files;
using Liberty.Graphics;

namespace Liberty.Rendering.Materials.Shading;

public sealed class LightMapMaterial : MaterialBase
{
    private enum Option
    {
        TextureName,
        TextureWrapMode,
        TextureAddressU,
        TextureAddressV,
    }

    private static readonly MaterialOption[] s_optionTable =
    [
        TextureNameOption("Dt_name", "Texture Name"),
        WrapModeOption("Dt_flags", "Texture Wrap Mode"),
        AddressUOption("Dt_flags", "Texture U Address Mode"),
        AddressVOption("Dt_flags", "Texture V Address Mode"),
    ];

    private static readonly (RenderState State, StateValue Value)[] s_renderMultiply =
    [
        (RenderState.Lighting, false),
        (RenderState.SpecularEnable, false),
        (RenderState.AlphaBlendEnable, true),
        (RenderState.SourceBlend, BlendFactor.DestinationColor),
        (RenderState.DestinationBlend, BlendFactor.Zero),
    ];

    public override string TypeName => "LightMap";

    public override bool IsTranslucent => true;

    protected override MaterialOption[] Options => s_optionTable;

    protected override OptionSlot GetOptionSlot(int index) => (Option)index switch
    {
        Option.TextureName => new(ref Textures[0].Name),
        Option.TextureWrapMode => new(ref Textures[0].WrapMode),
        Option.TextureAddressU => new(ref Textures[0].AddressU),
        Option.TextureAddressV => new(ref Textures[0].AddressV),
        _ => default,
    };

    public override bool Apply(MaterialContext? context)
    {
        base.Apply(context);
        SetRenderStates(MaterialStates.RenderNoColorVertex);
        SetStageTexture(0, Textures[0]);
        SetStageStates(0, MaterialStates.StageSelectTexture);
        SetStageStates(1, MaterialStates.StageDisable);
        SetRenderStates(s_renderMultiply);
        return true;
    }

    public override bool Render(MaterialContext context, PrimitiveType primitiveType, int startVertex, int vertexCount, int startIndex, int indexCount, DrawOptions options)
    {
        using ScopedRenderState zFunction = ScopedRenderState.SetZFunction(Pipeline, CompareFunction.LessEqual);
        Draw(context, primitiveType, startVertex, vertexCount, startIndex, indexCount, options);
        return true;
    }
}
