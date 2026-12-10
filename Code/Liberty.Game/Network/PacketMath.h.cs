
namespace Liberty.Game.Network;

[global::System.Runtime.InteropServices.StructLayout(global::System.Runtime.InteropServices.LayoutKind.Explicit, Size = 12)]
public partial struct PacketVector
{

    public PacketVector(float vx, float vy, float vz)
    {
        x = vx;
        y = vy;
        z = vz;
    }

    [global::System.Runtime.InteropServices.FieldOffset(0)] public float x;
    [global::System.Runtime.InteropServices.FieldOffset(4)] public float y;
    [global::System.Runtime.InteropServices.FieldOffset(8)] public float z;
}

[global::System.Runtime.InteropServices.StructLayout(global::System.Runtime.InteropServices.LayoutKind.Explicit, Size = 16)]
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

    [global::System.Runtime.InteropServices.FieldOffset(0)] public float w = 1.0f;
    [global::System.Runtime.InteropServices.FieldOffset(4)] public float x;
    [global::System.Runtime.InteropServices.FieldOffset(8)] public float y;
    [global::System.Runtime.InteropServices.FieldOffset(12)] public float z;
}
