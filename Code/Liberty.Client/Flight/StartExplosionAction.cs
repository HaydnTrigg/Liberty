namespace Liberty.Client.Flight;

public class StartExplosionAction : ClientFuseAction
{
    public StartExplosionAction()
    {
        PositionOffset = new Vector(0.0f, 0.0f, 0.0f);
        LoadedExplosion = null;
    }

    public override FuseAction? Clone()
    {
        StartExplosionAction action = new StartExplosionAction();
        action.CopyArchetypeProperties(this);
        return action;
    }

    protected IdString Explosion = new();
    protected CacheString Hardpoint = new();
    protected Vector PositionOffset;
    protected Archetype.Explosion? LoadedExplosion;

    public override bool Read(IniFileReader ini)
    {
        while (ini.ReadValue())
        {
            if (ReadFuseActionValue(ini))
            {
                continue;
            }
            if (ini.IsValue("explosion"))
            {
                Explosion = new IdString(ini.GetValueString());
            }
            else if (ini.IsValue("hardpoint"))
            {
                Hardpoint = new CacheString(ini.GetValueString());
            }
            else if (ini.IsValue("pos_offset"))
            {
                PositionOffset = ReadVector(ini);
            }
        }
        return true;
    }

    protected virtual void CopyArchetypeProperties(StartExplosionAction source)
    {
        base.CopyArchetypeProperties(source);
        Explosion = source.Explosion;
        Hardpoint = source.Hardpoint;
        PositionOffset = source.PositionOffset;
    }

    public override void Trigger(uint id, ushort subObject)
    {
        if (!IsTriggered())
        {
            Archetype.Explosion? explosion = Archetype.GetExplosion(Explosion);
            if (explosion != null && explosion.Process == ExplosionAction.ProcessNone)
            {
                int parent = default;
                global::Liberty.Engine.Scene.HardpointInfo placement = default;
                if (Hierarchy.FindHardpointInObjectSpace(Owner!.GetIndex(), Hardpoint, ref parent, ref placement))
                {
                    Hierarchy.HardpointToWorld(parent, ref placement);
                    ObjectAction? action = ExplosionAction.Create(explosion, Owner, placement.Orientation * PositionOffset + placement.Point);
                    if (action != null)
                    {
                        Owner.Actions.Add(action);
                    }
                }
            }
        }
        base.Trigger(id, subObject);
    }

    public override void Untrigger(ushort subObject)
    {
        base.Untrigger(subObject);
        if (TriggeredSubObjects.Count == 0)
        {
            Triggered = false;
        }
    }

    public override int Load()
    {
        LoadedExplosion = Archetype.GetExplosion(Explosion);
        if (LoadedExplosion != null)
        {
            ExplosionResources.AddReference(LoadedExplosion);
        }
        return base.Load();
    }

    public override int Unload()
    {
        if (LoadedExplosion != null)
        {
            ExplosionResources.Release(LoadedExplosion);
        }
        return base.Unload();
    }
}
