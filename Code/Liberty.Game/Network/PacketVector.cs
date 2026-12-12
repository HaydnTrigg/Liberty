namespace Liberty.Game.Network;

public struct PacketVector
{
    public PacketVector(float x, float y, float z)
    {
        X = x;
        Y = y;
        Z = z;
    }

    public float X;
    public float Y;
    public float Z;
}
