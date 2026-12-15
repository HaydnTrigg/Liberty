using Liberty.Game.Common.Ai;

namespace Liberty.Game.Server;

public class SimpleObjectUpdateInfo
{
    public ObjectId ObjectId;
    public Quaternion Direction;
    public Vector Position;
    public float Timestamp;
    public float Throttle;
    public BehaviorType State;
}
