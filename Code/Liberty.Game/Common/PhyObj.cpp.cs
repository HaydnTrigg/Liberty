
namespace Liberty.Game.Common;
using static Liberty.Game.Common.PhyObj_cpp;

public static partial class PhySys
{
    public static void SetMass(CObject? @object, float mass)
    {
        @object.physical.SetMass(mass);
    }

    public static float GetMass(CObject? @object)
    {
        return @object.physical.GetMass();
    }

    public static void SetMomentOfInertia(CObject? @object, in Vector inertia)
    {
        @object.physical.SetInertia(inertia);
    }

    public static Vector GetMomentOfInertia(CObject? @object)
    {
        return @object.physical.GetInertia();
    }

    public static float GetRadiusR(CObject? @object, bool children, ref Vector center)
    {
        return RadiusR(@object, children, true, ref center);
    }

    public static Vector GetCenterOfMass(CObject? @object)
    {
        return @object.physical.CenterOfMass(@object.multipart);
    }

    public static void Detach(CObject? @object, PhySys.DetachParms parms)
    {
        if (@object.animTechnique == CObject.ANIM_ATTACHED)
        {
            StdVector<CollisionState> states = new();
            DetachChildrenR(@object.index, @object, states);
            DetachOne(@object, parms);
            AttachChildren(@object, @object);
            RestoreCollisionStates(states);
        }
        else if (@object.animTechnique == CObject.ANIM_GOLEM)
        {
            @object.controller?.Delete();
            @object.controller = null;
        }

        @object.animTechnique = CObject.ANIM_OWN_OBJECT;
    }

    public static void AttachChildren(CObject? root, CObject? @object)
    {
        AttachChildrenR(@object.index, root, @object);
    }

    public static void Attach(CObject? root, CObject? @object)
    {
        StdVector<CollisionState> states = new();
        DetachChildrenR(@object.index, @object, states);
        AttachOne(root, @object);
        AttachChildren(root, @object);
        RestoreCollisionStates(states);
    }

    public static string? GetCollisionGroup(CObject? @object)
    {
        return @object.physical.GetGroup();
    }

    public static void SetCollisionGroup(CObject? @object, string? group)
    {
        @object.physical.SetGroup(group!);
    }

    public static void BeamR(CObject? @object, in Vector position, in Matrix3 orientation, bool optimize)
    {
        Transform transform = new(orientation, position);
        Transform inverse = @object.get_transform().Inverse();

        BeamOne(@object, transform, optimize);
        BeamChildrenR(@object, @object.get_index(), transform, inverse, optimize);
    }

    public static void DeactivatePhysics(CObject? @object)
    {
        @object.controller?.Delete();
        @object.controller = null;
        @object.collisionStateManager?.Delete();
        @object.collisionStateManager = null;

        if (@object.physical is global::Liberty.Physics.PhysicsBody physical)
        {
            @object.physical = null;
            @object.system = 0;
            physical.Destroy();
        }

        if (@object.multipart != null)
        {
            @object.multipart.Destroy();
            @object.multipart = null;
        }
    }

    public static void DeactivatePhysicsR(CObject? @object)
    {
        DeactivatePhysics(@object);
        DeactivateChildrenR(@object, @object.index);
    }

    public static void GetDamping(CObject? @object, ref float linear, ref Vector angular)
    {
        @object.physical.GetDamping(out linear, out Vector p);
        angular = p;
    }

    public static void SetDamping(CObject? @object, float linear, in Vector angular)
    {
        @object.physical.SetDamping(linear, angular);
    }

    public static void Wakeup(CObject? @object)
    {
        @object.physical.EnsureInSimulation();
    }

    public static void AddImpulseAtPoint(CObject? @object, in Vector impulse, in Vector point)
    {
        @object.physical.PushAtPoint(impulse, point);
    }

    public static void LinearImpulse(CObject? @object, in Vector impulse, float factor)
    {
        @object.physical.CenterPush(impulse, factor);
    }

    public static void AngularImpulse(CObject? @object, in Vector impulse, float factor)
    {
        @object.physical.RotPush(impulse, factor, false);
    }

    public static void AngularImpulseOS(CObject? @object, in Vector impulse, float factor)
    {
        @object.physical.RotPush(impulse, factor, true);
    }

    public static void AddToVelocity(CObject? @object, in Vector velocity)
    {
        @object.physical.AddVelocity(velocity);
    }

    public static void AddCoreVelocity(CObject? @object, in Vector velocity)
    {
        @object.physical.AddCoreVelocity(velocity);
    }

    public static void AddToAngularVelocityOS(CObject? @object, in Vector velocity)
    {
        @object.physical.AddRotSpeedCS(velocity);
    }

    public static Vector GetAngularVelocityOS(CObject? @object)
    {
        return @object.physical.GetRotSpeedCS();
    }

    public static Vector GetVelocity(CObject? @object)
    {
        if (!SinglePlayer() && @object.controller != null)
        {
            CRemotePhysicsController? remote = @object.controller as CRemotePhysicsController;
            if (remote != null)
            {
                return remote.CRemotePhysicsSimulation_state.predictedVelocity;
            }
        }

        if (@object.physical == null)
        {
            return new Vector(0.0f, 0.0f, 0.0f);
        }
        return @object.physical.GetVelocity();
    }

    public static bool GetCollisionState(CObject? @object)
    {
        if (@object.physical != null)
        {
            return @object.collisionStateManager.get_desired_collision_state();
        }
        return false;
    }

    public static void SetCollisionState(CObject? @object, bool enable)
    {
        if (@object.physical != null)
        {
            @object.collisionStateManager.enable_collisions(enable, true);
        }
    }

    public static void RCBegin(CSimple? simple, in Vector position, in Vector velocity, in Quaternion orientation, in Vector arg4)
    {
        global::Liberty.Physics.PhysicsGolemParms parms = default;
        parms.Force = 1.0f;
        parms.Damp = 1.0f;
        parms.Torque = 1.0f;
        parms.AngularDamp = 1.0f;
        parms.MaxForce = new Vector(1e12f, 1e12f, 1e12f);
        parms.MaxTorque = 1e12f;
        parms.MaxDeltaPosition = RC_MAX_DELTA_POSITION;
        parms.MaxDeltaOrientation = RC_MAX_DELTA_ORIENTATION;
        parms.Remote = true;
        simple.controller = new CRemotePhysicsController(simple.physical, parms, position, velocity, orientation);
    }

    public static void RCSet(CSimple? simple, in Vector position, in Quaternion orientation, double time)
    {
        if (simple.controller != null)
        {
            ((CRemotePhysicsController)simple.controller).RemoteUpdate(position, orientation, time);
        }
    }

    public static void RCEnd(CSimple? simple)
    {
        if (simple.controller != null)
        {
            simple.controller.Delete();
            simple.controller = null;
        }
    }
}

public static partial class PhySys
{
    public partial class Controller_State
    {
        public Controller_State()
        {
            handle = null;
        }

        protected virtual void Destruct()
        {
            if (handle != null)
            {
                handle.Destroy();
            }
        }

        public void Delete() => Destruct();
    }

    public partial interface Controller
    {
        void wakeup()
        {
            if (handle != null)
            {
                handle.Wakeup();
            }
        }

        static void Register(PhySys.Controller? controller, CObject? @object)
        {
            if (controller.handle == null)
            {
                controller.handle = new global::Liberty.Physics.PhysicsController(controller);
            }
            controller.handle.Register(@object.physical);
        }

        static void UnRegister(PhySys.Controller? controller)
        {
            if (controller.handle != null)
            {
                controller.handle.Unregister();
            }
        }

        void push(in Vector force, float time)
        {
            handle.Push(force, time);
        }

        void rotate(in Vector torque, float time)
        {
            handle.Rotate(torque, time);
        }
    }
}

public static partial class PhySys
{
    public partial class ObjectController
    {
        protected virtual void Destruct()
        {
            if (golem != null)
            {
                golem.Destroy();
            }
        }

        public void Delete() => Destruct();
    }
}

internal static partial class PhyObj_cpp
{
    internal static bool GetIVPRadius(CObject? @object, ref float radius)
    {
        if (@object.physical == null)
        {
            return false;
        }

        float own;
        if (@object.physical.OwnRadius(@object.multipart, out own))
        {
            radius = own;
        }
        return true;
    }

    internal static float RadiusR(CObject? @object, bool children, bool attached, ref Vector center)
    {
        float radius = 0.0f;
        bool own = false;

        switch (@object.animTechnique)
        {
            case CObject.ANIM_OWN_OBJECT:
                if (@object.phantoms.empty())
                {
                    radius = @object.physical.GeomRadius();
                }
                else
                {
                    GetIVPRadius(@object, ref radius);
                    own = true;
                }
                break;

            case CObject.ANIM_GOLEM:
                if (children)
                {
                    radius = @object.physical.GeomRadius();
                }
                break;

            case CObject.ANIM_ATTACHED:
                if (attached)
                {
                    GetIVPRadius(@object, ref radius);
                    own = true;
                }
                break;

            default:
                COMMON_ERROR("Common/PhyObj.cpp", 93, "%s", "PhySys::GetRadiusR(): Unknown anim_technique!");
                break;
        }

        center = PhySys.GetCenterOfMass(@object);
        if (!children && !own)
        {
            return radius;
        }

        float r = ChildrenRadiusR(center, @object, @object.index, children, own);
        return r > radius ? r : radius;
    }

    internal static float ChildrenRadiusR(in Vector center, CObject? owner, int instance, bool children, bool attached)
    {
        float radius = 0.0f;

        for (int child = DALib.Engine.GetInstanceChildNext(instance, global::Liberty.Engine.Scene.EngineFlags.DontRecurse, global::Liberty.Engine.Scene.SceneEngine.InvalidIndex);
            child != global::Liberty.Engine.Scene.SceneEngine.InvalidIndex; child = DALib.Engine.GetInstanceChildNext(instance, global::Liberty.Engine.Scene.EngineFlags.DontRecurse, child))
        {
            CObject? @object = (CObject?)DALib.Engine.GetUserObject(child);
            float r;

            if (@object != owner)
            {
                Vector child_center = default;
                float child_radius = RadiusR(@object, children, attached, ref child_center);
                r = child_radius + (child_center - center).Magnitude();
            }
            else
            {
                r = ChildrenRadiusR(center, owner, child, children, attached);
            }

            if (r > radius)
            {
                radius = r;
            }
        }

        return radius;
    }

    public partial class CollisionState
    {
        public CObject? @object;
        public bool enabled;
    }

    internal static void DetachOne(CObject? @object, PhySys.DetachParms parms)
    {
        if (@object.physical != null)
        {
            global::Liberty.Physics.PhysicsBodyParms body = default;
            body.Group = Text.Fit(parms.collisionGroup, 8);
            body.Mass = parms.mass;
            body.LinearDamping = parms.linearDamping;
            body.AngularDamping = parms.angularDamping;
            if (parms.hasInertia)
            {
                body.HasInertia = true;
                body.Inertia = parms.inertia;
            }
            @object.physical.Detach(body);
        }

        @object.animTechnique = CObject.ANIM_OWN_OBJECT;
    }

    internal static void DetachChildrenR(int instance, CObject? owner, StdVector<CollisionState> states)
    {
        if (instance == global::Liberty.Engine.Scene.SceneEngine.InvalidIndex)
        {
            return;
        }

        for (int child = DALib.Engine.GetInstanceChildNext(instance, global::Liberty.Engine.Scene.EngineFlags.DontRecurse, global::Liberty.Engine.Scene.SceneEngine.InvalidIndex);
            child != global::Liberty.Engine.Scene.SceneEngine.InvalidIndex; child = DALib.Engine.GetInstanceChildNext(instance, global::Liberty.Engine.Scene.EngineFlags.DontRecurse, child))
        {
            CObject? @object = (CObject?)DALib.Engine.GetUserObject(child);

            if (@object != null && @object != owner)
            {
                states.push_back(new CollisionState { @object = @object, enabled = PhySys.GetCollisionState(@object) });
                PhySys.SetCollisionState(@object, false);
                DetachOne(@object, new PhySys.DetachParms());
                DetachChildrenR(child, @object, states);
            }
            else
            {
                DetachChildrenR(child, owner, states);
            }
        }
    }

    internal static void RestoreCollisionStates(StdVector<CollisionState> states)
    {
        foreach (CollisionState state in states)
        {
            PhySys.SetCollisionState(state.@object, state.enabled);
        }
    }

    internal static void AttachOne(CObject? root, CObject? @object)
    {
        if (root.physical != null && @object.physical != null)
        {
            root.physical.Attach(@object.physical, -1.0f, true);
            @object.animTechnique = CObject.ANIM_ATTACHED;
        }
    }

    internal static void AttachChildrenR(int instance, CObject? root, CObject? owner)
    {
        if (instance == global::Liberty.Engine.Scene.SceneEngine.InvalidIndex)
        {
            return;
        }

        for (int child = DALib.Engine.GetInstanceChildNext(instance, global::Liberty.Engine.Scene.EngineFlags.DontRecurse, global::Liberty.Engine.Scene.SceneEngine.InvalidIndex);
            child != global::Liberty.Engine.Scene.SceneEngine.InvalidIndex; child = DALib.Engine.GetInstanceChildNext(instance, global::Liberty.Engine.Scene.EngineFlags.DontRecurse, child))
        {
            CObject? @object = (CObject?)DALib.Engine.GetUserObject(child);

            if (@object != null && @object != owner)
            {
                AttachOne(root, @object);
                AttachChildrenR(child, root, @object);
            }
            else
            {
                AttachChildrenR(child, root, owner);
            }
        }
    }

    internal static void BeamOne(CObject? @object, in Transform transform, bool optimize)
    {
        Vector position = transform.Translation;
        Quaternion rotation = new(transform.Orientation);

        @object.physical.Beam(position, rotation, optimize);
        if (!@object.phantoms.empty())
        {
            Matrix3 inverse = @object.get_orientation().Transpose();

            foreach (object? phantom in @object.phantoms)
            {
                Vector p = default;
                PhySys.GetPhantomPosition(phantom, ref p);
                PhySys.SetPhantomPosition(phantom, transform * (inverse * (p - @object.get_position())));
            }
        }

        @object.set_transform(transform);
        PhySys.UpdateJointsR(@object.get_index(), @object);
    }

    internal static void BeamChildrenR(CObject? @object, int instance, in Transform transform, in Transform inverse, bool optimize)
    {
        for (int child = DALib.Engine.GetInstanceChildNext(instance, global::Liberty.Engine.Scene.EngineFlags.DontRecurse, global::Liberty.Engine.Scene.SceneEngine.InvalidIndex);
            child != global::Liberty.Engine.Scene.SceneEngine.InvalidIndex; child = DALib.Engine.GetInstanceChildNext(instance, global::Liberty.Engine.Scene.EngineFlags.DontRecurse, child))
        {
            CObject? child_object = (CObject?)DALib.Engine.GetUserObject(child);

            if (child_object == @object)
            {
                BeamChildrenR(@object, child, transform, inverse, optimize);
                continue;
            }

            Transform new_transform = transform * (inverse * child_object.get_transform());

            if (child_object.animTechnique == CObject.ANIM_GOLEM)
            {
                BeamOne(child_object, new_transform, optimize);
            }
            else if (child_object.animTechnique == CObject.ANIM_ATTACHED)
            {
                child_object.set_transform(new_transform);
                PhySys.UpdateJointsR(child, child_object);
            }
            else
            {
                COMMON_ERROR("Common/PhyObj.cpp", 301, "%s", "Unknown anim_technique in PhySys::_BeamR_Children()");
            }

            BeamChildrenR(child_object, child, transform, inverse, optimize);
        }
    }

    internal static void DeactivateChildrenR(CObject? owner, int instance)
    {
        for (int child = DALib.Engine.GetInstanceChildNext(instance, global::Liberty.Engine.Scene.EngineFlags.DontRecurse, global::Liberty.Engine.Scene.SceneEngine.InvalidIndex);
            child != global::Liberty.Engine.Scene.SceneEngine.InvalidIndex; child = DALib.Engine.GetInstanceChildNext(instance, global::Liberty.Engine.Scene.EngineFlags.DontRecurse, child))
        {
            CObject? @object = (CObject?)DALib.Engine.GetUserObject(child);

            if (@object != owner)
            {
                PhySys.DeactivatePhysicsR(@object);
            }
            else
            {
                DeactivateChildrenR(@object, child);
            }
        }
    }
}
