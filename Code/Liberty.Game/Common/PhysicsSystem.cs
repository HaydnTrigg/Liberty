using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using Liberty.Engine.Scene;
using Liberty.Files.Ini;
using Liberty.Physics.World;
using Liberty.Platform;

namespace Liberty.Game.Common;

public static class PhysicsSystem
{
    public interface IPhantomCallback
    {
        void Enter(GameObject @object);

        void Leave(GameObject @object);
    }

    public class PhantomParameters
    {
        public PhantomParameters()
        {
            Orientation = Matrix3.Identity;
            CollisionGroup = "";
        }

        public SystemId System;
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
            CollisionGroup = "";
        }
    }

    public class RayHit
    {
        public GameObject? Object;

        public GameObject RequiredObject => Object ?? throw new InvalidOperationException("The ray hit has no object.");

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

    public interface IController : IPhysicsControllerUser
    {
        ControllerState ControllerState { get; }

        ref PhysicsController? Handle => ref ControllerState.Handle;

        PhysicsController RequiredHandle => Handle ?? throw new InvalidOperationException("The controller has no object.");

        void Wakeup()
        {
            if (Handle != null)
            {
                Handle.Wakeup();
            }
        }

        static void Register(PhysicsSystem.IController controller, GameObject @object)
        {
            if (controller.Handle == null)
            {
                controller.Handle = new PhysicsController(controller);
            }
            controller.Handle.Register(@object.RequiredPhysical);
        }

        static void UnRegister(PhysicsSystem.IController controller)
        {
            if (controller.Handle != null)
            {
                controller.Handle.Unregister();
            }
        }

        void Push(in Vector force, float time)
        {
            RequiredHandle.Push(force, time);
        }

        void Rotate(in Vector torque, float time)
        {
            RequiredHandle.Rotate(torque, time);
        }
    }

    public class ControllerState
    {
        public PhysicsController? Handle;

        protected virtual void Destruct()
        {
            if (Handle != null)
            {
                Handle.Dispose();
            }
        }

        public void Delete() => Destruct();
    }

    public class ObjectController
    {
        public ObjectController(PhysicsBody body, in PhysicsGolemParameters parameters)
        {
            Golem = body.AddGolem(parameters, this as IPhysicsGolemUser);
        }

        public readonly PhysicsGolem Golem;

        protected virtual void Destruct()
        {
            Golem.Dispose();
        }

        public void Delete() => Destruct();
    }

    public class CollisionStateManager
    {
        public GameObject GameObject;
        public PhysicsCollisionState State;

        public CollisionStateManager(GameObject @object)
        {
            GameObject = @object;
            bool phantomPhysics = false;
            if (@object.archetype is Archetype.Root rootArchetype)
            {
                phantomPhysics = rootArchetype.PhantomPhysics;
            }
            State = new PhysicsCollisionState(phantomPhysics);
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
            AnimTechnique = GameObject.AnimAttached;
            CollisionState = true;
            CollisionGroup = "";
        }

        public float Mass;
        public float LinearDamping;
        public Vector AngularDamping;
        public SystemId System;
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

    public static Func<GameObject?, GameObject?, bool>? CollisionFilter;

    public static float GetMass(GameObject @object)
    {
        return @object.RequiredPhysical.Mass;
    }

    public static Vector GetMomentOfInertia(GameObject @object)
    {
        return @object.RequiredPhysical.Inertia;
    }

    public static float GetBoundingRadius(GameObject @object, bool children, ref Vector center)
    {
        return BoundingRadius(@object, children, true, ref center);
    }

    public static Vector GetCenterOfMass(GameObject @object)
    {
        return @object.RequiredPhysical.CenterOfMass(@object.Multipart);
    }

    public static void Detach(GameObject @object, PhysicsSystem.DetachParameters parameters)
    {
        if (@object.AnimTechnique == GameObject.AnimAttached)
        {
            List<SavedCollisionState> states = [];
            DetachChildrenBelow(@object.Instance, @object, states);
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

    public static void AttachChildren(GameObject root, GameObject @object)
    {
        AttachChildrenBelow(@object.Instance, root, @object);
    }

    public static void Attach(GameObject root, GameObject @object)
    {
        List<SavedCollisionState> states = [];
        DetachChildrenBelow(@object.Instance, @object, states);
        AttachOne(root, @object);
        AttachChildren(root, @object);
        RestoreCollisionStates(states);
    }

    public static string GetCollisionGroup(GameObject @object)
    {
        return @object.RequiredPhysical.Group;
    }

    public static void SetCollisionGroup(GameObject @object, string group)
    {
        @object.RequiredPhysical.Group = group;
    }

    public static string CollisionGroupOf(ObjectId id)
    {
        const string Digits = "0123456789abcdefghijklmn";
        string text = "";
        uint rest = id.Value;
        do
        {
            text = Digits[(int)(rest % 24)] + text;
            rest /= 24;
        }
        while (rest != 0);
        return text;
    }

    public static void BeamWithChildren(GameObject @object, in Vector position, in Matrix3 orientation, bool optimize)
    {
        Transform transform = new(orientation, position);
        Transform inverse = @object.GetTransform().Inverse();

        BeamOne(@object, transform, optimize);
        BeamChildrenBelow(@object, @object.Instance, transform, inverse, optimize);
    }

    public static void DeactivatePhysics(GameObject @object)
    {
        @object.Controller?.Delete();
        @object.Controller = null;
        @object.CollisionStateManager?.Delete();
        @object.CollisionStateManager = null;

        if (@object.Physical is PhysicsBody physical)
        {
            @object.Physical = null;
            @object.System = SystemId.None;
            physical.Dispose();
        }

        @object.Multipart = null;
    }

    public static void GetDamping(GameObject @object, ref float linear, ref Vector angular)
    {
        @object.RequiredPhysical.GetDamping(out linear, out Vector angularDamping);
        angular = angularDamping;
    }

    public static void SetDamping(GameObject @object, float linear, in Vector angular)
    {
        @object.RequiredPhysical.SetDamping(linear, angular);
    }

    public static void Wakeup(GameObject @object)
    {
        @object.RequiredPhysical.EnsureInSimulation();
    }

    public static void AddImpulseAtPoint(GameObject @object, in Vector impulse, in Vector point)
    {
        @object.RequiredPhysical.PushAtPoint(impulse, point);
    }

    public static void LinearImpulse(GameObject @object, in Vector impulse, float factor)
    {
        @object.RequiredPhysical.CenterPush(impulse, factor);
    }

    public static void AddToVelocity(GameObject @object, in Vector velocity)
    {
        @object.RequiredPhysical.AddVelocity(velocity);
    }

    public static void AddCoreVelocity(GameObject @object, in Vector velocity)
    {
        @object.RequiredPhysical.AddCoreVelocity(velocity);
    }

    public static void AddToLocalAngularVelocity(GameObject @object, in Vector velocity)
    {
        @object.RequiredPhysical.AddRotationSpeedCoreSpace(velocity);
    }

    public static Vector GetLocalAngularVelocity(GameObject @object)
    {
        return @object.RequiredPhysical.RotationSpeedCoreSpace;
    }

    public static Vector GetVelocity(GameObject @object)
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
        return @object.Physical.Velocity;
    }

    public static bool GetCollisionState(GameObject @object)
    {
        if (@object.Physical != null)
        {
            return @object.RequiredCollisionStateManager.GetDesiredCollisionState();
        }
        return false;
    }

    public static void SetCollisionState(GameObject @object, bool enable)
    {
        if (@object.Physical != null)
        {
            @object.RequiredCollisionStateManager.EnableCollisions(enable, true);
        }
    }

    public static void BeginRemoteControl(SimpleObject simple, in Vector position, in Vector velocity, in Quaternion orientation)
    {
        PhysicsGolemParameters golemParameters = default;
        golemParameters.ForceFactor = 1.0f;
        golemParameters.DampFactor = 1.0f;
        golemParameters.TorqueFactor = 1.0f;
        golemParameters.AngularDampFactor = 1.0f;
        golemParameters.MaxForce = new Vector(1e12f, 1e12f, 1e12f);
        golemParameters.MaxTorque = 1e12f;
        golemParameters.MaxDeltaPosition = RemoteControlMaxDeltaPosition;
        golemParameters.MaxDeltaOrientation = RemoteControlMaxDeltaOrientation;
        golemParameters.Remote = true;
        simple.Controller = new RemotePhysicsController(simple.RequiredPhysical, golemParameters, position, velocity, orientation);
    }

    public static void UpdateRemoteControl(SimpleObject simple, in Vector position, in Quaternion orientation, double time)
    {
        if (simple.Controller != null)
        {
            ((RemotePhysicsController)simple.Controller).RemoteUpdate(position, orientation, time);
        }
    }

    public static void EndRemoteControl(SimpleObject simple)
    {
        if (simple.Controller != null)
        {
            simple.Controller.Delete();
            simple.Controller = null;
        }
    }

    internal static void GetOwnBodyRadius(GameObject @object, ref float radius)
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

    internal static float BoundingRadius(GameObject @object, bool children, bool attached, ref Vector center)
    {
        float radius = 0.0f;
        bool own = false;

        switch (@object.AnimTechnique)
        {
            case GameObject.AnimOwnObject:
                if (@object.Phantoms.Count == 0)
                {
                    radius = @object.RequiredPhysical.GeometryRadius();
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
                    radius = @object.RequiredPhysical.GeometryRadius();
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
                Log.Error("PhysicsSystem.CreateParameters.BoundingRadius: unknown animation technique!");
                break;
        }

        center = PhysicsSystem.GetCenterOfMass(@object);
        if (!children && !own)
        {
            return radius;
        }

        float childrenRadius = ChildrenBoundingRadius(center, @object, @object.Instance, children, own);
        return childrenRadius > radius ? childrenRadius : radius;
    }

    internal static float ChildrenBoundingRadius(in Vector center, GameObject? owner, EngineInstance? instance, bool children, bool attached)
    {
        float radius = 0.0f;

        if (instance == null)
        {
            return radius;
        }

        foreach (EngineInstance child in instance.Children)
        {
            GameObject @object = Hierarchy.RequireObject(child);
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
        public required GameObject Object;
        public bool Enabled;
    }

    internal static void DetachOne(GameObject @object, PhysicsSystem.DetachParameters parameters)
    {
        if (@object.Physical != null)
        {
            PhysicsBodyParameters body = default;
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

    internal static void DetachChildrenBelow(EngineInstance? instance, GameObject? owner, List<PhysicsSystem.SavedCollisionState> states)
    {
        if (instance == null)
        {
            return;
        }

        foreach (EngineInstance child in instance.Children)
        {
            GameObject? @object = child.Owner;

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

    internal static void AttachOne(GameObject root, GameObject @object)
    {
        if (root.Physical != null && @object.Physical != null)
        {
            root.Physical.Attach(@object.Physical, -1.0f, true);
            @object.AnimTechnique = GameObject.AnimAttached;
        }
    }

    internal static void AttachChildrenBelow(EngineInstance? instance, GameObject root, GameObject? owner)
    {
        if (instance == null)
        {
            return;
        }

        foreach (EngineInstance child in instance.Children)
        {
            GameObject? @object = child.Owner;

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

    internal static void BeamOne(GameObject @object, in Transform transform, bool optimize)
    {
        Vector position = transform.Translation;
        Quaternion rotation = new(transform.Orientation);

        @object.RequiredPhysical.Beam(position, rotation, optimize);
        if (@object.Phantoms.Count != 0)
        {
            Matrix3 inverse = @object.GetOrientation().Transpose();

            foreach (PhysicsSystem.Phantom phantom in @object.Phantoms)
            {
                Vector phantomPosition = default;
                PhysicsSystem.GetPhantomPosition(phantom, ref phantomPosition);
                PhysicsSystem.SetPhantomPosition(phantom, transform * (inverse * (phantomPosition - @object.GetPosition())));
            }
        }

        @object.SetTransform(transform);
        PhysicsSystem.UpdateJoints(@object.Instance, @object);
    }

    internal static void BeamChildrenBelow(GameObject? @object, EngineInstance? instance, in Transform transform, in Transform inverse, bool optimize)
    {
        if (instance == null)
        {
            return;
        }

        foreach (EngineInstance child in instance.Children)
        {
            GameObject childObject = Hierarchy.RequireObject(child);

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
                Log.Error("Unknown animation technique in PhysicsSystem.SavedCollisionState.BeamChildrenBelow");
            }

            BeamChildrenBelow(childObject, child, transform, inverse, optimize);
        }
    }

    public class Phantom : IPhysicsPhantomUser
    {
        public readonly PhysicsPhantom Handle;
        public readonly PhysicsSystem.IPhantomCallback? Callback;
        public GameObject? Attached;

        internal Phantom(StarSystemPhysics system, in PhysicsPhantomParameters template, float radius, PhysicsSystem.IPhantomCallback? callback)
        {
            Callback = callback;
            Handle = PhysicsPhantom.CreateBall(system.World, template, radius, callback != null ? this : null);
        }

        internal Phantom(StarSystemPhysics system, in PhysicsPhantomParameters template, PhysicsSurface surface, PhysicsSystem.IPhantomCallback? callback)
        {
            Callback = callback;
            Handle = PhysicsPhantom.CreateShape(system.World, template, surface, callback != null ? this : null);
        }

        void IPhysicsPhantomUser.ObjectEntered(IPhysicsObjectUser user)
        {
            Callback?.Enter((GameObject)user);
        }

        void IPhysicsPhantomUser.ObjectLeft(IPhysicsObjectUser user)
        {
            Callback?.Leave((GameObject)user);
        }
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
            PhysicsSystem.s_profile.UpdatesPerReport = Math.Max(0, (int)Settings.Number("Physics", "Profile", 0));
            PhysicsSystem.s_profile.TicksPerSecond = Stopwatch.Frequency;
        }
        return PhysicsSystem.s_profile.UpdatesPerReport > 0;
    }

    internal static void RecordUpdateTime(long started)
    {
        long ended = Stopwatch.GetTimestamp();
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
            Log.Write(LogSeverity.Notice, text);
            PhysicsSystem.s_profile.WindowTicks = 0;
        }
    }

    internal static Dictionary<SystemId, StarSystemPhysics> s_systems = [];

    internal static GameObject RequireGameObject(IPhysicsObjectUser? user)
    {
        return (GameObject?)user ?? throw new InvalidOperationException("The physics object has no game object.");
    }

    internal static void ApplyJoint(ref Transform transform, EngineInstance child)
    {
        JointInfo joint = Hierarchy.RequireJoint(child);
        Matrix3 orientation = transform.Orientation;
        ref Matrix3 rotation = ref transform.Orientation;

        switch (joint.Type)
        {
            case JointType.Revolute:
            {
                float angle = 0.0f;
                child.GetJointState(new Span<float>(ref angle));

                float halfAngle = angle * 0.5f;
                float sine = (float)Math.Sin((double)halfAngle) / joint.Axis.Magnitude();
                Quaternion turn = default;
                turn.W = (float)Math.Cos((double)halfAngle);
                Vector turnVector = joint.Axis * sine;
                turn.X = turnVector.X;
                turn.Y = turnVector.Y;
                turn.Z = turnVector.Z;

                rotation = rotation * (new Matrix3(turn) * joint.RelativeOrientation);
                transform.Translation = transform.Translation + (orientation * joint.ParentPoint - rotation * joint.ChildPoint);
                break;
            }

            case JointType.Fixed:
                rotation = rotation * joint.RelativeOrientation;
                transform.Translation = transform.Translation + orientation * joint.ChildPoint;
                break;

            case JointType.Prismatic:
            {
                float offset = 0.0f;
                child.GetJointState(new Span<float>(ref offset));
                rotation = rotation * joint.RelativeOrientation;
                transform.Translation = transform.Translation + (orientation * (joint.ParentPoint + joint.Axis * offset) - rotation * joint.ChildPoint);
                break;
            }

            default:
                break;
        }
    }

    internal static void AddPart(GameObject @object, uint id, EngineInstance? instance)
    {
        GameObject.PartInstance part = new();
        part.Part = id;
        part.Instance = instance;
        part.Shield = false;
        @object.Parts.Add(part);
    }

    internal static PhysicsBodyParameters BodyParameters(PhysicsSystem.CreateParameters parameters, bool inertia)
    {
        PhysicsBodyParameters body = default;
        body.Group = parameters.CollisionGroup;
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

    internal static void MakePartPhysical(GameObject @object, PhysicsArchetype.Part part, PhysicsSystem.CreateParameters parameters)
    {
        if (part.Surface == null)
        {
            Log.Error("MakePartPhysical: no surface for the part's archetype");
            return;
        }

        @object.SurfaceExtents = part;
        @object.Multipart = new PhysicsShape(part.Surface, @object);
        @object.CollisionStateManager = new PhysicsSystem.CollisionStateManager(@object);

        PhysicsBodyParameters body = PhysicsSystem.BodyParameters(parameters, true);
        body.Unmovable = parameters.Unmovable;
        body.MassCenterAtOrigin = !GameMode.IsSinglePlayer();

        if (PhysicsSystem.s_systems.TryGetValue(parameters.System, out StarSystemPhysics? systemPhysics))
        {
            systemPhysics.CreatePolygon(@object, body);
        }
        else
        {
            Log.Error("Tried to create physics before the physics world was initialized.");
        }
    }

    internal static void SetupPartController(GameObject @object, PhysicsSystem.CreateParameters parameters)
    {
        switch (parameters.AnimTechnique)
        {
            case GameObject.AnimGolem:
            {
                @object.AnimTechnique = GameObject.AnimGolem;
                PhysicsGolemParameters golem = default;
                golem.ForceFactor = PhysicsSystem.GolemForceFactor;
                golem.DampFactor = PhysicsSystem.GolemDampFactor;
                golem.TorqueFactor = PhysicsSystem.GolemTorqueFactor;
                golem.AngularDampFactor = PhysicsSystem.GolemAngularDampFactor;
                golem.MaxForce = PhysicsSystem.GolemMaxTranslationForce;
                golem.MaxTorque = PhysicsSystem.GolemMaxTorque;
                golem.MaxDeltaPosition = PhysicsSystem.GolemMaxDeltaPosition;
                golem.MaxDeltaOrientation = PhysicsSystem.GolemDeltaOrientation;
                @object.Controller = new PhysicsSystem.ObjectController(@object.RequiredPhysical, golem);

                Vector position = @object.GetPosition();
                Vector velocity = new Vector(0.0f, 0.0f, 0.0f);
                Quaternion orientation = new Quaternion(@object.GetOrientation());
                @object.Controller.Golem.SetTarget(position, velocity, orientation);
                break;
            }

            case GameObject.AnimAttached:
                @object.AnimTechnique = GameObject.AnimAttached;
                Hierarchy.RequireObject(@object.RequiredInstance.Root).RequiredPhysical.Attach(@object.RequiredPhysical, -1.0f, false);
                break;
        }
    }

    internal static void MakeChildPhysical(GameObject @object, EngineInstance instance, PhysicsSystem.CreateParameters parameters)
    {
        PartName name = instance.PartName;
        uint id = name.Crc;
        PhysicsArchetype.Part? part = @object.GetArchetype().GetPhysicalPart(id);
        GameObject? owner;

        if (part != null && !part.Fixed)
        {
            owner = GameObject.Alloc(GameObject.Class.Object);
            owner.Open(@object.GetArchetype());
            instance.Handler = owner;
            instance.Owner = owner;
            PhysicsSystem.AddPart(owner, id, instance);
            PhysicsSystem.MakePartPhysical(owner, part, parameters);
            PhysicsSystem.SetupPartController(owner, parameters);
        }
        else
        {
            instance.Owner = @object;
            PhysicsSystem.AddPart(@object, id, instance);
            owner = @object;
        }

        foreach (EngineInstance child in instance.Children)
        {
            MakeChildPhysical(owner, child, parameters);
        }
    }

    internal static GameObject? MakeDetachedPart(GameObject parent, EngineInstance instance, PhysicsSystem.DetachParameters parameters)
    {
        GameObject? @object = GameObject.Alloc(GameObject.Class.Object);
        instance.Handler = @object;
        @object.Open(parent.GetArchetype());
        PartName name = instance.PartName;
        PhysicsArchetype.Part part = parent.GetArchetype().GetPhysicalPart(name.Crc) ?? PhysicsArchetype.GetDefaultPart();
        @object.SurfaceExtents = part;
        @object.Multipart = new PhysicsShape(part.Surface ?? throw new InvalidOperationException("The part has no collision surface."), @object);
        @object.CollisionStateManager = new PhysicsSystem.CollisionStateManager(@object);

        PhysicsBodyParameters body = default;
        body.Mass = parameters.Mass;
        body.LinearDamping = parameters.LinearDamping;
        body.AngularDamping = parameters.AngularDamping;
        body.Group = parameters.CollisionGroup;
        if (parameters.HasInertia)
        {
            body.HasInertia = true;
            body.Inertia = parameters.Inertia;
        }

        PhysicsSystem.s_systems[parent.System].CreatePolygon(@object, body);
        instance.Owner = @object;

        foreach (EngineInstance child in instance.Descendants)
        {
            if (child.Owner == parent)
            {
                child.Owner = @object;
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

    internal static void RemakeBodies(GameObject @object, PhysicsSystem.CreateParameters parameters, float radius)
    {
        PhysicsBodyParameters body = PhysicsSystem.BodyParameters(parameters, true);

        StarSystemPhysics system = PhysicsSystem.s_systems[parameters.System];
        if (@object.Multipart != null)
        {
            system.CreatePolygon(@object, body);
        }
        else
        {
            @object.Physical = system.CreateBall(@object.GetPosition(), @object.GetOrientation(), radius, body, @object);
            @object.System = system.SystemId;
        }

        if (@object.Instance == null)
        {
            return;
        }

        foreach (EngineInstance child in @object.Instance.Children)
        {
            RemakeChild(@object, child, parameters);
        }
    }

    internal static void RemakeChild(GameObject owner, EngineInstance instance, PhysicsSystem.CreateParameters parameters)
    {
        GameObject? @object = instance.Owner;
        if (@object != null && @object != owner)
        {
            PhysicsSystem.RemakeBodies(@object, parameters, 0.0f);
            GameObject root = Hierarchy.RequireObject(owner.RequiredInstance.Root);
            PhysicsSystem.Attach(root, @object);
            if (parameters.CollisionState)
            {
                @object.RequiredCollisionStateManager.EnableCollisions(true, true);
            }
        }
        else
        {
            foreach (EngineInstance child in instance.Children)
            {
                RemakeChild(owner, child, parameters);
            }
        }
    }

    internal static void UnmakeChild(GameObject? owner, EngineInstance instance)
    {
        GameObject? @object = instance.Owner;
        if (@object != null && @object != owner)
        {
            UnmakeBodies(@object);
        }
        else
        {
            foreach (EngineInstance child in instance.Children)
            {
                UnmakeChild(owner, child);
            }
        }
    }

    internal static void UnmakeBodies(GameObject @object)
    {
        PhysicsBody physical = @object.RequiredPhysical;
        @object.Physical = null;
        @object.System = SystemId.None;
        physical.Dispose();

        if (@object.Instance != null)
        {
            foreach (EngineInstance child in @object.Instance.Children)
            {
                PhysicsSystem.UnmakeChild(@object, child);
            }
        }
    }

    internal static PhysicsPhantomParameters PhantomTemplate(PhysicsSystem.PhantomParameters parameters)
    {
        PhysicsPhantomParameters phantom = default;
        phantom.Position = parameters.Position;
        phantom.Orientation = new Quaternion(parameters.Orientation);
        phantom.Group = parameters.CollisionGroup;
        phantom.Unmovable = parameters.Unmovable;
        phantom.FullCollision = parameters.FullCollision;
        return phantom;
    }

    public static void UpdateJoints(EngineInstance? parent, GameObject? owner)
    {
        if (parent == null)
        {
            return;
        }

        Transform parentTransform = parent.Transform;

        foreach (EngineInstance child in parent.Children)
        {
            if (child.Owner == owner)
            {
                Transform transform = parentTransform;
                ApplyJoint(ref transform, child);
                child.Transform = transform;
                float radius;
                Vector center;
                child.GetBoundingSphere(out radius, out center, recurse: false);
                child.SetBoundingSphere(radius, center, recurse: false);
                UpdateJoints(child, owner);
            }
        }
    }

    public static bool AnyActive()
    {
        return s_systems.Count != 0;
    }

    public static void MakePhysical(GameObject @object, PhysicsSystem.CreateParameters parameters)
    {
        EngineInstance? instance = @object.Instance;
        if (instance != null)
        {
            instance.Owner = @object;
        }
        PartName name = instance?.PartName ?? default;
        uint id = name.Crc;
        AddPart(@object, id, instance);

        PhysicsArchetype.Part part = @object.GetArchetype().GetPhysicalPart(id) ?? PhysicsArchetype.GetDefaultPart();
        MakePartPhysical(@object, part, parameters);

        if (@object.Physical == null)
        {
            Log.Error($"MakePhysical: failed to create the physics object for part ({(name.Name != null ? name.Name : "")}) in file ({(@object.GetArchetype().ArchetypeFile.GetString())}).");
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

        if (instance != null)
        {
            foreach (EngineInstance child in instance.Children)
            {
                MakeChildPhysical(@object, child, childParameters);
            }
        }

        if (parameters.CollisionState)
        {
            @object.EnableCollisions(true);
        }
    }

    public static void MakePhysicalBall(GameObject @object, float radius, PhysicsSystem.CreateParameters parameters)
    {
        PhysicsBodyParameters body = BodyParameters(parameters, false);
        body.Unmovable = parameters.Unmovable;

        StarSystemPhysics system = s_systems[parameters.System];
        @object.Physical = system.CreateBall(@object.GetPosition(), @object.GetOrientation(), radius, body, @object);
        @object.System = system.SystemId;

        if (parameters.CollisionState && @object.Physical != null)
        {
            @object.CollisionStateManager = new CollisionStateManager(@object);
            @object.CollisionStateManager.EnableCollisions(true, true);
        }

        if (@object.Instance != null)
        {
            @object.Instance.Owner = @object;
        }
    }

    public static void Startup(SystemId system)
    {
        if (!s_systems.TryGetValue(system, out StarSystemPhysics? systemPhysics))
        {
            systemPhysics = new StarSystemPhysics(system);
            s_systems.Add(system, systemPhysics);
        }
        systemPhysics.StartupCount++;
    }

    public static void Shutdown(SystemId system)
    {
        if (s_systems.TryGetValue(system, out StarSystemPhysics? systemPhysics) && --systemPhysics.StartupCount == 0)
        {
            systemPhysics.World.Dispose();
            s_systems.Remove(system);
        }
    }

    public static void Update(SystemId system, float delta)
    {
        if (!IsProfiling())
        {
            s_systems[system].Update(delta);
            return;
        }

        long started = Stopwatch.GetTimestamp();
        s_systems[system].Update(delta);
        RecordUpdateTime(started);
    }

    public static void GetCollisions(SystemId system, out ReadOnlySpan<PhysicsSystem.CollisionEvent> events)
    {
        StarSystemPhysics systemPhysics = s_systems[system];
        events = CollectionsMarshal.AsSpan(systemPhysics.Collisions);
    }

    public static void ClearCollisions(SystemId system)
    {
        s_systems[system].Collisions.Clear();
    }

    public static void GenerateCollisions(Beam beam)
    {
        Vector direction = beam.GetPosition() - beam.GetLastPosition();
        float length = direction.Magnitude();
        if (length > 0.0001)
        {
            StarSystemPhysics systemPhysics = s_systems[beam.RequiredObjectDatabase.RequiredSystem.GetId()];
            direction = direction * (1.0f / length);
            systemPhysics.GenerateCollisions(beam, direction, length);
        }
    }

    public static int FindRayCollisions(SystemId system, in Vector rayStart, in Vector rayEnd, PhysicsSystem.RayHit[] hits)
    {
        return s_systems.TryGetValue(system, out StarSystemPhysics? systemPhysics) ? systemPhysics.FindRayCollisions(rayStart, rayEnd, hits) : 0;
    }

    public static int FindRayIntersect(GameObject @object, in Vector rayStart, in Vector rayEnd, PhysicsSystem.RayHit[] hits)
    {
        int maxHits = hits.Length;
        Vector direction = rayEnd - rayStart;
        float length = direction.Magnitude();
        direction = direction * (1.0f / length);

        PhysicsRayHit[] rayHits = new PhysicsRayHit[maxHits];
        Vector start = rayStart;
        Vector rayDirection = direction;
        int count = @object.RequiredPhysical.RayHits(start, rayDirection, length, rayHits);
        for (int hitIndex = 0; hitIndex < count; hitIndex++)
        {
            GameObject hitObject = RequireGameObject(rayHits[hitIndex].User);
            hits[hitIndex].Object = hitObject;
            hits[hitIndex].Position = rayStart + direction * rayHits[hitIndex].Distance;
            hits[hitIndex].Normal = hitObject.GetOrientation() * rayHits[hitIndex].NormalObjectSpace;
            hits[hitIndex].Part = rayHits[hitIndex].Part;
        }
        return count;
    }

    public static int FindSphereCollisions(SystemId system, in Vector center, float radius, GameObject?[] objects)
    {
        return s_systems[system].FindSphereCollisions(center, radius, objects);
    }

    public static GameObject? DetachPart(EngineInstance instance, PhysicsSystem.DetachParameters parameters)
    {
        instance.Detach();
        GameObject @object = Hierarchy.RequireObject(instance);
        if (@object.Instance == instance)
        {
            Detach(@object, parameters);
            return @object;
        }
        return MakeDetachedPart(@object, instance, parameters);
    }

    public static void DestroyPart(EngineInstance instance)
    {
        instance.Detach();
        GameObject @object = Hierarchy.RequireObject(instance);
        if (@object.Instance == instance)
        {
            @object.Release();
            return;
        }

        @object.Parts.RemoveAll(part => Hierarchy.IsDescendant(instance, part.Instance));
        instance.Destroy();
    }

    public static void RemakePhysical(GameObject @object, PhysicsSystem.CreateParameters parameters, float radius)
    {
        RemakeBodies(@object, parameters, radius);
        if (parameters.CollisionState)
        {
            @object.EnableCollisions(true);
        }
    }

    public static void UnmakePhysical(GameObject @object)
    {
        UnmakeBodies(@object);
    }

    public static void CreatePhantom(PhysicsSystem.PhantomParameters parameters, float radius, ref PhysicsSystem.Phantom? handle)
    {
        PhysicsPhantomParameters phantomTemplate = PhantomTemplate(parameters);
        StarSystemPhysics system = s_systems[parameters.System];
        handle = new Phantom(system, phantomTemplate, radius, parameters.Callback);
    }

    public static void CreatePhantom(PhysicsSystem.PhantomParameters parameters, PhysicsArchetype.Part part, ref PhysicsSystem.Phantom? handle)
    {
        if (part.Surface == null)
        {
            Log.Warning("Failed to create Phantom surface.");
            handle = null;
            return;
        }

        PhysicsPhantomParameters phantomTemplate = PhantomTemplate(parameters);
        StarSystemPhysics system = s_systems[parameters.System];
        handle = new Phantom(system, phantomTemplate, part.Surface, parameters.Callback);
    }

    public static void DestroyPhantom(PhysicsSystem.Phantom? phantom)
    {
        if (phantom == null)
        {
            return;
        }

        if (phantom.Attached != null)
        {
            phantom.Attached.Phantoms.Remove(phantom);
        }
        phantom.Handle.Dispose();
    }

    public static bool GetPhantomCollisionState(PhysicsSystem.Phantom? phantom)
    {
        if (phantom != null)
        {
            return phantom.Handle.CollisionEnabled;
        }
        return false;
    }

    public static void SetPhantomCollisionState(PhysicsSystem.Phantom? phantom, bool enable)
    {
        if (phantom != null)
        {
            phantom.Handle.CollisionEnabled = enable;
        }
    }

    public static void AttachPhantom(GameObject @object, PhysicsSystem.Phantom? phantom)
    {
        if (phantom == null)
        {
            return;
        }
        DetachPhantom(phantom);

        Vector position = phantom.Handle.Position;
        float distance = (@object.GetPosition() - position).Magnitude();
        phantom.Handle.Attach(@object.RequiredPhysical, distance);
        @object.Phantoms.Add(phantom);
        phantom.Attached = @object;
    }

    public static void DetachPhantom(PhysicsSystem.Phantom? phantom)
    {
        if (phantom == null || phantom.Attached == null)
        {
            return;
        }

        GameObject @object = phantom.Attached;
        phantom.Attached = null;
        @object.Phantoms.RemoveAll(attached => attached == phantom);

        phantom.Handle.Detach(@object.RequiredPhysical.Group);
    }

    public static void SetPhantomPosition(PhysicsSystem.Phantom? phantom, in Vector position)
    {
        if (phantom == null)
        {
            return;
        }

        Vector newPosition = position;
        phantom.Handle.Position = newPosition;
    }

    public static void GetPhantomPosition(PhysicsSystem.Phantom? phantom, ref Vector position)
    {
        if (phantom == null)
        {
            return;
        }

        Vector phantomPosition = phantom.Handle.Position;
        position = phantomPosition;
    }

    private static PhysicsIntruder[] s_intruders = new PhysicsIntruder[16];

    public static void GetClosestPhantomIntruderPosition(PhysicsSystem.Phantom? phantom, ObjectTypeSet types, ObjectId ignore, ref SimpleObject? closest, ref Vector position)
    {
        if (phantom == null)
        {
            return;
        }

        PhysicsIntruder[] intruders = s_intruders;
        int count = phantom.Handle.GetIntruders(intruders);
        if (count > intruders.Length)
        {
            s_intruders = intruders = new PhysicsIntruder[count];
            count = phantom.Handle.GetIntruders(intruders);
        }

        float best = float.MaxValue;
        for (int intruderIndex = 0; intruderIndex < count; intruderIndex++)
        {
            SimpleObject? simple = SimpleObject.Cast(Hierarchy.GetRoot(RequireGameObject(intruders[intruderIndex].User)));
            if (simple == null || !types.Contains(simple.Type) || simple.Id == ignore)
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
        Array.Clear(intruders, 0, Math.Min(count, intruders.Length));
    }
}
