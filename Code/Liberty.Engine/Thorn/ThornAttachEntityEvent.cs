using Liberty.Engine.Mathematics;

namespace Liberty.Engine.Thorn;

public sealed class ThornAttachEntityEvent : ThornEvent
{
    public Vector Offset;

    public uint TargetType;

    public Axis UpAxis;

    public Axis FrontAxis;

    public string? TargetPart;
}
