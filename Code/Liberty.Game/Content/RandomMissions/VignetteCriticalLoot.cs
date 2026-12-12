namespace Liberty.Game.Content.RandomMissions;

public class VignetteCriticalLoot
{
    public VignetteCriticalLoot()
    {
        NameStringId = 0;
        AllFactions = false;
    }

    public int NameStringId;

    public uint Archetype;

    public VectorSet<uint> Goals = new();

    public bool AllFactions;

    public VectorSet<uint> Factions = new();
}
