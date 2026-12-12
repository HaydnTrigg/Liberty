namespace Liberty.Game.Server;

public class PlayerStats
{
    public int MissionsCompleted = 0;
    public float TimePlayed = 0.0f;
    public int SystemsVisited = 0;
    public int BasesVisited = 0;
    public int HolesVisited = 0;
    public int Rank = 0;
    public int Worth = 0;
    public int MoneyToNextRank = 0;
    public global::System.Collections.Generic.List<ShipTypeKills> Kills = new();
    public global::System.Collections.Generic.List<ReputationRelation> Feelings = new();

    public void CopyFrom(PlayerStats other)
    {
        MissionsCompleted = other.MissionsCompleted;
        TimePlayed = other.TimePlayed;
        SystemsVisited = other.SystemsVisited;
        BasesVisited = other.BasesVisited;
        HolesVisited = other.HolesVisited;
        Rank = other.Rank;
        Worth = other.Worth;
        MoneyToNextRank = other.MoneyToNextRank;
        Kills.Clear();
        Kills.AddRange(other.Kills);
        Feelings.Clear();
        Feelings.AddRange(other.Feelings);
    }
}
