using System.Collections.Generic;

namespace Liberty.Engine.Thorn;

internal sealed class SoundEvent() : TypedEvent<ThornSoundEvent>(ThornEventType.StartSound)
{
    public override bool Start(List<ScriptEntity> entities, uint now)
    {
        SetEndTime();
        SoundEntity? entity = Find<SoundEntity>(entities, EntityIndex);
        return entity?.SoundControl != null && entity.SoundControl.StartSound(EventData, now);
    }

    public override bool Update(uint now, List<ScriptEntity> entities) => IsRunning(now);

    public override void Stop(List<ScriptEntity> entities)
    {
        Find<SoundEntity>(entities, EntityIndex)?.SoundControl?.StopSound();
    }

    protected override void SetProperties(ThornSoundEvent sound)
    {
        EventData.StartTime = sound.StartTime;
        EventData.Loop = sound.Loop;
    }

    protected override void ClearProperties()
    {
        EventData.StartTime = 0;
        EventData.Loop = false;
    }
}
