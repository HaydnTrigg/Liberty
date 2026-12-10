
namespace Liberty.Client;
using static Liberty.Client.CliFuseAction_cpp;

public partial class StartExplosionAction
{
    public override bool Read(INI_Reader ini)
    {
        while (ini.read_value())
        {
            if (ReadFuseActionValue(ini))
            {
                continue;
            }
            if (ini.is_value("explosion"))
            {
                explosion = new ID_String(ini.get_value_string());
            }
            else if (ini.is_value("hardpoint"))
            {
                hardpoint = new CacheString(ini.get_value_string());
            }
            else if (ini.is_value("pos_offset"))
            {
                posOffset = ReadVector(ini);
            }
        }
        return true;
    }

    protected virtual void CopyArchProperties(StartExplosionAction src)
    {
        base.CopyArchProperties(src);
        explosion = src.explosion;
        hardpoint = src.hardpoint;
        posOffset = src.posOffset;
    }

    public override void Trigger(uint id, ushort subObj)
    {
        if (!IsTriggered())
        {
            Archetype.Explosion? arch = Archetype.GetExplosion(explosion);
            if (arch != null && arch.process == EXPLOSION_PROCESS_NONE)
            {
                int parent = default;
                global::Liberty.Engine.Scene.HardpointInfo hp = default;
                if (FindHardpoint_OS(owner!.get_index(), hardpoint, ref parent, ref hp))
                {
                    HardpointToWorld(parent, ref hp);
                    IAction? action = Explosion_CreateAction(arch, owner, hp.Orientation * posOffset + hp.Point);
                    if (action != null)
                    {
                        owner.actions.add(action);
                    }
                }
            }
        }
        base.Trigger(id, subObj);
    }

    public override void UnTrigger(ushort subObj)
    {
        base.UnTrigger(subObj);
        if (triggeredSubObjs.empty())
        {
            triggered = false;
        }
    }

    public override int Load()
    {
        arch = Archetype.GetExplosion(explosion);
        if (arch != null)
        {
            Explosion_AddRef(arch);
        }
        return base.Load();
    }

    public override int UnLoad()
    {
        if (arch != null)
        {
            Explosion_Release(arch);
        }
        return base.UnLoad();
    }
}

public partial class StartCameraParticlesAction
{
    public override bool Read(INI_Reader ini)
    {
        while (ini.read_value())
        {
            if (!ReadFuseActionValue(ini) && ini.is_value("effect"))
            {
                effect = new ID_String(ini.get_value_string());
            }
        }
        return true;
    }

    protected virtual void CopyArchProperties(StartCameraParticlesAction src)
    {
        base.CopyArchProperties(src);
        effect = src.effect;
    }

    public override void Trigger(uint id, ushort subObj)
    {
        if (!IsTriggered())
        {
            cameraEffectFactory.create(effect, owner!.get_transform(), new Vector(0.0f, 0.0f, 0.0f), null);
        }
        base.Trigger(id, subObj);
    }

    public override void UnTrigger(ushort subObj)
    {
        base.UnTrigger(subObj);
        if (triggeredSubObjs.empty())
        {
            triggered = false;
        }
    }

    public override int Load()
    {
        arch = EffectArch_Find(effect.id);
        if (arch != null)
        {
            arch.AddRef(false);
        }
        return base.Load();
    }

    public override int UnLoad()
    {
        if (arch != null)
        {
            arch.Release();
        }
        return base.UnLoad();
    }
}

public partial class StartEffectAction
{
    protected override void Destruct()
    {
        instance.release();
        instance.Delete();
        base.Destruct();
    }

    public override bool Read(INI_Reader ini)
    {
        while (ini.read_value())
        {
            if (ReadFuseActionValue(ini))
            {
                continue;
            }
            if (ini.is_value("effect"))
            {
                effect = new ID_String(ini.get_value_string());
            }
            else if (ini.is_value("attached"))
            {
                attached = ini.get_value_bool(0);
            }
            else if (ini.is_value("hardpoint"))
            {
                Attachment attachment = new Attachment();
                attachment.hardpoint = new CacheString(ini.get_value_string());
                attachments.push_back(attachment);
            }
            else if (ini.is_value("pos_offset"))
            {
                if (!attachments.empty())
                {
                    Vector translation = ReadVector(ini);
                    attachments.back().offset.Translation = translation;
                }
                else
                {
                    ini.log_link("StartEffectAction::Read() pos_offset precedes any hardpoint.  Ignored.");
                }
            }
            else if (ini.is_value("ori_offset"))
            {
                if (!attachments.empty())
                {
                    float pitch = ini.get_value_float(0);
                    float roll = ini.get_value_float(1);
                    float yaw = ini.get_value_float(2);
                    attachments.back().offset.Orientation.SetOrientation(pitch, roll, yaw);
                }
                else
                {
                    ini.log_link("StartEffectAction::Read() ori_offset precedes any hardpoint.  Ignored.");
                }
            }
        }
        return true;
    }

    protected virtual void CopyArchProperties(StartEffectAction src)
    {
        base.CopyArchProperties(src);
        effect = src.effect;
        attached = src.attached;
        attachments.CopyFromDeep(src.attachments);
    }

    public override void Trigger(uint id, ushort subObj)
    {
        if (!IsTriggered())
        {
            int index = -1;
            Transform transform = Transform.Identity;
            bool found = false;

            if (attachments.empty())
            {
                index = owner!.get_index();
                found = true;
            }
            else
            {
                int count = attachments.size();
                int i = CRuntime.rand() * count / (CRuntime.RAND_MAX + 1);
                int start = i;
                do
                {
                    Attachment attachment = attachments[i];
                    if (CRuntime.StrICmp(attachment.hardpoint, ROOT_HARDPOINT) == 0)
                    {
                        index = owner!.get_index();
                        transform = attachment.offset;
                        found = true;
                    }
                    else
                    {
                        global::Liberty.Engine.Scene.HardpointInfo hp = default;
                        if (FindHardpoint_OS(owner!.get_index(), attachment.hardpoint, ref index, ref hp))
                        {
                            transform.Translation = hp.Orientation * attachment.offset.Translation + hp.Point;
                            transform.Orientation = hp.Orientation * attachment.offset.Orientation;
                            found = true;
                        }
                    }

                    if (++i == count)
                    {
                        i = 0;
                    }
                }
                while (i != start && !found);
            }

            if (found && attached && index != -1)
            {
                basicEffectFactory.create(effect, owner, index, transform, instance);
            }
            else if (found)
            {
                Transform world = DALib.Engine.GetTransform(index) * transform;
                basicEffectFactory.create(effect, world, owner!.get_velocity(), null);
            }
        }
        base.Trigger(id, subObj);
    }

    public override void UnTrigger(ushort subObj)
    {
        base.UnTrigger(subObj);
        if (triggeredSubObjs.empty())
        {
            if (!owner!.effects.remove(instance))
            {
                instance.release();
            }
            triggered = false;
        }
    }

    public override int Load()
    {
        arch = EffectArch_Find(effect.id);
        if (arch != null)
        {
            arch.AddRef(false);
        }
        return base.Load();
    }

    public override int UnLoad()
    {
        if (arch != null)
        {
            arch.Release();
        }
        return base.UnLoad();
    }
}

public partial class ClientImpulseAction
{
    public override bool Read(INI_Reader ini)
    {
        while (ini.read_value())
        {
            if (ReadFuseActionValue(ini))
            {
                continue;
            }
            if (ini.is_value("hardpoint"))
            {
                hardpoint = new CacheString(ini.get_value_string());
            }
            else if (ini.is_value("force"))
            {
                force = ini.get_value_float(0);
            }
            else if (ini.is_value("radius"))
            {
                radius = ini.get_value_float(0);
            }
            else if (ini.is_value("pos_offset"))
            {
                posOffset = ReadVector(ini);
            }
        }
        return true;
    }

    protected virtual void CopyArchProperties(ClientImpulseAction src)
    {
        base.CopyArchProperties(src);
        hardpoint = src.hardpoint;
        force = src.force;
        radius = src.radius;
        posOffset = src.posOffset;
    }

    public override void Trigger(uint id, ushort subObj)
    {
        if (!IsTriggered())
        {
            int parent = -1;
            global::Liberty.Engine.Scene.HardpointInfo hp = default;
            if (FindHardpoint_PS(owner!.get_index(), hardpoint, ref parent, ref hp))
            {
                HardpointToWorld(owner.get_index(), ref hp);
                Vector point = Matrix3.TransposeMultiply(hp.Orientation, posOffset) + hp.Point;

                if (radius > 0.0001 && force > 0.0001)
                {
                    for (GameObject? @object = ObjDB_First((int)OBJDB_OBJECT); @object != null; @object = @object.next)
                    {
                        CObject? cobj = CObject.cast(@object);
                        Vector impulse = cobj!.get_position() - point;
                        float distance = impulse.Magnitude();
                        if (force > 0.0f && distance < radius)
                        {
                            if (distance < 0.0001)
                            {
                                impulse = new Vector(0.0f, force, 0.0f);
                            }
                            else
                            {
                                impulse *= (float)((1.0 - distance / radius) * force / distance);
                            }
                            cobj.add_impulse(impulse);
                        }
                    }
                }
            }
        }
        base.Trigger(id, subObj);
    }
}

public partial class ClientIgniteFuseAction
{
    public override bool Read(INI_Reader ini)
    {
        while (ini.read_value())
        {
            if (!ReadFuseActionValue(ini) && ini.is_value("fuse"))
            {
                fuse = new ID_String(ini.get_value_string());
            }
        }
        return true;
    }

    protected virtual void CopyArchProperties(ClientIgniteFuseAction src)
    {
        base.CopyArchProperties(src);
        fuse = src.fuse;
    }

    public override int Load()
    {
        if (!loaded)
        {
            loaded = true;
            StdMap<uint, ClientFuse?> fuses = ClientFuseDB.GetFuses();
            StdMap<uint, ClientFuse?>.Iterator found = fuses.find(fuse.id);
            if (found != fuses.end() && found.Value.second != null)
            {
                found.Value.second.Load();
            }
        }
        return base.Load();
    }

    public override int UnLoad()
    {
        if (loaded)
        {
            loaded = false;
            StdMap<uint, ClientFuse?> fuses = ClientFuseDB.GetFuses();
            StdMap<uint, ClientFuse?>.Iterator found = fuses.find(fuse.id);
            if (found != fuses.end() && found.Value.second != null)
            {
                found.Value.second.UnLoad();
            }
        }
        return base.UnLoad();
    }
}

internal static partial class CliFuseAction_cpp
{
    internal const int EXPLOSION_PROCESS_NONE = 2;
    internal static readonly string? ROOT_HARDPOINT = "ROOT";

    internal static Vector ReadVector(INI_Reader ini)
    {
        Vector v = default;
        v.X = ini.get_value_float(0);
        v.Y = ini.get_value_float(1);
        v.Z = ini.get_value_float(2);
        return v;
    }
}
