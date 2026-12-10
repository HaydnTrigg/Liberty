
namespace Liberty.Client;

public partial class DamageArrow
{
    public Object3D model = new();
    public float time;
}

public partial class HUD_DamageIndicator : WinControl, HUDItem
{
    public DamageArrow top;
    public DamageArrow bottom;
    public DamageArrow left;
    public DamageArrow right;

    public HUDItem_State HUDItem_state { get; } = new();
}

public static partial class Globals
{
    public static HUD_DamageIndicator? damageIndicator;
}
