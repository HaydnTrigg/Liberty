using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace Liberty.Game.Common;

[CollectionBuilder(typeof(ObjectTypeSet), nameof(Create))]
public readonly record struct ObjectTypeSet
{
    private readonly uint _bits;

    private ObjectTypeSet(uint bits) => _bits = bits;

    public static ObjectTypeSet Ships => new((uint)(ObjectType.Fighter | ObjectType.Freighter | ObjectType.Gunboat |
        ObjectType.Cruiser | ObjectType.Transport | ObjectType.Capital | ObjectType.Mining));

    public static ObjectTypeSet Solars => new((uint)(ObjectType.Moon | ObjectType.Planet | ObjectType.Sun |
        ObjectType.BlackHole | ObjectType.Satellite | ObjectType.DockingRing | ObjectType.JumpGate |
        ObjectType.TradelaneRing | ObjectType.Station | ObjectType.AirlockGate | ObjectType.JumpHole |
        ObjectType.WeaponsPlatform | ObjectType.DestroyableDepot | ObjectType.NonTargetable | ObjectType.MissionSatellite));

    public static ObjectTypeSet Asteroids => new((uint)(ObjectType.Asteroid | ObjectType.DynamicAsteroid));

    public static ObjectTypeSet Gates => new((uint)(ObjectType.JumpGate | ObjectType.AirlockGate | ObjectType.JumpHole));

    public static ObjectTypeSet Dockable => new((uint)(ObjectType.DockingRing | ObjectType.JumpGate |
        ObjectType.TradelaneRing | ObjectType.Station | ObjectType.AirlockGate | ObjectType.JumpHole | ObjectType.Capital |
        ObjectType.Mining));

    public static ObjectTypeSet All => new(uint.MaxValue);

    public bool IsEmpty => _bits == 0;

    public bool Contains(ObjectType type) => (_bits & (uint)type) != 0;

    public bool Overlaps(ObjectTypeSet other) => (_bits & other._bits) != 0;

    public bool IsSupersetOf(ObjectTypeSet other) => (other._bits & ~_bits) == 0;

    public ObjectTypeSet Union(ObjectTypeSet other) => new(_bits | other._bits);

    public ObjectTypeSet Intersect(ObjectTypeSet other) => new(_bits & other._bits);

    public ObjectTypeSet Except(ObjectTypeSet other) => new(_bits & ~other._bits);

    public static ObjectTypeSet Create(ReadOnlySpan<ObjectType> types)
    {
        uint bits = 0;
        foreach (ObjectType type in types)
        {
            bits |= (uint)type;
        }
        return new(bits);
    }

    public IEnumerator<ObjectType> GetEnumerator()
    {
        for (uint bit = 1; bit != 0; bit <<= 1)
        {
            if ((_bits & bit) != 0)
            {
                yield return (ObjectType)bit;
            }
        }
    }
}
