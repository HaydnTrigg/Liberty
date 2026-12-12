using Liberty.Graphics;
using Liberty.Rendering.Materials.Appearance;

namespace Liberty.Rendering.Materials.Freelancer;

public sealed class ShadowMaterial : MaterialBase
{
    private readonly ShadowTexture _shadow = new();

    private uint _passCount;

    public override string TypeName => "ShadowMaterial";

    public override MaterialFlags Flags => MaterialFlags.OpacityPass;

    public override bool Apply(MaterialContext? context)
    {
        _shadow.Initialize(Services.Textures);
        if (context?.Material != null)
        {
            _passCount = context.Material.PassCount;
            GroupMaterial.Apply(context);
        }
        return false;
    }

    public override bool Unapply(MaterialContext? context) => context?.Material != null && GroupMaterial.Unapply(context);

    public override bool Render(MaterialContext context, uint primitiveType, int startVertex, int vertexCount, int startIndex, int indexCount, MaterialRenderFlags flags)
    {
        bool result = false;
        Pipeline.GetRenderState(RenderState.ZFunction, out uint oldZFunction);
        uint stage = _passCount <= 1 ? 1u : 0u;
        Pipeline.SetTexture(stage, _shadow.Texture);
        if (stage == 1)
        {
            SetStageStates(1, MaterialStates.StageModulateCurrent);
        }
        Pipeline.SetStageState(stage, StageState.AddressU, D3D8Values.AddressClamp);
        Pipeline.SetStageState(stage, StageState.AddressV, D3D8Values.AddressClamp);
        Pipeline.SetStageState(stage, StageState.TextureCoordinateIndex, D3D8Values.TextureCoordinateCameraSpacePosition);
        Pipeline.SetStageState(stage, StageState.TextureTransformFlags, D3D8Values.TextureTransformCount3 | D3D8Values.TextureTransformProjected);

        if (context.Material != null)
        {
            result = GroupMaterial.Render(context, primitiveType, startVertex, vertexCount, startIndex, indexCount, flags);
        }
        if (_passCount > 1)
        {
            Pipeline.SetRenderState(RenderState.Lighting, 0);
            Pipeline.SetRenderState(RenderState.ZFunction, D3D8Values.CompareLessEqual);
            result = Draw(context, primitiveType, startVertex, vertexCount, startIndex, indexCount, flags) >= GraphicsResult.Ok;
        }

        Pipeline.SetStageState(stage, StageState.TextureCoordinateIndex, stage);
        Pipeline.SetStageState(stage, StageState.TextureTransformFlags, D3D8Values.TextureTransformDisable);
        Pipeline.SetRenderState(RenderState.ZFunction, oldZFunction);
        Pipeline.SetRenderState(RenderState.Lighting, 1);
        return result;
    }

    public override void Dispose()
    {
        _shadow.Release();
        base.Dispose();
    }
}
