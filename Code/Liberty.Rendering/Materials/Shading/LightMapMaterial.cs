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
        AddressModeOption(MaterialOptionFlags.AddressU, "Dt_flags", "Texture U Address Mode"),
        AddressModeOption(MaterialOptionFlags.AddressV, "Dt_flags", "Texture V Address Mode"),
    ];

    private static readonly (RenderState State, uint Value)[] s_renderMultiply =
    [
        (RenderState.Lighting, 0),
        (RenderState.SpecularEnable, 0),
        (RenderState.AlphaBlendEnable, 1),
        (RenderState.SourceBlend, D3D8Values.BlendDestinationColor),
        (RenderState.DestinationBlend, D3D8Values.BlendZero),
    ];

    public override string TypeName => "LightMap";

    public override MaterialFlags Flags => (AlphaBlend ? MaterialFlags.Translucent : 0) | MaterialFlags.Translucent | MaterialFlags.OpacityPass;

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

    public override bool Render(MaterialContext context, uint primitiveType, int startVertex, int vertexCount, int startIndex, int indexCount, MaterialRenderFlags flags)
    {
        using ScopedRenderState zFunction = new(Pipeline, RenderState.ZFunction, D3D8Values.CompareLessEqual);
        Draw(context, primitiveType, startVertex, vertexCount, startIndex, indexCount, flags);
        return true;
    }
}
