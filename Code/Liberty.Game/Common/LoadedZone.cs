using System;
using Liberty.Engine.Scene;

namespace Liberty.Game.Common;

internal class LoadedZone : Universe.Zone
{
    public LoadedZone()
    {
        FogColor = new Vector(1.0f, 1.0f, 1.0f);
        System.Id = 0;
    }

    protected virtual void Destruct()
    {
        Mesh?.Dispose();
        Mesh = null;
    }

    public void Delete() => Destruct();

    public IdString Id = new();
    public IdString System = new();
    public Transform Transform = Transform.Identity;
    public ZoneShape Shape = ZoneShape.None;
    public ZoneProperties Properties = ZoneProperties.None;
    public Vector Size;
    public ArchetypeLease? Mesh;
    public float EdgeFraction = 0.0f;
    public int CachedChangesFlight = -1;
    public float DragModifier = 1.0f;
    public float Damage = 0.0f;
    public float Interference = 0.0f;
    public float BoundingRadius = -1.0f;
    public IdString Music = new();
    public CacheString Spacedust = new();
    public int SpacedustMaxParticles = 0;
    public Vector FogColor;
    public CommonAsteroids.LootableZone? Lootable;
    public bool PathLabel = false;
    public WeightedVector<ReputationGroupId> Population = new();
    public VisitState Visit = VisitState.Zone;
    public StringId IdsName = StringId.None;
    public StringId IdsInfo = StringId.None;

    internal class ZoneShapeName
    {
        public string? Name;
        public ZoneShape Shape;
    }

    internal static LoadedZone.ZoneShapeName[] s_zoneShapes =
    [
        new() { Name = "sphere", Shape = ZoneShape.Sphere },
        new() { Name = "ellipsoid", Shape = ZoneShape.Ellipsoid },
        new() { Name = "BOX", Shape = ZoneShape.Box },
        new() { Name = "CYLINDER", Shape = ZoneShape.Cylinder },
        new() { Name = "RING", Shape = ZoneShape.Ring },
        new() { Name = "MESH", Shape = ZoneShape.Mesh },
    ];

    internal static ZoneShape ParseZoneShape(string? name)
    {
        foreach (LoadedZone.ZoneShapeName entry in LoadedZone.s_zoneShapes)
        {
            if (string.Equals(name, entry.Name, StringComparison.OrdinalIgnoreCase))
            {
                return entry.Shape;
            }
        }
        Log.Warning($"invalid ZoneShape '{name}'");
        return ZoneShape.None;
    }

    internal const float FarAway = 1e10f;

    internal static readonly string? s_zoneUnsupported = "PCI - zone type not supported!\n";

    private static readonly IniFields<LoadedZone> s_fields = new()
    {
        ["nickname"] = (zone, ini) => zone.Id = new IdString(ini.GetValueString()),
        ["name"] = (zone, ini) => zone.Id = new IdString(ini.GetValueString()),
        ["pos"] = (zone, ini) =>
        {
            zone.Transform.Translation.X = ini.GetValueFloat(0);
            zone.Transform.Translation.Y = ini.GetValueFloat(1);
            zone.Transform.Translation.Z = ini.GetValueFloat(2);
        },
        ["rotate"] = (zone, ini) =>
        {
            float angleZ = ini.GetValueFloat(2);
            float angleY = ini.GetValueFloat(1);
            float angleX = ini.GetValueFloat(0);
            Vector angles = new(angleX, angleY, angleZ);
            zone.Transform.Orientation = OrientationMatrices.FromEulerAngles(angles);
        },
        ["shape"] = (zone, ini) => zone.Shape = ParseZoneShape(ini.GetValueString(0)),
        ["size"] = (zone, ini) =>
        {
            float x = ini.GetValueFloat(0);
            float y = !ini.IsValueEmpty(1) ? ini.GetValueFloat(1) : 0.0f;
            float z = !ini.IsValueEmpty(2) ? ini.GetValueFloat(2) : 0.0f;
            zone.Size = new Vector(x, y, z);
        },
        ["mesh"] = (zone, ini) => Archetype.Load(ini.GetValueString(), out zone.Mesh),
        ["edge_fraction"] = (zone, ini) =>
        {
            float fraction = ini.GetValueFloat(0);
            zone.EdgeFraction = fraction < 0.0 ? 0.0f : fraction < 1.0 ? fraction : 1.0f;
        },
        ["property_flags"] = (zone, ini) => zone.Properties |= (ZoneProperties)(uint)ini.GetValueInt(0),
        ["property_fog_color"] = (zone, ini) =>
        {
            zone.FogColor.X = (float)(ini.GetValueFloat(0) * (1.0 / 255.0));
            zone.FogColor.Y = (float)(ini.GetValueFloat(1) * (1.0 / 255.0));
            zone.FogColor.Z = (float)(ini.GetValueFloat(2) * (1.0 / 255.0));
        },
        ["drag_modifier"] = (zone, ini) =>
        {
            float drag = ini.GetValueFloat(0);
            if (drag < 1.0f)
            {
                Log.Error($"drag modifier should be >= 1.0  in zone ({zone.Id.GetString()}) in file ({ini.FileName})");
            }
            zone.DragModifier = drag < 1.0 ? 1.0f : drag;
            if (drag > 1.0f)
            {
                zone.Properties |= ZoneProperties.Drag;
            }
        },
        ["damage"] = (zone, ini) =>
        {
            zone.Damage = ini.GetValueFloat(0);
            if (zone.Damage > 0.0f)
            {
                zone.Properties |= ZoneProperties.Damage;
            }
        },
        ["interference"] = (zone, ini) =>
        {
            zone.Interference = ini.GetValueFloat(0);
            if (zone.Interference != 0.0f)
            {
                zone.Properties |= ZoneProperties.Interference;
            }
        },
        ["music"] = (zone, ini) =>
        {
            zone.Music = new IdString(ini.GetValueString());
            zone.Properties |= ZoneProperties.Music;
        },
        ["spacedust"] = (zone, ini) =>
        {
            zone.Spacedust = new CacheString(ini.GetValueString());
            zone.Properties |= ZoneProperties.Spacedust;
        },
        ["spacedust_maxparticles"] = (zone, ini) => zone.SpacedustMaxParticles = ini.GetValueInt(0),
        ["faction"] = (zone, ini) =>
        {
            ReputationGroupId faction = ReputationGroupId.FromNickname(ini.GetValueString(0));
            zone.Population.Add((faction, ini.GetValueFloat(1)));
        },
        ["path_label"] = (zone, ini) => zone.PathLabel = true,
        ["visit"] = (zone, ini) => zone.SetVisit((VisitState)ini.GetValueInt(0)),
        ["ids_name"] = (zone, ini) => zone.IdsName = (StringId)ini.GetValueInt(0),
        ["ids_info"] = (zone, ini) => zone.IdsInfo = (StringId)ini.GetValueInt(0),
    };

    public void Read(IniFileReader ini)
    {
        Properties = ZoneProperties.None;
        while (ini.ReadValue())
        {
            s_fields.Read(ini, this);
        }
    }

    public override uint GetId()
    {
        return Id.Id;
    }

    public override SystemId GetSystem()
    {
        return new SystemId(System.Id);
    }

    public override ref readonly Transform GetTransform()
    {
        return ref Transform;
    }

    public override ref readonly Vector GetPosition()
    {
        return ref Transform.Translation;
    }

    public override ref readonly Matrix3 GetOrientation()
    {
        return ref Transform.Orientation;
    }

    public override ZoneShape GetShape()
    {
        return Shape;
    }

    public override ZoneProperties GetProperties()
    {
        return Properties;
    }

    public override bool HasFog()
    {
        return (Properties & ZoneProperties.Fog) != 0;
    }

    public override ref readonly Vector GetFogColor()
    {
        return ref FogColor;
    }

    public override Vector GetSize()
    {
        return Size;
    }

    public override float GetRadius()
    {
        if (BoundingRadius < 0.0f)
        {
            float radius = 0.0f;
            switch (Shape)
            {
                case ZoneShape.Sphere:
                    radius = Size.X;
                    break;

                case ZoneShape.Ellipsoid:
                    radius = Math.Max(Math.Max(Size.X, Size.Y), Size.Z);
                    break;

                case ZoneShape.Box:
                    radius = (float)(Geometry.Diagonal(Size.X, Size.Y, Size.Z) * 0.5);
                    break;

                case ZoneShape.Cylinder:
                    radius = Geometry.CylinderBoundingRadius(Size.X, Size.Y);
                    break;

                case ZoneShape.Ring:
                    radius = Geometry.CylinderBoundingRadius(Size.X, Size.Z);
                    break;

                default:
                    Log.Warning($"{s_zoneUnsupported}");
                    break;
            }
            BoundingRadius = radius;
        }
        return BoundingRadius;
    }

    public override bool InZone(in Vector position, float radius)
    {
        Vector offset = default;
        offset = position - Transform.Translation;
        float distanceSquared = offset.MagnitudeSquared();
        if (distanceSquared < Geometry.Epsilon)
        {
            return true;
        }

        float reach = GetRadius() + radius;
        if (distanceSquared >= reach * reach)
        {
            return false;
        }

        switch (Shape)
        {
            case ZoneShape.Sphere:
                return true;

            case ZoneShape.Ellipsoid:
                {
                    float distance = MathF.Sqrt(distanceSquared);
                    offset /= distance;
                    return GetEdgeDistance(offset) + radius >= distance;
                }

            case ZoneShape.Box:
                return new Geometry.OrientedBox(Transform, new Vector(Size.X * 0.5f, Size.Y * 0.5f, Size.Z * 0.5f)).GetDistanceSquared(position) <
                    radius * radius;

            case ZoneShape.Cylinder:
                {
                    Vector local = Matrix3.TransposeMultiply(Transform.Orientation, position - Transform.Translation);
                    if (Math.Abs((double)local.Y) - radius <= Size.Y * 0.5)
                    {
                        float axisDistanceSquared = local.X * local.X + local.Z * local.Z;
                        return axisDistanceSquared - ((2.0f * radius + Size.X) * Size.X + radius * radius) < 0.0f;
                    }
                    return false;
                }

            case ZoneShape.Ring:
                {
                    Vector local = Matrix3.TransposeMultiply(Transform.Orientation, position - Transform.Translation);
                    float inner = Geometry.CylinderBoundingRadius(Size.Y, Size.Z);
                    if (Math.Abs((double)local.Y) - radius <= Size.Z * 0.5)
                    {
                        float axisDistanceSquared = local.X * local.X + local.Z * local.Z;
                        return axisDistanceSquared - ((2.0f * radius + Size.X) * Size.X + radius * radius) <= 0.0f &&
                            axisDistanceSquared - ((2.0f * inner + Size.Y) * Size.Y + inner * inner) >= 0.0f;
                    }
                    return false;
                }

            case ZoneShape.Mesh:
                return false;

            default:
                Log.Warning($"{s_zoneUnsupported}");
                return false;
        }
    }

    public override bool InZoneXz(in Vector position, float radius)
    {
        Vector offset = position - Transform.Translation;
        offset.Y = 0.0f;
        float distanceSquared = offset.Z * offset.Z + offset.X * offset.X;
        if (distanceSquared < Geometry.Epsilon)
        {
            return true;
        }

        float reach = GetRadius() + radius;
        if (distanceSquared >= reach * reach)
        {
            return false;
        }

        switch (Shape)
        {
            case ZoneShape.Sphere:
                return true;

            case ZoneShape.Ellipsoid:
                {
                    float distance = MathF.Sqrt(distanceSquared);
                    offset /= distance;
                    return GetEdgeDistance(offset) + radius >= distance;
                }

            case ZoneShape.Box:
                {
                    Transform flat = Transform;
                    flat.Translation.Y = 0.0f;
                    return new Geometry.OrientedBox(flat, new Vector(Size.X * 0.5f, Size.Y * 0.5f, Size.Z * 0.5f)).GetDistanceSquared(position) <
                        radius * radius;
                }

            case ZoneShape.Cylinder:
                {
                    Vector local = Matrix3.TransposeMultiply(Transform.Orientation, position - Transform.Translation);
                    local.Y = 0.0f;
                    return Math.Abs((double)local.Y) - radius <= Size.Y * 0.5 &&
                        local.X * local.X + local.Z * local.Z - ((2.0f * radius + Size.X) * Size.X + radius * radius) < 0.0f;
                }

            case ZoneShape.Ring:
                {
                    Vector local = Matrix3.TransposeMultiply(Transform.Orientation, position - Transform.Translation);
                    local.Y = 0.0f;
                    float inner = Geometry.CylinderBoundingRadius(Size.Y, Size.Z);
                    if (Math.Abs((double)local.Y) - radius <= Size.Z * 0.5)
                    {
                        float axisDistanceSquared = local.X * local.X + local.Z * local.Z;
                        return axisDistanceSquared - ((2.0f * radius + Size.X) * Size.X + radius * radius) <= 0.0f &&
                            axisDistanceSquared - ((2.0f * inner + Size.Y) * Size.Y + inner * inner) >= 0.0f;
                    }
                    return false;
                }

            case ZoneShape.Mesh:
                return false;

            default:
                Log.Warning($"{s_zoneUnsupported}");
                return false;
        }
    }

    public override float GetDistance(in Vector position)
    {
        switch (Shape)
        {
            case ZoneShape.Sphere:
                return (position - Transform.Translation).Magnitude() - Size.X;

            case ZoneShape.Cylinder:
            case ZoneShape.Box:
                {
                    Vector extent = Shape == ZoneShape.Box ? Size * 0.5f :
                        new Vector(Size.X, (float)(Size.Y * 0.5), Size.X);
                    float distanceSquared = new Geometry.OrientedBox(Transform, extent).GetDistanceSquared(position);
                    return distanceSquared < 0.0f ? -MathF.Sqrt(-distanceSquared) : MathF.Sqrt(distanceSquared);
                }

            case ZoneShape.Ellipsoid:
                return new Geometry.ScaledEllipsoid(Transform, Size).GetDistance(position);

            default:
                {
                    float distance = (GetEdgePoint(position) - Transform.Translation).Magnitude();
                    return InZone(position, 0.0f) ? -distance : distance;
                }
        }
    }

    public override float GetEdgeDistance(in Vector direction)
    {
        switch (Shape)
        {
            case ZoneShape.Sphere:
                return Size.X;

            case ZoneShape.Ellipsoid:
                return new Geometry.ScaledEllipsoid(Transform, Size).GetRadius(Matrix3.TransposeMultiply(Transform.Orientation, direction));

            case ZoneShape.Box:
                {
                    Vector local = default;
                    local = Matrix3.TransposeMultiply(Transform.Orientation, direction);
                    float x = MathF.Abs(local.X) > Geometry.Epsilon ? Size.X / MathF.Abs(local.X) : FarAway;
                    float y = MathF.Abs(local.Y) > Geometry.Epsilon ? Size.Y / MathF.Abs(local.Y) : FarAway;
                    float z = MathF.Abs(local.Z) > Geometry.Epsilon ? Size.Z / MathF.Abs(local.Z) : FarAway;
                    return (float)(Math.Min(Math.Min(x, y), z) * 0.5);
                }

            case ZoneShape.Cylinder:
            case ZoneShape.Ring:
                {
                    Vector local = Matrix3.TransposeMultiply(Transform.Orientation, direction);
                    float half = (float)((Shape == ZoneShape.Cylinder ? Size.Y : Size.Z) * 0.5);
                    float y = MathF.Abs(local.Y);
                    float corner = (float)(half / Math.Sqrt((double)(Size.X * Size.X) + half * half));
                    if (y > corner)
                    {
                        return half / y;
                    }
                    return Size.X / MathF.Sqrt(local.X * local.X + local.Z * local.Z);
                }

            default:
                Log.Warning($"{s_zoneUnsupported}");
                return GetRadius();
        }
    }

    public float RingEdge(in Vector local, ref Vector circle, ref Vector direction, ref float distance)
    {
        circle = new Vector(local.X, 0.0f, local.Z);
        float resize = (float)((Size.X + Size.Y) * 0.5);
        float inverse = resize / circle.Magnitude();
        circle.X *= inverse;
        circle.Y *= inverse;
        circle.Z *= inverse;
        direction = local - circle;
        distance = direction.Magnitude();
        Geometry.TryNormalize(ref direction);

        float half = (float)(Size.Z * 0.5);
        float y = MathF.Abs(direction.Y);
        float corner = half / MathF.Sqrt(Size.X * Size.X + half * half);
        if (y > corner)
        {
            return half / y;
        }
        return (float)((Size.X - Size.Y) * 0.5 / MathF.Sqrt(direction.X * direction.X + direction.Z * direction.Z));
    }

    public override Vector GetEdgePoint(in Vector position)
    {
        switch (Shape)
        {
            case ZoneShape.Ring:
                {
                    Vector local = Matrix3.TransposeMultiply(Transform.Orientation, position - Transform.Translation);
                    Vector circle = default;
                    Vector direction = default;
                    float distance = 0.0f;
                    float scale = RingEdge(local, ref circle, ref direction, ref distance);
                    return Transform.Translation + Transform.Orientation * (circle + direction * scale);
                }

            case ZoneShape.Box:
                return new Geometry.OrientedBox(Transform, Size * 0.5f).GetClosestPoint(position);

            default:
                {
                    Vector direction = position - Transform.Translation;
                    if (Geometry.TryNormalize(ref direction))
                    {
                        return Transform.Translation + direction * GetEdgeDistance(direction);
                    }
                    return Transform.Translation;
                }
        }
    }

    public override float ClassifyPoint(in Vector position)
    {
        switch (Shape)
        {
            case ZoneShape.Ring:
                {
                    Vector local = Matrix3.TransposeMultiply(Transform.Orientation, position - Transform.Translation);
                    Vector circle = default;
                    Vector direction = default;
                    float distance = 0.0f;
                    float edge = RingEdge(local, ref circle, ref direction, ref distance);
                    return edge > Geometry.Epsilon ? distance / edge : 0.0f;
                }

            case ZoneShape.Box:
                {
                    float distance = new Geometry.OrientedBox(Transform, Size * 0.5f).GetDistanceSquared(position);
                    float radius = GetRadius();
                    return (distance + radius * radius) / (radius * radius);
                }

            default:
                {
                    Vector direction = position - Transform.Translation;
                    float distance = direction.Magnitude();
                    if (distance < Geometry.Epsilon)
                    {
                        return 0.0f;
                    }
                    direction *= (float)(1.0 / distance);
                    float edge = GetEdgeDistance(direction);
                    return edge > Geometry.Epsilon ? distance / edge : 0.0f;
                }
        }
    }

    public override bool Intersect(in Vector start, in Vector end, ref Vector intersection)
    {
        Geometry.Segment segment = new(start, end);
        switch (Shape)
        {
            case ZoneShape.Ellipsoid:
                return Geometry.Intersect(new Geometry.Ellipsoid { Transform = this.Transform, Radii = Size }, segment, ref intersection);

            case ZoneShape.Cylinder:
                return Geometry.Intersect(new Geometry.Cylinder { Transform = this.Transform, Radius = Size.X, Height = Size.Y }, segment, ref intersection);

            case ZoneShape.Box:
                return Geometry.Intersect(new Geometry.Box { Transform = this.Transform, Size = this.Size }, segment, ref intersection);

            case ZoneShape.Ring:
                return Geometry.Intersect(new Geometry.Ring { Transform = this.Transform, Outer = Size.X, Inner = Size.Y, Height = Size.Z }, segment, ref intersection);

            case ZoneShape.Sphere:
            default:
                if (Shape != ZoneShape.Sphere)
                {
                    Log.Warning($"{s_zoneUnsupported}");
                }
                return Geometry.Intersect(new Geometry.Sphere(Transform.Translation, GetRadius()), segment, ref intersection);
        }
    }

    public override float GetEdgeFraction()
    {
        return EdgeFraction;
    }

    public override float GetImmersion(in Vector position)
    {
        float radius = GetRadius();
        if ((position - Transform.Translation).MagnitudeSquared() > radius * radius)
        {
            return 0.0f;
        }
        float depth = ClassifyPoint(position);
        if (depth >= 1.0)
        {
            return 0.0f;
        }
        if (depth < 1.0 - EdgeFraction || EdgeFraction < 0.0001)
        {
            return 1.0f;
        }
        return (float)((1.0 - depth) / EdgeFraction);
    }

    public override bool ChangesFlight()
    {
        if (CachedChangesFlight < 0)
        {
            CachedChangesFlight = DragModifier > 1.0f || Interference > 0.0f || Damage > 0.0f ? 1 : 0;
        }
        return CachedChangesFlight != 0;
    }

    public override float GetDragModifier()
    {
        return DragModifier;
    }

    public override float GetDamage()
    {
        return Damage;
    }

    public override float GetInterference()
    {
        return Interference;
    }

    public override uint GetFactionCount()
    {
        return (uint)Population.Count;
    }

    public override bool GetFaction(int index, ref ReputationGroupId faction, ref float weight)
    {
        if (index < 0 || (uint)index >= (uint)Population.Count)
        {
            return false;
        }
        (faction, weight) = Population[index];
        return true;
    }

    public override WeightedVector<ReputationGroupId>? GetPopulation()
    {
        return Population;
    }

    public override bool HasPathLabel()
    {
        return PathLabel;
    }

    public override IdString GetMusic()
    {
        return Music;
    }

    public override bool GetSpacedust(ref CacheString dust, ref int maxParticles)
    {
        dust = Spacedust;
        maxParticles = SpacedustMaxParticles;
        return (Properties & ZoneProperties.Spacedust) != 0;
    }

    public override CommonAsteroids.LootableZone? GetLootable()
    {
        return Lootable;
    }

    public override VisitState GetVisit()
    {
        return Visit;
    }

    public override StringId GetName()
    {
        return IdsName;
    }

    public override StringId GetIdsInfo()
    {
        return IdsInfo;
    }

    public override void SetLootable(CommonAsteroids.LootableZone? loot)
    {
        Lootable = loot;
    }

    public override void SetVisit(VisitState zoneVisit)
    {
        Visit = zoneVisit | VisitState.Zone;
    }
}
