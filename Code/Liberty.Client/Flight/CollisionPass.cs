using System;
using Liberty.Engine.Scene;

namespace Liberty.Client.Flight;

public static class CollisionPass
{
    public static ICollisionObserver? Observer;

    public static void Update()
    {
        for (ClientGameObject? beam = ObjectDatabase.First(ObjectKind.Beam); beam != null; beam = beam.Next)
        {
            Beam common = (Beam)beam.RequiredCommonObject;
            if (common.IsAlive() && !beam.IsVanished())
            {
                PhysicsSystem.GenerateCollisions(common);
            }
        }

        ReadOnlySpan<PhysicsSystem.CollisionEvent> events;
        PhysicsSystem.GetCollisions(CurrentSystem.GetId(), out events);

        Observer?.Begin();
        for (int eventIndex = 0; eventIndex != events.Length; ++eventIndex)
        {
            PhysicsSystem.CollisionEvent @event = events[eventIndex];
            Observer?.Observe(@event);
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
            DockAssist.NoteCollision(first, second);
            first.Collide(collision, second, secondSubObject);
            collision.Normal = @event.Normal;
            collision.Impulse = @event.Impulse;
            second.Collide(collision, first, firstSubObject);
        }

        PhysicsSystem.ClearCollisions(CurrentSystem.GetId());
    }

    internal static void FindObject(GameObject? partner, uint part, ref ClientGameObject? gameObject, ref ushort subObject)
    {
        subObject = SubObjectIds.None;
        GameObject hit = partner ?? throw new InvalidOperationException("The collision has no partner object.");
        gameObject = ObjectDatabase.Find(Hierarchy.GetRoot(hit));
        if (gameObject == null)
        {
            return;
        }

        if (EquippedObject.Cast(gameObject) is not { } commonObject)
        {
            subObject = SubObjectIds.Root;
            return;
        }

        EngineInstance? instance = partner.PartToInstance(part);
        if (instance == null)
        {
            instance = partner.Instance;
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
