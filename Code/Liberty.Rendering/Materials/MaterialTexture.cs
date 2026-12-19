using Liberty.Graphics;
using Liberty.Graphics.Textures;

namespace Liberty.Rendering.Materials;

public sealed class MaterialTexture
{
    public string? Name = MaterialBase.TextureNone;

    public TextureReference Reference = TextureReference.None;

    public TextureFrame Frame;

    public uint WrapMode = MaterialBase.WrapModeDefault;

    public TextureAddress AddressU = TextureAddress.Wrap;

    public TextureAddress AddressV = TextureAddress.Wrap;

    public bool StaticFrame;

    public static MaterialTexture Clamped() => new() { AddressU = TextureAddress.Clamp, AddressV = TextureAddress.Clamp };
}
