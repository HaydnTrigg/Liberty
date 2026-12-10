
namespace Liberty.Game.Server;

public abstract partial class SrvLauncher : ServerEquip
{
    public SrvLauncher(CEquip? equip, EqObj? owner) : base(equip, owner)
    {
        lastDamage = 0.0;
    }

    public abstract bool fire(in Vector target);

    public abstract bool fire_remote(in Vector target);

    public double lastDamage;
}
