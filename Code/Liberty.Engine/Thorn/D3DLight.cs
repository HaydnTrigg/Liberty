using Liberty.Engine.Mathematics;
using Liberty.Platform;

namespace Liberty.Engine.Thorn;

public struct D3DLight
{
    public LightType Type;

    public D3DColorValue Diffuse;

    public D3DColorValue Specular;

    public D3DColorValue Ambient;

    public Vector Position;

    public Vector Direction;

    public float Range;

    public float Falloff;

    public float ConstantAttenuation;

    public float LinearAttenuation;

    public float QuadraticAttenuation;

    public float Theta;

    public float Phi;
}
