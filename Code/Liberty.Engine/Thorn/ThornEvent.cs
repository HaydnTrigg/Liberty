namespace Liberty.Engine.Thorn;

public class ThornEvent
{
    public const int InvalidIndex = -1;

    public ThornEventType EventType;

    public uint EventTime;

    public bool UseScriptDuration;

    public uint EventFlags;

    public int EventId = InvalidIndex;

    public int Duration;

    public int EntityIndex = ThornEntity.InvalidIndex;

    public int TargetEntityIndex = ThornEntity.InvalidIndex;

    public ParameterCurve? ParameterCurve;

    public int ParameterCurvePeriod = -1;

    public void CopyFrom(ThornEvent other)
    {
        EventType = other.EventType;
        EventTime = other.EventTime;
        UseScriptDuration = other.UseScriptDuration;
        EventFlags = other.EventFlags;
        EventId = other.EventId;
        Duration = other.Duration;
        EntityIndex = other.EntityIndex;
        TargetEntityIndex = other.TargetEntityIndex;
        ParameterCurve = other.ParameterCurve;
        ParameterCurvePeriod = other.ParameterCurvePeriod;
    }
}
