using System.Numerics;
using Liberty.Rendering.Materials;

namespace Liberty.Client.Interface;

public class ObjectColor : IAppearanceColor
{
    public AppearanceColor AppearanceColor =>
        new(new Vector4(R, G, B, 1.0f), Alpha);

    public ObjectColor()
    {
        R = 1.0f;
        G = 1.0f;
        B = 1.0f;
        Alpha = 1.0f;
    }

    public float R;

    public float G;

    public float B;

    public float Alpha;
}
