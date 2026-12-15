namespace Liberty.Game.Server;

public class BurnFusePacket
{
    public BurnFusePacket()
    {
        Inflictor = ObjectId.None;
        Object = ObjectId.None;
        FuseId = 0;
        SubObject = SubObjectIds.None;
        Time = 0.0f;
        Lifetime = -1.0f;
        Ignite = true;
    }

    public ObjectId Inflictor;
    public ObjectId Object;
    public uint FuseId;
    public ushort SubObject;
    public float Time;
    public float Lifetime;
    public bool Ignite;
}
