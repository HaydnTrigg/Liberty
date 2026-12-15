namespace Liberty.Game.Content.MetaBehaviors;

public class MetaBehaviorDefinition : MetaBehaviorInfo
{
    public virtual void Read(IniFileReader ini)
    {
    }

    public void ReadSection(IniFileReader ini)
    {
        Line = ini.GetLine();
        Read(ini);
    }

    public string Line { get; set => field = NameLimits.Cut(value, NameLimits.Line); } = "";

    public MetaBehaviorDefinition(MetaBehaviorType type, NpcShip? owner) : base(type, owner)
    {
    }
}
