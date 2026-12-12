namespace Liberty.Game.Content;

public abstract class RandomEncounterParameterizer
{
    public abstract bool HandleEvent(RandomEncounterParameters? parameters, int @event, object? data);

    public abstract void Read(RandomEncounterParameters? parameters, IniFileReader ini);

    public abstract void Reset(RandomEncounterParameters? parameters);
}
