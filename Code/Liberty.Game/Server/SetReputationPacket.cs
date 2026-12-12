namespace Liberty.Game.Server;

public class SetReputationPacket
{
    public const int MaxNameLength = 23;

    public SetReputationPacket()
    {
        Relations = null;
        RelationCount = 0;
    }

    public int Vibe;
    public float Attitude;
    public uint Affiliation;
    public uint Rank;
    public ReputationRelation[]? Relations;
    public byte RelationCount;
    public FormattedText FirstName = new();
    public FormattedText SecondName = new();
    public string Name = "";
}
