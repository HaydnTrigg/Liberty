using Liberty.Engine.Components;
using Liberty.Files;
using Liberty.Graphics;
using Liberty.Graphics.Textures;

namespace Liberty.Rendering.Materials.Freelancer;

public sealed class EnvironmentMapMaterial : MaterialBase
{
    private const string GlassTexture = "envmapglass";

    private static readonly uint s_glassCrc = DacomCrc.Compute(GlassMaterial.Type);

    private uint _textureId;

    private uint _textureCrc;

    private uint _frameTexture;

    private bool _glass;

    public override string TypeName => "EnvMapMaterial";

    public override bool Apply(MaterialContext? context)
    {
        string? mapName = null;
        _glass = false;
        if (context?.Material is IMaterial group)
        {
            if (!GroupMaterial.IsBatched(group))
            {
                _glass = s_glassCrc == DacomCrc.Compute(group.TypeName);
            }
            GroupMaterial.Apply(context);
            if (_glass)
            {
                mapName = GlassTexture;
            }
            else if (Services.Instances?.TryGetRootValue(context.Instance, out Appearance.AppearanceValue value) == true)
            {
                mapName = value.Name;
            }
        }

        _frameTexture = 0;
        TextureLibrary? library = Services.Textures;
        if (mapName == null)
        {
            ReleaseTexture();
            _textureCrc = 0;
        }
        else
        {
            uint crc = NameCrc.Compute(mapName);
            if (_textureCrc != crc)
            {
                ReleaseTexture();
                _textureCrc = crc;
                if (crc != 0 && library != null && library.GetTextureIdByCrc(crc, true, out uint id) == GraphicsResult.Ok)
                {
                    _textureId = id;
                }
            }
        }

        if (_textureId != 0 && library != null && library.GetFrame(_textureId, 0, out TextureFrame frame) >= GraphicsResult.Ok)
        {
            _frameTexture = frame.Texture;
        }
        if (!_glass && _frameTexture != 0)
        {
            SetEnvironmentMap();
        }
        return true;
    }

    public override bool Unapply(MaterialContext? context)
    {
        if (_textureId != 0)
        {
            Pipeline.SetNormalizeNormals(false);
            Pipeline.SetLocalViewer(false);
            Pipeline.SetTextureCoordinateIndex(0, 0);
            Pipeline.SetTextureCoordinateIndex(1, 1);
        }
        if (context?.Material != null)
        {
            GroupMaterial.Unapply(context);
        }
        return true;
    }

    public override bool Render(MaterialContext context, PrimitiveType primitiveType, int startVertex, int vertexCount, int startIndex, int indexCount, DrawOptions options)
    {
        if (context.Material == null)
        {
            return false;
        }
        if (!_glass)
        {
            return GroupMaterial.Render(context, primitiveType, startVertex, vertexCount, startIndex, indexCount, options);
        }

        Pipeline.SetCullMode(CullMode.CounterClockwise);
        GraphicsResult result = Draw(context, primitiveType, startVertex, vertexCount, startIndex, indexCount, options);
        Pipeline.SetCullMode(CullMode.Clockwise);
        if (result < GraphicsResult.Ok)
        {
            return true;
        }
        if (_frameTexture != 0)
        {
            SetEnvironmentMap();
        }
        SetRenderStates(MaterialStates.RenderAlphaBlend);
        Draw(context, primitiveType, startVertex, vertexCount, startIndex, indexCount, options);
        return true;
    }

    public override void Dispose()
    {
        ReleaseTexture();
        _textureCrc = 0;
        base.Dispose();
    }

    private void ReleaseTexture()
    {
        if (_textureId != 0)
        {
            Services.Textures?.ReleaseTexture(_textureId);
        }
        _textureId = 0;
    }

    private void SetEnvironmentMap()
    {
        uint stage = 0;
        Pipeline.GetStageState(0, StageState.ColorOperation, out StateValue colorOperation);
        if (colorOperation != TextureOperation.Disable)
        {
            stage = 1;
            Pipeline.GetStageState(1, StageState.ColorOperation, out colorOperation);
            if (colorOperation != TextureOperation.Disable)
            {
                return;
            }
        }
        SetStageStates(stage, MaterialStates.StageDetail);
        SetStageStates(stage + 1, MaterialStates.StageDisable);
        Pipeline.SetTexture(stage, _frameTexture);
        Pipeline.SetTextureCoordinateGeneration(stage, TextureCoordinateGeneration.CameraSpaceReflectionVector);
        Pipeline.SetLocalViewer(true);
        Pipeline.SetNormalizeNormals(true);
    }
}
