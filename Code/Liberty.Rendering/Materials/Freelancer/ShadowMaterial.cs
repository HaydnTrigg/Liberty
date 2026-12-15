using Liberty.Files;
using Liberty.Graphics;
using Liberty.Rendering.Materials.Appearance;

namespace Liberty.Rendering.Materials.Freelancer;

public sealed class ShadowMaterial : MaterialBase
{
    private readonly ShadowTexture _shadow = new();

    private uint _passCount;

    public override string TypeName => "ShadowMaterial";

    public override bool IsTranslucent => false;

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

    public override bool Render(MaterialContext context, PrimitiveType primitiveType, int startVertex, int vertexCount, int startIndex, int indexCount, DrawOptions options)
    {
        bool result = false;
        Pipeline.GetRenderState(RenderState.ZFunction, out StateValue oldZFunction);
        uint stage = _passCount <= 1 ? 1u : 0u;
        Pipeline.SetTexture(stage, _shadow.Texture);
        if (stage == 1)
        {
            SetStageStates(1, MaterialStates.StageModulateCurrent);
        }
        Pipeline.SetTextureAddressU(stage, TextureAddress.Clamp);
        Pipeline.SetTextureAddressV(stage, TextureAddress.Clamp);
        Pipeline.SetTextureCoordinateGeneration(stage, TextureCoordinateGeneration.CameraSpacePosition);
        Pipeline.SetTextureTransformFlags(stage, TextureTransformFlags.Count3 | TextureTransformFlags.Projected);

        if (context.Material != null)
        {
            result = GroupMaterial.Render(context, primitiveType, startVertex, vertexCount, startIndex, indexCount, options);
        }
        if (_passCount > 1)
        {
            Pipeline.SetLighting(false);
            Pipeline.SetZFunction(CompareFunction.LessEqual);
            result = Draw(context, primitiveType, startVertex, vertexCount, startIndex, indexCount, options) >= GraphicsResult.Ok;
        }

        Pipeline.SetTextureCoordinateIndex(stage, stage);
        Pipeline.SetTextureTransformFlags(stage, TextureTransformFlags.Disable);
        Pipeline.SetRenderState(RenderState.ZFunction, oldZFunction);
        Pipeline.SetLighting(true);
        return result;
    }

    public override void Dispose()
    {
        _shadow.Release();
        base.Dispose();
    }
}
