
namespace Liberty.Game.Common;

public partial class MissionVendorAcceptance
{
    public uint mission = 0xFFFFFFFF;
    public uint @base = 0;
    public bool accepted = false;
    public FmtStr text = new();

    public void CopyFrom(MissionVendorAcceptance other)
    {
        mission = other.mission;
        @base = other.@base;
        accepted = other.accepted;
        text.CopyFrom(other.text);
    }
}
