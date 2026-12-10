using Liberty.Engine.Mathematics;

namespace Liberty.Engine.Thorn;

public enum ThornEntityType
{
    Unknown = 0,

    Compound,

    Deformable,

    Camera,

    Monitor,

    Light,

    Sound,

    Marker,

    Hardpoint,

    Scene,

    SubScene,

    MotionPath,

    Deleted,

    PSys,

    Last,
}

public enum ThornEventType
{
    Undefined = 0,

    UserEvent,

    SetCamera,

    StartSound,

    StartLightPropertyAnimation,

    StartCameraPropertyAnimation,

    StartPathAnimation,

    StartSpatialPropertyAnimation,

    AttachEntity,

    ConnectHardpoints,

    StartMotion,

    StartIK,

    StartSubScene,

    StartPSys,

    StartPSysPropertyAnimation,

    StartAudioPropertyAnimation,

    StartFogPropertyAnimation,

    StartReverbPropertyAnimation,

    StartFloorHeightAnimation,

    Subtitle,

    Last,
}

public enum ThornState
{
    Invalid = 0,

    Deleted,

    Ready,

    Stopped,

    Complete,

    Paused,

    Playing,

    Looping,
}

public enum Axis
{
    X = 0,

    Y,

    Z,

    NegativeX,

    NegativeY,

    NegativeZ,

    Undefined,
}

public static class ThornTarget
{
    public const uint Root = 0;

    public const uint Hardpoint = 1;

    public const uint Part = 2;
}

public static class ThornFlags
{
    public const uint EntityReference = 0x01;

    public const uint LitAmbient = 0x02;

    public const uint LitDynamic = 0x04;

    public const uint EntityHidden = 0x10;

    public const uint FogPropertiesRemoved = 0x20;

    public const uint Sound3D = 0x02;

    public const uint StreamSound = 0x04;

    public const uint LoopSound = 0x08;

    public const uint UseScriptDuration = 0x01;

    public const uint LoopMotion = 0x02;

    public const uint UpdatePosition = 0x02;

    public const uint UpdateOrientation = 0x04;

    public const uint LookAtEntity = 0x08;

    public const uint QuaternionOrientation = 0x10;

    public const uint EntityRelative = 0x20;

    public const uint ParentChild = 0x40;

    public const uint OrientationRelative = 0x80;
}

public enum LightPropertyIndex
{
    Color = 0,

    Direction,

    Range,

    Cutoff,

    On,

    Infinite,

    Attenuation,

    Theta,

    Type,

    Specular,

    Ambient,

    Diffuse,

    Count,
}

public enum CameraPropertyIndex
{
    HFov = 0,

    Near,

    Far,

    Aspect,

    Count,
}

public enum SpatialPropertyIndex
{
    Position = 0,

    Orientation,

    AxisRotation,

    Count,
}

public enum AudioPropertyIndex
{
    Attenuation = 0,

    Pan,

    DMin,

    DMax,

    AIn,

    AOut,

    AtOut,

    RMix,

    Count,
}

public enum FogPropertyIndex
{
    On = 0,

    Table,

    Color,

    Mode,

    Start,

    End,

    Density,

    Count,
}

public enum ReverbPropertyIndex
{
    Environment = 0,

    Volume,

    Decay,

    Damping,

    Count,
}

public struct LightRgb
{
    public int R;

    public int G;

    public int B;
}

public enum D3DLightType
{
    None = 0,

    Point = 1,

    Spot = 2,

    Directional = 3,
}

public struct D3DColorValue
{
    public float R;

    public float G;

    public float B;

    public float A;
}

public struct D3DLight
{
    public D3DLightType Type;

    public D3DColorValue Diffuse;

    public D3DColorValue Specular;

    public D3DColorValue Ambient;

    public Vector Position;

    public Vector Direction;

    public float Range;

    public float Falloff;

    public float Attenuation0;

    public float Attenuation1;

    public float Attenuation2;

    public float Theta;

    public float Phi;
}

public struct ThornCameraProperties
{
    public float HFov;

    public float NearPlane;

    public float FarPlane;

    public float HvAspect;
}

public struct ThornLightProperties
{
    public LightRgb Color;

    public Vector Direction;

    public float Range;

    public float Cutoff;

    public int On;

    public int Infinite;

    public D3DLight D3DLight;
}

public struct ThornAudioProperties
{
    public float Attenuation;

    public float Pan;

    public float DMin;

    public float DMax;

    public uint AIn;

    public uint AOut;

    public float AtOut;

    public float RMix;
}

public struct ThornFogProperties
{
    public bool FogOn;

    public bool FogTable;

    public LightRgb FogColor;

    public uint FogMode;

    public float FogStart;

    public float FogEnd;

    public float FogDensity;
}

public struct ThornReverbProperties
{
    public uint Environment;

    public float Volume;

    public float Decay;

    public float Damping;
}

public struct SceneEntityProperties
{
    public LightRgb Ambient;

    public uint Duration;

    public uint StartTime;

    public Axis Up;

    public Axis Front;

    public ThornFogProperties Fog;
}

public struct MotionPathProps
{
    public string? PathType;

    public IMotionPath? Path;
}

public struct ThornSpatialProperties
{
    public Transform Transform;

    public Quaternion Orientation;

    public ThornSpatialProperties()
    {
        Transform = Transform.Identity;
        Orientation = default;
    }
}
