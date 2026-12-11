using Liberty.Graphics;
using Liberty.Rendering.Materials.Appearance;

namespace Liberty.Rendering.Materials.FL;

public sealed class ShadowMaterial : MaterialBase
{
    private readonly ShadowTexture shadow = new();

    private uint passCount;

    public override string TypeName => "ShadowMaterial";

    public override MaterialFlags Flags => MaterialFlags.OpacityPass;

    public override bool Apply(MaterialContext? context)
    {
        shadow.Initialize(services.Textures);
        if (context?.Material != null)
        {
            passCount = context.Material.PassCount;
            GroupMaterial.Apply(context);
        }
        return false;
    }

    public override bool Unapply(MaterialContext? context) => context?.Material != null && GroupMaterial.Unapply(context);

    public override bool Render(MaterialContext context, uint primitiveType, int startVertex, int vertexCount, int startIndex, int indexCount, MaterialRenderFlags flags)
    {
        bool result = false;
        pipeline.GetRenderState(RenderState.ZFunction, out uint oldZFunction);
        uint stage = passCount <= 1 ? 1u : 0u;
        pipeline.SetTexture(stage, shadow.Texture);
        if (stage == 1)
        {
            SetStageStates(1, MaterialStates.StageModulateCurrent);
        }
        pipeline.SetStageState(stage, StageState.AddressU, D3D8Values.AddressClamp);
        pipeline.SetStageState(stage, StageState.AddressV, D3D8Values.AddressClamp);
        pipeline.SetStageState(stage, StageState.TextureCoordinateIndex, D3D8Values.TextureCoordinateCameraSpacePosition);
        pipeline.SetStageState(stage, StageState.TextureTransformFlags, D3D8Values.TextureTransformCount3 | D3D8Values.TextureTransformProjected);

        if (context.Material != null)
        {
            result = GroupMaterial.Render(context, primitiveType, startVertex, vertexCount, startIndex, indexCount, flags);
        }
        if (passCount > 1)
        {
            pipeline.SetRenderState(RenderState.Lighting, 0);
            pipeline.SetRenderState(RenderState.ZFunction, D3D8Values.CompareLessEqual);
            result = Draw(context, primitiveType, startVertex, vertexCount, startIndex, indexCount, flags) >= GraphicsResult.Ok;
        }

        pipeline.SetStageState(stage, StageState.TextureCoordinateIndex, stage);
        pipeline.SetStageState(stage, StageState.TextureTransformFlags, D3D8Values.TextureTransformDisable);
        pipeline.SetRenderState(RenderState.ZFunction, oldZFunction);
        pipeline.SetRenderState(RenderState.Lighting, 1);
        return result;
    }

    public override void Dispose()
    {
        shadow.Release();
        base.Dispose();
    }
}
