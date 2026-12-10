
namespace Liberty.Game.Server;

public abstract partial class SrvLauncher : ServerEquip
{
    public SrvLauncher(CEquip? equip, EqObj? owner) : base(equip, owner)
    {
        shots = 0;
        lastDamage = 0.0;
    }

    public abstract bool fire(in Vector target);

    public abstract bool fire_remote(in Vector target);

    public int shots;
    public double lastDamage;
}
