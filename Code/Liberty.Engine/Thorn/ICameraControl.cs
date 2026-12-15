namespace Liberty.Engine.Thorn;

public interface ICameraControl : IThornComponent
{
    void SetHorizontalFov(float fov);

    void SetVToHAspectRatio();

    void SetNearPlaneDistance(float distance);

    void SetFarPlaneDistance(float distance);

    void GetHorizontalFov(ref float fov);

    void GetVToHAspectRatio(ref float aspectRatio);

    void GetNearPlaneDistance(ref float distance);

    void GetFarPlaneDistance(ref float distance);
}
