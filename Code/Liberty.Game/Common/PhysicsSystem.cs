using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;

namespace Liberty.Game.Common;

public static class PhysicsSystem
{
    public interface IPhantomCallback
    {
        void Enter(GameObject? @object);

        void Leave(GameObject? @object);
    }

    public class PhantomParameters
    {
        public PhantomParameters()
        {
            System = 0;
            Unmovable = false;
            FullCollision = false;
            Position = new Vector(0.0f, 0.0f, 0.0f);
            Callback = null;
            Orientation = Matrix3.Identity;
            CollisionGroup = "";
        }

        public uint System;
        public bool Unmovable;
        public bool FullCollision;
        public string CollisionGroup = "";
        public Vector Position;
        public Matrix3 Orientation;
        public PhysicsSystem.IPhantomCallback? Callback;
    }

    public class DetachParameters
    {
        public float LinearDamping;
        public Vector AngularDamping;
        public string CollisionGroup = "";
        public float Mass;
        public bool HasInertia;
        public Vector Inertia;

        public DetachParameters()
        {
            LinearDamping = DefaultLinearDamping;
            AngularDamping = DefaultAngularDamping;
            Mass = 1.0f;
            HasInertia = false;
            Inertia = new Vector(0.0f, 0.0f, 0.0f);
            CollisionGroup = "";
        }
    }

    public class RayHit
    {
        public GameObject? Object;
        public Vector Position;
        public Vector Normal;
        public uint Part;
    }

    public class CollisionEvent
    {
        public GameObject? ObjectA;
        public GameObject? ObjectB;
        public uint PartA;
        public uint PartB;
        public Vector Position;
        public Vector Normal;
        public Vector Impulse;
    }

    public interface IController
    {
        ControllerState ControllerState { get; }

        ref global::Liberty.Physics.World.PhysicsController? Handle => ref ControllerState.Handle;

        void Simulate(float delta);

        void Wakeup()
        {
            if (Handle != null)
            {
                Handle.Wakeup();
            }
        }

        static void Register(PhysicsSystem.IController? controller, GameObject? @object)
        {
            if (controller.Handle == null)
            {
                controller.Handle = new global::Liberty.Physics.World.PhysicsController(controller);
            }
            controller.Handle.Register(@object.Physical);
        }

        static void UnRegister(PhysicsSystem.IController? controller)
        {
            if (controller.Handle != null)
            {
                controller.Handle.Unregister();
            }
        }

        void Push(in Vector force, float time)
        {
            Handle.Push(force, time);
        }

        void Rotate(in Vector torque, float time)
        {
            Handle.Rotate(torque, time);
        }
    }

    public class ControllerState
    {
        public global::Liberty.Physics.World.PhysicsController? Handle;

        public ControllerState()
        {
            Handle = null;
        }

        protected virtual void Destruct()
        {
            if (Handle != null)
            {
                Handle.Destroy();
            }
        }

        public void Delete() => Destruct();
    }

    public class ObjectController
    {
        public ObjectController()
        {
            Golem = null;
        }

        public global::Liberty.Physics.World.PhysicsGolem? Golem;

        protected virtual void Destruct()
        {
            if (Golem != null)
            {
                Golem.Destroy();
            }
        }

        public void Delete() => Destruct();
    }

    public class CollisionStateManager
    {
        public GameObject? GameObject;
        public global::Liberty.Physics.World.PhysicsCollisionState? State;

        public CollisionStateManager(GameObject? @object)
        {
            GameObject = @object;
            State = null;
            bool phantomPhysics = false;
            if (@object.GetArchetype() is Archetype.Root rootArchetype)
            {
                phantomPhysics = rootArchetype.PhantomPhysics;
            }
            State = new global::Liberty.Physics.World.PhysicsCollisionState(phantomPhysics);
        }

        protected virtual void Destruct()
        {
            State.Destroy(GameObject.Physical);
        }

        public void Delete() => Destruct();

        public void EnableCollisions(bool enable, bool force)
        {
            if (GameObject.Physical != null)
            {
                State.Enable(GameObject.Physical, enable, force);
            }
        }

        public bool GetDesiredCollisionState()
        {
            return GameObject.Physical != null && State.IsDesired(GameObject.Physical);
        }

        public void Update()
        {
            if (GameObject.Physical != null)
            {
                State.Update(GameObject.Physical);
            }
        }
    }

    public class CreateParameters
    {
        public CreateParameters()
        {
            Mass = 1.0f;
            LinearDamping = DefaultLinearDamping;
            AngularDamping = DefaultAngularDamping;
            System = 0;
            AnimTechnique = GameObject.AnimAttached;
            Unmovable = false;
            CollisionState = true;
            HasInertia = false;
            MomentOfInertia = new Vector(0.0f, 0.0f, 0.0f);
            CollisionGroup = "";
        }

        public float Mass;
        public float LinearDamping;
        public Vector AngularDamping;
        public uint System;
        public int AnimTechnique;
        public bool Unmovable;
        public bool CollisionState;
        public string CollisionGroup = "";
        public bool HasInertia;
        public Vector MomentOfInertia;

        public CreateParameters Clone()
        {
            CreateParameters copy = new();
            copy.CopyFrom(this);
            return copy;
        }

        public void CopyFrom(CreateParameters other)
        {
            Mass = other.Mass;
            LinearDamping = other.LinearDamping;
            AngularDamping = other.AngularDamping;
            System = other.System;
            AnimTechnique = other.AnimTechnique;
            Unmovable = other.Unmovable;
            CollisionState = other.CollisionState;
            CollisionGroup = other.CollisionGroup;
            HasInertia = other.HasInertia;
            MomentOfInertia = other.MomentOfInertia;
        }
    }
    public static float AnomalyLimitsMaxAngularVelocityPerPsi = 0.94247788f;
    public static float AnomalyLimitsMaxVelocity = 1000.0f;
    public static float BulletLengthFudge = 0.0f;
    public static Vector DefaultAngularDamping = new Vector(2.0f, 2.0f, 2.0f);
    public static float DefaultLinearDamping = 1.0f;
    public static float GolemAngularDampFactor = 1.0f;
    public static Vector GolemChildAngularDamping = new Vector(1.0f, 1.0f, 1.0f);
    public static float GolemChildLinearDamping = 1.0f;
    public static float GolemChildMass = 100000.0f;
    public static float GolemDampFactor = 1.0f;
    public static float GolemDeltaOrientation = 1.5707964f;
    public static float GolemForceFactor = 0.8f;
    public static float GolemMaxDeltaPosition = 10.0f;
    public static float GolemMaxTorque = 1e12f;
    public static Vector GolemMaxTranslationForce = new Vector(1e12f, 1e12f, 1e12f);
    public static float GolemTorqueFactor = 0.8f;
    public static double MaterialElasticity = 0.9;
    public static double MaterialFriction = 0.1;
    public static int MaxSpawnedMinDistanceCount = 100;
    public static double MinTimeBetweenCollisions = 0.5;
    public static float PhysicalSimulationRate = 16.0f;
    public static float RemoteControlMaxDeltaOrientation = 5.0f;
    public static float RemoteControlMaxDeltaPosition = 50.0f;
    public static float RangeManagerLookAheadMaxDistanceIntra = 50.0f;
    public static float RangeManagerLookAheadMaxDistanceWorld = 1000.0f;
    public static float RangeManagerLookAheadMaxRadiusIntra = 0.9f;
    public static float RangeManagerLookAheadMaxRadiusWorld = 5.0f;
    public static float RangeManagerLookAheadMinDistanceIntra = 5.0f;
    public static float RangeManagerLookAheadMinDistanceWorld = 100.0f;
    private const float RangeManagerLookAheadMinSteps = 2.1f;
    public static float RangeManagerLookAheadMinSecondsIntra = RangeManagerLookAheadMinSteps / PhysicalSimulationRate;
    public static float RangeManagerLookAheadMinSecondsWorld = RangeManagerLookAheadMinSteps / PhysicalSimulationRate;
    public static float RangeManagerLookAheadTimeIntra = 0.5f;
    public static float RangeManagerLookAheadTimeWorld = 1.0f;

    public static global::System.Func<GameObject?, GameObject?, bool>? CollisionFilter;

    public static float GetMass(GameObject? @object)
    {
        return @object.Physical.GetMass();
    }

    public static Vector GetMomentOfInertia(GameObject? @object)
    {
        return @object.Physical.GetInertia();
    }

    public static float GetBoundingRadius(GameObject? @object, bool children, ref Vector center)
    {
        return BoundingRadius(@object, children, true, ref center);
    }

    public static Vector GetCenterOfMass(GameObject? @object)
    {
        return @object.Physical.CenterOfMass(@object.Multipart);
    }

    public static void Detach(GameObject? @object, PhysicsSystem.DetachParameters parameters)
    {
        if (@object.AnimTechnique == GameObject.AnimAttached)
        {
            List<SavedCollisionState> states = [];
            DetachChildrenBelow(@object.Index, @object, states);
            DetachOne(@object, parameters);
            AttachChildren(@object, @object);
            RestoreCollisionStates(states);
        }
        else if (@object.AnimTechnique == GameObject.AnimGolem)
        {
            @object.Controller?.Delete();
            @object.Controller = null;
        }

        @object.AnimTechnique = GameObject.AnimOwnObject;
    }

    public static void AttachChildren(GameObject? root, GameObject? @object)
    {
        AttachChildrenBelow(@object.Index, root, @object);
    }

    public static void Attach(GameObject? root, GameObject? @object)
    {
        List<SavedCollisionState> states = [];
        DetachChildrenBelow(@object.Index, @object, states);
        AttachOne(root, @object);
        AttachChildren(root, @object);
        RestoreCollisionStates(states);
    }

    public static string? GetCollisionGroup(GameObject? @object)
    {
        return @object.Physical.GetGroup();
    }

    public static void SetCollisionGroup(GameObject? @object, string? group)
    {
        @object.Physical.SetGroup(group!);
    }

    public static string CollisionGroupOf(uint id)
    {
        const string Digits = "0123456789abcdefghijklmn";
        string text = "";
        do
        {
            text = Digits[(int)(id % 24)] + text;
            id /= 24;
        }
        while (id != 0);
        return text;
    }

    public static void BeamWithChildren(GameObject? @object, in Vector position, in Matrix3 orientation, bool optimize)
    {
        Transform transform = new(orientation, position);
        Transform inverse = @object.GetTransform().Inverse();

        BeamOne(@object, transform, optimize);
        BeamChildrenBelow(@object, @object.GetIndex(), transform, inverse, optimize);
    }

    public static void DeactivatePhysics(GameObject? @object)
    {
        @object.Controller?.Delete();
        @object.Controller = null;
        @object.CollisionStateManager?.Delete();
        @object.CollisionStateManager = null;

        if (@object.Physical is global::Liberty.Physics.World.PhysicsBody physical)
        {
            @object.Physical = null;
            @object.System = 0;
            physical.Destroy();
        }

        if (@object.Multipart != null)
        {
            @object.Multipart.Destroy();
            @object.Multipart = null;
        }
    }

    public static void GetDamping(GameObject? @object, ref float linear, ref Vector angular)
    {
        @object.Physical.GetDamping(out linear, out Vector angularDamping);
        angular = angularDamping;
    }

    public static void SetDamping(GameObject? @object, float linear, in Vector angular)
    {
        @object.Physical.SetDamping(linear, angular);
    }

    public static void Wakeup(GameObject? @object)
    {
        @object.Physical.EnsureInSimulation();
    }

    public static void AddImpulseAtPoint(GameObject? @object, in Vector impulse, in Vector point)
    {
        @object.Physical.PushAtPoint(impulse, point);
    }

    public static void LinearImpulse(GameObject? @object, in Vector impulse, float factor)
    {
        @object.Physical.CenterPush(impulse, factor);
    }

    public static void AddToVelocity(GameObject? @object, in Vector velocity)
    {
        @object.Physical.AddVelocity(velocity);
    }

    public static void AddCoreVelocity(GameObject? @object, in Vector velocity)
    {
        @object.Physical.AddCoreVelocity(velocity);
    }

    public static void AddToLocalAngularVelocity(GameObject? @object, in Vector velocity)
    {
        @object.Physical.AddRotationSpeedCoreSpace(velocity);
    }

    public static Vector GetLocalAngularVelocity(GameObject? @object)
    {
        return @object.Physical.GetRotationSpeedCoreSpace();
    }

    public static Vector GetVelocity(GameObject? @object)
    {
        if (!GameMode.IsSinglePlayer() && @object.Controller != null)
        {
            RemotePhysicsController? remote = @object.Controller as RemotePhysicsController;
            if (remote != null)
            {
                return remote.SimulationState.PredictedVelocity;
            }
        }

        if (@object.Physical == null)
        {
            return new Vector(0.0f, 0.0f, 0.0f);
        }
        return @object.Physical.GetVelocity();
    }

    public static bool GetCollisionState(GameObject? @object)
    {
        if (@object.Physical != null)
        {
            return @object.CollisionStateManager.GetDesiredCollisionState();
        }
        return false;
    }

    public static void SetCollisionState(GameObject? @object, bool enable)
    {
        if (@object.Physical != null)
        {
            @object.CollisionStateManager.EnableCollisions(enable, true);
        }
    }

    public static void BeginRemoteControl(SimpleObject? simple, in Vector position, in Vector velocity, in Quaternion orientation)
    {
        global::Liberty.Physics.World.PhysicsGolemParameters golemParameters = default;
        golemParameters.ForceFactor = 1.0f;
        golemParameters.DampFactor = 1.0f;
        golemParameters.TorqueFactor = 1.0f;
        golemParameters.AngularDampFactor = 1.0f;
        golemParameters.MaxForce = new Vector(1e12f, 1e12f, 1e12f);
        golemParameters.MaxTorque = 1e12f;
        golemParameters.MaxDeltaPosition = RemoteControlMaxDeltaPosition;
        golemParameters.MaxDeltaOrientation = RemoteControlMaxDeltaOrientation;
        golemParameters.Remote = true;
        simple.Controller = new RemotePhysicsController(simple.Physical, golemParameters, position, velocity, orientation);
    }

    public static void UpdateRemoteControl(SimpleObject? simple, in Vector position, in Quaternion orientation, double time)
    {
        if (simple.Controller != null)
        {
            ((RemotePhysicsController)simple.Controller).RemoteUpdate(position, orientation, time);
        }
    }

    public static void EndRemoteControl(SimpleObject? simple)
    {
        if (simple.Controller != null)
        {
            simple.Controller.Delete();
            simple.Controller = null;
        }
    }

    internal static void GetOwnBodyRadius(GameObject? @object, ref float radius)
    {
        if (@object.Physical == null)
        {
            return;
        }

        float own;
        if (@object.Physical.OwnRadius(@object.Multipart, out own))
        {
            radius = own;
        }
    }

    internal static float BoundingRadius(GameObject? @object, bool children, bool attached, ref Vector center)
    {
        float radius = 0.0f;
        bool own = false;

        switch (@object.AnimTechnique)
        {
            case GameObject.AnimOwnObject:
                if (@object.Phantoms.Count == 0)
                {
                    radius = @object.Physical.GeometryRadius();
                }
                else
                {
                    PhysicsSystem.GetOwnBodyRadius(@object, ref radius);
                    own = true;
                }
                break;

            case GameObject.AnimGolem:
                if (children)
                {
                    radius = @object.Physical.GeometryRadius();
                }
                break;

            case GameObject.AnimAttached:
                if (attached)
                {
                    PhysicsSystem.GetOwnBodyRadius(@object, ref radius);
                    own = true;
                }
                break;

            default:
                GameLog.Error("PhysicsSystem.CreateParameters.BoundingRadius: unknown animation technique!");
                break;
        }

        center = PhysicsSystem.GetCenterOfMass(@object);
        if (!children && !own)
        {
            return radius;
        }

        float childrenRadius = ChildrenBoundingRadius(center, @object, @object.Index, children, own);
        return childrenRadius > radius ? childrenRadius : radius;
    }

    internal static float ChildrenBoundingRadius(in Vector center, GameObject? owner, int instance, bool children, bool attached)
    {
        float radius = 0.0f;

        for (int child = EngineHost.Engine.GetInstanceChildNext(instance, global::Liberty.Engine.Scene.EngineFlags.DontRecurse, global::Liberty.Engine.Scene.SceneEngine.InvalidIndex);
            child != global::Liberty.Engine.Scene.SceneEngine.InvalidIndex; child = EngineHost.Engine.GetInstanceChildNext(instance, global::Liberty.Engine.Scene.EngineFlags.DontRecurse, child))
        {
            GameObject? @object = (GameObject?)EngineHost.Engine.GetUserObject(child);
            float reach;

            if (@object != owner)
            {
                Vector childCenter = default;
                float childRadius = PhysicsSystem.BoundingRadius(@object, children, attached, ref childCenter);
                reach = childRadius + (childCenter - center).Magnitude();
            }
            else
            {
                reach = ChildrenBoundingRadius(center, owner, child, children, attached);
            }

            if (reach > radius)
            {
                radius = reach;
            }
        }

        return radius;
    }

    internal class SavedCollisionState
    {
        public GameObject? Object;
        public bool Enabled;
    }

    internal static void DetachOne(GameObject? @object, PhysicsSystem.DetachParameters parameters)
    {
        if (@object.Physical != null)
        {
            global::Liberty.Physics.World.PhysicsBodyParameters body = default;
            body.Group = parameters.CollisionGroup;
            body.Mass = parameters.Mass;
            body.LinearDamping = parameters.LinearDamping;
            body.AngularDamping = parameters.AngularDamping;
            if (parameters.HasInertia)
            {
                body.HasInertia = true;
                body.Inertia = parameters.Inertia;
            }
            @object.Physical.Detach(body);
        }

        @object.AnimTechnique = GameObject.AnimOwnObject;
    }

    internal static void DetachChildrenBelow(int instance, GameObject? owner, List<PhysicsSystem.SavedCollisionState> states)
    {
        if (instance == global::Liberty.Engine.Scene.SceneEngine.InvalidIndex)
        {
            return;
        }

        for (int child = EngineHost.Engine.GetInstanceChildNext(instance, global::Liberty.Engine.Scene.EngineFlags.DontRecurse, global::Liberty.Engine.Scene.SceneEngine.InvalidIndex);
            child != global::Liberty.Engine.Scene.SceneEngine.InvalidIndex; child = EngineHost.Engine.GetInstanceChildNext(instance, global::Liberty.Engine.Scene.EngineFlags.DontRecurse, child))
        {
            GameObject? @object = (GameObject?)EngineHost.Engine.GetUserObject(child);

            if (@object != null && @object != owner)
            {
                states.Add(new PhysicsSystem.SavedCollisionState { Object = @object, Enabled = PhysicsSystem.GetCollisionState(@object) });
                PhysicsSystem.SetCollisionState(@object, false);
                PhysicsSystem.DetachOne(@object, new PhysicsSystem.DetachParameters());
                DetachChildrenBelow(child, @object, states);
            }
            else
            {
                DetachChildrenBelow(child, owner, states);
            }
        }
    }

    internal static void RestoreCollisionStates(List<PhysicsSystem.SavedCollisionState> states)
    {
        foreach (PhysicsSystem.SavedCollisionState state in states)
        {
            PhysicsSystem.SetCollisionState(state.Object, state.Enabled);
        }
    }

    internal static void AttachOne(GameObject? root, GameObject? @object)
    {
        if (root.Physical != null && @object.Physical != null)
        {
            root.Physical.Attach(@object.Physical, -1.0f, true);
            @object.AnimTechnique = GameObject.AnimAttached;
        }
    }

    internal static void AttachChildrenBelow(int instance, GameObject? root, GameObject? owner)
    {
        if (instance == global::Liberty.Engine.Scene.SceneEngine.InvalidIndex)
        {
            return;
        }

        for (int child = EngineHost.Engine.GetInstanceChildNext(instance, global::Liberty.Engine.Scene.EngineFlags.DontRecurse, global::Liberty.Engine.Scene.SceneEngine.InvalidIndex);
            child != global::Liberty.Engine.Scene.SceneEngine.InvalidIndex; child = EngineHost.Engine.GetInstanceChildNext(instance, global::Liberty.Engine.Scene.EngineFlags.DontRecurse, child))
        {
            GameObject? @object = (GameObject?)EngineHost.Engine.GetUserObject(child);

            if (@object != null && @object != owner)
            {
                PhysicsSystem.AttachOne(root, @object);
                AttachChildrenBelow(child, root, @object);
            }
            else
            {
                AttachChildrenBelow(child, root, owner);
            }
        }
    }

    internal static void BeamOne(GameObject? @object, in Transform transform, bool optimize)
    {
        Vector position = transform.Translation;
        Quaternion rotation = new(transform.Orientation);

        @object.Physical.Beam(position, rotation, optimize);
        if (@object.Phantoms.Count != 0)
        {
            Matrix3 inverse = @object.GetOrientation().Transpose();

            foreach (object? phantom in @object.Phantoms)
            {
                Vector phantomPosition = default;
                PhysicsSystem.GetPhantomPosition(phantom, ref phantomPosition);
                PhysicsSystem.SetPhantomPosition(phantom, transform * (inverse * (phantomPosition - @object.GetPosition())));
            }
        }

        @object.SetTransform(transform);
        PhysicsSystem.UpdateJoints(@object.GetIndex(), @object);
    }

    internal static void BeamChildrenBelow(GameObject? @object, int instance, in Transform transform, in Transform inverse, bool optimize)
    {
        for (int child = EngineHost.Engine.GetInstanceChildNext(instance, global::Liberty.Engine.Scene.EngineFlags.DontRecurse, global::Liberty.Engine.Scene.SceneEngine.InvalidIndex);
            child != global::Liberty.Engine.Scene.SceneEngine.InvalidIndex; child = EngineHost.Engine.GetInstanceChildNext(instance, global::Liberty.Engine.Scene.EngineFlags.DontRecurse, child))
        {
            GameObject? childObject = (GameObject?)EngineHost.Engine.GetUserObject(child);

            if (childObject == @object)
            {
                BeamChildrenBelow(@object, child, transform, inverse, optimize);
                continue;
            }

            Transform newTransform = transform * (inverse * childObject.GetTransform());

            if (childObject.AnimTechnique == GameObject.AnimGolem)
            {
                PhysicsSystem.BeamOne(childObject, newTransform, optimize);
            }
            else if (childObject.AnimTechnique == GameObject.AnimAttached)
            {
                childObject.SetTransform(newTransform);
                PhysicsSystem.UpdateJoints(child, childObject);
            }
            else
            {
                GameLog.Error("Unknown animation technique in PhysicsSystem.SavedCollisionState.BeamChildrenBelow");
            }

            BeamChildrenBelow(childObject, child, transform, inverse, optimize);
        }
    }

    public class Phantom
    {
        public global::Liberty.Physics.World.PhysicsPhantom? Handle;
        public PhysicsSystem.IPhantomCallback? Callback;
        public GameObject? Attached;
    }

    internal class UpdateProfile
    {
        public int UpdatesPerReport = -1;
        public long Updates = 0;
        public long TotalTicks;
        public long WindowTicks;
        public long LongestTicks;
        public long TicksPerSecond;
    }

    internal static PhysicsSystem.UpdateProfile s_profile = new();

    internal static bool IsProfiling()
    {
        if (PhysicsSystem.s_profile.UpdatesPerReport < 0)
        {
            string? value = global::Liberty.Platform.Settings.GetValue("Physics", "Profile");
            PhysicsSystem.s_profile.UpdatesPerReport = LeadingNumber.Integer(value);
            PhysicsSystem.s_profile.UpdatesPerReport = PhysicsSystem.s_profile.UpdatesPerReport > 0 ? PhysicsSystem.s_profile.UpdatesPerReport : 0;
            PhysicsSystem.s_profile.TicksPerSecond = global::System.Diagnostics.Stopwatch.Frequency;
        }
        return PhysicsSystem.s_profile.UpdatesPerReport > 0;
    }

    internal static void RecordUpdateTime(long started)
    {
        long ended = global::System.Diagnostics.Stopwatch.GetTimestamp();
        long ticks = ended - started;
        PhysicsSystem.s_profile.TotalTicks += ticks;
        PhysicsSystem.s_profile.WindowTicks += ticks;
        PhysicsSystem.s_profile.LongestTicks = ticks > PhysicsSystem.s_profile.LongestTicks ? ticks : PhysicsSystem.s_profile.LongestTicks;
        if (++PhysicsSystem.s_profile.Updates % PhysicsSystem.s_profile.UpdatesPerReport == 0)
        {
            double millisecondsPerTick = 1000.0 / (double)PhysicsSystem.s_profile.TicksPerSecond;
            string text = string.Create(CultureInfo.InvariantCulture,
                $"PhysicsSystem.Update: {PhysicsSystem.s_profile.Updates} updates, {PhysicsSystem.s_profile.WindowTicks * millisecondsPerTick / PhysicsSystem.s_profile.UpdatesPerReport:F3} ms mean of the last {PhysicsSystem.s_profile.UpdatesPerReport}, " +
                $"{PhysicsSystem.s_profile.TotalTicks * millisecondsPerTick / PhysicsSystem.s_profile.Updates:F3} ms mean, {PhysicsSystem.s_profile.LongestTicks * millisecondsPerTick:F3} ms longest");
            global::Liberty.Platform.Log.Write(global::Liberty.Platform.LogSeverity.Notice, text, global::Liberty.Platform.LogStyle.Normal);
            PhysicsSystem.s_profile.WindowTicks = 0;
        }
    }

    internal static Dictionary<uint, StarSystemPhysics> s_systems = [];

    internal static bool FilterCollision(object? userA, object? userB)
    {
        return PhysicsSystem.CollisionFilter == null || PhysicsSystem.CollisionFilter((GameObject?)userA, (GameObject?)userB);
    }

    internal static void OnObjectEvent(object? worldUser, object? user, global::Liberty.Physics.World.PhysicsObjectEvent @event)
    {
        StarSystemPhysics system = (StarSystemPhysics)worldUser!;
        GameObject? @object = (GameObject?)user;
        switch (@event)
        {
            case global::Liberty.Physics.World.PhysicsObjectEvent.Revived:
                if (@object != null)
                {
                    system.MovingObjects.Add(@object);
                }
                break;

            case global::Liberty.Physics.World.PhysicsObjectEvent.Frozen:
                system.MovingObjects.Remove(@object);
                break;

            case global::Liberty.Physics.World.PhysicsObjectEvent.Deleted:
                if (@object != null)
                {
                    system.MovingObjects.Remove(@object);
                }
                break;
        }
    }

    internal static void OnCollision(object? worldUser, in global::Liberty.Physics.World.PhysicsCollision @event)
    {
        StarSystemPhysics system = (StarSystemPhysics)worldUser!;
        PhysicsSystem.CollisionEvent collision = new();
        collision.ObjectA = (GameObject?)@event.FirstUser;
        collision.ObjectB = (GameObject?)@event.SecondUser;
        if (collision.ObjectA != null && collision.ObjectB != null)
        {
            collision.PartA = @event.FirstPart;
            collision.PartB = @event.SecondPart;
            collision.Position = @event.Position;
            collision.Normal = @event.Normal;
            collision.Impulse = @event.Speed;
            system.Collisions.Add(collision);
        }
        if (Projectile.Cast(collision.ObjectA) != null)
        {
            collision.ObjectA!.Physical!.DisableSimulation();
            collision.ObjectA.EnableCollisions(false);
        }
        if (Projectile.Cast(collision.ObjectB) != null)
        {
            collision.ObjectB!.Physical!.DisableSimulation();
            collision.ObjectB.EnableCollisions(false);
        }
    }

    internal static void OnPhantomEvent(object? phantomUser, object? objectUser, bool entered)
    {
        PhysicsSystem.Phantom phantom = (PhysicsSystem.Phantom)phantomUser!;
        GameObject? @object = (GameObject?)objectUser;
        if (entered)
        {
            phantom.Callback!.Enter(@object);
        }
        else
        {
            phantom.Callback!.Leave(@object);
        }
    }

    internal static bool IsPartPresent(object? shapeUser, uint part)
    {
        return ((GameObject)shapeUser!).PartToInstance(part) != -1;
    }

    internal static void OnControllerStep(object? controllerUser, float delta)
    {
        ((PhysicsSystem.IController)controllerUser!).Simulate(delta);
    }

    internal static void OnRemotePredict(object? golemUser, float delta, out Vector position, out Vector velocity, out Quaternion orientation)
    {
        ((RemotePhysicsController)golemUser!).Predict(delta, out position, out velocity, out orientation);
    }

    internal static readonly global::Liberty.Physics.World.PhysicsCallbackTable s_callbacks = new(PhysicsSystem.FilterCollision, PhysicsSystem.OnObjectEvent, PhysicsSystem.OnCollision, PhysicsSystem.OnPhantomEvent, PhysicsSystem.IsPartPresent, PhysicsSystem.OnControllerStep, PhysicsSystem.OnRemotePredict);

    internal static void ApplyJoint(ref Transform transform, int child)
    {
        global::Liberty.Engine.Scene.JointInfo? joint = EngineHost.Engine.GetJointInfo(child);
        Matrix3 orientation = transform.Orientation;
        ref Matrix3 rotation = ref transform.Orientation;

        switch (joint!.Value.Type)
        {
            case global::Liberty.Engine.Scene.JointType.Revolute:
            {
                float angle = 0.0f;
                EngineHost.Engine.GetJointState(child, new global::System.Span<float>(ref angle));

                float halfAngle = angle * 0.5f;
                float sine = (float)global::System.Math.Sin((double)halfAngle) / joint.Value.Axis.Magnitude();
                Quaternion turn = default;
                turn.W = (float)global::System.Math.Cos((double)halfAngle);
                Vector turnVector = joint.Value.Axis * sine;
                turn.X = turnVector.X;
                turn.Y = turnVector.Y;
                turn.Z = turnVector.Z;

                rotation = rotation * (new Matrix3(turn) * joint.Value.RelativeOrientation);
                transform.Translation = transform.Translation + (orientation * joint.Value.ParentPoint - rotation * joint.Value.ChildPoint);
                break;
            }

            case global::Liberty.Engine.Scene.JointType.Fixed:
                rotation = rotation * joint.Value.RelativeOrientation;
                transform.Translation = transform.Translation + orientation * joint.Value.ChildPoint;
                break;

            case global::Liberty.Engine.Scene.JointType.Prismatic:
            {
                float offset = 0.0f;
                EngineHost.Engine.GetJointState(child, new global::System.Span<float>(ref offset));
                rotation = rotation * joint.Value.RelativeOrientation;
                transform.Translation = transform.Translation + (orientation * (joint.Value.ParentPoint + joint.Value.Axis * offset) - rotation * joint.Value.ChildPoint);
                break;
            }

            default:
                break;
        }
    }

    internal static void AddPart(GameObject? @object, uint id, int instance)
    {
        GameObject.PartInstance part = new();
        part.Part = id;
        part.Instance = instance;
        part.Shield = false;
        @object!.Parts.Add(part);
    }

    internal static void CopyGroup(ref string target, string? group)
    {
        target = group!;
    }

    internal static global::Liberty.Physics.World.PhysicsBodyParameters BodyParameters(PhysicsSystem.CreateParameters parameters, bool inertia)
    {
        global::Liberty.Physics.World.PhysicsBodyParameters body = default;
        PhysicsSystem.CopyGroup(ref body.Group, parameters.CollisionGroup);
        body.Mass = parameters.Mass;
        body.LinearDamping = parameters.LinearDamping;
        body.AngularDamping = parameters.AngularDamping;
        if (inertia && parameters.HasInertia)
        {
            body.HasInertia = true;
            body.Inertia = parameters.MomentOfInertia;
        }
        return body;
    }

    internal static void MakePartPhysical(GameObject? @object, PhysicsArchetype.Part? part, PhysicsSystem.CreateParameters parameters)
    {
        if (part!.Surface == null)
        {
            GameLog.Error("MakePartPhysical: no surface for the part's archetype");
            return;
        }

        @object!.SurfaceExtents = part;
        @object.Multipart = new global::Liberty.Physics.World.PhysicsShape(part.Surface, @object);
        @object.CollisionStateManager = new PhysicsSystem.CollisionStateManager(@object);

        global::Liberty.Physics.World.PhysicsBodyParameters body = PhysicsSystem.BodyParameters(parameters, true);
        body.Unmovable = parameters.Unmovable;
        body.MassCenterAtOrigin = !GameMode.IsSinglePlayer();

        if (PhysicsSystem.s_systems.TryGetValue(parameters.System, out StarSystemPhysics? systemPhysics))
        {
            systemPhysics.CreatePolygon(@object, body);
        }
        else
        {
            GameLog.Error("Tried to create physics before the physics world was initialized.");
        }
    }

    internal static void SetupPartController(GameObject? @object, PhysicsSystem.CreateParameters parameters)
    {
        switch (parameters.AnimTechnique)
        {
            case GameObject.AnimGolem:
            {
                @object!.AnimTechnique = GameObject.AnimGolem;
                global::Liberty.Physics.World.PhysicsGolemParameters golem = default;
                golem.ForceFactor = PhysicsSystem.GolemForceFactor;
                golem.DampFactor = PhysicsSystem.GolemDampFactor;
                golem.TorqueFactor = PhysicsSystem.GolemTorqueFactor;
                golem.AngularDampFactor = PhysicsSystem.GolemAngularDampFactor;
                golem.MaxForce = PhysicsSystem.GolemMaxTranslationForce;
                golem.MaxTorque = PhysicsSystem.GolemMaxTorque;
                golem.MaxDeltaPosition = PhysicsSystem.GolemMaxDeltaPosition;
                golem.MaxDeltaOrientation = PhysicsSystem.GolemDeltaOrientation;
                @object.Controller = new PhysicsSystem.ObjectController();
                @object.Controller.Golem = global::Liberty.Physics.World.PhysicsGolem.Create(@object.Physical!, golem, null);

                Vector position = @object.GetPosition();
                Vector velocity = new Vector(0.0f, 0.0f, 0.0f);
                Quaternion orientation = new Quaternion(@object.GetOrientation());
                @object.Controller.Golem.SetTarget(position, velocity, orientation);
                break;
            }

            case GameObject.AnimAttached:
                @object!.AnimTechnique = GameObject.AnimAttached;
                Hierarchy.GetRoot(@object)!.Physical!.Attach(@object.Physical!, -1.0f, false);
                break;
        }
    }

    internal static void MakeChildPhysical(GameObject? @object, int instance, PhysicsSystem.CreateParameters parameters)
    {
        global::Liberty.Engine.Scene.PartName name = EngineHost.Engine.GetInstancePartName(instance);
        uint id = name.Crc;
        PhysicsArchetype.Part? part = @object!.GetArchetype()!.GetPhysicalPart(id);
        GameObject? owner;

        if (part != null && !part.Fixed)
        {
            owner = GameObject.Alloc(GameObject.Class.ObjectMask);
            owner!.Open(@object.GetArchetype());
            EngineHost.Engine.SetInstanceHandler(instance, owner);
            EngineHost.Engine.SetUserObject(instance, owner);
            PhysicsSystem.AddPart(owner, id, instance);
            PhysicsSystem.MakePartPhysical(owner, part, parameters);
            PhysicsSystem.SetupPartController(owner, parameters);
        }
        else
        {
            EngineHost.Engine.SetUserObject(instance, @object);
            PhysicsSystem.AddPart(@object, id, instance);
            owner = @object;
        }

        for (int child = EngineHost.Engine.GetInstanceChildNext(instance, global::Liberty.Engine.Scene.EngineFlags.DontRecurse, -1);
            child != -1; child = EngineHost.Engine.GetInstanceChildNext(instance, global::Liberty.Engine.Scene.EngineFlags.DontRecurse, child))
        {
            MakeChildPhysical(owner, child, parameters);
        }
    }

    internal static GameObject? MakeDetachedPart(GameObject? parent, int instance, PhysicsSystem.DetachParameters parameters)
    {
        GameObject? @object = GameObject.Alloc(GameObject.Class.ObjectMask);
        EngineHost.Engine.SetInstanceHandler(instance, @object);
        @object!.Open(parent!.GetArchetype());
        global::Liberty.Engine.Scene.PartName name = EngineHost.Engine.GetInstancePartName(instance);
        PhysicsArchetype.Part? part = parent.GetArchetype()!.GetPhysicalPart(name.Crc);
        if (part == null)
        {
            part = PhysicsArchetype.GetDefaultPart();
        }
        @object.SurfaceExtents = part;
        @object.Multipart = new global::Liberty.Physics.World.PhysicsShape(part!.Surface!, @object);
        @object.CollisionStateManager = new PhysicsSystem.CollisionStateManager(@object);

        global::Liberty.Physics.World.PhysicsBodyParameters body = default;
        body.Mass = parameters.Mass;
        body.LinearDamping = parameters.LinearDamping;
        body.AngularDamping = parameters.AngularDamping;
        PhysicsSystem.CopyGroup(ref body.Group, parameters.CollisionGroup);
        if (parameters.HasInertia)
        {
            body.HasInertia = true;
            body.Inertia = parameters.Inertia;
        }

        PhysicsSystem.s_systems[parent.System].CreatePolygon(@object, body);
        EngineHost.Engine.SetUserObject(instance, @object);

        for (int child = EngineHost.Engine.GetInstanceChildNext(instance, global::Liberty.Engine.Scene.EngineFlags.None, -1);
            child != -1; child = EngineHost.Engine.GetInstanceChildNext(instance, global::Liberty.Engine.Scene.EngineFlags.None, child))
        {
            if ((GameObject?)EngineHost.Engine.GetUserObject(child) == parent)
            {
                EngineHost.Engine.SetUserObject(child, @object);
            }
        }

        foreach (GameObject.PartInstance moved in parent.Parts)
        {
            if (Hierarchy.IsDescendant(instance, moved.Instance))
            {
                @object.Parts.Add(moved.Clone());
            }
        }
        parent.Parts.RemoveAll(moved => Hierarchy.IsDescendant(instance, moved.Instance));

        PhysicsSystem.AttachChildren(@object, @object);
        if (PhysicsSystem.GetCollisionState(parent) && @object.Physical != null)
        {
            @object.CollisionStateManager.EnableCollisions(true, true);
        }
        PhysicsSystem.AddToVelocity(@object, PhysicsSystem.GetVelocity(parent));
        return @object;
    }

    internal static void RemakeBodies(GameObject? @object, PhysicsSystem.CreateParameters parameters, float radius)
    {
        global::Liberty.Physics.World.PhysicsBodyParameters body = PhysicsSystem.BodyParameters(parameters, true);

        StarSystemPhysics system = PhysicsSystem.s_systems[parameters.System];
        if (@object!.Multipart != null)
        {
            system.CreatePolygon(@object, body);
        }
        else
        {
            @object.Physical = system.CreateBall(@object.GetPosition(), @object.GetOrientation(), radius, body, @object);
            @object.System = system.SystemId;
        }

        for (int child = EngineHost.Engine.GetInstanceChildNext(@object.GetIndex(), global::Liberty.Engine.Scene.EngineFlags.DontRecurse, -1);
            child != -1; child = EngineHost.Engine.GetInstanceChildNext(@object.GetIndex(), global::Liberty.Engine.Scene.EngineFlags.DontRecurse, child))
        {
            RemakeChild(@object, child, parameters);
        }
    }

    internal static void RemakeChild(GameObject? owner, int instance, PhysicsSystem.CreateParameters parameters)
    {
        GameObject? @object = (GameObject?)EngineHost.Engine.GetUserObject(instance);
        if (@object != null && @object != owner)
        {
            PhysicsSystem.RemakeBodies(@object, parameters, 0.0f);
            GameObject? root = (GameObject?)EngineHost.Engine.GetUserObject(Hierarchy.GetRoot(owner!.GetIndex()));
            PhysicsSystem.Attach(root, @object);
            if (parameters.CollisionState)
            {
                @object.CollisionStateManager!.EnableCollisions(true, true);
            }
        }
        else
        {
            for (int child = EngineHost.Engine.GetInstanceChildNext(instance, global::Liberty.Engine.Scene.EngineFlags.DontRecurse, -1);
                child != -1; child = EngineHost.Engine.GetInstanceChildNext(instance, global::Liberty.Engine.Scene.EngineFlags.DontRecurse, child))
            {
                RemakeChild(owner, child, parameters);
            }
        }
    }

    internal static void UnmakeChild(GameObject? owner, int instance)
    {
        GameObject? @object = (GameObject?)EngineHost.Engine.GetUserObject(instance);
        if (@object != null && @object != owner)
        {
            UnmakeBodies(@object);
        }
        else
        {
            for (int child = EngineHost.Engine.GetInstanceChildNext(instance, global::Liberty.Engine.Scene.EngineFlags.DontRecurse, -1);
                child != -1; child = EngineHost.Engine.GetInstanceChildNext(instance, global::Liberty.Engine.Scene.EngineFlags.DontRecurse, child))
            {
                UnmakeChild(owner, child);
            }
        }
    }

    internal static void UnmakeBodies(GameObject? @object)
    {
        global::Liberty.Physics.World.PhysicsBody? physical = @object!.Physical;
        @object.Physical = null;
        @object.System = 0;
        physical!.Destroy();

        if (@object.Index != -1)
        {
            for (int child = EngineHost.Engine.GetInstanceChildNext(@object.Index, global::Liberty.Engine.Scene.EngineFlags.DontRecurse, -1);
                child != -1; child = EngineHost.Engine.GetInstanceChildNext(@object.Index, global::Liberty.Engine.Scene.EngineFlags.DontRecurse, child))
            {
                PhysicsSystem.UnmakeChild(@object, child);
            }
        }
    }

    internal static global::Liberty.Physics.World.PhysicsPhantomParameters PhantomTemplate(PhysicsSystem.PhantomParameters parameters)
    {
        global::Liberty.Physics.World.PhysicsPhantomParameters phantom = default;
        phantom.Position = parameters.Position;
        phantom.Orientation = new Quaternion(parameters.Orientation);
        PhysicsSystem.CopyGroup(ref phantom.Group, parameters.CollisionGroup);
        phantom.Unmovable = parameters.Unmovable;
        phantom.FullCollision = parameters.FullCollision;
        return phantom;
    }

    internal static PhysicsSystem.Phantom? NewPhantom(PhysicsSystem.PhantomParameters parameters)
    {
        PhysicsSystem.Phantom phantom = new();
        phantom.Handle = null;
        phantom.Callback = parameters.Callback;
        phantom.Attached = null;
        return phantom;
    }

    public static void UpdateJoints(int parent, GameObject? owner)
    {
        if (parent == -1)
        {
            return;
        }

        Transform parentTransform = EngineHost.Engine.GetTransform(parent);

        for (int child = EngineHost.Engine.GetInstanceChildNext(parent, global::Liberty.Engine.Scene.EngineFlags.DontRecurse, -1);
            child != -1; child = EngineHost.Engine.GetInstanceChildNext(parent, global::Liberty.Engine.Scene.EngineFlags.DontRecurse, child))
        {
            if ((GameObject?)EngineHost.Engine.GetUserObject(child) == owner)
            {
                Transform transform = parentTransform;
                ApplyJoint(ref transform, child);
                EngineHost.Engine.SetTransform(child, transform);
                float radius;
                Vector center;
                EngineHost.Engine.GetInstanceBoundingSphere(child, global::Liberty.Engine.Scene.EngineFlags.DontRecurse, out radius, out center);
                EngineHost.Engine.SetInstanceBoundingSphere(child, global::Liberty.Engine.Scene.EngineFlags.DontRecurse, radius, center);
                UpdateJoints(child, owner);
            }
        }
    }

    public static bool AnyActive()
    {
        return s_systems.Count != 0;
    }

    public static void MakePhysical(GameObject? @object, PhysicsSystem.CreateParameters parameters)
    {
        int instance = @object!.Index;
        EngineHost.Engine.SetUserObject(instance, @object);
        global::Liberty.Engine.Scene.PartName name = EngineHost.Engine.GetInstancePartName(instance);
        uint id = name.Crc;
        AddPart(@object, id, instance);

        PhysicsArchetype.Part? part = @object.GetArchetype()!.GetPhysicalPart(id);
        if (part == null)
        {
            part = PhysicsArchetype.GetDefaultPart();
        }
        MakePartPhysical(@object, part, parameters);

        if (@object.Physical == null)
        {
            GameLog.Error($"MakePhysical: failed to create the physics object for part ({(name.Name != null ? name.Name : "")}) in file ({(@object.GetArchetype()!.ArchetypeFile.GetString())}).");
            return;
        }

        CreateParameters childParameters = parameters.Clone();
        childParameters.Unmovable = false;
        if (parameters.AnimTechnique == GameObject.AnimGolem)
        {
            childParameters.Mass = GolemChildMass;
            childParameters.LinearDamping = GolemChildLinearDamping;
            childParameters.AngularDamping = GolemChildAngularDamping;
        }
        else if (parameters.AnimTechnique == GameObject.AnimAttached)
        {
            childParameters.Mass = 1.0f;
            childParameters.LinearDamping = DefaultLinearDamping;
            childParameters.AngularDamping = DefaultAngularDamping;
        }

        for (int child = EngineHost.Engine.GetInstanceChildNext(instance, global::Liberty.Engine.Scene.EngineFlags.DontRecurse, -1);
            child != -1; child = EngineHost.Engine.GetInstanceChildNext(instance, global::Liberty.Engine.Scene.EngineFlags.DontRecurse, child))
        {
            MakeChildPhysical(@object, child, childParameters);
        }

        if (parameters.CollisionState)
        {
            @object.EnableCollisions(true);
        }
    }

    public static void MakePhysicalBall(GameObject? @object, float radius, PhysicsSystem.CreateParameters parameters)
    {
        global::Liberty.Physics.World.PhysicsBodyParameters body = BodyParameters(parameters, false);
        body.Unmovable = parameters.Unmovable;

        StarSystemPhysics system = s_systems[parameters.System];
        @object!.Physical = system.CreateBall(@object.GetPosition(), @object.GetOrientation(), radius, body, @object);
        @object.System = system.SystemId;

        if (parameters.CollisionState && @object.Physical != null)
        {
            @object.CollisionStateManager = new CollisionStateManager(@object);
            @object.CollisionStateManager.EnableCollisions(true, true);
        }

        EngineHost.Engine.SetUserObject(@object.GetIndex(), @object);
    }

    public static void Startup(uint system)
    {
        if (s_systems.Count == 0)
        {
            global::Liberty.Physics.World.PhysicsCallbacks.Set(s_callbacks);
        }

        if (!s_systems.TryGetValue(system, out StarSystemPhysics? systemPhysics))
        {
            systemPhysics = new StarSystemPhysics(system);
            s_systems.Add(system, systemPhysics);
        }
        systemPhysics.Startup();
    }

    public static void Shutdown(uint system)
    {
        if (s_systems.TryGetValue(system, out StarSystemPhysics? systemPhysics))
        {
            if (--systemPhysics.StartupCount == 0)
            {
                systemPhysics.World!.Destroy();
                systemPhysics.World = null;
            }
            if (systemPhysics.StartupCount == 0)
            {
                s_systems.Remove(system);
            }
        }
    }

    public static void Update(uint system, float delta)
    {
        if (!IsProfiling())
        {
            s_systems[system].Update(delta);
            return;
        }

        long started = global::System.Diagnostics.Stopwatch.GetTimestamp();
        s_systems[system].Update(delta);
        RecordUpdateTime(started);
    }

    public static void GetCollisions(uint system, out global::System.ReadOnlySpan<PhysicsSystem.CollisionEvent> events)
    {
        StarSystemPhysics systemPhysics = s_systems[system];
        events = CollectionsMarshal.AsSpan(systemPhysics.Collisions);
    }

    public static void GenerateCollisions(Beam? beam)
    {
        Vector direction = beam!.GetPosition() - beam.GetLastPosition();
        float length = direction.Magnitude();
        if (length > 0.0001)
        {
            StarSystemPhysics systemPhysics = s_systems[beam.GetObjectDatabase()!.GetSystem()!.GetId()];
            direction = direction * (1.0f / length);
            systemPhysics.GenerateCollisions(beam, direction, length);
        }
    }

    public static int FindRayCollisions(uint system, in Vector rayStart, in Vector rayEnd, PhysicsSystem.RayHit[] hits)
    {
        return s_systems.TryGetValue(system, out StarSystemPhysics? systemPhysics) ? systemPhysics.FindRayCollisions(rayStart, rayEnd, hits) : 0;
    }

    public static int FindRayIntersect(GameObject? @object, in Vector rayStart, in Vector rayEnd, PhysicsSystem.RayHit[] hits)
    {
        int maxHits = hits.Length;
        Vector direction = rayEnd - rayStart;
        float length = direction.Magnitude();
        direction = direction * (1.0f / length);

        global::Liberty.Physics.World.PhysicsRayHit[] rayHits = new global::Liberty.Physics.World.PhysicsRayHit[maxHits];
        Vector start = rayStart;
        Vector rayDirection = direction;
        int count = @object!.Physical!.RayHits(start, rayDirection, length, rayHits);
        for (int hitIndex = 0; hitIndex < count; hitIndex++)
        {
            GameObject? hitObject = (GameObject?)rayHits[hitIndex].User;
            hits[hitIndex].Object = hitObject;
            hits[hitIndex].Position = rayStart + direction * rayHits[hitIndex].Distance;
            hits[hitIndex].Normal = hitObject!.GetOrientation() * rayHits[hitIndex].NormalObjectSpace;
            hits[hitIndex].Part = rayHits[hitIndex].Part;
        }
        return count;
    }

    public static int FindSphereCollisions(uint system, in Vector center, float radius, GameObject?[] objects)
    {
        return s_systems[system].FindSphereCollisions(center, radius, objects);
    }

    public static GameObject? DetachPart(int instance, PhysicsSystem.DetachParameters parameters)
    {
        EngineHost.Engine.DestroyJoint(EngineHost.Engine.GetInstanceParent(instance), instance);
        GameObject? @object = (GameObject?)EngineHost.Engine.GetUserObject(instance);
        if (@object!.Index == instance)
        {
            Detach(@object, parameters);
            return @object;
        }
        return MakeDetachedPart(@object, instance, parameters);
    }

    public static void DestroyPart(int instance)
    {
        EngineHost.Engine.DestroyJoint(EngineHost.Engine.GetInstanceParent(instance), instance);
        GameObject? @object = (GameObject?)EngineHost.Engine.GetUserObject(instance);
        if (@object!.Index == instance)
        {
            @object.Release();
            return;
        }

        @object.Parts.RemoveAll(part => Hierarchy.IsDescendant(instance, part.Instance));
        EngineHost.Engine.DestroyInstance(instance);
    }

    public static void RemakePhysical(GameObject? @object, PhysicsSystem.CreateParameters parameters, float radius)
    {
        RemakeBodies(@object, parameters, radius);
        if (parameters.CollisionState)
        {
            @object!.EnableCollisions(true);
        }
    }

    public static void UnmakePhysical(GameObject? @object)
    {
        UnmakeBodies(@object);
    }

    public static void CreatePhantom(PhysicsSystem.PhantomParameters parameters, float radius, ref object? handle)
    {
        global::Liberty.Physics.World.PhysicsPhantomParameters phantomTemplate = PhantomTemplate(parameters);
        StarSystemPhysics system = s_systems[parameters.System];
        Phantom phantom = NewPhantom(parameters)!;
        phantom.Handle = global::Liberty.Physics.World.PhysicsPhantom.CreateBall(system.World!, phantomTemplate, radius, parameters.Callback != null ? phantom : null);
        handle = phantom;
    }

    public static void CreatePhantom(PhysicsSystem.PhantomParameters parameters, PhysicsArchetype.Part part, ref object? handle)
    {
        if (part.Surface == null)
        {
            GameLog.Warning("Failed to create Phantom surface.");
            handle = null;
            return;
        }

        global::Liberty.Physics.World.PhysicsPhantomParameters phantomTemplate = PhantomTemplate(parameters);
        StarSystemPhysics system = s_systems[parameters.System];
        Phantom phantom = NewPhantom(parameters)!;
        phantom.Handle = global::Liberty.Physics.World.PhysicsPhantom.CreateShape(system.World!, phantomTemplate, part.Surface, parameters.Callback != null ? phantom : null);
        handle = phantom;
    }

    public static void DestroyPhantom(object? handle)
    {
        Phantom? phantom = (Phantom?)handle;
        if (phantom == null)
        {
            return;
        }

        if (phantom.Attached != null)
        {
            phantom.Attached.Phantoms.Remove(handle);
        }
        phantom.Handle!.Destroy();
    }

    public static bool GetPhantomCollisionState(object? handle)
    {
        Phantom? phantom = (Phantom?)handle;
        if (phantom != null && phantom.Handle != null)
        {
            return phantom.Handle.GetCollision();
        }
        return false;
    }

    public static void SetPhantomCollisionState(object? handle, bool enable)
    {
        Phantom? phantom = (Phantom?)handle;
        if (phantom != null)
        {
            phantom.Handle!.SetCollision(enable);
        }
    }

    public static void AttachPhantom(GameObject? @object, object? handle)
    {
        Phantom? phantom = (Phantom?)handle;
        if (phantom == null)
        {
            return;
        }
        DetachPhantom(handle);

        Vector position = phantom.Handle!.GetPosition();
        float distance = (@object!.GetPosition() - position).Magnitude();
        phantom.Handle.Attach(@object.Physical!, distance);
        @object.Phantoms.Add(handle);
        phantom.Attached = @object;
    }

    public static void DetachPhantom(object? handle)
    {
        Phantom? phantom = (Phantom?)handle;
        if (phantom == null || phantom.Attached == null)
        {
            return;
        }

        GameObject @object = phantom.Attached;
        phantom.Attached = null;
        @object.Phantoms.RemoveAll(attached => ReferenceEquals(attached, handle));

        phantom.Handle!.Detach(@object.Physical!.GetGroup());
    }

    public static void SetPhantomPosition(object? handle, in Vector position)
    {
        Phantom? phantom = (Phantom?)handle;
        if (phantom == null)
        {
            return;
        }

        Vector newPosition = position;
        phantom.Handle!.SetPosition(newPosition);
    }

    public static void GetPhantomPosition(object? handle, ref Vector position)
    {
        Phantom? phantom = (Phantom?)handle;
        if (phantom == null)
        {
            return;
        }

        Vector phantomPosition = phantom.Handle!.GetPosition();
        position = phantomPosition;
    }

    public static void GetClosestPhantomIntruderPosition(object? handle, ObjectType types, uint ignore, ref SimpleObject? closest, ref Vector position)
    {
        Phantom? phantom = (Phantom?)handle;
        if (phantom == null)
        {
            return;
        }

        global::Liberty.Physics.World.PhysicsIntruder[] intruders = new global::Liberty.Physics.World.PhysicsIntruder[16];
        int count = phantom.Handle!.GetIntruders(intruders);
        if (count > intruders.Length)
        {
            intruders = new global::Liberty.Physics.World.PhysicsIntruder[count];
            count = phantom.Handle.GetIntruders(intruders);
        }

        float best = float.MaxValue;
        for (int intruderIndex = 0; intruderIndex < count; intruderIndex++)
        {
            SimpleObject? simple = SimpleObject.Cast(Hierarchy.GetRoot((GameObject?)intruders[intruderIndex].User));
            if (simple == null || (simple.Type & types) == 0 || simple.Id == ignore)
            {
                continue;
            }
            if (intruders[intruderIndex].SquaredDistance < best)
            {
                best = intruders[intruderIndex].SquaredDistance;
                position = intruders[intruderIndex].ClosestPoint;
                closest = simple;
            }
        }
    }
}
