
namespace Liberty.Game.Server;

public partial class Mine : Projectile, PhySys.Controller, PhySys.CObjectCB
{
    public object? phantom;
    public int intruders;
    public bool seeking;
    public Vector target;
    public float timer;
    public bool triggered;
    public uint killer;

    public PhySys.Controller_State Controller_state { get; } = new();
}
