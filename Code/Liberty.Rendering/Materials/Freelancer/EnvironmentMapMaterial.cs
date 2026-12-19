using Liberty.Files;
using Liberty.Graphics;
using Liberty.Graphics.Textures;
using Liberty.Platform;

namespace Liberty.Rendering.Materials.Freelancer;

public sealed class EnvironmentMapMaterial : MaterialBase
{
    private const string GlassTexture = "envmapglass";

    private static readonly uint s_glassCrc = DacomCrc.Compute(GlassMaterial.Type);

    private TextureLease _texture = TextureLease.None;

    private uint _textureCrc;

    private PipelineTexture _frameTexture = PipelineTexture.None;

    private bool _glass;

    public override string TypeName => "EnvMapMaterial";

    public override void Apply(MaterialContext? context)
    {
        string? mapName = null;
        _glass = false;
        if (context?.Material is MaterialBase group)
        {
            if (!group.IsBatched)
            {
                _glass = s_glassCrc == DacomCrc.Compute(group.TypeName);
            }
            group.Apply(context);
            if (_glass)
            {
                mapName = GlassTexture;
            }
            else if (Services.Instances?.TryGetRootValue(context.Instance, out Appearance.AppearanceValue value) == true)
            {
                mapName = value.Name;
            }
        }

        _frameTexture = PipelineTexture.None;
        TextureLibrary? library = Services.Textures;
        if (mapName == null)
        {
            ReleaseTexture();
            _textureCrc = 0;
        }
        else
        {
            uint crc = DacomCrc.Compute(mapName);
            if (_textureCrc != crc)
            {
                ReleaseTexture();
                _textureCrc = crc;
                if (crc != 0 && library != null)
                {
                    _texture = library.Acquire(crc);
                }
            }
        }

        if (_texture.Texture.FrameCount > 0)
        {
            _frameTexture = _texture.Texture.Frame(0).Texture;
        }
        if (!_glass && _frameTexture != PipelineTexture.None)
        {
            SetEnvironmentMap();
        }
    }

    public override void Unapply(MaterialContext? context)
    {
        if (_texture != TextureLease.None)
        {
            Pipeline.States.NormalizeNormals = false;
            Pipeline.States.LocalViewer = false;
            Pipeline.Stage(0).TextureCoordinateIndex = 0;
            Pipeline.Stage(1).TextureCoordinateIndex = 1;
        }
        if (context?.Material != null)
        {
            context.RequiredMaterial.Unapply(context);
        }
    }

    public override void Render(MaterialContext context, PrimitiveType primitiveType, int startVertex, int vertexCount, int startIndex, int indexCount, DrawOptions options)
    {
        if (context.Material == null)
        {
            return;
        }
        if (!_glass)
        {
            context.RequiredMaterial.Render(context, primitiveType, startVertex, vertexCount, startIndex, indexCount, options);
            return;
        }

        Pipeline.States.CullMode = CullMode.CounterClockwise;
        bool drawn = Draw(context, primitiveType, startVertex, vertexCount, startIndex, indexCount, options);
        Pipeline.States.CullMode = CullMode.Clockwise;
        if (!drawn)
        {
            return;
        }
        if (_frameTexture != PipelineTexture.None)
        {
            SetEnvironmentMap();
        }
        MaterialStates.Lit(ref Pipeline.States, true);
        Draw(context, primitiveType, startVertex, vertexCount, startIndex, indexCount, options);
    }

    public override void Dispose()
    {
        ReleaseTexture();
        _textureCrc = 0;
        base.Dispose();
    }

    private void ReleaseTexture()
    {
        _texture.Dispose();
        _texture = TextureLease.None;
    }

    private void SetEnvironmentMap()
    {
        uint stage = 0;
        if (Pipeline.Stage(0).ColorOperation != TextureOperation.Disable)
        {
            stage = 1;
            if (Pipeline.Stage(1).ColorOperation != TextureOperation.Disable)
            {
                return;
            }
        }
        MaterialStates.Detail(ref Pipeline.Stage(stage));
        MaterialStates.Disable(ref Pipeline.Stage(stage + 1));
        Pipeline.SetTexture(stage, _frameTexture);
        Pipeline.Stage(stage).TextureCoordinateIndex = (uint)TextureCoordinateGeneration.CameraSpaceReflectionVector;
        Pipeline.States.LocalViewer = true;
        Pipeline.States.NormalizeNormals = true;
    }
}
