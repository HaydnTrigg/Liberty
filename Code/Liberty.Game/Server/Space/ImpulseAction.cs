namespace Liberty.Game.Server.Space;

public class ImpulseAction : ServerFuseAction
{
    public ImpulseAction()
    {
        Force = 0.0f;
        Radius = 0.0f;
        Damage = 0.0f;
        PositionOffset = new Vector(0.0f, 0.0f, 0.0f);
    }

    protected internal CacheString Hardpoint = new();
    protected internal float Force;
    protected internal float Radius;
    protected internal float Damage;
    protected internal Vector PositionOffset;

    public override FuseAction Clone()
    {
        ImpulseAction action = new ImpulseAction();
        action.CopyArchetypeProperties(this);
        return action;
    }

    public override bool Read(IniFileReader ini)
    {
        while (ini.ReadValue())
        {
            if (ReadFuseActionValue(ini))
            {
                continue;
            }

            if (ini.IsValue("hardpoint"))
            {
                Hardpoint = new CacheString(ini.GetValueString());
            }
            else if (ini.IsValue("force"))
            {
                Force = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("radius"))
            {
                Radius = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("damage"))
            {
                Damage = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("pos_offset"))
            {
                float z = ini.GetValueFloat(2);
                float y = ini.GetValueFloat(1);
                float x = ini.GetValueFloat(0);
                PositionOffset = new Vector(x, y, z);
            }
        }
        return true;
    }

    public override void Trigger(ObjectId @object, ushort subObject)
    {
        if (!IsTriggered())
        {
            ServerObject? found = null;
            StarSystem? system = null;
            int parent = -1;
            global::Liberty.Engine.Scene.HardpointInfo hardpoint = default;
            if (ServerSpace.FindObject(RequiredOwner.GetId(), ref found, ref system) && system != null &&
                Hierarchy.FindHardpointInParentSpace(RequiredOwner.GetIndex(), Hardpoint, ref parent, ref hardpoint))
            {
                Hierarchy.HardpointToWorld(RequiredOwner.GetIndex(), ref hardpoint);
                Vector position = Matrix3.TransposeMultiply(hardpoint.Orientation, PositionOffset) + hardpoint.Point;

                Archetype.Explosion explosion = new Archetype.Explosion(new IdString("FuseImpulse"));
                explosion.Radius = Radius;
                explosion.Impulse = Force;
                explosion.HullDamage = Damage;

                ExplosionDamageEvent @event = new ExplosionDamageEvent { Explosion = explosion };
                @event.AttackerId = RequiredOwner.GetId();
                @event.SourceId = RequiredOwner.GetId();
                @event.Cause = DamageCause.Fuse;
                @event.Position = position;
                system.Explosion(@event);
            }
        }
        base.Trigger(@object, subObject);
    }

    protected internal void CopyArchetypeProperties(ImpulseAction other)
    {
        base.CopyArchetypeProperties(other);
        Hardpoint = other.Hardpoint;
        Force = other.Force;
        Radius = other.Radius;
        Damage = other.Damage;
        PositionOffset = other.PositionOffset;
    }
}
