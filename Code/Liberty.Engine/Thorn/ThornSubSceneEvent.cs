using Liberty.Files.Ini;

namespace Liberty.Engine.Thorn;

public sealed class ThornSubSceneEvent(ThornEntity entity, ThornEntity? target) : ThornEvent(ThornEventType.StartSubScene, entity, target)
{
    public float StartTime;

    internal override bool Start(uint now)
    {
        SetEndTime();
        ThornSceneEntity? entity = Entity as ThornSceneEntity;
        return entity?.Control != null && entity.Control.StartScript(unchecked((uint)Numbers.TruncateToInt(StartTime)));
    }

    internal override bool Update(uint now) => IsRunning(now);

    internal override void Stop()
    {
        (Entity as ThornSceneEntity)?.Control?.StopScript();
    }
}
