namespace Liberty.Game.Server;

public class MissionLogData
{
    public int Type = 0;
    public global::System.Collections.Generic.List<FormattedText> Entries = new();

    public void CopyFrom(MissionLogData other)
    {
        Type = other.Type;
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
