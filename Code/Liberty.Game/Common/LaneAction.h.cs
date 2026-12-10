
namespace Liberty.Game.Common;

public partial class LaneAction : IAction, PhySys.Controller
{
    public partial class Ring : IClone<Ring>
    {
        public IObjInspect? ring;
        public Transform hardpoint = Transform.Identity;

        public Ring Clone()
        {
            LaneAction.Ring copy = new LaneAction.Ring();
            copy.CopyFrom(this);
            return copy;
        }

        public void CopyFrom(Ring other)
        {
            ring = other.ring;
            hardpoint = other.hardpoint;
        }
    }

    public const int FINISHED = 0;
    public const int ACCELERATING = 1;
    public const int CRUISING = 2;
    public const int ARRIVING = 3;
    public const int LEAVING = 4;
    public const int LEFT = 5;

    public override bool update(float arg0)
    {
        return state != FINISHED;
    }

    public Watcher<IObjRW> ship = new();
    public IObjInspect? entrance;
    public IObjInspect? second;
    public LaneAction.Ring current = new();
    public new LaneAction.Ring next = new();
    public int state;
    public bool disrupted;
    public bool unknown95;
    public bool forward;
    public bool instant;
    public float position;
    public Transform xform = Transform.Identity;
    public Vector lanePos;
    public Quaternion startOrient;
    public float time;
    public float speed;
    public float minSpeed;
    public float exitSpeed;
    public bool unknownF8;

    public PhySys.Controller_State Controller_state { get; } = new();

    protected override void Destruct()
    {
        ship.Delete();
        base.Destruct();
        Controller_state.Delete();
    }
}
