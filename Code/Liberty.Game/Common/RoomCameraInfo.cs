namespace Liberty.Game.Common;

public class RoomCameraInfo
{
    public string Name = "";
    public Csys Csys = new();

    public float Fov;

    public float NearPlane;

    public float FarPlane;

    public void CopyFrom(RoomCameraInfo other)
    {
        Name = other.Name;
        Csys.CopyFrom(other.Csys);
        Fov = other.Fov;
        NearPlane = other.NearPlane;
        FarPlane = other.FarPlane;
    }

    public RoomCameraInfo()
    {
        Clear();
    }

    public void Clear()
    {
        Name = "";
        Csys.SetIdentity();
        Fov = DefaultFov;
        NearPlane = DefaultNearPlane;
        FarPlane = DefaultFarPlane;
    }

    internal const float DefaultFov = 35.0f;

    internal const float DefaultNearPlane = 0.25f;

    internal const float DefaultFarPlane = 1000000.0f;
}
