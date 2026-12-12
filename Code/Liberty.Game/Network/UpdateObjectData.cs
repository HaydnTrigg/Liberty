namespace Liberty.Game.Network;

public struct UpdateObjectData
{
    public UpdateObjectData()
    {
    }

    public sbyte State = 0;
    public uint ObjectId = 0;
    public PacketVector Position;
    public PacketQuaternion Orientation = new();
    public float Timestamp = 0.0f;
    public float Throttle = 0.0f;
}
