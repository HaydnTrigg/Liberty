
using System.Collections.Generic;
namespace Liberty.Client;
using static System.FormattableString;
using static Liberty.Client.explosion_cpp;

public partial class Action_Explode : IAction
{
    public Action_Explode(Archetype.Explosion? arch, GameObject? @object, in Vector pos)
    {
        explosion = arch;
        this.@object = @object;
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
                    damageIndicator.add_explosion(position);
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
        List<CObject> parts = [];
        detach_parts(@object.get_index(), (uint)explosion.numChildPieces, parts);

        foreach (CObject part in parts)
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

    private void detach_parts(int index, uint max, List<CObject> parts)
    {
        int child = EngineHost.Engine.GetInstanceChildNext(index, global::Liberty.Engine.Scene.EngineFlags.DontRecurse, global::Liberty.Engine.Scene.SceneEngine.InvalidIndex);
        if (child != global::Liberty.Engine.Scene.SceneEngine.InvalidIndex)
        {
            while (child != global::Liberty.Engine.Scene.SceneEngine.InvalidIndex)
            {
                detach_parts(child, max, parts);
                child = EngineHost.Engine.GetInstanceChildNext(index, global::Liberty.Engine.Scene.EngineFlags.DontRecurse, global::Liberty.Engine.Scene.SceneEngine.InvalidIndex);
            }
            return;
        }

        int parent = EngineHost.Engine.GetInstanceParent(index);
        if (parent == global::Liberty.Engine.Scene.SceneEngine.InvalidIndex)
        {
            return;
        }

        CObject? part = (CObject?)EngineHost.Engine.GetUserObject(index);
        CObject? parentObject = (CObject?)EngineHost.Engine.GetUserObject(parent);

        EngineHost.Engine.DestroyJoint(parent, index);
        if (part == parentObject)
        {
            if ((uint)parts.Count < max)
            {
                part = CObject.Alloc(CObject.Class.COBJECT_MASK);
                EngineHost.Engine.SetInstanceHandler(index, part);
                part.open(parentObject.get_archetype());
                parts.Add(part);
            }
            else
            {
                EngineHost.Engine.DestroyInstance(index);
            }
        }
        else if ((uint)parts.Count < max)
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
            parts.Add(part);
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

        int count = explosion.innardsDebrisObjects.Count;
        if (count <= 0)
        {
            GameLog.Error(
                Invariant($"Lancer/space/explosion.cpp(420) : *** ERROR: [Explosion] {explosion.id.get_string()} has innards_debris_num = {(double)explosion.innardsDebrisNum:G6}, but has no 'innards_debris_object =' entries"));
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
                arch.AddRef();
            }
        }
        foreach (ID_String name in explosion.innardsDebrisObjects)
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
        foreach (ID_String name in explosion.innardsDebrisObjects)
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
        return GameRandom.Next(n);
    }

    internal static DebrisArch? PickDebrisType(IEnumerable<Archetype.Explosion.Debris> types)
    {
        float r = (float)frand();
        float sum = 0.0f;
        Archetype.Explosion.Debris? picked = null;
        foreach (Archetype.Explosion.Debris type in types)
        {
            sum += type.count;
            if (r < sum)
            {
                picked = type;
                break;
            }
        }

        if (picked == null)
        {
            return Debris_DefaultArch();
        }

        DebrisArch? arch = Debris_FindArch(picked.type.id);
        if (arch == null)
        {
            GameLog.Warning($"Lancer/space/explosion.cpp(76) : *** WARNING: Exploding: Couldn't find debris_type[{picked.type.get_string()}]. using default.");
            return Debris_DefaultArch();
        }
        return arch;
    }
}
