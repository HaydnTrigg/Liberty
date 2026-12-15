using Liberty.Game.Common.Ai;

namespace Liberty.Game.Network;

public struct UpdateObjectData
{
    public UpdateObjectData()
    {
    }

    public BehaviorType State = BehaviorType.Null;
    public ObjectId ObjectId = ObjectId.None;
    public PacketVector Position;
    public PacketQuaternion Orientation = new();
    public float Timestamp = 0.0f;
    public float Throttle = 0.0f;
}
