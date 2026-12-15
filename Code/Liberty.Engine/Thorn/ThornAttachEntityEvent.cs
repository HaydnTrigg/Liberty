using Liberty.Engine.Mathematics;

namespace Liberty.Engine.Thorn;

public sealed class ThornAttachEntityEvent : ThornEvent
{
    public Vector Offset;

    public ThornTargetType TargetType;

    public Axis UpAxis;

    public Axis FrontAxis;

    public string? TargetPart;

    public bool UpdatePosition;

    public bool UpdateOrientation;

    public bool LookAtEntity;

    public bool EntityRelative;

    public bool ParentChild;

    public bool OrientationRelative;
}
