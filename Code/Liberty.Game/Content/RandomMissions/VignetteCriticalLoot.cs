using Liberty.Game.Content.Encounters;

namespace Liberty.Game.Content.RandomMissions;

public class VignetteCriticalLoot
{
    public VignetteCriticalLoot()
    {
        DescriptionIndex = 0;
        AllFactions = false;
    }

    public int DescriptionIndex;

    public ArchetypeId Archetype;

    public VectorSet<LootGoal> Goals = new();

    public bool AllFactions;

    public VectorSet<ReputationGroupId> Factions = new();
}
