namespace Liberty.Game.Server;

public class BurnFusePacket
{
    public BurnFusePacket()
    {
        Inflictor = 0;
        Object = 0;
        FuseId = 0;
        SubObject = SubObjectIds.None;
        Time = 0.0f;
        Lifetime = -1.0f;
        Ignite = true;
    }

    public uint Inflictor;
    public uint Object;
    public uint FuseId;
    public ushort SubObject;
    public float Time;
    public float Lifetime;
    public bool Ignite;
}
