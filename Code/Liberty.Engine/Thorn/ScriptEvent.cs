using System.Collections.Generic;
using Liberty.Engine.Mathematics;
using Liberty.Files.Ini;

namespace Liberty.Engine.Thorn;

internal abstract class ScriptEvent
{
    private static int eventCount;

    protected ScriptEvent()
    {
        Id = eventCount++;
    }

    public ThornScene? Scene { get; set; }

    public uint Time { get; protected set; }

    public int Id { get; }

    public ThornEventType Type { get; protected set; }

    public int Entity1 { get; protected set; } = ThornEntity.InvalidIndex;

    public int Entity2 { get; protected set; } = ThornEntity.InvalidIndex;

    public int EndTime { get; protected set; }

    public abstract ThornEvent Data { get; }

    public static ScriptEvent? Create(ThornEventType type, ThornEvent source)
    {
        ScriptEvent? created = type switch
        {
            ThornEventType.UserEvent => new UserEvent(),
            ThornEventType.SetCamera => new SetCameraEvent(),
            ThornEventType.StartSound => new SoundEvent(),
            ThornEventType.StartLightPropertyAnimation => new LightPropertyAnimEvent(),
            ThornEventType.StartCameraPropertyAnimation => new CameraPropertyAnimEvent(),
            ThornEventType.StartPathAnimation => new PathAnimEvent(),
            ThornEventType.StartSpatialPropertyAnimation => new SpatialPropertyAnimEvent(),
            ThornEventType.AttachEntity => new AttachEntityEvent(),
            ThornEventType.ConnectHardpoints => new ConnectHardpointsEvent(),
            ThornEventType.StartMotion => new MotionEvent(),
            ThornEventType.StartIK => new IKEvent(),
            ThornEventType.StartSubScene => new SubSceneEvent(),
            ThornEventType.StartPSys => new PSysEvent(),
            ThornEventType.StartPSysPropertyAnimation => new PSysPropertyAnimEvent(),
            ThornEventType.StartAudioPropertyAnimation => new AudioPropertyAnimEvent(),
            ThornEventType.StartFogPropertyAnimation => new FogPropertyAnimEvent(),
            ThornEventType.StartReverbPropertyAnimation => new ReverbPropertyAnimEvent(),
            ThornEventType.StartFloorHeightAnimation => new FloorHeightAnimEvent(),
            ThornEventType.Subtitle => new SubtitleEvent(),
            _ => null,
        };
        if (created != null)
        {
            created.SetData(source);
            created.Data.EventId = created.Id;
        }
        return created;
    }

    public abstract void SetData(ThornEvent source);

    public abstract bool Start(List<ScriptEntity> entities, uint now);

    public virtual bool Stop(List<ScriptEntity> entities) => false;

    public abstract bool Update(uint now, List<ScriptEntity> entities);

    protected static T? Find<T>(List<ScriptEntity> entities, int id) where T : ScriptEntity =>
        (uint)id < (uint)entities.Count ? entities[id] as T : null;

    protected static T? Find<T>(List<ScriptEntity> entities, int id, ThornEntityType type) where T : ScriptEntity =>
        Find<T>(entities, id) is T entity && entity.Type == type ? entity : null;

    protected static float Interpolate(float start, float target, float percent) =>
        (float)(((double)target - start) * percent + start);

    protected static int Interpolate(int start, int target, float percent) =>
        CNumbers.LegacyFtol((double)unchecked(target - start) * percent + (double)start);

    protected static uint Interpolate(uint start, uint target, float percent) =>
        unchecked((uint)CNumbers.LegacyFtol((double)unchecked(target - start) * percent + (double)start));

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
        ThornEvent data = Data;
        EndTime = (data.Flags & ThornFlags.UseScriptDuration) != 0 ? -1 : unchecked(data.Duration + (int)data.EventTime);
    }

    protected bool IsRunning(uint now) => now < (uint)EndTime || EndTime < 0;

    protected float GetPercent(uint now, bool usePeriod = true)
    {
        ThornEvent data = Data;
        int total = data.Duration;
        if (total != 0)
        {
            uint elapsed = now - data.EventTime;
            if (data.ParamCurve != null)
            {
                if (usePeriod && data.PCurvePeriod > 0)
                {
                    return data.ParamCurve.EvaluateStep((int)elapsed, data.PCurvePeriod);
                }
                return data.ParamCurve.Evaluate((float)elapsed / total);
            }
            return (float)elapsed / total;
        }
        return 1.0f;
    }

    protected bool GetPartTransform(ScriptEntity entity, uint targetType, string? targetPart, ref Transform transform)
    {
        if (targetPart == null || targetType == ThornTarget.Root)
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

internal abstract class TypedEvent<TData> : ScriptEvent where TData : ThornEvent, new()
{
    private readonly ThornEventType kind;

    protected readonly TData data = new();

    protected TypedEvent(ThornEventType kind)
    {
        this.kind = kind;
    }

    public override ThornEvent Data => data;

    public override void SetData(ThornEvent source)
    {
        data.CopyFrom(source);
        data.EventType = kind;

        if (source.EventType == kind && source is TData typed)
        {
            SetProperties(typed);
        }
        else
        {
            ClearProperties();
        }

        Time = data.EventTime;
        Type = data.EventType;
        EndTime = unchecked((int)(data.EventTime + (uint)data.Duration));
        Entity1 = data.EntityIndex1;
        Entity2 = data.EntityIndex2;
    }

    protected abstract void SetProperties(TData source);

    protected abstract void ClearProperties();
}
