
namespace Liberty.Client;

public partial class PickResult
{
    public PickResult()
    {
        @object = null;
        instance = -1;
        position = new Vector(0.0f, 0.0f, 0.0f);
        distance = 0.0f;
    }

    public CObject? @object;
    public int instance;
    public Vector position;
    public float distance;
}
