using Liberty.Game.Content;

namespace Liberty.Game.Common;

public class MissionVendorOfferDescription
{
    public MissionVendorOfferDescription()
    {
        Clear();
    }

    public void Clear()
    {
        Base = BaseId.None;
        OfferId = 0;
        ResponseType = OfferResponseType.None;
        MissionType = MissionKind.KillShips;
        Destination.Clear();
        Title.Clear();
        Text.Clear();
        Reward = 0;
        Client = ClientId.All;
    }

    public BaseId Base;
    public uint OfferId;
    public OfferResponseType ResponseType;
    public MissionKind MissionType;
    public FormattedText Destination = new();
    public FormattedText Title = new();
    public FormattedText Text = new();
    public uint Reward;
    public ClientId Client;
}
