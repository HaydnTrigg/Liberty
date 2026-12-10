global using static Liberty.Game.Common.CancelRequestType;
global using static Liberty.Game.Common.EvaluateResult;

namespace Liberty.Game.Common;

public enum CancelRequestType
{
}

public enum EvaluateResult
{
}

public partial class IDirectiveInfo : IClone<IDirectiveInfo>
{
    public IDirectiveInfo()
    {
        kind = 0;
        fireWeapons = 0;
        behavior = -1;
    }

    public int kind;
    public int fireWeapons;
    public int behavior;

    public IDirectiveInfo Clone()
    {
        IDirectiveInfo copy = new IDirectiveInfo();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(IDirectiveInfo other)
    {
        kind = other.kind;
        fireWeapons = other.fireWeapons;
        behavior = other.behavior;
    }
}

public partial class BehaviorEvent
{
    public int type;
    public object? data;
}

public partial class IBehaviorManager
{
    public enum IBehaviorCameraMode
    {
        CAMERA_FIRST_PERSON = 0,
        CAMERA_THIRD_PERSON = 1,
    }

    public partial class FollowerEvent : IClone<FollowerEvent>
    {
        public FollowerEvent()
        {
            leader.CopyFrom((IObjRW?)null);
            @object.CopyFrom((IObjRW?)null);
            delay = 0.0f;
        }

        public int type;
        public Watcher<IObjRW> leader = new();
        public Watcher<IObjRW> @object = new();
        public int @event;
        public float delay;

        protected virtual void Destruct()
        {
            @object.Delete();
            leader.Delete();
        }

        public void Delete() => Destruct();

        public FollowerEvent Clone()
        {
            FollowerEvent copy = new FollowerEvent();
            copy.CopyFrom(this);
            return copy;
        }

        public void CopyFrom(FollowerEvent other)
        {
            type = other.type;
            leader.CopyFrom(other.leader);
            @object.CopyFrom(other.@object);
            @event = other.@event;
            delay = other.delay;
        }
    }

    public partial struct DockingPort
    {
        public DockingPort()
        {
            steerable = true;
            valid = false;
            kind = 0;
        }

        public void reset()
        {
            steerable = true;
            valid = false;
            kind = 0;
        }

        public bool steerable;
        public bool valid;
        public int kind;
    }

    public partial struct Candidate
    {
        public float weight;
        public int behavior;
    }

    public IStateGraph? stateGraph;
    public SystemManager? sys;
    public PathfindManager? pathfindManager;
    public IBehaviorManager.Candidate[] candidates = new IBehaviorManager.Candidate[21];
    public uint disabledManeuvers;
    public bool maneuversLocked;
    public int behaviorID;
    public IDirectiveInfo directive = new();
    public float evaluate_time;
    public float update_time;
    public bool update_now;
    public float time;
    public float target_time;
    public float target_period;
    public uint in_sights;
    public IObjDB? db;
    public Watcher<IObjRW> owner = new();
    public bool scan_state;
    public bool levelCamera;
    public Pub.AI.DirectiveCallback?[] directiveCallbacks = new Pub.AI.DirectiveCallback?[5];
    public Pub.AI.ContentCallback? contentCallback;
    public int creationType;
    public int behavior_result;
    public int result_behavior;
    public int default_behavior;
    public Vector direction;
    public bool unknown130;
    public Vector shipUp;
    public Vector cameraUp;
    public int unknown14C;
    public bool userTurningInput;
    public IBehaviorManager.IBehaviorCameraMode cameraMode;
    public StdList<IBehaviorManager.FollowerEvent> events = new(() => new IBehaviorManager.FollowerEvent());
    public float turn_sensitivity;
    public IBehaviorManager.DockingPort port = new();
    public bool stopped;
    public Behavior?[] behaviors = new Behavior?[21];
    private byte bitfield0;
    public bool targeting { get => ((bitfield0 >> 0) & 0x1) != 0; set => bitfield0 = (byte)((bitfield0 & ~(0x1 << 0)) | ((value ? 1 : 0) << 0)); }
}
