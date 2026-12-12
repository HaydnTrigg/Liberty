namespace Liberty.Game.Common;

public class MineDropperEquip : LauncherEquip
{
    public MineDropperEquip(EquippedObject? owner, ushort id, Archetype.MineDropper? archetype, bool temporary) : base(EquipType.MineDropper, owner, id, archetype, temporary)
    {
    }

    public Archetype.Mine? MineArchetype()
    {
        return (Archetype.Mine?)Projectile;
    }

    protected override FireResult CanFire(in Vector target)
    {
        FireResult result = base.CanFire(target);
        if (result != FireResult.Success)
        {
            return result;
        }
        Ship? ship = Ship.Cast(Owner);
        if (ship != null && ship.IsCruiseActive())
        {
            return FireResult.CruiseActive;
        }
        return FireResult.Success;
    }
}
