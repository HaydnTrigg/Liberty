namespace Liberty.Client.Interface;

public class ObjectColor : global::Liberty.Rendering.Materials.IAppearanceColor
{
    public global::Liberty.Rendering.Materials.AppearanceColor AppearanceColor =>
        new(new global::System.Numerics.Vector4(R, G, B, 1.0f), Alpha);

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
