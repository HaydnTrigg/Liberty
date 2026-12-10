
namespace Liberty.Game.Server;

public partial class Guided : Munition, PhySys.Controller, PhySys.CObjectCB
{
    public virtual void leave(CObject? arg0)
    {
    }

    public object? phantom;
    public bool triggered;
    public uint killer;

    public PhySys.Controller_State Controller_state { get; } = new();
}
