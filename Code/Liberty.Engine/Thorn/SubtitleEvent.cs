using System.Collections.Generic;

namespace Liberty.Engine.Thorn;

internal sealed class SubtitleEvent() : TypedEvent<ThornSubtitleEvent>(ThornEventType.Subtitle)
{
    public override bool Start(List<ScriptEntity> entities, uint now)
    {
        SetEndTime();
        return true;
    }

    public override bool Update(uint now, List<ScriptEntity> entities) => IsRunning(now);
}
