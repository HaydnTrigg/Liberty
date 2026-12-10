
namespace Liberty.Client;

public partial class PickResult
{
    public PickResult()
    {
        @object = null;
        instance = -1;
        distance = 0.0f;
    }

    public CObject? @object;
    public int instance;
    public float distance;
}
