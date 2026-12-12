namespace Liberty.Game.Content;

public class NpcReputationInfo
{
    public NpcReputationInfo()
    {
        Gender = 0;
        Affiliation = unchecked((uint)-1);
    }

    public FormattedText Name = new();

    public FormattedText CallSign = new();

    public int Gender;

    public uint Affiliation;

    protected virtual void Destruct()
    {
    }

    public void Delete() => Destruct();

    public void CopyFrom(NpcReputationInfo other)
    {
        Name.CopyFrom(other.Name);
        CallSign.CopyFrom(other.CallSign);
        Gender = other.Gender;
        Affiliation = other.Affiliation;
    }
}
