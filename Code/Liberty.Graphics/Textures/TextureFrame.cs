using System.Runtime.InteropServices;

namespace Liberty.Graphics.Textures;

[StructLayout(LayoutKind.Sequential)]
public struct TextureFrame
{
    private PipelineTexture? _texture;
    public float U0;
    public float V0;
    public float U1;
    public float V1;

    public PipelineTexture Texture
    {
        readonly get => _texture ?? PipelineTexture.None;
        set => _texture = value;
    }

    public static TextureFrame None => new() { U1 = 1, V1 = 1 };
}
