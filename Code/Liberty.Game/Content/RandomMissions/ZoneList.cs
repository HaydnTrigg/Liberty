using System.Collections.Generic;
using Liberty.Game.Server.Space;

namespace Liberty.Game.Content.RandomMissions;

public class ZoneList : StarSystems.ZoneEnumerator
{
    public override void Zone(uint id, IniFileReader ini)
    {
        Zones.Add(id);
    }

    public List<uint> Zones = new();
}
