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

    private static readonly MaterialOption[] OptionTable =
    [
        TextureNameOption("Dt_name", "Texture Name"),
        WrapModeOption("Dt_flags", "Texture Wrap Mode"),
        AddressModeOption(MaterialOptionFlags.AddressU, "Dt_flags", "Texture U Address Mode"),
        AddressModeOption(MaterialOptionFlags.AddressV, "Dt_flags", "Texture V Address Mode"),
    ];

    private static readonly (RenderState State, uint Value)[] RenderMultiply =
    [
        (RenderState.Lighting, 0),
        (RenderState.SpecularEnable, 0),
        (RenderState.AlphaBlendEnable, 1),
        (RenderState.SourceBlend, D3D8Values.BlendDestinationColor),
        (RenderState.DestinationBlend, D3D8Values.BlendZero),
    ];

    public override string TypeName => "LightMap";

    public override MaterialFlags Flags => (alphaBlend ? MaterialFlags.Translucent : 0) | MaterialFlags.Translucent | MaterialFlags.OpacityPass;

    protected override MaterialOption[] Options => OptionTable;

    protected override OptionSlot GetOptionSlot(int index) => (Option)index switch
    {
        Option.TextureName => new(ref textures[0].Name),
        Option.TextureWrapMode => new(ref textures[0].WrapMode),
        Option.TextureAddressU => new(ref textures[0].AddressU),
        Option.TextureAddressV => new(ref textures[0].AddressV),
        _ => default,
    };

    public override bool Apply(MaterialContext? context)
    {
        base.Apply(context);
        SetRenderStates(MaterialStates.RenderNoColorVertex);
        SetStageTexture(0, textures[0]);
        SetStageStates(0, MaterialStates.StageSelectTexture);
        SetStageStates(1, MaterialStates.StageDisable);
        SetRenderStates(RenderMultiply);
        return true;
    }

    public override bool Render(MaterialContext context, uint primitiveType, int startVertex, int vertexCount, int startIndex, int indexCount, MaterialRenderFlags flags)
    {
        using ScopedRenderState zFunction = new(pipeline, RenderState.ZFunction, D3D8Values.CompareLessEqual);
        Draw(context, primitiveType, startVertex, vertexCount, startIndex, indexCount, flags);
        return true;
    }
}
