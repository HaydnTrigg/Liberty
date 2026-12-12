using Liberty.Engine.Mathematics;

namespace Liberty.Engine.Thorn;

public struct ThornLightProperties
{
    public LightRgb Color;

    public Vector Direction;

    public float Range;

    public float Cutoff;

    public bool IsOn;

    public bool Infinite;

    public D3DLight D3DLight;
}
