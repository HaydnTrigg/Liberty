using System;
using Liberty.Engine.Mathematics;

namespace Liberty.Engine.Thorn;

public enum ThornEntityType
{
    Invalid = 0,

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

    Ready,

    Stopped,

    Complete,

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

[Flags]
public enum ThornEntityFlags : uint
{
    None = 0,

    EntityReference = 0x01,

    LitAmbient = 0x02,

    LitDynamic = 0x04,

    EntityHidden = 0x10,

    FogPropertiesRemoved = 0x20,

    Sound3D = 0x02,

    StreamSound = 0x04,

    LoopSound = 0x08,
}

[Flags]
public enum ThornEventFlags : uint
{
    None = 0,

    UseScriptDuration = 0x01,

    LoopMotion = 0x02,

    UpdatePosition = 0x02,

    UpdateOrientation = 0x04,

    LookAtEntity = 0x08,

    QuaternionOrientation = 0x10,

    EntityRelative = 0x20,

    ParentChild = 0x40,

    OrientationRelative = 0x80,

    Sound3D = 0x02,

    StreamSound = 0x04,

    LoopSound = 0x08,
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
}

public enum CameraPropertyIndex
{
    HFov = 0,

    Near,

    Far,

    Aspect,
}

public enum SpatialPropertyIndex
{
    Position = 0,

    Orientation,

    AxisRotation,
}

[Flags]
public enum AudioProperties : uint
{
    None = 0,

    Attenuation = 1 << 0,

    Pan = 1 << 1,

    DMin = 1 << 2,

    DMax = 1 << 3,

    AIn = 1 << 4,

    AOut = 1 << 5,

    AtOut = 1 << 6,

    RMix = 1 << 7,

    All = 0xFFFFFFFF,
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
}

public enum ReverbPropertyIndex
{
    Environment = 0,

    Volume,

    Decay,

    Damping,
}

public struct LightRgb
{
    public int R;

    public int G;

    public int B;
}

public enum D3DLightType
{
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

    public bool On;

    public bool Infinite;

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
