namespace Liberty.Client.Common;

public class QuadImage
{
    public uint Texture;
    public QuadRect Uv;

    public void CopyFrom(QuadImage other)
    {
        Texture = other.Texture;
        Uv = other.Uv;
    }

    public static QuadImage FromFrame(global::Liberty.Graphics.Textures.TextureFrame frame)
    {
        return new QuadImage { Texture = frame.Texture, Uv = new QuadRect { X0 = frame.U0, Y0 = frame.V0, X1 = frame.U1, Y1 = frame.V1 } };
    }
}
