
namespace Liberty.Client;

public partial class Rollover : TextWin
{
    public override bool hit_test(in Vector mouse)
    {
        return false;
    }

    public ToolTipInfo info = new();
    public StdMap<uint, uint> table = new();
    public float timer;
    public Vector position;
    public bool wasShown;
    public float delay;
    public float hoverTime;
    public float x;
}

public static partial class Globals
{
    public static Rollover? rolloverWindow;
}
