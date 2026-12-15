using Liberty.Graphics;
using Liberty.Graphics.Textures;

namespace Liberty.Rendering.Materials;

public sealed class MaterialTexture
{
    public string? Name;

    public uint Reference = TextureLibrary.InvalidId;

    public TextureFrame Frame;

    public uint WrapMode = MaterialBase.WrapModeDefault;

    public TextureAddress AddressU = TextureAddress.Wrap;

    public TextureAddress AddressV = TextureAddress.Wrap;

    public bool StaticFrame;
}
