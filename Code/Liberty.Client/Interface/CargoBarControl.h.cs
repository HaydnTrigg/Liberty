
namespace Liberty.Client;

public partial class CargoBarControl : WinControl
{
    public override int get_pick_order()
    {
        return 100;
    }

    public override void update_hardpoint()
    {
    }

    public int labelIds;
    public float capacity;
    public float used;
    public RGBA color = new();
    public bool mouseOver;
    public bool hasTip;
    public bool frame;
}
