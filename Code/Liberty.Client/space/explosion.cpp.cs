
namespace Liberty.Client;
using static Liberty.Client.explosion_cpp;

public partial class Action_Explode : IAction
{
    public Action_Explode(Archetype.Explosion? arch, GameObject? obj, in Vector pos)
    {
        explosion = arch;
        @object = obj;
        position = pos;
        lifetime = 0.0f;
        elapsed = -1.0f;
        lastElapsed = -1.0f;
        lifetime = RandRange(explosion.lifetimeMin, explosion.lifetimeMax);
        go_off();
    }

    private bool due(float time)
    {
        if (time >= 0.0f)
        {
            return lastElapsed < time && elapsed >= time;
        }
        return lifetime <= 0.0f && (lastElapsed == -1.0f || elapsed - lastElapsed + lifetime > 0.0f);
    }

    private Archetype.Explosion? explosion;
    private GameObject? @object;
    private Vector position;
    private float lifetime;
    private float elapsed;
    private float lastElapsed;
}

public partial class Action_Explode
{
    private void push_all()
    {
        if (explosion.impulse <= 0.0f)
        {
            return;
        }

        GameObject? player = Space_GetPlayer();
        if (player != null && player.get_id() != @object.get_id())
        {
            push(player);
        }

        for (GameObject? other = ObjDB_First((int)OBJDB_OBJECT); other != null; other = other.next)
        {
            push(other);
        }
        for (GameObject? other = ObjDB_First((int)OBJDB_DYNAMIC_ASTEROID); other != null; other = other.next)
        {
            push(other);
        }
    }

    private void go_off()
    {
        push_all();

        if (explosion.hullDamage > 0.0f || explosion.energyDamage > 0.0f)
        {
            GameObject? player = Space_GetPlayer();
            if (player != null && player.get_id() != @object.get_id())
            {
                float radius = 0.0f;
                Vector center = default;
                player.get_physical_radius(ref radius, ref center);

                float reach = radius + explosion.radius;
                if ((position - center).MagnitudeSquared() < reach * reach && damageIndicator != null)
                {
                    damageIndicator.add_explosion(position, explosion.radius);
                }
            }
        }

        update(0.0f);
    }

    public override bool update(float dt)
    {
        if (@object.is_vanished())
        {
            return false;
        }

        lastElapsed = elapsed;
        if (elapsed == -1.0f)
        {
            elapsed = dt;
        }
        else
        {
            elapsed += dt;
        }
        lifetime -= dt;

        foreach (Archetype.Explosion.Effect effect in explosion.effects)
        {
            if (due(effect.time))
            {
                Transform transform = new Transform(@object.get_orientation(), position);
                basicEffectFactory.create(effect.effect, transform, @object.get_velocity(), null);
            }
        }

        if (explosion.innardsDebrisNum > 0.0f && due(explosion.innardsDebrisStartTime))
        {
            throw_innards();
        }

        if (due(-1.0f))
        {
            if (explosion.process != 2)
            {
                @object.set_vanished(true);
            }
            if (explosion.process == 0)
            {
                break_up();
            }
        }

        return lifetime > 0.0f;
    }

    private void push(GameObject? target)
    {
        CObject? cobj = CObject.cast(target);
        Vector center = cobj.get_center_of_mass();

        if ((center - position).MagnitudeSquared() < explosion.radius * explosion.radius)
        {
            Vector direction = center - position;
            if (direction.MagnitudeSquared() != 0.0f)
            {
                direction.Normalize();
            }
            else
            {
                direction = random_on_unit_sphere();
            }
            direction *= explosion.impulse;
            cobj.add_impulse(direction, position);
        }
    }

    private void break_up()
    {
        StdVector<CObject?> parts = new StdVector<CObject?>();
        detach_parts(@object.get_index(), (uint)explosion.numChildPieces, parts);

        foreach (CObject? part in parts)
        {
            if (part.hierarchy_radius() <= 0.0f)
            {
                part.Release();
                continue;
            }

            DebrisArch? type = PickDebrisType(explosion.debris);
            if (type == null)
            {
                continue;
            }

            if (part.physical == null)
            {
                PhySys.CreateParms parms = new PhySys.CreateParms();
                parms.mass = part.hierarchy_radius() * 200.0f;
                parms.system = StarSys_GetSystem();
                parms.collisionGroup = PhySys.GetCollisionGroup(CObject.cast(@object));
                PhySys.BuildIVP_Sphere(part, (float)(part.hierarchy_radius() * 0.65), parms);
            }
            Debris_Create(part, type);

            Vector center = @object.get_center_of_mass();
            Vector velocity = @object.get_velocity();
            Vector direction = PhySys.GetCenterOfMass(part) - center;
            if (direction.Magnitude() < 0.0001)
            {
                direction = random_on_unit_sphere();
            }
            float impulse = explosion.debrisImpulse;
            direction *= impulse / direction.Magnitude();
            direction += random_inside_sphere(impulse * 0.25f);
            PhySys.AddToVelocity(part, velocity);
            part.add_impulse(direction);
            PhySys.AddToAngularVelocityOS(part, random_inside_sphere(2.0f));
        }
    }

    private void detach_parts(int index, uint max, StdVector<CObject?> parts)
    {
        int child = DALib.Engine.GetInstanceChildNext(index, global::Liberty.Engine.Scene.EngineFlags.DontRecurse, global::Liberty.Engine.Scene.SceneEngine.InvalidIndex);
        if (child != global::Liberty.Engine.Scene.SceneEngine.InvalidIndex)
        {
            while (child != global::Liberty.Engine.Scene.SceneEngine.InvalidIndex)
            {
                detach_parts(child, max, parts);
                child = DALib.Engine.GetInstanceChildNext(index, global::Liberty.Engine.Scene.EngineFlags.DontRecurse, global::Liberty.Engine.Scene.SceneEngine.InvalidIndex);
            }
            return;
        }

        int parent = DALib.Engine.GetInstanceParent(index);
        if (parent == global::Liberty.Engine.Scene.SceneEngine.InvalidIndex)
        {
            return;
        }

        CObject? part = (CObject?)DALib.Engine.GetUserObject(index);
        CObject? parentObject = (CObject?)DALib.Engine.GetUserObject(parent);

        DALib.Engine.DestroyJoint(parent, index);
        if (part == parentObject)
        {
            if ((uint)parts.size() < max)
            {
                part = CObject.Alloc(CObject.Class.COBJECT_MASK);
                DALib.Engine.SetInstanceHandler(index, part);
                part.open(parentObject.get_archetype());
                parts.push_back(part);
            }
            else
            {
                DALib.Engine.DestroyInstance(index);
            }
        }
        else if ((uint)parts.size() < max)
        {
            if (part.animTechnique == CObject.ANIM_ATTACHED)
            {
                PhySys.DetachParms parms = new PhySys.DetachParms();
                parms.mass = part.hierarchy_radius() * 200.0f;
                PhySys.Detach(part, parms);
                part.enable_collisions_r(true);
            }
            else
            {
                PhySys.DeactivatePhysics(part);
            }
            parts.push_back(part);
        }
        else
        {
            part.Release();
        }
    }

    private void throw_innards()
    {
        float radius = CObject.cast(@object).hierarchy_radius();
        if (explosion.innardsDebrisRadius > 0.0f)
        {
            radius = explosion.innardsDebrisRadius;
        }

        int count = explosion.innardsDebrisObjects.size();
        if (count <= 0)
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR),
                "%s(%d) : *** ERROR: [Explosion] %s has innards_debris_num = %g, but has no 'innards_debris_object =' entries",
                "Lancer/space/explosion.cpp", 420, explosion.id.get_string(), (double)explosion.innardsDebrisNum);
            return;
        }

        for (int i = 0; i < explosion.innardsDebrisNum; i++)
        {
            ID_String name = explosion.innardsDebrisObjects[RandInt(count)];
            Vector offset = random_inside_sphere(radius);
            Vector pos = offset + position;
            Archetype.Root? arch = Archetype.GetSimple(Archetype.GetSimpleID(name));
            DebrisArch? type = PickDebrisType(explosion.debris);
            if (type == null || arch == null)
            {
                continue;
            }

            CObject? debris = CObject.cast(Debris_Create(arch, type, pos));
            PhySys.SetCollisionGroup(debris, PhySys.GetCollisionGroup(CObject.cast(@object)));
            ShapeDB_HookUpInstanceMaterials(debris.index);

            Vector velocity = offset;
            velocity.Resize((float)(frand() * (explosion.debrisImpulse * 2.0f)));
            velocity += @object.get_velocity();
            PhySys.AddToVelocity(debris, velocity);
            PhySys.AddToAngularVelocityOS(debris, random_inside_sphere(5.0f));
        }
    }
}

public static partial class Globals
{
    public static void Explosion_AddRef(Archetype.Explosion? explosion)
    {
        if (explosion == null)
        {
            return;
        }

        foreach (Archetype.Explosion.Effect effect in explosion.effects)
        {
            EffectArch? arch = EffectArch_Find(effect.effect.id);
            if (arch != null)
            {
                arch.AddRef(true);
            }
        }
        foreach (ref var name in explosion.innardsDebrisObjects)
        {
            Archetype.Root? root = Archetype.GetSimple(name.id);
            if (root != null)
            {
                root.load();
            }
        }
    }

    public static void Explosion_Release(Archetype.Explosion? explosion)
    {
        if (explosion == null)
        {
            return;
        }

        foreach (Archetype.Explosion.Effect effect in explosion.effects)
        {
            EffectArch? arch = EffectArch_Find(effect.effect.id);
            if (arch != null)
            {
                arch.Release();
            }
        }
        foreach (ref var name in explosion.innardsDebrisObjects)
        {
            Archetype.Root? root = Archetype.GetSimple(name.id);
            if (root != null)
            {
                root.Release();
            }
        }
    }

    public static IAction? Explosion_CreateAction(Archetype.Explosion? explosion, GameObject? @object, in Vector position)
    {
        return new Action_Explode(explosion, @object, position);
    }
}

internal static partial class explosion_cpp
{
    internal static int RandInt(int n)
    {
        return CRuntime.rand() * n / 32768;
    }

    internal static DebrisArch? PickDebrisType(StdVector<Archetype.Explosion.Debris> types)
    {
        float r = (float)frand();
        float sum = 0.0f;
        int index = -1;
        int count = types.size();

        for (int i = 0; i < count; i++)
        {
            sum += types[i].count;
            if (r < sum)
            {
                index = i;
                break;
            }
        }

        if (index == -1)
        {
            return Debris_DefaultArch();
        }

        DebrisArch? arch = Debris_FindArch(types[index].type.id);
        if (arch == null)
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: Exploding: Couldn't find debris_type[%s]. using default.",
                "Lancer/space/explosion.cpp", 76, types[index].type.get_string());
            return Debris_DefaultArch();
        }
        return arch;
    }
}
