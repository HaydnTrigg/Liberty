
namespace Liberty.Game.Common;

public static partial class PhySys
{
    public partial interface CObjectCB
    {
        void enter(CObject? @object);

        void leave(CObject? @object);
    }

    public partial class PhantomParms
    {
        public PhantomParms()
        {
            system = 0;
            unmoveable = false;
            fullCollision = false;
            position = new Vector(0.0f, 0.0f, 0.0f);
            callback = null;
            orientation = Matrix3.Identity;
            collisionGroup = "";
        }

        public uint system;
        public bool unmoveable;
        public bool fullCollision;
        public string collisionGroup { get; set => field = Text.Fit(value, 9); } = "";
        public Vector position;
        public Matrix3 orientation;
        public PhySys.CObjectCB? callback;
    }

    public partial class DetachParms
    {
        public float linearDamping;
        public Vector angularDamping;
        public string collisionGroup { get; set => field = Text.Fit(value, 7); } = "";
        public float mass;
        public bool hasInertia;
        public Vector inertia;
    }

    public partial class RayHit
    {
        public CObject? @object;
        public Vector position;
        public Vector normal;
        public uint part;
    }

    public partial class CollisionEvent
    {
        public CObject? objA;
        public CObject? objB;
        public uint partA;
        public uint partB;
        public Vector position;
        public Vector normal;
        public Vector impulse;
    }

    public partial interface Controller
    {
        Controller_State Controller_state { get; }

        ref global::Liberty.Physics.PhysicsController? handle => ref Controller_state.handle;

        void simulate(float delta);
    }

    public partial class Controller_State
    {
        public global::Liberty.Physics.PhysicsController? handle;
    }

    public partial class ObjectController
    {
        public ObjectController()
        {
            golem = null;
        }

        public global::Liberty.Physics.PhysicsGolem? golem;
    }

    public partial class PhyCollisionStateManager
    {
        public CObject? cobject;
        public global::Liberty.Physics.PhysicsCollisionState? state;
    }

    public partial class CreateParms : IClone<CreateParms>
    {
        public CreateParms()
        {
            mass = 1.0f;
            linearDamping = DEFAULT_LINEAR_DAMPING;
            angularDamping = DEFAULT_ANGULAR_DAMPING;
            system = 0;
            animTechnique = 2;
            unmoveable = false;
            collisionState = true;
            hasInertia = false;
            momentOfInertia = new Vector(0.0f, 0.0f, 0.0f);
            collisionGroup = "";
        }

        public float mass;
        public float linearDamping;
        public Vector angularDamping;
        public uint system;
        public int animTechnique;
        public bool unmoveable;
        public bool collisionState;
        public string collisionGroup { get; set => field = Text.Fit(value, 8); } = "";
        public bool hasInertia;
        public Vector momentOfInertia;

        public CreateParms Clone()
        {
            CreateParms copy = new();
            copy.CopyFrom(this);
            return copy;
        }

        public void CopyFrom(CreateParms other)
        {
            mass = other.mass;
            linearDamping = other.linearDamping;
            angularDamping = other.angularDamping;
            system = other.system;
            animTechnique = other.animTechnique;
            unmoveable = other.unmoveable;
            collisionState = other.collisionState;
            collisionGroup = other.collisionGroup;
            hasInertia = other.hasInertia;
            momentOfInertia = other.momentOfInertia;
        }
    }
    public static float ANOM_LIMITS_MAX_ANGULAR_VELOCITY_PER_PSI = 0.94247788f;
    public static float ANOM_LIMITS_MAX_VELOCITY = 1000.0f;
    public static float BULLET_LENGTH_FUDGE = 0.0f;
    public static Vector DEFAULT_ANGULAR_DAMPING = new Vector(2.0f, 2.0f, 2.0f);
    public static float DEFAULT_LINEAR_DAMPING = 1.0f;
    public static float GOLEM_ANGULAR_DAMP_FACTOR = 1.0f;
    public static Vector GOLEM_CHILD_ANGULAR_DAMP = new Vector(1.0f, 1.0f, 1.0f);
    public static float GOLEM_CHILD_LINEAR_DAMP = 1.0f;
    public static float GOLEM_CHILD_MASS = 100000.0f;
    public static float GOLEM_DAMP_FACTOR = 1.0f;
    public static float GOLEM_DELTA_ORIENTATION = 1.5707964f;
    public static float GOLEM_FORCE_FACTOR = 0.8f;
    public static float GOLEM_MAX_DELTA_POSITION = 10.0f;
    public static float GOLEM_MAX_TORQUE = 1e12f;
    public static Vector GOLEM_MAX_TRANSLATION_FORCE = new Vector(1e12f, 1e12f, 1e12f);
    public static float GOLEM_TORQUE_FACTOR = 0.8f;
    public static double MATERIAL_ELASTICITY = 0.9;
    public static double MATERIAL_FRICTION = 0.1;
    public static int MAX_SPAWNED_MINDIST_COUNT = 100;
    public static double MIN_TIME_BETWEEN_COLLISIONS = 0.5;
    public static float PHYSICAL_SIM_RATE = 16.0f;
    public static float RC_MAX_DELTA_ORIENTATION = 5.0f;
    public static float RC_MAX_DELTA_POSITION = 50.0f;
    public static float RMGR_LOOK_AHEAD_MAX_DISTANCE_INTRA = 50.0f;
    public static float RMGR_LOOK_AHEAD_MAX_DISTANCE_WORLD = 1000.0f;
    public static float RMGR_LOOK_AHEAD_MAX_RADIUS_INTRA = 0.9f;
    public static float RMGR_LOOK_AHEAD_MAX_RADIUS_WORLD = 5.0f;
    public static float RMGR_LOOK_AHEAD_MIN_DISTANCE_INTRA = 5.0f;
    public static float RMGR_LOOK_AHEAD_MIN_DISTANCE_WORLD = 100.0f;
    public static float RMGR_LOOK_AHEAD_MIN_SECONDS_INTRA = 2.1f / PHYSICAL_SIM_RATE;
    public static float RMGR_LOOK_AHEAD_MIN_SECONDS_WORLD = 2.1f / PHYSICAL_SIM_RATE;
    public static float RMGR_LOOK_AHEAD_TIME_INTRA = 0.5f;
    public static float RMGR_LOOK_AHEAD_TIME_WORLD = 1.0f;
    public static global::System.Func<CObject?, CObject?, bool>? m_pCollisionFilter;
}

public static partial class PhySys
{
    public partial class DetachParms
    {
        public DetachParms()
        {
            linearDamping = DEFAULT_LINEAR_DAMPING;
            angularDamping = DEFAULT_ANGULAR_DAMPING;
            mass = 1.0f;
            hasInertia = false;
            inertia = new Vector(0.0f, 0.0f, 0.0f);
            collisionGroup = "";
        }
    }
}
