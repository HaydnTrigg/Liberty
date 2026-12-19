using System.Collections.Generic;
using Liberty.Game.Content.Systems;
using Liberty.Game.Server.Space;
using Liberty.Files.Ini;

namespace Liberty.Game.Content;

public class SystemZoneReader : StarSystems.ZoneEnumerator
{
    public SystemZoneReader(SystemInfo system, bool readPopulation, List<SystemZone> zones, List<SystemPathLabel> pathLabels)
    {
        this.System = system;
        this.ReadPopulation = readPopulation;
        this.Zones = zones;
        this.PathLabels = pathLabels;
    }

    public SystemInfo System;
    public bool ReadPopulation;
    public List<SystemZone> Zones;
    public List<SystemPathLabel>? PathLabels;

    public override void Zone(uint id, IniReader ini)
    {
        SystemZone zone = new(id, System);
        SystemPathLabel pathLabel = new();

        if (zone.Read(ini, pathLabel, ReadPopulation))
        {
            Zones.Add(zone);
            if (PathLabels != null && pathLabel.Zone != 0)
            {
                PathLabels.Add(pathLabel);
            }
        }
    }
}
