global using static Liberty.Client.CargoBarControl_h;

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

public static partial class CargoBarControl_h
{
    public const int CARGOBAR_SET_COLOR = 0x3F;
    public const int CARGOBAR_SET_AMOUNT = 0x40;
}
