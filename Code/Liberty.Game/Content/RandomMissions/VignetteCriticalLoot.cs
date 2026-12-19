using Liberty.Game.Content.Encounters;

namespace Liberty.Game.Content.RandomMissions;

public class VignetteCriticalLoot
{
    public int DescriptionIndex;

    public ArchetypeId Archetype;

    public VectorSet<LootGoal> Goals = new();

    public bool AllFactions;

    public VectorSet<ReputationGroupId> Factions = new();
}
