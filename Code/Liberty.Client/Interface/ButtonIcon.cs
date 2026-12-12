using Liberty.Client.Common;

namespace Liberty.Client.Interface;

public class ButtonIcon
{
    public ButtonIcon(string? name, float textureU, float textureV, float size, Shape? shape, float scale)
    {
        this.Name = name!;
        this.TextureU = textureU;
        this.TextureV = textureV;
        this.Size = size;
        this.Shape = shape;
        this.Scale = scale;
    }

    public string Name = "";

    public float TextureU;

    public float TextureV;

    public float Size;

    public Shape? Shape;

    public float Scale;
}
