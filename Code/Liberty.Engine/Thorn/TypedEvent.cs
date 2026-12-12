namespace Liberty.Engine.Thorn;

internal abstract class TypedEvent<TData> : ScriptEvent where TData : ThornEvent, new()
{
    private readonly ThornEventType _kind;

    protected readonly TData EventData = new();

    protected TypedEvent(ThornEventType kind)
    {
        _kind = kind;
    }

    public override ThornEvent Data => EventData;

    public override void SetData(ThornEvent source)
    {
        EventData.CopyFrom(source);
        EventData.EventType = _kind;

        if (source.EventType == _kind && source is TData typed)
        {
            SetProperties(typed);
        }
        else
        {
            ClearProperties();
        }

        Time = EventData.EventTime;
        Type = EventData.EventType;
        EndTime = unchecked((int)(EventData.EventTime + (uint)EventData.Duration));
        EntityIndex = EventData.EntityIndex;
        TargetEntityIndex = EventData.TargetEntityIndex;
    }

    protected virtual void SetProperties(TData source)
    {
    }

    protected virtual void ClearProperties()
    {
    }
}
