
namespace Liberty.Game.Common;

public partial class RoomCameraInfo : IClone<RoomCameraInfo>
{
    public string name = "";
    public Csys csys = new();
    public float fov;
    public float znear;
    public float zfar;

    public RoomCameraInfo Clone()
    {
        RoomCameraInfo copy = new RoomCameraInfo();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(RoomCameraInfo other)
    {
        name = other.name;
        csys.CopyFrom(other.csys);
        fov = other.fov;
        znear = other.znear;
        zfar = other.zfar;
    }
}
