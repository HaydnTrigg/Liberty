using System.Collections.Generic;

namespace Liberty.Engine.Thorn;

internal sealed class MotionEvent() : TypedEvent<ThornMotionEvent>(ThornEventType.StartMotion)
{
    public override bool Start(List<ScriptEntity> entities, uint now)
    {
        SetEndTime();
        CompoundEntity? entity = Find<CompoundEntity>(entities, EntityIndex);
        return entity?.CompoundControl != null && entity.CompoundControl.StartMotion(EventData);
    }

    public override bool Update(uint now, List<ScriptEntity> entities) => IsRunning(now);

    public override void Stop(List<ScriptEntity> entities)
    {
        Find<CompoundEntity>(entities, EntityIndex)?.CompoundControl?.StopMotion(EventData);
    }

    protected override void SetProperties(ThornMotionEvent motion)
    {
        EventData.Heading = motion.Heading;
        EventData.StartTime = motion.StartTime;
        EventData.TimeScale = motion.TimeScale;
        EventData.TransitionDuration = motion.TransitionDuration;
        EventData.TranslationScale = motion.TranslationScale;
        EventData.Weight = motion.Weight;
        EventData.ScriptName = motion.ScriptName;
        EventData.LockedBone = motion.LockedBone;
        EventData.Loop = motion.Loop;
    }

    protected override void ClearProperties()
    {
        EventData.Heading = -1.0f;
        EventData.StartTime = 0.0f;
        EventData.TimeScale = 1.0f;
        EventData.TransitionDuration = 0.0f;
        EventData.TranslationScale = 1.0f;
        EventData.Weight = 1.0f;
        EventData.ScriptName = null;
        EventData.LockedBone = null;
        EventData.Loop = false;
    }
}
