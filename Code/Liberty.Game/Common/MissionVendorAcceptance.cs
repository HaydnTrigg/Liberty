namespace Liberty.Game.Common;

public class MissionVendorAcceptance
{
    public uint Mission = 0xFFFFFFFF;
    public BaseId Base = BaseId.None;
    public bool Accepted = false;
    public FormattedText Text = new();

    public void CopyFrom(MissionVendorAcceptance other)
    {
        Mission = other.Mission;
        Base = other.Base;
        Accepted = other.Accepted;
        Text.CopyFrom(other.Text);
    }
}
