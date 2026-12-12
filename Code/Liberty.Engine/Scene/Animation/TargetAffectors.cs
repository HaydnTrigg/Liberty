namespace Liberty.Engine.Scene.Animation;

internal sealed class TargetAffectors
{
    public MotionList Motions { get; } = new();

    public float TransitionDuration { get; set; }
}
