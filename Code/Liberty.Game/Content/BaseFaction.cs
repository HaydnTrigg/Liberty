namespace Liberty.Game.Content;

public class BaseFaction
{
    public BaseFaction()
    {
        Faction = ReputationGroupId.None;
    }

    public ReputationGroupId Faction;
    public VectorSet<uint> Npcs = new();
    public WeightedVector<NpcMission> Missions = new();

    public BaseFaction Clone()
    {
        BaseFaction copy = new();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(BaseFaction other)
    {
        Faction = other.Faction;
        Npcs.Clear();
        Npcs.AddRange(other.Npcs);

        Missions.Clear();
        foreach ((NpcMission mission, float weight) in other.Missions)
        {
            Missions.Add((mission.Clone(), weight));
        }
    }
}
