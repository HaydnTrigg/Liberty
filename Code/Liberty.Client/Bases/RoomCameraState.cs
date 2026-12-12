namespace Liberty.Client.Bases;

public class RoomCameraState
{
    public Quaternion Orientation;

    public Vector Position;

    public float Fov;

    public float NearClip;

    public float FarClip;

    internal static RoomCameraState From(BaseCamera? camera)
    {
        RoomCameraState state = new();
        state.Orientation = new Quaternion(camera!.GetOrientation());
        state.Position = camera.GetPosition();
        state.Fov = camera.GetFovx();
        state.NearClip = camera.GetZnear();
        state.FarClip = camera.GetZfar();
        return state;
    }

    internal static RoomCameraState From(RoomCameraInfo? roomCamera)
    {
        RoomCameraState state = new();
        state.Orientation = new Quaternion(roomCamera!.Csys.Orientation);
        state.Position = roomCamera.Csys.Position;
        state.Fov = roomCamera.Fov;
        state.NearClip = roomCamera.NearPlane;
        state.FarClip = roomCamera.FarPlane;
        return state;
    }

    internal static void Apply(BaseCamera? camera, RoomCameraState state)
    {
        RoomCamera.SetTransform(camera, new Transform(new Matrix3(state.Orientation), state.Position));
        RoomCamera.SetFov(camera, state.Fov);
        RoomCamera.SetZNear(camera, state.NearClip);
        RoomCamera.SetZFar(camera, state.FarClip);
    }

    internal static bool AreSame(RoomCameraState first, RoomCameraState second)
    {
        Vector offset = first.Position - second.Position;
        if (global::System.MathF.Abs(offset.X) >= 1e-7f || global::System.MathF.Abs(offset.Y) >= 1e-7f || global::System.MathF.Abs(offset.Z) >= 1e-7f ||
            global::System.MathF.Abs(first.Fov - second.Fov) >= 1e-4f || global::System.MathF.Abs(first.NearClip - second.NearClip) >= 1e-7f ||
            global::System.MathF.Abs(first.FarClip - second.FarClip) >= 1e-7f)
        {
            return false;
        }
        Quaternion turn = first.Orientation - second.Orientation;
        return global::System.MathF.Abs(turn.X) < 1e-5f && global::System.MathF.Abs(turn.Y) < 1e-5f && global::System.MathF.Abs(turn.Z) < 1e-5f &&
            global::System.MathF.Abs(turn.W) < 1e-5f;
    }
}
