namespace Liberty.Game.Content;

public class NpcMission
{
    public void SetType(string? name)
    {
        Type = NameLimits.Cut(name ?? "", NameLimits.MissionType);
    }

    public NpcMission Clone()
    {
        NpcMission copy = new();
        copy.MinDifficulty = MinDifficulty;
        copy.MaxDifficulty = MaxDifficulty;
        copy.Type = Type;
        return copy;
    }

    public float MinDifficulty;

    public float MaxDifficulty;

    public string Type = "";
}
