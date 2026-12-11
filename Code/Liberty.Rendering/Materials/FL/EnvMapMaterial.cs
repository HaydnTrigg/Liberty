using Liberty.Engine.Components;
using Liberty.Graphics;
using Liberty.Graphics.Textures;

namespace Liberty.Rendering.Materials.FL;

public sealed class EnvMapMaterial : MaterialBase
{
    private const string GlassTexture = "envmapglass";

    private static readonly uint GlassCrc = DacomCrc.Compute(GlassMaterial.Type);

    private uint textureId;

    private uint textureCrc;

    private uint frameTexture;

    private bool glass;

    public override string TypeName => "EnvMapMaterial";

    public override MaterialFlags Flags => (alphaBlend ? MaterialFlags.Translucent : 0) | MaterialFlags.OpacityPass;

    public override bool Apply(MaterialContext? context)
    {
        string? mapName = null;
        glass = false;
        if (context?.Material is IMaterial group)
        {
            if (!GroupMaterial.IsBatched(group))
            {
                glass = GlassCrc == DacomCrc.Compute(group.TypeName);
            }
            GroupMaterial.Apply(context);
            if (glass)
            {
                mapName = GlassTexture;
            }
            else if (services.Instances?.TryGetRootValue(context.Instance, out Appearance.AppearanceValue value) == true)
            {
                mapName = value.Name;
            }
        }

        frameTexture = 0;
        TextureLibrary? library = services.Textures;
        if (mapName == null)
        {
            ReleaseTexture();
            textureCrc = 0;
        }
        else
        {
            uint crc = NameCrc.Compute(mapName);
            if (textureCrc != crc)
            {
                ReleaseTexture();
                textureCrc = crc;
                if (crc != 0 && library != null && library.GetTextureIdByCrc(crc, true, out uint id) == GraphicsResult.Ok)
                {
                    textureId = id;
                }
            }
        }

        if (textureId != 0 && library != null && library.GetFrame(textureId, 0, out TextureFrame frame) >= GraphicsResult.Ok)
        {
            frameTexture = frame.Texture;
        }
        if (!glass && frameTexture != 0)
        {
            SetEnvironmentMap();
        }
        return true;
    }

    public override bool Unapply(MaterialContext? context)
    {
        if (textureId != 0)
        {
            pipeline.SetRenderState(RenderState.NormalizeNormals, 0);
            pipeline.SetRenderState(RenderState.LocalViewer, 0);
            pipeline.SetStageState(0, StageState.TextureCoordinateIndex, 0);
            pipeline.SetStageState(1, StageState.TextureCoordinateIndex, 1);
        }
        if (context?.Material != null)
        {
            GroupMaterial.Unapply(context);
        }
        return true;
    }

    public override bool Render(MaterialContext context, uint primitiveType, int startVertex, int vertexCount, int startIndex, int indexCount, MaterialRenderFlags flags)
    {
        if (context.Material == null)
        {
            return false;
        }
        if (!glass)
        {
            return GroupMaterial.Render(context, primitiveType, startVertex, vertexCount, startIndex, indexCount, flags);
        }

        pipeline.SetRenderState(RenderState.CullMode, D3D8Values.CullCounterClockwise);
        GraphicsResult result = Draw(context, primitiveType, startVertex, vertexCount, startIndex, indexCount, flags);
        pipeline.SetRenderState(RenderState.CullMode, D3D8Values.CullClockwise);
        if (result < GraphicsResult.Ok)
        {
            return true;
        }
        if (frameTexture != 0)
        {
            SetEnvironmentMap();
        }
        SetRenderStates(MaterialStates.RenderAlphaBlend);
        Draw(context, primitiveType, startVertex, vertexCount, startIndex, indexCount, flags);
        return true;
    }

    public override void Dispose()
    {
        ReleaseTexture();
        textureCrc = 0;
        base.Dispose();
    }

    private void ReleaseTexture()
    {
        if (textureId != 0)
        {
            services.Textures?.ReleaseTexture(textureId);
        }
        textureId = 0;
    }

    private void SetEnvironmentMap()
    {
        uint stage = 0;
        pipeline.GetStageState(0, StageState.ColorOperation, out uint colorOperation);
        if (colorOperation != (uint)TextureOperation.Disable)
        {
            stage = 1;
            pipeline.GetStageState(1, StageState.ColorOperation, out colorOperation);
            if (colorOperation != (uint)TextureOperation.Disable)
            {
                return;
            }
        }
        SetStageStates(stage, MaterialStates.StageDetail);
        SetStageStates(stage + 1, MaterialStates.StageDisable);
        pipeline.SetTexture(stage, frameTexture);
        pipeline.SetStageState(stage, StageState.TextureCoordinateIndex, D3D8Values.TextureCoordinateCameraSpaceReflectionVector);
        pipeline.SetRenderState(RenderState.LocalViewer, 1);
        pipeline.SetRenderState(RenderState.NormalizeNormals, 1);
    }
}
