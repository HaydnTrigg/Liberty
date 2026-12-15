using System;
using Liberty.Game.Content.Systems;
using Liberty.Game.Server.Space;

namespace Liberty.Game.Content;

public class SystemZone
{
    public SystemZone(uint id, SystemInfo system)
    {
        Zone = id;
        this.System = system;
        Path = null;
        Unpopulated = true;
        IsTradeLane = false;
        LawfulMissions = false;
        UnlawfulMissions = false;
        Type = VignetteZoneTypes.Open;
    }

    public float GetRadius()
    {
        return Zones.GetRadius(Zone);
    }

    public uint Zone;
    public SystemInfo System;
    public SystemPatrolPath? Path;
    public bool Unpopulated;
    public bool IsTradeLane;
    public bool LawfulMissions;
    public bool UnlawfulMissions;
    public VignetteZoneTypes Type;
    public ZonePopulation Population = new();

    public bool Read(IniFileReader ini, SystemPathLabel pathLabel, bool readPopulation)
    {
        while (ini.ReadValue())
        {
            if (ini.IsValue("nickname"))
            {
                if (ini.GetValueString().IndexOf("Tradelane", global::System.StringComparison.Ordinal) != -1)
                {
                    ZoneShape shape = default;
                    Zones.GetShape(Zone, ref shape);
                    if (shape == ZoneShape.Box)
                    {
                        Vector size = default;
                        Zones.GetSize(Zone, ref size);
                        if (size.X * 10.0f < size.Z && size.Y * 10.0f < size.Z)
                        {
                            IsTradeLane = true;
                        }
                    }
                }
                else if (ini.GetValueString().IndexOf("vignette", global::System.StringComparison.Ordinal) != -1)
                {
                    LawfulMissions = true;
                }
            }
            else if (ini.IsValue("path_label"))
            {
                pathLabel.Zone = Zone;
                pathLabel.Label.Id = NicknameId.Create(ini.GetValueString(0));
                pathLabel.Indices.AddUnique((uint)ini.GetValueInt(1));
                for (uint valueIndex = 2; !ini.IsValueEmpty(valueIndex); valueIndex++)
                {
                    pathLabel.Indices.AddUnique((uint)ini.GetValueInt(valueIndex));
                }
            }
            else if (ini.IsValue("usage"))
            {
                for (uint valueIndex = 0; !ini.IsValueEmpty(valueIndex); valueIndex++)
                {
                    string usage = ini.GetValueString(valueIndex);
                    if (string.Equals(usage, "trade", StringComparison.OrdinalIgnoreCase))
                    {
                        pathLabel.IsTradeRoute = true;
                    }
                }
            }
            else if (ini.IsValue("mission_eligible"))
            {
            }
            else if (ini.IsValue("faction"))
            {
            }
            else if (ini.IsValue("density"))
            {
                Population.Density = (uint)ini.GetValueInt(0);
            }
            else if (ini.IsValue("repop_time"))
            {
                Population.RepopulationTime = ini.GetValueFloat(0);
                if (Population.RepopulationTime <= 0.0f)
                {
                    Population.RepopulationTime = 1.0f;
                }
            }
            else if (ini.IsValue("mission_type"))
            {
                LawfulMissions = false;
                for (uint valueIndex = 0; !ini.IsValueEmpty(valueIndex); valueIndex++)
                {
                    string type = ini.GetValueString(valueIndex);
                    if (string.Equals(type, "unlawful", StringComparison.OrdinalIgnoreCase))
                    {
                        UnlawfulMissions = true;
                    }
                    else if (string.Equals(type, "lawful", StringComparison.OrdinalIgnoreCase))
                    {
                        LawfulMissions = true;
                    }
                }
                if (!UnlawfulMissions && !LawfulMissions)
                {
                    LawfulMissions = true;
                }
            }
            else if (ini.IsValue("vignette_type"))
            {
                string type = ini.GetValueString(0);
                if (string.Equals(type, "field", StringComparison.OrdinalIgnoreCase))
                {
                    this.Type = VignetteZoneTypes.Field;
                }
                else if (string.Equals(type, "exclusion", StringComparison.OrdinalIgnoreCase))
                {
                    this.Type = VignetteZoneTypes.Exclusion;
                }
                else
                {
                    this.Type = VignetteZoneTypes.Open;
                }
            }
            else if (readPopulation)
            {
                Population.Read(ini, System, this);
            }
        }

        if (readPopulation)
        {
            Unpopulated = !Population.Populated && pathLabel.Zone == 0;
        }

        return !Unpopulated || pathLabel.Zone != 0 || LawfulMissions || UnlawfulMissions;
    }

    public WeightedVector<ReputationGroupId>? GetPopulation()
    {
        WeightedVector<ReputationGroupId>? table = null;
        Zones.GetPopulation(Zone, ref table);
        return table;
    }

    public WeightedVector<ReputationGroupId> RequiredPopulation => GetPopulation() ?? throw new InvalidOperationException("The zone has no population.");

    public float GetAttackWeight()
    {
        if (Unpopulated)
        {
            return 0.0f;
        }
        return Population.TradeLaneAttackWeight;
    }

    public void GetEnds(ref Vector start, ref Vector end)
    {
        Vector size = default;
        Zones.GetSize(Zone, ref size);

        Matrix3 orientation = default;
        Zones.GetOrientation(Zone, ref orientation);
        Transform transform = new(orientation, Zones.GetPosition(Zone));

        start = transform.RotateTranslate(new Vector(0.0f, size.Y * 0.5f, 0.0f));
        end = transform.RotateTranslate(new Vector(0.0f, size.Y * -0.5f, 0.0f));
    }

    public void SetPath(SystemPatrolPath path)
    {
        this.Path = path;
    }

    public SystemPatrolPath? GetPath()
    {
        return Path;
    }
}
