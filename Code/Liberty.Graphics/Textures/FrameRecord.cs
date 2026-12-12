namespace Liberty.Graphics.Textures;

internal struct FrameRecord
{
    public uint TextureIndex;
    public float U0;
    public float V0;
    public float U1;
    public float V1;

    public static FrameRecord Default => new() { U1 = 1, V1 = 1 };
}
