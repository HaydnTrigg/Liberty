
namespace Liberty.Game.Common;
using static Liberty.Game.Common.physys_cpp;

public partial class PhysicalSystem : IClone<PhysicalSystem>
{
    public uint system;
    public global::Liberty.Physics.PhysicsWorld? world;
    public StdVector<PhySys.CollisionEvent> collisions = new(() => new PhySys.CollisionEvent());
    public StdSet<CObject?> moving = new();
    public int refCount;
    public double unstepped;

    public PhysicalSystem Clone()
    {
        PhysicalSystem copy = new(system);
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(PhysicalSystem other)
    {
        system = other.system;
        world = other.world;
        collisions.clear();
        foreach (PhySys.CollisionEvent e in other.collisions)
        {
            PhySys.CollisionEvent copy = new();
            copy.objA = e.objA;
            copy.objB = e.objB;
            copy.partA = e.partA;
            copy.partB = e.partB;
            copy.position = e.position;
            copy.normal = e.normal;
            copy.impulse = e.impulse;
            collisions.push_back(copy);
        }
        moving.CopyFrom(other.moving);
        refCount = other.refCount;
        unstepped = other.unstepped;
    }
}

public static partial class PhySys
{
    public partial class Phantom
    {
        public global::Liberty.Physics.PhysicsPhantom? handle;
        public PhySys.CObjectCB? callback;
        public CObject? attached;
        public uint system;
    }
}

public static partial class PhySys
{
    public static void UpdateJointsR(int parent, CObject? owner)
    {
        if (parent == -1)
        {
            return;
        }

        Transform parent_transform = DALib.Engine.GetTransform(parent);

        for (int child = DALib.Engine.GetInstanceChildNext(parent, global::Liberty.Engine.Scene.EngineFlags.DontRecurse, -1);
            child != -1; child = DALib.Engine.GetInstanceChildNext(parent, global::Liberty.Engine.Scene.EngineFlags.DontRecurse, child))
        {
            if ((CObject?)DALib.Engine.GetUserObject(child) == owner)
            {
                Transform transform = parent_transform;
                ApplyJoint(ref transform, child);
                DALib.Engine.SetTransform(child, transform);
                float radius;
                Vector center;
                DALib.Engine.GetInstanceBoundingSphere(child, global::Liberty.Engine.Scene.EngineFlags.DontRecurse, out radius, out center);
                DALib.Engine.SetInstanceBoundingSphere(child, global::Liberty.Engine.Scene.EngineFlags.DontRecurse, radius, center);
                UpdateJointsR(child, owner);
            }
        }
    }

    public static bool AnyActive()
    {
        return !systems.empty();
    }

    public static void BuildIVP_Real(CObject? @object, PhySys.CreateParms parms)
    {
        int instance = @object!.index;
        DALib.Engine.SetUserObject(instance, @object);
        global::Liberty.Engine.Scene.PartName name = DALib.Engine.GetInstancePartName(instance);
        uint id = name.Crc;
        AddPart(@object, id, instance);

        PhyArch.Part? part = @object.get_archetype()!.get_phy_part(id);
        if (part == null)
        {
            part = PhyArch.GetDefaultPart();
        }
        BuildPartIVP_Real(@object, part, parms);

        if (@object.physical == null)
        {
            COMMON_ERROR("Common/physys.cpp", 685, "BuildIVP_Real(): failed to create ivp_real for part (%s) in file (%s).", name.Name != null ? name.Name : "",
                @object.get_archetype()!.archName.get_string());
            return;
        }

        CreateParms child_parms = parms.Clone();
        child_parms.unmoveable = false;
        if (parms.animTechnique == 1)
        {
            child_parms.mass = GOLEM_CHILD_MASS;
            child_parms.linearDamping = GOLEM_CHILD_LINEAR_DAMP;
            child_parms.angularDamping = GOLEM_CHILD_ANGULAR_DAMP;
        }
        else if (parms.animTechnique == 2)
        {
            child_parms.mass = 1.0f;
            child_parms.linearDamping = DEFAULT_LINEAR_DAMPING;
            child_parms.angularDamping = DEFAULT_ANGULAR_DAMPING;
        }

        for (int child = DALib.Engine.GetInstanceChildNext(instance, global::Liberty.Engine.Scene.EngineFlags.DontRecurse, -1);
            child != -1; child = DALib.Engine.GetInstanceChildNext(instance, global::Liberty.Engine.Scene.EngineFlags.DontRecurse, child))
        {
            BuildChildIVP_Real(@object, child, child_parms);
        }

        if (parms.collisionState)
        {
            @object.enable_collisions_r(true);
        }
    }

    public static void BuildIVP_Sphere(CObject? @object, float radius, PhySys.CreateParms parms)
    {
        global::Liberty.Physics.PhysicsBodyParms body = BodyParms(parms, false);
        body.Unmoveable = parms.unmoveable;

        PhysicalSystem system = systems.find(parms.system).Value.second;
        @object!.physical = system.create_ball(@object.get_position(), @object.get_orientation(), radius, body, @object);
        @object.system = system.system;

        if (parms.collisionState && @object.physical != null)
        {
            @object.collisionStateManager = new PhyCollisionStateManager(@object);
            @object.collisionStateManager.enable_collisions(true, true);
        }

        DALib.Engine.SetUserObject(@object.get_index(), @object);
    }

    public static void Startup(uint system)
    {
        if (systems.empty())
        {
            global::Liberty.Physics.PhysicsCallbacks.Set(callbacks);
        }

        systems.try_emplace(system, new PhysicalSystem(system)).first.Value.second.startup();
    }

    public static void Shutdown(uint system)
    {
        StdMap<uint, PhysicalSystem>.Iterator it = systems.find(system);
        if (it != systems.end())
        {
            PhysicalSystem ps = it.Value.second;
            if (--ps.refCount == 0)
            {
                ps.world!.Destroy();
                ps.world = null;
            }
            if (ps.refCount == 0)
            {
                systems.erase(it);
            }
        }
    }

    public static void Update(uint system, float delta)
    {
        if (!ProfileOn())
        {
            systems.find(system).Value.second.update(delta);
            return;
        }

        long started = global::System.Diagnostics.Stopwatch.GetTimestamp();
        systems.find(system).Value.second.update(delta);
        ProfileUpdate(started);
    }

    public static void GetCollisions(uint system, out global::System.ReadOnlySpan<PhySys.CollisionEvent> events)
    {
        PhysicalSystem ps = systems.find(system).Value.second;
        events = ps.collisions.data();
    }

    public static uint MovingObjectCount(uint system)
    {
        return (uint)systems.find(system).Value.second.moving.size();
    }

    public static void GenerateCollisions(CBeam? beam)
    {
        Vector direction = beam!.get_position() - beam.get_last_pos();
        float length = direction.Magnitude();
        if (length > 0.0001)
        {
            PhysicalSystem ps = systems.find(beam.get_object_database()!.get_system()!.get_id()).Value.second;
            direction = direction * (1.0f / length);
            ps.generate_collisions(beam, direction, length);
        }
    }

    public static int FindRayCollisions(uint system, in Vector from, in Vector to, PhySys.RayHit[] hits)
    {
        StdMap<uint, PhysicalSystem>.Iterator it = systems.find(system);
        if (it == systems.end())
        {
            return 0;
        }
        return it.Value.second.find_ray_collisions(from, to, hits);
    }

    public static int FindRayIntersect(CObject? @object, in Vector from, in Vector to, PhySys.RayHit[] hits)
    {
        int max_hits = hits.Length;
        Vector direction = to - from;
        float length = direction.Magnitude();
        direction = direction * (1.0f / length);

        StdVector<global::Liberty.Physics.PhysicsRayHit> ray_hits = new(max_hits > 0 ? max_hits : 1);
        Vector start = from;
        Vector ray_direction = direction;
        int count = @object!.physical!.RayHits(start, ray_direction, length, ray_hits.data()[..max_hits]);
        for (int i = 0; i < count; i++)
        {
            CObject? hit_object = (CObject?)ray_hits[i].User;
            hits[i].@object = hit_object;
            hits[i].position = from + direction * ray_hits[i].Distance;
            hits[i].normal = hit_object!.get_orientation() * ray_hits[i].NormalOS;
            hits[i].part = ray_hits[i].Part;
        }
        return count;
    }

    public static int FindSphereCollisions(uint system, in Vector center, float radius, CObject?[] objects)
    {
        return systems.find(system).Value.second.find_sphere_collisions(center, radius, objects);
    }

    public static CObject? DetachPart(int instance, PhySys.DetachParms parms)
    {
        DALib.Engine.DestroyJoint(DALib.Engine.GetInstanceParent(instance), instance);
        CObject? @object = (CObject?)DALib.Engine.GetUserObject(instance);
        if (@object!.index == instance)
        {
            Detach(@object, parms);
            return @object;
        }
        return MakeDetachedPart(@object, instance, parms);
    }

    public static void DestroyPart(int instance)
    {
        DALib.Engine.DestroyJoint(DALib.Engine.GetInstanceParent(instance), instance);
        CObject? @object = (CObject?)DALib.Engine.GetUserObject(instance);
        if (@object!.index == instance)
        {
            @object.Release();
            return;
        }

        for (StdVector<CObject.PartInstance>.Iterator it = @object.parts.begin(); it != @object.parts.end(); )
        {
            if (IsDescendant(instance, it.Value.inst))
            {
                it = @object.parts.erase(it);
            }
            else
            {
                ++it;
            }
        }
        DALib.Engine.DestroyInstance(instance);
    }

    public static void ReMakePhysicalR(CObject? @object, PhySys.CreateParms parms, float radius)
    {
        ReMakePhysical(@object, parms, radius);
        if (parms.collisionState)
        {
            @object!.enable_collisions_r(true);
        }
    }

    public static void UnMakePhysicalR(CObject? @object)
    {
        UnMakeObjectR(@object);
    }

    public static int CreatePhantom(PhySys.PhantomParms parms, in Vector extents, ref object? handle)
    {
        global::Liberty.Physics.PhysicsPhantomParms templ = PhantomTemplate(parms);
        PhysicalSystem system = systems.find(parms.system).Value.second;
        Phantom phantom = NewPhantom(parms)!;
        Vector half_extents = extents;
        phantom.handle = global::Liberty.Physics.PhysicsPhantom.CreateBox(system.world!, templ, half_extents, parms.callback != null ? phantom : null);
        handle = phantom;
        return 0;
    }

    public static int CreatePhantom(PhySys.PhantomParms parms, float radius, ref object? handle)
    {
        global::Liberty.Physics.PhysicsPhantomParms templ = PhantomTemplate(parms);
        PhysicalSystem system = systems.find(parms.system).Value.second;
        Phantom phantom = NewPhantom(parms)!;
        phantom.handle = global::Liberty.Physics.PhysicsPhantom.CreateBall(system.world!, templ, radius, parms.callback != null ? phantom : null);
        handle = phantom;
        return 0;
    }

    public static int CreatePhantom(PhySys.PhantomParms parms, PhyArch.Part part, ref object? handle)
    {
        if (part.surface == null)
        {
            COMMON_WARNING("Common/physys.cpp", 928, "%s", "Failed to create Phantom surface.");
            handle = null;
            return 1;
        }

        global::Liberty.Physics.PhysicsPhantomParms templ = PhantomTemplate(parms);
        PhysicalSystem system = systems.find(parms.system).Value.second;
        Phantom phantom = NewPhantom(parms)!;
        phantom.handle = global::Liberty.Physics.PhysicsPhantom.CreateShape(system.world!, templ, part.surface, parms.callback != null ? phantom : null);
        handle = phantom;
        return 0;
    }

    public static void DestroyPhantom(object? handle)
    {
        Phantom? phantom = (Phantom?)handle;
        if (phantom == null)
        {
            return;
        }

        if (phantom.attached != null)
        {
            StdList<object?> phantoms = phantom.attached.phantoms;
            for (StdList<object?>.Iterator it = phantoms.begin(); it != phantoms.end(); ++it)
            {
                if (it.Value == handle)
                {
                    phantoms.erase(it);
                    break;
                }
            }
        }
        phantom.handle!.Destroy();
    }

    public static bool GetCollisionStatePhantom(object? handle)
    {
        Phantom? phantom = (Phantom?)handle;
        if (phantom != null && phantom.handle != null)
        {
            return phantom.handle.GetCollision();
        }
        return false;
    }

    public static void SetCollisionStatePhantom(object? handle, bool on)
    {
        Phantom? phantom = (Phantom?)handle;
        if (phantom != null)
        {
            phantom.handle!.SetCollision(on);
        }
    }

    public static int AttachPhantom(CObject? @object, object? handle)
    {
        Phantom? phantom = (Phantom?)handle;
        if (phantom == null)
        {
            return 1;
        }
        DetachPhantom(handle);

        Vector position = phantom.handle!.GetPosition();
        float distance = (@object!.get_position() - position).Magnitude();
        phantom.handle.Attach(@object.physical!, distance);
        @object.phantoms.push_back(handle);
        phantom.attached = @object;
        return 0;
    }

    public static int DetachPhantom(object? handle)
    {
        Phantom? phantom = (Phantom?)handle;
        if (phantom == null || phantom.attached == null)
        {
            return 1;
        }

        CObject @object = phantom.attached;
        phantom.attached = null;
        @object.phantoms.remove(handle);

        phantom.handle!.Detach(@object.physical!.GetGroup());
        return 0;
    }

    public static int SetPhantomPosition(object? handle, in Vector position)
    {
        Phantom? phantom = (Phantom?)handle;
        if (phantom == null)
        {
            return 1;
        }

        Vector p = position;
        phantom.handle!.SetPosition(p);
        return 0;
    }

    public static int GetPhantomPosition(object? handle, ref Vector position)
    {
        Phantom? phantom = (Phantom?)handle;
        if (phantom == null)
        {
            return 1;
        }

        Vector p = phantom.handle!.GetPosition();
        position = p;
        return 0;
    }

    public static bool GetClosestPhantomIntruderPos(object? handle, uint types, uint ignore, ref CSimple? closest, ref Vector position)
    {
        Phantom? phantom = (Phantom?)handle;
        if (phantom == null)
        {
            return false;
        }

        StdVector<global::Liberty.Physics.PhysicsIntruder> intruders = new(16);
        int count = phantom.handle!.Intruders(intruders.data());
        if (count > intruders.size())
        {
            intruders.resize(count);
            count = phantom.handle.Intruders(intruders.data());
        }

        float best = float.MaxValue;
        for (int i = 0; i < count; i++)
        {
            CSimple? simple = CSimple.cast(GetRoot((CObject?)intruders[i].User));
            if (simple == null || (simple.type & types) == 0 || simple.id == ignore)
            {
                continue;
            }
            if (intruders[i].QuadDistance < best)
            {
                best = intruders[i].QuadDistance;
                position = intruders[i].Closest;
                closest = simple;
            }
        }
        return best < float.MaxValue;
    }
}

public partial class PhysicalSystem
{
    public PhysicalSystem(uint system)
    {
        this.system = system;
        world = null;
        refCount = 0;
        unstepped = 0.0;
    }

    public void create_polygon(CObject? @object, in global::Liberty.Physics.PhysicsBodyParms parms)
    {
        Vector position = @object!.get_position();
        Quaternion rotation = new Quaternion(@object.get_orientation());
        @object.physical = global::Liberty.Physics.PhysicsBody.CreatePolygon(world!, @object.multipart!, parms, position, rotation, @object);
        @object.system = system;
    }

    public global::Liberty.Physics.PhysicsBody? create_ball(in Vector position, in Matrix3 orientation, float radius, in global::Liberty.Physics.PhysicsBodyParms parms, CObject? @object)
    {
        Vector ball_position = position;
        Quaternion rotation = new Quaternion(orientation);
        return global::Liberty.Physics.PhysicsBody.CreateBall(world!, radius, parms, ball_position, rotation, @object);
    }

    public void startup()
    {
        if (refCount++ != 0)
        {
            return;
        }

        global::Liberty.Physics.PhysicsWorldParms parms = new();
        parms.SimRate = PhySys.PHYSICAL_SIM_RATE;
        parms.MaxSpawnedMindists = PhySys.MAX_SPAWNED_MINDIST_COUNT;
        parms.MaxVelocity = PhySys.ANOM_LIMITS_MAX_VELOCITY;
        parms.MaxAngularVelocityPerPsi = PhySys.ANOM_LIMITS_MAX_ANGULAR_VELOCITY_PER_PSI;
        parms.Friction = PhySys.MATERIAL_FRICTION;
        parms.Elasticity = PhySys.MATERIAL_ELASTICITY;
        parms.MinTimeBetweenCollisions = PhySys.MIN_TIME_BETWEEN_COLLISIONS;
        parms.LookAheadWorld[0] = PhySys.RMGR_LOOK_AHEAD_TIME_WORLD;
        parms.LookAheadWorld[1] = PhySys.RMGR_LOOK_AHEAD_MAX_RADIUS_WORLD;
        parms.LookAheadWorld[2] = PhySys.RMGR_LOOK_AHEAD_MIN_DISTANCE_WORLD;
        parms.LookAheadWorld[3] = PhySys.RMGR_LOOK_AHEAD_MAX_DISTANCE_WORLD;
        parms.LookAheadWorld[4] = PhySys.RMGR_LOOK_AHEAD_MIN_SECONDS_WORLD;
        parms.LookAheadIntra[0] = PhySys.RMGR_LOOK_AHEAD_TIME_INTRA;
        parms.LookAheadIntra[1] = PhySys.RMGR_LOOK_AHEAD_MAX_RADIUS_INTRA;
        parms.LookAheadIntra[2] = PhySys.RMGR_LOOK_AHEAD_MIN_DISTANCE_INTRA;
        parms.LookAheadIntra[3] = PhySys.RMGR_LOOK_AHEAD_MAX_DISTANCE_INTRA;
        parms.LookAheadIntra[4] = PhySys.RMGR_LOOK_AHEAD_MIN_SECONDS_INTRA;
        world = global::Liberty.Physics.PhysicsWorld.Create(parms, this);
    }

    public void update(float delta)
    {
        collisions.clear();
        if (!SinglePlayer())
        {
            unstepped += delta;
            if (unstepped > MIN_TIME_STEP)
            {
                while (unstepped > MAX_TIME_STEP)
                {
                    world!.Simulate((float)MAX_TIME_STEP);
                    unstepped -= MAX_TIME_STEP;
                    foreach (CObject? @object in moving)
                    {
                        UpdateObject(@object);
                    }
                }
                if (unstepped > 1e-5f)
                {
                    world!.Simulate((float)unstepped);
                }
                unstepped = 0.0;
            }
        }
        else
        {
            if (delta > MAX_TIME_STEP)
            {
                delta = (float)MAX_TIME_STEP;
            }
            world!.Simulate(delta);
        }

        foreach (CObject? @object in moving)
        {
            UpdateObject(@object);
        }
    }

    public void generate_collisions(CBeam? beam, in Vector direction, float length)
    {
        string group = beam!.collisionGroup;
        Vector start = beam.get_last_pos();
        if (PhySys.BULLET_LENGTH_FUDGE * 0.5f < length)
        {
            length += PhySys.BULLET_LENGTH_FUDGE;
            start = start - direction * PhySys.BULLET_LENGTH_FUDGE * 0.5f;
        }

        Vector ray_start = start;
        Vector ray_direction = direction;
        global::Liberty.Physics.PhysicsBeamHit hit;
        if (!world!.BeamHit(ray_start, ray_direction, length, group, out hit))
        {
            return;
        }

        PhySys.CollisionEvent collision = new();
        collision.objA = (CObject?)hit.User;
        collision.partA = hit.Part;
        collision.objB = beam;
        collision.partB = 0;
        beam.set_position(start + direction * hit.Distance);
        collision.position = beam.get_position();
        collision.normal = hit.NormalWS;
        collision.impulse = beam.get_velocity() - hit.SurfaceSpeedWS;
        collisions.push_back(collision);
    }

    public int find_ray_collisions(in Vector from, in Vector to, PhySys.RayHit[] hits)
    {
        int max_hits = hits.Length;
        Vector dir = to - from;
        float length = dir.Magnitude();
        dir = dir / length;

        StdVector<global::Liberty.Physics.PhysicsRayHit> ray_hits = new(max_hits > 0 ? max_hits : 1);
        Vector start = from;
        Vector direction = dir;
        int count = world!.RayHits(start, direction, length, ray_hits.data()[..max_hits]);
        for (int i = 0; i < count; i++)
        {
            CObject? @object = (CObject?)ray_hits[i].User;
            hits[i].@object = @object;
            hits[i].position = from + dir * ray_hits[i].Distance;
            hits[i].normal = @object!.get_orientation() * ray_hits[i].NormalOS;
            hits[i].part = ray_hits[i].Part;
        }
        return count;
    }

    public int find_sphere_collisions(in Vector center, float radius, CObject?[] objects)
    {
        int max_objects = objects.Length;
        StdVector<object?> users = new(max_objects > 0 ? max_objects : 1);
        Vector sphere_center = center;
        int count = world!.Sphere(sphere_center, radius, users.data()[..max_objects]);
        for (int i = 0; i < count; i++)
        {
            objects[i] = (CObject?)users[i];
        }
        return count;
    }
}

internal static partial class physys_cpp
{
    internal const double MAX_TIME_STEP = 0.0999;
    internal const double MIN_TIME_STEP = 0.0051;

    public partial class UpdateProfile
    {
        public int every = -1;
        public long updates = 0;
        public long total;
        public long window;
        public long longest;
        public long frequency;
    }

    internal static UpdateProfile profile = new();

    internal static bool ProfileOn()
    {
        if (profile.every < 0)
        {
            string? value = global::Liberty.Platform.Settings.GetValue("Physics", "Profile");
            profile.every = value != null ? CRuntime.atoi(Text.Fit(value, 15)) : 0;
            profile.every = profile.every > 0 ? profile.every : 0;
            profile.frequency = global::System.Diagnostics.Stopwatch.Frequency;
        }
        return profile.every > 0;
    }

    internal static void ProfileUpdate(long started)
    {
        long ended = global::System.Diagnostics.Stopwatch.GetTimestamp();
        long ticks = ended - started;
        profile.total += ticks;
        profile.window += ticks;
        profile.longest = ticks > profile.longest ? ticks : profile.longest;
        if (++profile.updates % profile.every == 0)
        {
            double ms = 1000.0 / (double)profile.frequency;
            string text = Text.Fit(CFormat.Swprintf("PhySys::Update: %lld updates, %.3f ms mean of the last %d, %.3f ms mean, %.3f ms longest",
                profile.updates, (double)profile.window * ms / profile.every, profile.every,
                (double)profile.total * ms / (double)profile.updates,
                (double)profile.longest * ms), 199);
            global::Liberty.Platform.Log.Write(global::Liberty.Platform.LogSeverity.Notice, global::Liberty.Platform.Log.GeneralKind, text, global::Liberty.Platform.LogStyle.Normal);
            profile.window = 0;
        }
    }

    internal static StdMap<uint, PhysicalSystem> systems = new();

    internal static bool Filter(object? userA, object? userB)
    {
        return PhySys.m_pCollisionFilter == null || PhySys.m_pCollisionFilter((CObject?)userA, (CObject?)userB);
    }

    internal static void ObjectEvent(object? worldUser, object? user, global::Liberty.Physics.PhysicsObjectEvent @event)
    {
        PhysicalSystem system = (PhysicalSystem)worldUser!;
        CObject? @object = (CObject?)user;
        switch (@event)
        {
            case global::Liberty.Physics.PhysicsObjectEvent.Revived:
                if (@object != null)
                {
                    system.moving.insert(@object);
                }
                break;

            case global::Liberty.Physics.PhysicsObjectEvent.Frozen:
                system.moving.erase(@object);
                break;

            case global::Liberty.Physics.PhysicsObjectEvent.Deleted:
                if (@object != null)
                {
                    system.moving.erase(@object);
                }
                break;
        }
    }

    internal static void Collision(object? worldUser, in global::Liberty.Physics.PhysicsCollision @event)
    {
        PhysicalSystem system = (PhysicalSystem)worldUser!;
        PhySys.CollisionEvent collision = new();
        collision.objA = (CObject?)@event.UserA;
        collision.objB = (CObject?)@event.UserB;
        if (collision.objA != null && collision.objB != null)
        {
            collision.partA = @event.PartA;
            collision.partB = @event.PartB;
            collision.position = @event.Position;
            collision.normal = @event.Normal;
            collision.impulse = @event.Speed;
            system.collisions.push_back(collision);
        }
        if (CProjectile.cast(collision.objA) != null)
        {
            collision.objA!.physical!.DisableSimulation();
            collision.objA.enable_collisions_r(false);
        }
        if (CProjectile.cast(collision.objB) != null)
        {
            collision.objB!.physical!.DisableSimulation();
            collision.objB.enable_collisions_r(false);
        }
    }

    internal static void PhantomEvent(object? phantomUser, object? objectUser, bool entered)
    {
        PhySys.Phantom phantom = (PhySys.Phantom)phantomUser!;
        CObject? @object = (CObject?)objectUser;
        if (entered)
        {
            phantom.callback!.enter(@object);
        }
        else
        {
            phantom.callback!.leave(@object);
        }
    }

    internal static bool PartPresent(object? shapeUser, uint part)
    {
        return ((CObject)shapeUser!).part_to_inst(part) != -1;
    }

    internal static void ControllerStep(object? controllerUser, float delta)
    {
        ((PhySys.Controller)controllerUser!).simulate(delta);
    }

    internal static void RemotePredict(object? golemUser, float delta, out Vector position, out Vector velocity, out Quaternion orientation)
    {
        ((CRemotePhysicsController)golemUser!).Predict(delta, out position, out velocity, out orientation);
    }

    internal static readonly global::Liberty.Physics.PhysicsCallbackTable callbacks = new(Filter, ObjectEvent, Collision, PhantomEvent, PartPresent, ControllerStep, RemotePredict);

    internal static void ApplyJoint(ref Transform transform, int child)
    {
        global::Liberty.Engine.Scene.JointInfo? info = DALib.Engine.GetJointInfo(child);
        Matrix3 orientation = transform.Orientation;
        ref Matrix3 rotation = ref transform.Orientation;

        switch (info!.Value.Type)
        {
            case global::Liberty.Engine.Scene.JointType.Revolute:
            {
                float angle = 0.0f;
                DALib.Engine.GetJointState(child, global::Liberty.Engine.Scene.JointStateType.Basic, new global::System.Span<float>(ref angle));

                float half_angle = angle * 0.5f;
                float sine = (float)global::System.Math.Sin((double)half_angle) / info.Value.Axis.Magnitude();
                Quaternion q = default;
                q.W = (float)global::System.Math.Cos((double)half_angle);
                Vector v = info.Value.Axis * sine;
                q.X = v.X;
                q.Y = v.Y;
                q.Z = v.Z;

                rotation = rotation * (new Matrix3(q) * info.Value.RelativeOrientation);
                transform.Translation = transform.Translation + (orientation * info.Value.ParentPoint - rotation * info.Value.ChildPoint);
                break;
            }

            case global::Liberty.Engine.Scene.JointType.Fixed:
                rotation = rotation * info.Value.RelativeOrientation;
                transform.Translation = transform.Translation + orientation * info.Value.ChildPoint;
                break;

            case global::Liberty.Engine.Scene.JointType.Prismatic:
            {
                float offset = 0.0f;
                DALib.Engine.GetJointState(child, global::Liberty.Engine.Scene.JointStateType.Basic, new global::System.Span<float>(ref offset));
                rotation = rotation * info.Value.RelativeOrientation;
                transform.Translation = transform.Translation + (orientation * (info.Value.ParentPoint + info.Value.Axis * offset) - rotation * info.Value.ChildPoint);
                break;
            }

            default:
                break;
        }
    }

    internal static void AddPart(CObject? @object, uint id, int instance)
    {
        CObject.PartInstance part = new();
        part.part = id;
        part.inst = instance;
        part.shield = false;
        @object!.parts.push_back(part);
    }

    internal static void CopyGroup(ref string target, string? group)
    {
        target = Text.Fit(group, 8);
    }

    internal static global::Liberty.Physics.PhysicsBodyParms BodyParms(PhySys.CreateParms parms, bool inertia)
    {
        global::Liberty.Physics.PhysicsBodyParms body = default;
        CopyGroup(ref body.Group, parms.collisionGroup);
        body.Mass = parms.mass;
        body.LinearDamping = parms.linearDamping;
        body.AngularDamping = parms.angularDamping;
        if (inertia && parms.hasInertia)
        {
            body.HasInertia = true;
            body.Inertia = parms.momentOfInertia;
        }
        return body;
    }

    internal static void BuildPartIVP_Real(CObject? @object, PhyArch.Part? part, PhySys.CreateParms parms)
    {
        if (part!.surface == null)
        {
            COMMON_ERROR("Common/physys.cpp", 334, "%s", "BuildPartIVP_Real(): No surface input for part_arch");
            return;
        }

        @object!.surfaceExtents = part;
        @object.multipart = new global::Liberty.Physics.PhysicsShape(part.surface, @object);
        @object.collisionStateManager = new PhySys.PhyCollisionStateManager(@object);

        global::Liberty.Physics.PhysicsBodyParms body = BodyParms(parms, true);
        body.Unmoveable = parms.unmoveable;
        body.MassCenterIdentity = !SinglePlayer();

        StdMap<uint, PhysicalSystem>.Iterator it = systems.find(parms.system);
        if (it != systems.end())
        {
            it.Value.second.create_polygon(@object, body);
        }
        else
        {
            COMMON_ERROR("Common/physys.cpp", 353, "%s", "Tried to create physics before Ipion was initialized.");
        }
    }

    internal static void SetupPartController(CObject? @object, PhySys.CreateParms parms)
    {
        switch (parms.animTechnique)
        {
            case 1:
            {
                @object!.animTechnique = CObject.ANIM_GOLEM;
                global::Liberty.Physics.PhysicsGolemParms golem = default;
                golem.Force = PhySys.GOLEM_FORCE_FACTOR;
                golem.Damp = PhySys.GOLEM_DAMP_FACTOR;
                golem.Torque = PhySys.GOLEM_TORQUE_FACTOR;
                golem.AngularDamp = PhySys.GOLEM_ANGULAR_DAMP_FACTOR;
                golem.MaxForce = PhySys.GOLEM_MAX_TRANSLATION_FORCE;
                golem.MaxTorque = PhySys.GOLEM_MAX_TORQUE;
                golem.MaxDeltaPosition = PhySys.GOLEM_MAX_DELTA_POSITION;
                golem.MaxDeltaOrientation = PhySys.GOLEM_DELTA_ORIENTATION;
                @object.controller = new PhySys.ObjectController();
                @object.controller.golem = global::Liberty.Physics.PhysicsGolem.Create(@object.physical!, golem, null);

                Vector position = @object.get_position();
                Vector velocity = new Vector(0.0f, 0.0f, 0.0f);
                Quaternion orientation = new Quaternion(@object.get_orientation());
                @object.controller.golem.SetTarget(position, velocity, orientation);
                break;
            }

            case 2:
                @object!.animTechnique = CObject.ANIM_ATTACHED;
                GetRoot(@object)!.physical!.Attach(@object.physical!, -1.0f, false);
                break;
        }
    }

    internal static void BuildChildIVP_Real(CObject? @object, int instance, PhySys.CreateParms parms)
    {
        global::Liberty.Engine.Scene.PartName name = DALib.Engine.GetInstancePartName(instance);
        uint id = name.Crc;
        PhyArch.Part? part = @object!.get_archetype()!.get_phy_part(id);
        CObject? owner;

        if (part != null && !part.@fixed)
        {
            owner = CObject.Alloc(CObject.Class.COBJECT_MASK);
            owner!.open(@object.get_archetype());
            DALib.Engine.SetInstanceHandler(instance, owner);
            DALib.Engine.SetUserObject(instance, owner);
            AddPart(owner, id, instance);
            BuildPartIVP_Real(owner, part, parms);
            SetupPartController(owner, parms);
        }
        else
        {
            DALib.Engine.SetUserObject(instance, @object);
            AddPart(@object, id, instance);
            owner = @object;
        }

        for (int child = DALib.Engine.GetInstanceChildNext(instance, global::Liberty.Engine.Scene.EngineFlags.DontRecurse, -1);
            child != -1; child = DALib.Engine.GetInstanceChildNext(instance, global::Liberty.Engine.Scene.EngineFlags.DontRecurse, child))
        {
            BuildChildIVP_Real(owner, child, parms);
        }
    }

    internal static CObject? MakeDetachedPart(CObject? parent, int instance, PhySys.DetachParms parms)
    {
        CObject? @object = CObject.Alloc(CObject.Class.COBJECT_MASK);
        DALib.Engine.SetInstanceHandler(instance, @object);
        @object!.open(parent!.get_archetype());
        global::Liberty.Engine.Scene.PartName name = DALib.Engine.GetInstancePartName(instance);
        PhyArch.Part? part = parent.get_archetype()!.get_phy_part(name.Crc);
        if (part == null)
        {
            part = PhyArch.GetDefaultPart();
        }
        @object.surfaceExtents = part;
        @object.multipart = new global::Liberty.Physics.PhysicsShape(part!.surface!, @object);
        @object.collisionStateManager = new PhySys.PhyCollisionStateManager(@object);

        global::Liberty.Physics.PhysicsBodyParms body = default;
        body.Mass = parms.mass;
        body.LinearDamping = parms.linearDamping;
        body.AngularDamping = parms.angularDamping;
        CopyGroup(ref body.Group, parms.collisionGroup);
        if (parms.hasInertia)
        {
            body.HasInertia = true;
            body.Inertia = parms.inertia;
        }

        systems.find(parent.system).Value.second.create_polygon(@object, body);
        DALib.Engine.SetUserObject(instance, @object);

        for (int child = DALib.Engine.GetInstanceChildNext(instance, global::Liberty.Engine.Scene.EngineFlags.None, -1);
            child != -1; child = DALib.Engine.GetInstanceChildNext(instance, global::Liberty.Engine.Scene.EngineFlags.None, child))
        {
            if ((CObject?)DALib.Engine.GetUserObject(child) == parent)
            {
                DALib.Engine.SetUserObject(child, @object);
            }
        }

        for (StdVector<CObject.PartInstance>.Iterator it = parent.parts.begin(); it != parent.parts.end(); )
        {
            if (IsDescendant(instance, it.Value.inst))
            {
                @object.parts.push_back(it.Value.Clone());
                it = parent.parts.erase(it);
            }
            else
            {
                ++it;
            }
        }

        PhySys.AttachChildren(@object, @object);
        if (PhySys.GetCollisionState(parent) && @object.physical != null)
        {
            @object.collisionStateManager.enable_collisions(true, true);
        }
        PhySys.AddToVelocity(@object, PhySys.GetVelocity(parent));
        return @object;
    }

    internal static void ReMakePhysical(CObject? @object, PhySys.CreateParms parms, float radius)
    {
        global::Liberty.Physics.PhysicsBodyParms body = BodyParms(parms, true);

        PhysicalSystem system = systems.find(parms.system).Value.second;
        if (@object!.multipart != null)
        {
            system.create_polygon(@object, body);
        }
        else
        {
            @object.physical = system.create_ball(@object.get_position(), @object.get_orientation(), radius, body, @object);
            @object.system = system.system;
        }

        for (int child = DALib.Engine.GetInstanceChildNext(@object.get_index(), global::Liberty.Engine.Scene.EngineFlags.DontRecurse, -1);
            child != -1; child = DALib.Engine.GetInstanceChildNext(@object.get_index(), global::Liberty.Engine.Scene.EngineFlags.DontRecurse, child))
        {
            ReMakeChildR(@object, child, parms);
        }
    }

    internal static void ReMakeChildR(CObject? owner, int instance, PhySys.CreateParms parms)
    {
        CObject? @object = (CObject?)DALib.Engine.GetUserObject(instance);
        if (@object != null && @object != owner)
        {
            ReMakePhysical(@object, parms, 0.0f);
            CObject? root = (CObject?)DALib.Engine.GetUserObject(GetRoot(owner!.get_index()));
            PhySys.Attach(root, @object);
            if (parms.collisionState)
            {
                @object.collisionStateManager!.enable_collisions(true, true);
            }
        }
        else
        {
            for (int child = DALib.Engine.GetInstanceChildNext(instance, global::Liberty.Engine.Scene.EngineFlags.DontRecurse, -1);
                child != -1; child = DALib.Engine.GetInstanceChildNext(instance, global::Liberty.Engine.Scene.EngineFlags.DontRecurse, child))
            {
                ReMakeChildR(owner, child, parms);
            }
        }
    }

    internal static void UnMakeChildR(CObject? owner, int instance)
    {
        CObject? @object = (CObject?)DALib.Engine.GetUserObject(instance);
        if (@object != null && @object != owner)
        {
            UnMakeObjectR(@object);
        }
        else
        {
            for (int child = DALib.Engine.GetInstanceChildNext(instance, global::Liberty.Engine.Scene.EngineFlags.DontRecurse, -1);
                child != -1; child = DALib.Engine.GetInstanceChildNext(instance, global::Liberty.Engine.Scene.EngineFlags.DontRecurse, child))
            {
                UnMakeChildR(owner, child);
            }
        }
    }

    internal static void UnMakeObjectR(CObject? @object)
    {
        global::Liberty.Physics.PhysicsBody? physical = @object!.physical;
        @object.physical = null;
        @object.system = 0;
        physical!.Destroy();

        if (@object.index != -1)
        {
            for (int child = DALib.Engine.GetInstanceChildNext(@object.index, global::Liberty.Engine.Scene.EngineFlags.DontRecurse, -1);
                child != -1; child = DALib.Engine.GetInstanceChildNext(@object.index, global::Liberty.Engine.Scene.EngineFlags.DontRecurse, child))
            {
                UnMakeChildR(@object, child);
            }
        }
    }

    internal static global::Liberty.Physics.PhysicsPhantomParms PhantomTemplate(PhySys.PhantomParms parms)
    {
        global::Liberty.Physics.PhysicsPhantomParms phantom = default;
        phantom.Position = parms.position;
        phantom.Orientation = new Quaternion(parms.orientation);
        CopyGroup(ref phantom.Group, parms.collisionGroup);
        phantom.Unmoveable = parms.unmoveable;
        phantom.FullCollision = parms.fullCollision;
        return phantom;
    }

    internal static PhySys.Phantom? NewPhantom(PhySys.PhantomParms parms)
    {
        PhySys.Phantom phantom = new();
        phantom.handle = null;
        phantom.callback = parms.callback;
        phantom.attached = null;
        phantom.system = parms.system;
        return phantom;
    }

    internal static void UpdateObject(CObject? @object)
    {
        Vector position;
        Quaternion rotation;
        @object!.physical!.GetTransform(out position, out rotation);
        @object.set_position(position);
        @object.set_orientation(new Matrix3(rotation));
        if (@object.index != -1)
        {
            float radius;
            Vector center;
            DALib.Engine.GetInstanceBoundingSphere(@object.index, global::Liberty.Engine.Scene.EngineFlags.DontRecurse, out radius, out center);
            DALib.Engine.SetInstanceBoundingSphere(@object.index, global::Liberty.Engine.Scene.EngineFlags.DontRecurse, radius, center);
            PhySys.UpdateJointsR(@object.index, @object);
        }
        CSimple? simple = CSimple.cast(@object);
        if (simple != null)
        {
            simple.cache_physical_props();
        }
    }
}
