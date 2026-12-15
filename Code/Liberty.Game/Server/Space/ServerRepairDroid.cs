namespace Liberty.Game.Server.Space;

public class ServerRepairDroid : ServerEquipment
{
    public ServerRepairDroid(Equip equipment, ServerEquippedObject owner) : base(equipment, owner)
    {
        TimeSinceRepair = 0.0f;
        RepairTarget = SubObjectIds.None;
    }

    public float TimeSinceRepair;
    public ushort RepairTarget;

    public override void Update(float delta)
    {
        RepairDroidEquip? droid = (RepairDroidEquip?)Equipment;
        if (droid == null)
        {
            return;
        }

        if (!droid.IsActive())
        {
            return;
        }

        if (RepairTarget == SubObjectIds.None)
        {
            RepairTarget = FindTarget();
        }
        if (RepairTarget == SubObjectIds.None)
        {
            return;
        }

        TimeSinceRepair += delta;
        if (TimeSinceRepair <= RepairInterval)
        {
            return;
        }

        EquippedObject? equippedObject = RequiredEquipment.GetOwner();
        float relativeHealth = 0.0f;
        float hitPoints = 0.0f;
        if (!equippedObject.GetSubObjectRelativeHealth(RepairTarget, ref relativeHealth) || relativeHealth >= 1.0f ||
            !equippedObject.GetSubObjectHitPoints(RepairTarget, ref hitPoints))
        {
            RepairTarget = SubObjectIds.None;
            TimeSinceRepair = 0.0f;
            return;
        }

        DamageList damage = new DamageList();
        damage.SetCause(DamageCause.Repair);
        damage.SetInflictorId(Owner.GetId());
        damage.SetInflictorOwnerPlayer(Owner.CommonSimpleObject().GetOwnerPlayer());

        float repair = droid.RepairDroidArchetype().RepairRate * TimeSinceRepair;
        float left = droid.GetHitPoints() - repair;
        damage.AddDamageEntry(droid.GetId(), left < 0.0f ? 0.0f : left, DamageEntry.SubObjectFate.Alive);

        float maxHitPoints = 0.0f;
        if (relativeHealth > 0.0f)
        {
            maxHitPoints = hitPoints / relativeHealth;
        }
        else
        {
            equippedObject.GetSubObjectMaxHitPoints(RepairTarget, ref maxHitPoints);
        }
        damage.AddDamageEntry(RepairTarget, maxHitPoints < repair + hitPoints ? maxHitPoints : repair + hitPoints, DamageEntry.SubObjectFate.Alive);

        Owner.ApplyDamageList(damage);
        TimeSinceRepair = 0.0f;
    }

    public ushort FindTarget()
    {
        float lowest = 1.0f;
        ushort part = SubObjectIds.None;
        EquippedObject? equippedObject = RequiredEquipment.GetOwner();

        EquipTraverser traverser = new EquipTraverser();
        for (Equip? equipment = equippedObject.EquipManager.Traverse(traverser); equipment != null; equipment = equippedObject.EquipManager.Traverse(traverser))
        {
            if (AttachedEquip.Cast(equipment) != null && equipment.GetType() != EquipType.Shield)
            {
                float health = equipment.GetRelativeHealth();
                if (health < lowest)
                {
                    lowest = health;
                    part = equipment.GetId();
                }
            }
        }

        CollisionGroupTraverser groups = new CollisionGroupTraverser();
        for (CollisionGroupInstance? group = equippedObject.CollisionGroupManager.Traverse(groups); group != null;
            group = equippedObject.CollisionGroupManager.Traverse(groups))
        {
            float health = group.GetRelativeHealth();
            if (health < lowest)
            {
                lowest = health;
                part = group.GetId();
            }
        }

        return part;
    }

    internal const float RepairInterval = 2.0f;
}
