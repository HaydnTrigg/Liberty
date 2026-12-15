using Liberty.Game.Common.Notifications;

namespace Liberty.Game.Common;

public class CounterMeasureDropperEquip : LauncherEquip
{
    public CounterMeasureDropperEquip(EquippedObject owner, ushort id, Archetype.CounterMeasureDropper archetype, bool temporary) : base(EquipType.CountermeasureDropper, owner, id, archetype, temporary)
    {
    }

    public Archetype.CounterMeasure? CounterMeasureArchetype()
    {
        return (Archetype.CounterMeasure?)Projectile;
    }

    public Archetype.CounterMeasureDropper CounterMeasureDropperArchetype()
    {
        return (Archetype.CounterMeasureDropper)archetype;
    }

    public override bool Update(float delta, UpdateLevel level)
    {
        if (IsFunctioning() && level != UpdateLevel.Dumb && CounterMeasureDropperArchetype().AiRangeSquared > 0.0f)
        {
            ScannerEquip? scanner = (ScannerEquip?)Owner.EquipManager.FindFirst(EquipType.Scanner);
            for (int scanIndex = 0; scanner != null && scanIndex < scanner.ScanList.Count; scanIndex++)
            {
                SpaceObject? @object = scanner.ScanList.Objects[scanIndex].Get();
                if (@object == null)
                {
                    continue;
                }
                ObjectType type = ObjectType.None;
                @object.QueryObjectType(ref type);
                if (type != ObjectType.Guided)
                {
                    continue;
                }
                SpaceObject? target = null;
                @object.GetTarget(ref target);
                if (target != null && target.GetId() == Owner.GetId())
                {
                    Vector center = default;
                    GetCenterOfMass(ref center);
                    if ((@object.GetPosition() - center).MagnitudeSquared() < CounterMeasureDropperArchetype().AiRangeSquared)
                    {
                        Notify(new CountermeasureAutoFireNotification());
                        break;
                    }
                }
            }
        }
        return base.Update(delta, level);
    }
}
