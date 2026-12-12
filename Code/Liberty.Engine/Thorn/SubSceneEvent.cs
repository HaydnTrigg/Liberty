using System.Collections.Generic;
using Liberty.Files.Ini;

namespace Liberty.Engine.Thorn;

internal sealed class SubSceneEvent() : TypedEvent<ThornSubSceneEvent>(ThornEventType.StartSubScene)
{
    public override bool Start(List<ScriptEntity> entities, uint now)
    {
        SetEndTime();
        SceneEntity? entity = Find<SceneEntity>(entities, EntityIndex);
        return entity?.ScriptControl != null && entity.ScriptControl.StartScript(unchecked((uint)Numbers.TruncateToInt(EventData.StartTime)));
    }

    public override bool Update(uint now, List<ScriptEntity> entities) => IsRunning(now);

    public override void Stop(List<ScriptEntity> entities)
    {
        Find<SceneEntity>(entities, EntityIndex)?.ScriptControl?.StopScript();
    }

    protected override void SetProperties(ThornSubSceneEvent subScene) => EventData.StartTime = subScene.StartTime;

    protected override void ClearProperties() => EventData.StartTime = 0.0f;
}
