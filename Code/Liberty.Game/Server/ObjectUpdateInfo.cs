using Liberty.Game.Common.Ai;

namespace Liberty.Game.Server;

public class ObjectUpdateInfo
{
    public ObjectId ObjectId;
    public Quaternion Direction;
    public Vector Position;
    public double Timestamp;
    public float Throttle;
    public BehaviorType State;
}
