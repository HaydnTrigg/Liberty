namespace Liberty.Game.Server.Space;

public class ServerTractor : ServerEquipment
{
    public ServerTractor(Equip? equipment, ServerEquippedObject? owner) : base(equipment, owner)
    {
    }

    public override void Notify(INotify.Event @event, object? data)
    {
        if (@event == INotify.Event.TractoredLootArrived)
        {
            Loot? loot = ((TractorArm)data).GetTarget();
            if (loot != null)
            {
                int count = ObjectCast.To<Ship>(Owner).GetSpaceForCargoType(loot.ContentsArchetype());
                if (count != 0)
                {
                    ServerObject? @object = Owner.StarSystem.Find(loot.GetId(), ObjectType.Loot);
                    if (@object != null && !@object.IsDead())
                    {
                        Owner.StarSystem.TractorIn(@object, Owner, count, Equipment.GetId());
                    }
                }
            }
        }

        base.Notify(@event, data);
    }
}
