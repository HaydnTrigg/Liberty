using Liberty.Graphics;
using Liberty.Graphics.Textures;

namespace Liberty.Client.Common;

public class QuadImage
{
    public PipelineTexture Texture = PipelineTexture.None;
    public QuadRect Uv;

    public void CopyFrom(QuadImage other)
    {
        Texture = other.Texture;
        Uv = other.Uv;
    }

    public static QuadImage FromFrame(TextureFrame frame) =>
        new QuadImage { Texture = frame.Texture, Uv = new QuadRect { X0 = frame.U0, Y0 = frame.V0, X1 = frame.U1, Y1 = frame.V1 } };
}
