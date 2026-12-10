
namespace Liberty.Game.Common;

public partial class MissionVendorAcceptance : IClone<MissionVendorAcceptance>
{
    public uint get_key()
    {
        return mission;
    }

    public uint mission = 0xFFFFFFFF;
    public uint @base = 0;
    public bool accepted = false;
    public FmtStr text = new();

    protected virtual void Destruct()
    {
        text.Delete();
    }

    public void Delete() => Destruct();

    public MissionVendorAcceptance Clone()
    {
        MissionVendorAcceptance copy = new MissionVendorAcceptance();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(MissionVendorAcceptance other)
    {
        mission = other.mission;
        @base = other.@base;
        accepted = other.accepted;
        text.CopyFrom(other.text);
    }
}
