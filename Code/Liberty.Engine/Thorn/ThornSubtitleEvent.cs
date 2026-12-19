namespace Liberty.Engine.Thorn;

public sealed class ThornSubtitleEvent(ThornEntity entity, ThornEntity? target) : ThornEvent(ThornEventType.Subtitle, entity, target)
{
    internal override bool Start(uint now)
    {
        SetEndTime();
        return true;
    }

    internal override bool Update(uint now) => IsRunning(now);
}
