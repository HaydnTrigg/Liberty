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
    public float endHighlight;
    public float startHighlight;
    public RGBA color = new();
    public RGBA highlight = new();
    public bool horizontal;
    public bool mouseOver;
    public bool hasTip;
    public bool flash;
    public bool frame;
    public bool barVisible;
}

public static partial class CargoBarControl_h
{
    public const int CARGOBAR_SET_INVISIBLE = 0x02;
    public const int CARGOBAR_SET_COLOR = 0x3F;
    public const int CARGOBAR_SET_AMOUNT = 0x40;
    public const int CARGOBAR_SET_HIGHLIGHTS = 0x41;
}
