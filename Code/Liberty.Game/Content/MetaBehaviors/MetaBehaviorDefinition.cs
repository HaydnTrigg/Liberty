using Liberty.Files.Ini;

namespace Liberty.Game.Content.MetaBehaviors;

public class MetaBehaviorDefinition : MetaBehaviorInfo
{
    public virtual void Read(IniReader ini)
    {
    }

    public void ReadSection(IniReader ini)
    {
        Line = ini.Line;
        Read(ini);
    }

    public string Line { get; set => field = NameLimits.Cut(value, NameLimits.Line); } = "";

    public MetaBehaviorDefinition(MetaBehaviorType type, NpcShip? owner) : base(type, owner)
    {
    }
}
