using Liberty.Engine.Mathematics;

namespace Liberty.Engine.Thorn;

public sealed class ThornPathAnimationEvent : ThornEvent
{
    public float StartPercent;

    public float StopPercent;

    public float Length;

    public Vector Offset;

    public Axis UpAxis;

    public Axis FrontAxis;

    public bool UpdatePosition;

    public bool UpdateOrientation;

    public bool LookAtEntity;
}
