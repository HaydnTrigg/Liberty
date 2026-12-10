
namespace Liberty.Game.Common;

public partial class CRemotePhysicsController : PhySys.ObjectController, CRemotePhysicsSimulation
{
    protected override void Destruct()
    {
        CRemotePhysicsSimulation_state.Delete();
        base.Destruct();
    }

    public CRemotePhysicsSimulation_State CRemotePhysicsSimulation_state { get; } = new();
}
