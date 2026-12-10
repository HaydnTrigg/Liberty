
namespace Liberty.Client;

public partial class EngineLight
{
    public nuint lightKey;
    private static nuint lightKeys;

    public const int AMBIENT = -2;
    public const int INVALID = -1;
    public const int POINT = 1;
    public const int SPOT = 2;
    public const int DIRECTIONAL = 3;

    public float get_range()
    {
        return light.Range;
    }

    public EngineLight? next;
    public EngineLight? prev;
    public global::Liberty.Engine.Thorn.D3DLight light;
    public Transform transform = Transform.Identity;
    public Vector color;
    public int type;
    public bool effectOwned = false;
    public bool animated = false;
    public bool added = false;
    public bool on = false;
    public bool active = false;
    public bool @fixed = false;
    public IGraph? ambient_curve;
    public IGraph? atten_curve;
    public IGraph? color_curve;
    public float color_period;
}
