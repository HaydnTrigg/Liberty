namespace Liberty.Game.Common;

public class MissionVendorProperties
{
    public uint GetKey()
    {
        return Id;
    }

    public uint Id = 0xFFFFFFFF;
    public uint Base = 0;
    public uint OfferId = 0;
    public uint ResponseType = 0;
    public int MissionType = 0;
    public FormattedText Destination = new();
    public FormattedText Title = new();
    public FormattedText Text = new();
    public uint Reward = 0;

    protected virtual void Destruct()
    {
        Text.Delete();
        Title.Delete();
        Destination.Delete();
    }

    public void Delete() => Destruct();

    public MissionVendorProperties Clone()
    {
        MissionVendorProperties copy = new MissionVendorProperties();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(MissionVendorProperties other)
    {
        Id = other.Id;
        Base = other.Base;
        OfferId = other.OfferId;
        ResponseType = other.ResponseType;
        MissionType = other.MissionType;
        Destination.CopyFrom(other.Destination);
        Title.CopyFrom(other.Title);
        Text.CopyFrom(other.Text);
        Reward = other.Reward;
    }

    public void Initialize(MissionVendorOfferDescription description)
    {
        Id = unchecked((uint)(-1));
        Base = description.Base;
        OfferId = description.OfferId;
        ResponseType = description.ResponseType;
        MissionType = description.MissionType;
        Destination.CopyFrom(description.Destination);
        Title.CopyFrom(description.Title);
        Text.CopyFrom(description.Text);
        Reward = description.Reward;
    }

    public string? GetIconTexture()
    {
        switch (MissionType)
        {
            case 1:
                return "MIS_destroy";
            case 2:
                return "MIS_destroyinstallation";
            case 3:
                return "MIS_assassinate";
            case 4:
                return "MIS_destroycontraband";
            case 5:
                return "MIS_bountyoffer";
            case 6:
                return "MIS_retrievemissingitem";
            default:
                return null;
        }
    }
}
