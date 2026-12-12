using Liberty.Graphics.Textures;

namespace Liberty.Rendering.Materials;

public sealed class MaterialTexture
{
    public string? Name;

    public uint Reference = TextureLibrary.InvalidId;

    public TextureFrame Frame;

    public uint WrapMode = MaterialBase.WrapModeDefault;

    public uint AddressU;

    public uint AddressV;

    public bool StaticFrame;
}
