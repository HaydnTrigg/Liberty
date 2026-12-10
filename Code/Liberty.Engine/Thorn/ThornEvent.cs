using Liberty.Engine.Mathematics;

namespace Liberty.Engine.Thorn;

public class ThornEvent
{
    public const int InvalidIndex = -1;

    public ThornEventType EventType;

    public uint EventTime;

    public uint Flags;

    public uint EventFlags;

    public uint UserInfo;

    public int EventId = InvalidIndex;

    public int Duration;

    public int EntityIndex1 = ThornEntity.InvalidIndex;

    public int EntityIndex2 = ThornEntity.InvalidIndex;

    public ParamCurve? ParamCurve;

    public int PCurvePeriod = -1;

    public void CopyFrom(ThornEvent other)
    {
        EventType = other.EventType;
        EventTime = other.EventTime;
        Flags = other.Flags;
        EventFlags = other.EventFlags;
        UserInfo = other.UserInfo;
        EventId = other.EventId;
        Duration = other.Duration;
        EntityIndex1 = other.EntityIndex1;
        EntityIndex2 = other.EntityIndex2;
        ParamCurve = other.ParamCurve;
        PCurvePeriod = other.PCurvePeriod;
    }
}

public sealed class ThornUserEvent : ThornEvent
{
    public uint Unknown2C;
}

public sealed class ThornSetCameraEvent : ThornEvent
{
}

public sealed class ThornSoundEvent : ThornEvent
{
    public uint StartTime;
}

public sealed class ThornMotionEvent : ThornEvent
{
    public float StartTime;

    public float TransitionDuration;

    public float TimeScale;

    public float Weight;

    public string? ScriptName;

    public bool Overlay;

    public float Heading;

    public string? LockedBone;

    public float TranslationScale;

    public Transform? StartTransform;
}

public sealed class ThornIKEvent : ThornEvent
{
    public uint IKId;

    public uint CountToRoot;

    public Axis Up = Axis.Y;

    public Axis Front = Axis.NegativeZ;

    public float DampingFactor = 1.0f;

    public bool PointAt;

    public bool MoveTo;

    public float TransitionDuration = 1.0f;

    public string? EndEffector;

    public string? TargetPart;

    public uint TargetType = ThornTarget.Root;

    public Transform EndEffectorTransform = Transform.Identity;
}

public sealed class ThornAttachEntityEvent : ThornEvent
{
    public Vector Offset;

    public uint TargetType;

    public Axis Up;

    public Axis Front;

    public string? TargetPart;
}

public sealed class ThornConnectHardpointsEvent : ThornEvent
{
    public string? Hardpoint;

    public string? ParentHardpoint;
}

public sealed class ThornPathAnimEvent : ThornEvent
{
    public float StartPercent;

    public float StopPercent;

    public float Length;

    public Vector Offset;

    public Axis Up;

    public Axis Front;
}

public sealed class ThornSubSceneEvent : ThornEvent
{
    public float StartTime;
}

public sealed class ThornPSysEvent : ThornEvent
{
}

public sealed class ThornSubtitleEvent : ThornEvent
{
    public uint StringId;
}

public sealed class ThornFloorHeightAnimEvent : ThornEvent
{
    public float FloorHeight;

    public string? TargetPart;

    public uint TargetType;
}

public abstract class ThornPropertyAnimEvent : ThornEvent
{
    public uint PropertyMask;
}

public sealed class ThornLightPropertyAnimEvent : ThornPropertyAnimEvent
{
    public ThornLightProperties TargetProps;
}

public sealed class ThornCameraPropertyAnimEvent : ThornPropertyAnimEvent
{
    public ThornCameraProperties TargetProps;
}

public sealed class ThornSpatialPropertyAnimEvent : ThornPropertyAnimEvent
{
    public ThornSpatialProperties TargetProps = new();

    public float AxisRotationAngle;

    public Axis AxisRotationAxis;

    public string? TargetPart;

    public uint TargetType;
}

public sealed class ThornPSysPropertyAnimEvent : ThornPropertyAnimEvent
{
    public float SParam;
}

public sealed class ThornAudioPropertyAnimEvent : ThornPropertyAnimEvent
{
    public ThornAudioProperties TargetProps;
}

public sealed class ThornFogPropertyAnimEvent : ThornPropertyAnimEvent
{
    public ThornFogProperties TargetProps;
}

public sealed class ThornReverbPropertyAnimEvent : ThornPropertyAnimEvent
{
    public ThornReverbProperties TargetProps;
}
