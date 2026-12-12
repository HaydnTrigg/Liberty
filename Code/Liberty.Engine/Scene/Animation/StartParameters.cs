using Liberty.Engine.Mathematics;

namespace Liberty.Engine.Scene.Animation;

public sealed class StartParameters
{
    public float StartTime;

    public AnimationFlags Flags;

    public float TimeScale = 1.0f;

    public float TransitionDuration;

    public float Weight = 1.0f;

    public float TranslationScale = 1.0f;

    public Transform? Transform;
}
