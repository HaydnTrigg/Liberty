using System;
using Liberty.Game.Content.Bases;

namespace Liberty.Game.Content;

public class Fixture
{
    public NpcRecord? Npc;

    public int Placement;
    public string Name { get; set => field = NameLimits.Cut(value ?? "", NameLimits.LongName); } = "";
    public string Type { get; set => field = NameLimits.Cut(value ?? "", NameLimits.ShortName); } = "";
}
