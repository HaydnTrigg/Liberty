namespace Liberty.Game.Server;

public class MissionLogData
{
    public MissionLogChange Change = MissionLogChange.Clear;
    public global::System.Collections.Generic.List<FormattedText> Entries = new();

    public void CopyFrom(MissionLogData other)
    {
        Change = other.Change;
        if (!ReferenceEquals(Entries, other.Entries))
        {
            Entries.Clear();
            foreach (FormattedText entry in other.Entries)
            {
                Entries.Add(entry.Clone());
            }
        }
    }
}
