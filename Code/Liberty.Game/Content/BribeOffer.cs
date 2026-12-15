using Liberty.Game.Content.Bases;

namespace Liberty.Game.Content;

public class BribeOffer : IReferenceCounted, IOfferContent
{
    public uint Cost;
    public ReputationGroupId Faction;
    public ReputationGroupId[] ResentfulGroups = new ReputationGroupId[3];
    public float Reputation;
    public StringId TextId;

    public int ReferenceCount { get; set; } = 1;
}
