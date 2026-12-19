using Liberty.Engine.Mathematics;
using Liberty.Files.Ini;

namespace Liberty.Engine.Thorn;

public abstract class ThornEvent
{
    public uint EventTime;

    public bool UseScriptDuration;

    public uint EventFlags;

    public int Duration;

    public ParameterCurve? ParameterCurve;

    public int ParameterCurvePeriod = -1;

    private protected ThornEvent(ThornEventType type, ThornEntity entity, ThornEntity? target)
    {
        EventType = type;
        Entity = entity;
        Target = target;
    }

    public ThornEventType EventType { get; }

    public ThornEntity Entity { get; }

    public ThornEntity? Target { get; }

    public int EntityIndex => Entity.Index;

    public int TargetEntityIndex => Target?.Index ?? ThornEntity.InvalidIndex;

    internal ThornScene? Scene { get; set; }

    internal int EndTime { get; set; }

    internal static ThornEvent? Create(ThornEventType type, ThornEntity entity, ThornEntity? target) => type switch
    {
        ThornEventType.SetCamera => new ThornSetCameraEvent(entity, target),
        ThornEventType.StartSound => new ThornSoundEvent(entity, target),
        ThornEventType.StartLightPropertyAnimation => new ThornLightPropertyAnimationEvent(entity, target),
        ThornEventType.StartCameraPropertyAnimation => new ThornCameraPropertyAnimationEvent(entity, target),
        ThornEventType.StartPathAnimation => new ThornPathAnimationEvent(entity, target),
        ThornEventType.StartSpatialPropertyAnimation => new ThornSpatialPropertyAnimationEvent(entity, target),
        ThornEventType.AttachEntity => new ThornAttachEntityEvent(entity, target),
        ThornEventType.ConnectHardpoints => new ThornConnectHardpointsEvent(entity, target),
        ThornEventType.StartMotion => new ThornMotionEvent(entity, target),
        ThornEventType.StartIK => new ThornIKEvent(entity, target),
        ThornEventType.StartSubScene => new ThornSubSceneEvent(entity, target),
        ThornEventType.StartParticleSystem => new ThornParticleSystemEvent(entity, target),
        ThornEventType.StartParticleSystemPropertyAnimation => new ThornParticleSystemPropertyAnimationEvent(entity, target),
        ThornEventType.StartAudioPropertyAnimation => new ThornAudioPropertyAnimationEvent(entity, target),
        ThornEventType.StartFogPropertyAnimation => new ThornFogPropertyAnimationEvent(entity, target),
        ThornEventType.StartReverbPropertyAnimation => new ThornReverbPropertyAnimationEvent(entity, target),
        ThornEventType.StartFloorHeightAnimation => new ThornFloorHeightAnimationEvent(entity, target),
        ThornEventType.Subtitle => new ThornSubtitleEvent(entity, target),
        _ => null,
    };

    internal abstract bool Start(uint now);

    internal virtual void Stop()
    {
    }

    internal abstract bool Update(uint now);

    private protected static float Interpolate(float start, float target, float percent) =>
        (float)(((double)target - start) * percent + start);

    private protected static int Interpolate(int start, int target, float percent) =>
        Numbers.TruncateToInt((double)unchecked(target - start) * percent + (double)start);

    private protected static uint Interpolate(uint start, uint target, float percent) =>
        unchecked((uint)Numbers.TruncateToInt((double)unchecked(target - start) * percent + (double)start));

    private protected static Vector Interpolate(in Vector start, in Vector target, float percent) => new(
        Interpolate(start.X, target.X, percent), Interpolate(start.Y, target.Y, percent), Interpolate(start.Z, target.Z, percent));

    private protected static float GetStep(float percent, ref float lastPercent)
    {
        double delta = (double)percent - lastPercent;
        if (delta == 0.0)
        {
            return 0.0f;
        }
        if (percent < 1.0f)
        {
            double remaining = 1.0 - lastPercent;
            lastPercent = percent;
            return remaining == 0.0 ? 1.0f : (float)(delta / remaining);
        }
        return 1.0f;
    }

    private protected void SetEndTime() => EndTime = UseScriptDuration ? -1 : unchecked(Duration + (int)EventTime);

    private protected bool IsRunning(uint now) => now < (uint)EndTime || EndTime < 0;

    private protected float GetPercent(uint now, bool usePeriod = true)
    {
        if (Duration != 0)
        {
            uint elapsed = now - EventTime;
            if (ParameterCurve != null)
            {
                if (usePeriod && ParameterCurvePeriod > 0)
                {
                    return ParameterCurve.EvaluateStep((int)elapsed, ParameterCurvePeriod);
                }
                return ParameterCurve.Evaluate((float)elapsed / Duration);
            }
            return (float)elapsed / Duration;
        }
        return 1.0f;
    }

    private protected bool GetPartTransform(ThornEntity entity, ThornTargetType targetType, string? targetPart, ref Transform transform)
    {
        if (targetPart == null || targetType == ThornTargetType.Root)
        {
            return false;
        }
        ThornEntityType type = entity.EntityType;
        if (type != ThornEntityType.Deformable && type != ThornEntityType.Compound)
        {
            return false;
        }
        if (entity is not ThornCompoundEntity compound || compound.Control == null)
        {
            return false;
        }

        transform = compound.Control.GetPartTransform(targetType, targetPart, transform);
        if (Scene != null)
        {
            transform = Scene.Transform.Inverse() * transform;
        }
        return true;
    }
}
