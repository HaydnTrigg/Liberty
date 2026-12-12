namespace Liberty.Client.Flight;

public static class CollisionPass
{
    public static void Update()
    {
        for (ClientGameObject? beam = ObjectDatabase.First((int)ObjectKind.Beam); beam != null; beam = beam.Next)
        {
            if (Beam.Cast(beam).IsAlive() && !beam.IsVanished())
            {
                PhysicsSystem.GenerateCollisions(Beam.Cast(beam));
            }
        }

        global::System.ReadOnlySpan<PhysicsSystem.CollisionEvent> events;
        PhysicsSystem.GetCollisions(CurrentSystem.GetId(), out events);

        for (int eventIndex = 0; eventIndex != events.Length; ++eventIndex)
        {
            PhysicsSystem.CollisionEvent @event = events[eventIndex];
            ClientGameObject? first = null;
            ushort firstSubObject = 0;
            FindObject(@event.ObjectA, @event.PartA, ref first, ref firstSubObject);
            if (first == null)
            {
                continue;
            }

            ClientGameObject? second = null;
            ushort secondSubObject = 0;
            FindObject(@event.ObjectB, @event.PartB, ref second, ref secondSubObject);
            if (second == null)
            {
                continue;
            }

            CollisionContact collision = new();
            collision.Position = @event.Position;
            collision.Normal = -@event.Normal;
            collision.Impulse = -@event.Impulse;
            first.Collide(collision, second, secondSubObject);
            collision.Normal = @event.Normal;
            collision.Impulse = @event.Impulse;
            second.Collide(collision, first, firstSubObject);
        }
    }

    internal static void FindObject(GameObject? partner, uint part, ref ClientGameObject? gameObject, ref ushort subObject)
    {
        subObject = SubObjectIds.None;
        gameObject = ObjectDatabase.Find(Hierarchy.GetRoot(partner));
        if (gameObject == null)
        {
            return;
        }

        EquippedObject? commonObject = EquippedObject.Cast(gameObject);
        if (commonObject == null)
        {
            subObject = SubObjectIds.Root;
            return;
        }

        int instance = partner.PartToInstance(part);
        if (instance == -1)
        {
            instance = partner.GetIndex();
        }
        subObject = commonObject.InstanceToSubObjectId(instance);
        if (!SubObjectIds.IsShieldId(subObject))
        {
            ShieldEquip? shield = ShieldEquip.Cast(commonObject.EquipManager.FindFirst(EquipType.Shield));
            if (shield != null && shield.IsFunctioning())
            {
                subObject = shield.GetId();
            }
        }
    }
}
