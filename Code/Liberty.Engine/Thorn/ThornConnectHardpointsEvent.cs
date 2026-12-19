namespace Liberty.Engine.Thorn;

public sealed class ThornConnectHardpointsEvent(ThornEntity entity, ThornEntity? target) : ThornEvent(ThornEventType.ConnectHardpoints, entity, target)
{
    public string? Hardpoint;

    public string? ParentHardpoint;

    internal override bool Start(uint now)
    {
        SetEndTime();
        ThornCompoundEntity? entity = Entity as ThornCompoundEntity;
        return entity?.Control != null && entity.Control.ConnectHardpoints(this);
    }

    internal override bool Update(uint now) => IsRunning(now);

    internal override void Stop()
    {
        (Entity as ThornCompoundEntity)?.Control?.DisconnectHardpoints(this);
    }
}
