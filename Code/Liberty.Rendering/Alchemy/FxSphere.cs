using Liberty.Engine.Mathematics;

namespace Liberty.Rendering.Alchemy;

public struct FxSphere
{
    public Vector Center;

    public float Radius;

    public FxSphere(in Vector center, float radius)
    {
        Center = center;
        Radius = radius;
    }
}
