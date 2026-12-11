using Liberty.Graphics;

namespace Liberty.Rendering.Materials.Shading;

public class NebulaMaterial : MaterialBase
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

    private static readonly (RenderState State, uint Value)[] RenderAdditive =
    [
        (RenderState.Lighting, 0),
        (RenderState.SpecularEnable, 0),
        (RenderState.AlphaBlendEnable, 1),
        (RenderState.SourceBlend, D3D8Values.BlendSourceAlpha),
        (RenderState.DestinationBlend, D3D8Values.BlendOne),
    ];

    public override string TypeName => "Nebula";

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
        SetStageTexture(0, textures[0]);
        SetStageStates(0, MaterialStates.StageModulate);
        SetStageStates(1, MaterialStates.StageDisable);
        SetRenderStates(RenderAdditive);
        return true;
    }
}

public sealed class NebulaTwoMaterial : NebulaMaterial
{
    public override string TypeName => "NebulaTwo";

    public override MaterialFlags Flags => (alphaBlend ? MaterialFlags.Translucent : 0) | MaterialFlags.Translucent | MaterialFlags.TwoSided;

    public override bool Render(MaterialContext context, uint primitiveType, int startVertex, int vertexCount, int startIndex, int indexCount, MaterialRenderFlags flags) =>
        DrawTwoSided(context, primitiveType, startVertex, vertexCount, startIndex, indexCount, flags) >= GraphicsResult.Ok;
}
