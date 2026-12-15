using System.Collections.Generic;
using Liberty.Engine.Mathematics;
using Liberty.Files.Ini;

namespace Liberty.Engine.Thorn;

internal abstract class ScriptEvent
{
    private static int s_eventCount;

    protected ScriptEvent()
    {
        Id = s_eventCount++;
    }

    public ThornScene? Scene { get; set; }

    public uint Time { get; protected set; }

    public int Id { get; }

    public ThornEventType Type { get; protected set; }

    public int EntityIndex { get; protected set; } = ThornEntity.InvalidIndex;

    public int TargetEntityIndex { get; protected set; } = ThornEntity.InvalidIndex;

    public int EndTime { get; protected set; }

    public abstract ThornEvent Data { get; }

    public static ScriptEvent? Create(ThornEventType type, ThornEvent source)
    {
        ScriptEvent? created = type switch
        {
            ThornEventType.SetCamera => new SetCameraEvent(),
            ThornEventType.StartSound => new SoundEvent(),
            ThornEventType.StartLightPropertyAnimation => new LightPropertyAnimationEvent(),
            ThornEventType.StartCameraPropertyAnimation => new CameraPropertyAnimationEvent(),
            ThornEventType.StartPathAnimation => new PathAnimationEvent(),
            ThornEventType.StartSpatialPropertyAnimation => new SpatialPropertyAnimationEvent(),
            ThornEventType.AttachEntity => new AttachEntityEvent(),
            ThornEventType.ConnectHardpoints => new ConnectHardpointsEvent(),
            ThornEventType.StartMotion => new MotionEvent(),
            ThornEventType.StartIK => new IKEvent(),
            ThornEventType.StartSubScene => new SubSceneEvent(),
            ThornEventType.StartParticleSystem => new ParticleSystemEvent(),
            ThornEventType.StartParticleSystemPropertyAnimation => new ParticleSystemPropertyAnimationEvent(),
            ThornEventType.StartAudioPropertyAnimation => new AudioPropertyAnimationEvent(),
            ThornEventType.StartFogPropertyAnimation => new FogPropertyAnimationEvent(),
            ThornEventType.StartReverbPropertyAnimation => new ReverbPropertyAnimationEvent(),
            ThornEventType.StartFloorHeightAnimation => new FloorHeightAnimationEvent(),
            ThornEventType.Subtitle => new SubtitleEvent(),
            _ => null,
        };
        return created?.Initialize(source);
    }

    public ScriptEvent Initialize(ThornEvent source)
    {
        SetData(source);
        Data.EventId = Id;
        return this;
    }

    public abstract void SetData(ThornEvent source);

    public abstract bool Start(List<ScriptEntity> entities, uint now);

    public virtual void Stop(List<ScriptEntity> entities)
    {
    }

    public abstract bool Update(uint now, List<ScriptEntity> entities);

    protected static T? Find<T>(List<ScriptEntity> entities, int id) where T : ScriptEntity =>
        (uint)id < (uint)entities.Count ? entities[id] as T : null;

    protected static T? Find<T>(List<ScriptEntity> entities, int id, ThornEntityType type) where T : ScriptEntity =>
        Find<T>(entities, id) is T entity && entity.Type == type ? entity : null;

    protected static float Interpolate(float start, float target, float percent) =>
        (float)(((double)target - start) * percent + start);

    protected static int Interpolate(int start, int target, float percent) =>
        Numbers.TruncateToInt((double)unchecked(target - start) * percent + (double)start);

    protected static uint Interpolate(uint start, uint target, float percent) =>
        unchecked((uint)Numbers.TruncateToInt((double)unchecked(target - start) * percent + (double)start));

    protected static Vector Interpolate(in Vector start, in Vector target, float percent) => new(
        Interpolate(start.X, target.X, percent), Interpolate(start.Y, target.Y, percent), Interpolate(start.Z, target.Z, percent));

    protected static float GetStep(float percent, ref float lastPercent)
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

    protected void SetEndTime()
    {
        ThornEvent eventData = Data;
        EndTime = eventData.UseScriptDuration ? -1 : unchecked(eventData.Duration + (int)eventData.EventTime);
    }

    protected bool IsRunning(uint now) => now < (uint)EndTime || EndTime < 0;

    protected float GetPercent(uint now, bool usePeriod = true)
    {
        ThornEvent eventData = Data;
        int total = eventData.Duration;
        if (total != 0)
        {
            uint elapsed = now - eventData.EventTime;
            if (eventData.ParameterCurve != null)
            {
                if (usePeriod && eventData.ParameterCurvePeriod > 0)
                {
                    return eventData.ParameterCurve.EvaluateStep((int)elapsed, eventData.ParameterCurvePeriod);
                }
                return eventData.ParameterCurve.Evaluate((float)elapsed / total);
            }
            return (float)elapsed / total;
        }
        return 1.0f;
    }

    protected bool GetPartTransform(ScriptEntity entity, ThornTargetType targetType, string? targetPart, ref Transform transform)
    {
        if (targetPart == null || targetType == ThornTargetType.Root)
        {
            return false;
        }
        ThornEntityType type = entity.Type;
        if (type != ThornEntityType.Deformable && type != ThornEntityType.Compound)
        {
            return false;
        }
        if (entity is not CompoundEntity compound || compound.CompoundControl == null)
        {
            return false;
        }

        compound.CompoundControl.GetPartTransform(targetType, targetPart, ref transform);
        if (Scene != null)
        {
            transform = Scene.Transform.Inverse() * transform;
        }
        return true;
    }
}
