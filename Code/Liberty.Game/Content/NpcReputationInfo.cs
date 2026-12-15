namespace Liberty.Game.Content;

public class NpcReputationInfo
{
    public NpcReputationInfo()
    {
        Gender = Gender.None;
        Affiliation = ReputationGroupId.None;
    }

    public FormattedText Name = new();

    public FormattedText CallSign = new();

    public Gender Gender;

    public ReputationGroupId Affiliation;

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
