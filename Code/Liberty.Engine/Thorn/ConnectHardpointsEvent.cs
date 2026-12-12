using System.Collections.Generic;

namespace Liberty.Engine.Thorn;

internal sealed class ConnectHardpointsEvent() : TypedEvent<ThornConnectHardpointsEvent>(ThornEventType.ConnectHardpoints)
{
    public override bool Start(List<ScriptEntity> entities, uint now)
    {
        SetEndTime();
        CompoundEntity? entity = Find<CompoundEntity>(entities, EntityIndex);
        return entity?.CompoundControl != null && entity.CompoundControl.ConnectHardpoints(EventData);
    }

    public override bool Update(uint now, List<ScriptEntity> entities) => IsRunning(now);

    public override void Stop(List<ScriptEntity> entities)
    {
        Find<CompoundEntity>(entities, EntityIndex)?.CompoundControl?.DisconnectHardpoints(EventData);
    }

    protected override void SetProperties(ThornConnectHardpointsEvent connect)
    {
        EventData.Hardpoint = connect.Hardpoint;
        EventData.ParentHardpoint = connect.ParentHardpoint;
    }

    protected override void ClearProperties()
    {
        EventData.Hardpoint = null;
        EventData.ParentHardpoint = null;
    }
}
