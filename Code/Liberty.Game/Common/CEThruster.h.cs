
namespace Liberty.Game.Common;

public partial class CEThruster : CAttachedEquip, CPhysControllerEquip
{
    public Archetype.Thruster? ThrusterArch()
    {
        return (Archetype.Thruster?)archetype;
    }

    public bool couldThrust;

    public CPhysControllerEquip_State CPhysControllerEquip_state { get; } = new();

    public PhySys.Controller_State Controller_state { get; } = new();
}
