
namespace Liberty.Game.Network;

public partial struct PacketVector
{

    public PacketVector(float vx, float vy, float vz)
    {
        x = vx;
        y = vy;
        z = vz;
    }

    public float x;
    public float y;
    public float z;
}

public partial struct PacketQuaternion
{
    public PacketQuaternion()
    {
    }

    public PacketQuaternion(float qw, float qx, float qy, float qz)
    {
        w = qw;
        x = qx;
        y = qy;
        z = qz;
    }

    public float w = 1.0f;
    public float x;
    public float y;
    public float z;
}
