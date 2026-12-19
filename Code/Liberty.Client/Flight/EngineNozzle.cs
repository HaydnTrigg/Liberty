namespace Liberty.Client.Flight;

public class EngineNozzle
{
    public ushort ArchetypeGroup;

    public readonly EffectReference Flame = new();

    public readonly EffectReference Trail = new();
}
