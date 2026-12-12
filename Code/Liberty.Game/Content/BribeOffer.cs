namespace Liberty.Game.Content;

public class BribeOffer : IReferenceCounted
{
    public uint Cost;
    public uint Faction;
    public uint[] ResentfulGroups = new uint[3];
    public float Reputation;
    public int TextId;

    public int ReferenceCount { get; set; } = 1;
}
