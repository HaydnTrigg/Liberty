using Liberty.Engine.Mathematics;

namespace Liberty.Engine.Thorn;

public sealed class ThornIKEvent : ThornEvent
{
    public uint IKId;

    public uint CountToRoot;

    public Axis UpAxis = Axis.Y;

    public Axis FrontAxis = Axis.NegativeZ;

    public float DampingFactor = 1.0f;

    public bool PointAt;

    public bool MoveTo;

    public float TransitionDuration = 1.0f;

    public string? EndEffector;

    public string? TargetPart;

    public ThornTargetType TargetType = ThornTargetType.Root;

    public ThornIKFlags Flags => (ThornIKFlags)EventFlags;

    public Transform EndEffectorTransform = Transform.Identity;
}
