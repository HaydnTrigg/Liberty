namespace Liberty.Game.Content.MissionScripts;

public class NpcSystemEntry
{
    public NpcSystemEntry(string name)
    {
        this.Name = name;
        System = SystemId.None;
    }

    public string Name { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public SystemId System;

    public NpcSystemEntry Clone()
    {
        NpcSystemEntry copy = new(Name);
        copy.System = System;
        return copy;
    }
}
