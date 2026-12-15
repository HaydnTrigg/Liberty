using Liberty.Game.Content;

namespace Liberty.Game.Common;

public class MissionVendorProperties
{
    public uint GetKey()
    {
        return Id;
    }

    public uint Id = 0xFFFFFFFF;
    public BaseId Base = BaseId.None;
    public uint OfferId = 0;
    public OfferResponseType ResponseType = OfferResponseType.None;
    public MissionKind MissionType;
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
            case MissionKind.KillShips:
                return "MIS_destroy";
            case MissionKind.DestroyInstallation:
                return "MIS_destroyinstallation";
            case MissionKind.Assassinate:
                return "MIS_assassinate";
            case MissionKind.DestroyContraband:
                return "MIS_destroycontraband";
            case MissionKind.CapturePrisoner:
                return "MIS_bountyoffer";
            case MissionKind.TractorLoot:
                return "MIS_retrievemissingitem";
            default:
                return null;
        }
    }
}
