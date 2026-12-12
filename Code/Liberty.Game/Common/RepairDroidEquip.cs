namespace Liberty.Game.Common;

public class RepairDroidEquip : InternalEquip
{
    public override float GetHitPoints()
    {
        return HitPoints;
    }

    protected float HitPoints;

    public RepairDroidEquip(EquippedObject? owner, ushort id, Archetype.RepairDroid? archetype, bool temporary) : base(EquipType.RepairDroid, owner, id, archetype, temporary)
    {
    }

    protected override void Destruct()
    {
        base.Destroy();
        base.Destruct();
    }

    public Archetype.RepairDroid? RepairDroidArchetype()
    {
        return (Archetype.RepairDroid?)archetype;
    }

    public override void SetHitPoints(float hitPoints)
    {
        HitPoints = hitPoints;
        if (hitPoints <= 0.0f)
        {
            Activate(false);
        }
    }
}
