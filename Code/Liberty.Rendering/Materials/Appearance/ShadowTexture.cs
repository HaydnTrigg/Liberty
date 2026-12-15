using System;
using Liberty.Engine.Components;
using Liberty.Graphics.Textures;
using Liberty.Platform;

namespace Liberty.Rendering.Materials.Appearance;

public sealed class ShadowTexture
{
    public const string Name = "efxshadow";

    private TextureLibrary? _library;
    private bool _initialized;

    public uint Texture { get; private set; }

    public uint TextureId { get; private set; }

    public void Initialize(TextureLibrary? textures)
    {
        if (_initialized)
        {
            return;
        }
        _initialized = true;
        _library = textures;
        if (_library == null || _library.GetTextureIdByCrc(DacomCrc.Compute(Name), true, out uint id) < 0)
        {
            Log.Warning("couldnt find texture '" + Name + "' (from efx.txm?)");
            return;
        }
        TextureId = id;
        if (_library.GetFrame(id, 0, out TextureFrame frame) >= 0)
        {
            Texture = frame.Texture;
        }
    }

    public void Release()
    {
        if (TextureId != 0 && _library != null)
        {
            _library.ReleaseTexture(TextureId);
            TextureId = 0;
        }
    }
}
