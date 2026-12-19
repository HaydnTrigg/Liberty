using System.Collections.Generic;
using Liberty.Game.Server.Space;
using Liberty.Files.Ini;

namespace Liberty.Game.Content.RandomMissions;

public class ZoneList : StarSystems.ZoneEnumerator
{
    public override void Zone(uint id, IniReader ini)
    {
        Zones.Add(id);
    }

    public List<uint> Zones = new();
}
