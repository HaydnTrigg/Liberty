namespace Liberty.Engine.Thorn;

public sealed class ThornFloorHeightAnimationEvent : ThornEvent
{
    public float FloorHeight;

    public string? TargetPart;

    public ThornTargetType TargetType;
}
