using System.Collections.Generic;

namespace Liberty.Game.Common;

public static class Exclusion
{
    public enum ExcludeObjectType
    {
        ClientAsteroids = 0,
        Asteroids = 1,
        Billboards = 2,
        DynamicAsteroids = 3,
        Nebula = 4,
    }

    public class AsteroidExclusionZone
    {
        public Universe.Zone? Zone;
        public float Distance;
        public bool ExcludeBillboards;
        public bool ExcludeDynamicAsteroids;
        public float EmptyCubeFrequency;
        public float BillboardCount;

        public AsteroidExclusionZone()
        {
            Zone = null;
            Distance = 10000000.0f;
            ExcludeBillboards = false;
            ExcludeDynamicAsteroids = false;
            EmptyCubeFrequency = -1.0f;
            BillboardCount = -1.0f;
        }

        protected virtual void Destruct()
        {
        }

        public void Delete() => Destruct();

        public void UpdateDistance(in Vector position)
        {
            if (Zone == null)
            {
                return;
            }

            Vector offset = position - Zone.GetPosition();
            float length;
            float edge;
            switch ((int)Zone.GetShape())
            {
                case ZoneSphere:
                    length = offset.Magnitude();
                    edge = Zone.GetRadius();
                    break;

                case ZoneEllipsoid:
                    length = offset.Magnitude();
                    offset /= length;
                    edge = Zone.GetEdgeDistance(offset);
                    break;

                default:
                    Distance = 0.0f;
                    return;
            }

            Distance = length - edge;
            if (Distance < 0.0f)
            {
                Distance = 0.0f;
            }
            else
            {
                Distance *= Distance;
            }
        }

        public void SetZone(Universe.Zone? newZone)
        {
            Zone = newZone;
        }
    }

    public abstract class ExclusionZoneManager
    {
        public abstract void PushBack(Universe.Zone? zone, Universe.Zone? fieldZone);

        public abstract bool IsExcluded(in Vector position, Exclusion.ExcludeObjectType type, ref float density);

        public bool IsExcluded(in Vector position, Exclusion.ExcludeObjectType type)
        {
            float density = 0.0f;
            return IsExcluded(position, type, ref density);
        }

        public abstract void Sort(in Vector viewpoint);
    }

    public class AsteroidExclusionZoneManager : Exclusion.ExclusionZoneManager
    {
        public void SetMaxClientAsteroidExclusionDistance(float distance)
        {
            MaxClientAsteroidDistanceSquared = distance * distance;
        }

        public void SetMaxDynamicAsteroidExclusionDistance(float distance)
        {
            MaxDynamicAsteroidDistanceSquared = distance * distance;
        }

        public List<Exclusion.AsteroidExclusionZone> Zones = [];
        public float MaxClientAsteroidDistanceSquared;
        public float MaxDynamicAsteroidDistanceSquared;

        public AsteroidExclusionZoneManager()
        {
            MaxClientAsteroidDistanceSquared = 4000000.0f;
            MaxDynamicAsteroidDistanceSquared = 250000.0f;
        }

        protected virtual void Destruct()
        {
            foreach (Exclusion.AsteroidExclusionZone zone in Zones)
            {
                zone.Delete();
            }
            Zones.Clear();
        }

        public void Delete() => Destruct();

        public override void PushBack(Universe.Zone? zone, Universe.Zone? fieldZone)
        {
            Exclusion.AsteroidExclusionZone exclusion = new();
            Zones.Add(exclusion);
            exclusion.SetZone(zone);
        }

        public Exclusion.AsteroidExclusionZone? Back()
        {
            return Zones[^1];
        }

        public override bool IsExcluded(in Vector position, Exclusion.ExcludeObjectType type, ref float density)
        {
            switch (type)
            {
                case Exclusion.ExcludeObjectType.ClientAsteroids:
                    return IsClientAsteroidExcluded(position, ref density);
                case Exclusion.ExcludeObjectType.Asteroids:
                    return IsCommonAsteroidExcluded(position, ref density);
                case Exclusion.ExcludeObjectType.Billboards:
                    return IsBillboardExcluded(position, ref density);
                case Exclusion.ExcludeObjectType.DynamicAsteroids:
                    return IsDynamicAsteroidExcluded(position);
            }
            return false;
        }

        public override void Sort(in Vector viewpoint)
        {
            foreach (Exclusion.AsteroidExclusionZone? zone in Zones)
            {
                zone!.UpdateDistance(viewpoint);
            }
            Zones.SortAsVisualCpp(Nearer);
        }

        private bool IsClientAsteroidExcluded(in Vector position, ref float density)
        {
            density = -1.0f;

            bool excluded = false;
            for (int index = 0; !excluded && index < Zones.Count; index++)
            {
                Exclusion.AsteroidExclusionZone zone = Zones[index];
                if (zone.Distance > MaxClientAsteroidDistanceSquared)
                {
                    break;
                }
                excluded = zone.Zone!.GetImmersion(position) != 0.0f;
                if (excluded && zone.EmptyCubeFrequency >= 0.0f)
                {
                    density = zone.EmptyCubeFrequency;
                    excluded = false;
                }
            }
            return excluded;
        }

        private bool IsCommonAsteroidExcluded(in Vector position, ref float density)
        {
            density = -1.0f;

            foreach (Exclusion.AsteroidExclusionZone? zone in Zones)
            {
                if (zone!.Zone!.GetImmersion(position) != 0.0f)
                {
                    if (zone.EmptyCubeFrequency < 0.0f)
                    {
                        return true;
                    }
                    density = zone.EmptyCubeFrequency;
                }
            }
            return false;
        }

        private bool IsBillboardExcluded(in Vector position, ref float count)
        {
            bool found = false;

            foreach (Exclusion.AsteroidExclusionZone? zone in Zones)
            {
                if (zone!.ExcludeBillboards)
                {
                    if (zone.Zone!.GetImmersion(position) != 0.0f)
                    {
                        return true;
                    }
                }
                else
                {
                    float billboards = zone.BillboardCount;
                    if (!found && billboards > 0.0f && zone.Zone!.GetImmersion(position) != 0.0f)
                    {
                        found = true;
                        count = billboards;
                    }
                }
            }
            return false;
        }

        private bool IsDynamicAsteroidExcluded(in Vector position)
        {
            bool excluded = false;

            for (int index = 0; !excluded && index < Zones.Count; index++)
            {
                Exclusion.AsteroidExclusionZone zone = Zones[index];
                if (zone.Distance > MaxDynamicAsteroidDistanceSquared)
                {
                    break;
                }
                if (zone.ExcludeDynamicAsteroids)
                {
                    excluded = zone.Zone!.GetImmersion(position) != 0.0f;
                }
            }
            return excluded;
        }

        public int GetMaxBillboardCount()
        {
            int largestCount = -1;

            foreach (Exclusion.AsteroidExclusionZone? zone in Zones)
            {
                int count = FloatToInt(zone!.BillboardCount);
                if (count > 0.0f && count > largestCount)
                {
                    largestCount = count;
                }
            }
            return largestCount;
        }

        public void NormalizeBillboardDensity(int total)
        {
            float scale = 1.0f / total;

            foreach (Exclusion.AsteroidExclusionZone? zone in Zones)
            {
                int count = FloatToInt(zone!.BillboardCount);
                if (count > 0.0f)
                {
                    zone.BillboardCount = count * scale;
                }
            }
        }
    }

    public class NebulaExclusionZone
    {
        public IdString GetZoneShellName()
        {
            return ZoneShellName;
        }

        public Universe.Zone? Zone;
        public float Distance;
        public float FogFar;
        public IdString ZoneShellName = new();

        public NebulaExclusionZone()
        {
            Zone = null;
            Distance = 10000000.0f;
            FogFar = -1.0f;
            ZoneShellName.Clear();
        }

        protected virtual void Destruct()
        {
        }

        public void Delete() => Destruct();

        public void UpdateDistance(in Vector position)
        {
            if (Zone != null)
            {
                Distance = (position - Zone.GetPosition()).Magnitude() - Zone.GetRadius();
                if (Distance < 0.0f)
                {
                    Distance = 0.0f;
                }
                else
                {
                    Distance *= Distance;
                }
            }
        }

        public bool SetZone(Universe.Zone? newZone, Universe.Zone? nebulaZone)
        {
            Zone = newZone;

            if ((int)newZone!.GetShape() != ZoneSphere)
            {
                GameLog.Error($"DATA ERROR: nebula exclusion zones may only be SPHERE shaped\n {newZone.GetId()} is not a sphere zone");
            }

            float immersion = nebulaZone!.GetImmersion(Zone!.GetPosition());
            if (!(immersion >= 1.0f))
            {
                GameLog.Error($"DATA ERROR: nebula exclusion zone ({newZone.GetId()}) is not fully inside nebula zone ({nebulaZone.GetId()})");
            }
            return immersion > 0.0f;
        }

        public void SetZoneShellName(string? name)
        {
            ZoneShellName = new IdString(name);
        }
    }

    public class NebulaExclusionZoneManager : Exclusion.ExclusionZoneManager
    {
        public List<Exclusion.NebulaExclusionZone> Zones = [];

        public NebulaExclusionZoneManager()
        {
        }

        protected virtual void Destruct()
        {
            foreach (Exclusion.NebulaExclusionZone zone in Zones)
            {
                zone.Delete();
            }
            Zones.Clear();
        }

        public void Delete() => Destruct();

        public Exclusion.NebulaExclusionZone? Back()
        {
            return Zones[^1];
        }

        public override void PushBack(Universe.Zone? zone, Universe.Zone? nebulaZone)
        {
            Zones.Add(new Exclusion.NebulaExclusionZone());

            bool inside = Back()!.SetZone(zone, nebulaZone);
            if (zone!.GetEdgeFraction() <= 0.0f)
            {
                GameLog.Error($"DATA ERROR: edge fraction must be added to exclusion zone {zone.GetId()} inorder for transitions to work");
            }
            if (!inside)
            {
                GameLog.Error($"DATA ERROR: exclusion zone {zone.GetId()} not inside nebula");
            }
        }

        public override bool IsExcluded(in Vector position, Exclusion.ExcludeObjectType type, ref float density)
        {
            if (type != Exclusion.ExcludeObjectType.Nebula)
            {
                return false;
            }

            foreach (Exclusion.NebulaExclusionZone? zone in Zones)
            {
                if (zone!.Zone!.GetImmersion(position) != 0.0f)
                {
                    return true;
                }
            }
            return false;
        }

        public override void Sort(in Vector viewpoint)
        {
            foreach (Exclusion.NebulaExclusionZone? zone in Zones)
            {
                zone!.UpdateDistance(viewpoint);
            }
            Zones.SortAsVisualCpp(Nearer);
        }

        public bool IsInExclusionZone(in Vector position, ref Exclusion.NebulaExclusionZone? found, ref float immersion, bool checkDistance)
        {
            found = null;
            immersion = 0.0f;
            foreach (Exclusion.NebulaExclusionZone? zone in Zones)
            {
                if (checkDistance && zone!.Distance > 10.0f)
                {
                    break;
                }

                float value = zone!.Zone!.GetImmersion(position);
                if (value > 1e-5f)
                {
                    found = zone;
                    immersion = value;
                    return true;
                }
            }
            return false;
        }
    }

    internal const int ZoneSphere = 1;

    internal const int ZoneEllipsoid = 2;

    internal static bool Nearer(Exclusion.AsteroidExclusionZone zone, Exclusion.AsteroidExclusionZone other)
    {
        return zone.Distance < other.Distance;
    }

    internal static bool Nearer(Exclusion.NebulaExclusionZone zone, Exclusion.NebulaExclusionZone other)
    {
        return zone.Distance < other.Distance;
    }
}
