
namespace Liberty.Client;

public partial class FirstPersonCamera : HUDCamera
{
    public override void draw_stars()
    {
    }

    public override string? get_name()
    {
        return "FirstPerson";
    }

    public Vector cockpitPosition;
    public Matrix3 cockpitOrientation;
    public Vector cameraPosition;
    public Matrix3 cameraOrientation;
    public Vector eyePosition;
    public Matrix3 unknown16C;
    public ObjectHandle cockpit = new();
    public bool setCameraMode;

    protected override void Destruct()
    {
        cockpit.Delete();
        base.Destruct();
    }
}

public partial class ThirdPersonCamera : HUDCamera
{
    public Vector cockpitPosition;
    public Matrix3 cockpitOrientation;
    public Vector eyePosition;
    public bool levelCamera;
    public Vector offset;
    public Vector extraOffset;
    public Matrix3 lastView;
    public Matrix3 unknown17C;
    public Vector viewDirection;
    public float angularSpeed;
    public Matrix3 targetOrientation;
    public float angularAcceleration;
    public float angularSlerpMultiplier;
    public float horizontalTurnAngle;
    public float verticalTurnUpAngle;
    public float verticalTurnDownAngle;
    public float turnLookAheadSlerpAmount;
    public float lastSpeed;
    public float distancePerSpeed;
    public float catchUpRate;
    public float laggedSpeed;
    public float lag;
    public float levelRate;
    public Vector up;
    public float unknown210;
    public bool viewKept;
}

public partial class TurretCamera : HUDCamera
{
    public Vector offset;
    public float viewYaw;
    public float yaw;
    public float viewPitch;
    public float pitch;
    public float yawKey;
    public float pitchKey;
    public float keySpeed;
    public float yawRotateSpeed;
    public float pitchRotateSpeed;
    public float accelSpeed;
    public float buttonHeld;
}

public partial class RearViewCamera : HUDCamera
{
    public Vector offset;
}
