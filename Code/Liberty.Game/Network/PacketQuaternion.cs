namespace Liberty.Game.Network;

public struct PacketQuaternion
{
    public PacketQuaternion()
    {
    }

    public PacketQuaternion(float w, float x, float y, float z)
    {
        W = w;
        X = x;
        Y = y;
        Z = z;
    }

    public float W = 1.0f;
    public float X;
    public float Y;
    public float Z;
}
