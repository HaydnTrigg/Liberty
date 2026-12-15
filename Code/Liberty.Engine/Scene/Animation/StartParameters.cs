using Liberty.Engine.Mathematics;

namespace Liberty.Engine.Scene.Animation;

public sealed class StartParameters
{
    public float StartTime;

    public AnimationOptions Options;

    public float TimeScale = 1.0f;

    public float TransitionDuration;

    public float Weight = 1.0f;

    public float TranslationScale = 1.0f;

    public Transform? Transform;
}
