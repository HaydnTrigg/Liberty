
namespace Liberty.Client;

public partial class DebrisArch
{
    public const int EXPLODING = 0;
    public const int VANISHING = 1;

    public DebrisArch()
    {
        lifetimeMin = 0.0f;
        lifetimeMax = float.MaxValue;
        deathMethod = VANISHING;
        linearDrag = 0.0f;
        angularDrag = new Vector(0.0f, 0.0f, 0.0f);
    }

    public float lifetimeMin;
    public float lifetimeMax;
    public int deathMethod;
    public ID_String explosion = new();
    public ID_String trail = new();
    public float linearDrag;
    public Vector angularDrag;
}
