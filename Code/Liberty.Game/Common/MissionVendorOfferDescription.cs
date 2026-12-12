namespace Liberty.Game.Common;

public class MissionVendorOfferDescription
{
    public MissionVendorOfferDescription()
    {
        Clear();
    }

    public void Clear()
    {
        Base = 0;
        OfferId = 0;
        ResponseType = 0;
        MissionType = 0;
        Destination.Clear();
        Title.Clear();
        Text.Clear();
        Reward = 0;
        Client = 0;
    }

    public uint Base;
    public uint OfferId;
    public uint ResponseType;
    public int MissionType;
    public FormattedText Destination = new();
    public FormattedText Title = new();
    public FormattedText Text = new();
    public uint Reward;
    public uint Client;
}
