using System.Runtime.InteropServices;

namespace Liberty.Graphics.Textures;

[StructLayout(LayoutKind.Sequential)]
public struct TextureFrame
{
    public uint Texture;
    public float U0;
    public float V0;
    public float U1;
    public float V1;

    public static TextureFrame None => new() { Texture = TextureLibrary.NoTexture, U1 = 1, V1 = 1 };
}
