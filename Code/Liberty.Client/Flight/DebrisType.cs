using System;
using System.Collections.Generic;

namespace Liberty.Client.Flight;

public class DebrisType
{
    public const int Exploding = 0;
    public const int Vanishing = 1;

    public DebrisType()
    {
        LifetimeMin = 0.0f;
        LifetimeMax = float.MaxValue;
        DeathMethod = Vanishing;
        LinearDrag = 0.0f;
        AngularDrag = new Vector(0.0f, 0.0f, 0.0f);
    }

    public float LifetimeMin;
    public float LifetimeMax;
    public int DeathMethod;
    public IdString Explosion = new();
    public IdString Trail = new();
    public float LinearDrag;
    public Vector AngularDrag;

    public static DebrisType? Find(uint id)
    {
        return DebrisType.s_types.GetValueOrDefault(id);
    }

    public static DebrisType? GetDefault()
    {
        return DebrisType.s_default;
    }

    public static void Load(string? file, bool quiet)
    {
        IniFileReader ini = new IniFileReader();
        if (ini.Open(file))
        {
            while (ini.ReadHeader())
            {
                if (ini.IsHeader("Debris"))
                {
                    DebrisType.ReadSection(ini, quiet);
                }
            }
        }
        else
        {
            GameLog.Warning($"Failed to open debris file[{file}].");
        }
    }

    public static void Shutdown()
    {
        DebrisType.s_types.Clear();
    }

    public static void WriteCensus(CensusWriter census)
    {
        census.Section("client.debris");
        foreach ((uint id, DebrisType type) in DebrisType.s_types)
        {
            using CensusScope scope = new CensusScope(census, $"debris 0x{id:x8}");
            census.Real("lifetime_min", type.LifetimeMin);
            census.Real("lifetime_max", type.LifetimeMax);
            census.Integer("death_method", type.DeathMethod);
            census.Hex("explosion", type.Explosion.Id);
            census.Hex("trail", type.Trail.Id);
            census.Real("linear_drag", type.LinearDrag);
            census.Vector("angular_drag", type.AngularDrag);
        }
        using CensusScope totalScope = new CensusScope(census, "debris");
        census.Integer("count", DebrisType.s_types.Count);
    }

    internal static SortedDictionary<uint, DebrisType> s_types = [];
    internal static DebrisType s_default = new();

    internal static void ReadSection(IniFileReader ini, bool quiet)
    {
        DebrisType type = new DebrisType();
        IdString nickname = new IdString();

        while (ini.ReadValue())
        {
            if (ini.IsValue("nickname"))
            {
                nickname = new IdString(ini.GetValueString());
            }
            else if (ini.IsValue("trail"))
            {
                type.Trail = new IdString(ini.GetValueString());
            }
            else if (ini.IsValue("lifetime"))
            {
                type.LifetimeMin = ini.GetValueFloat(0);
                if (!ini.IsValueEmpty(1))
                {
                    float lifetimeMax = ini.GetValueFloat(1);
                    type.LifetimeMax = type.LifetimeMin < lifetimeMax ? lifetimeMax : type.LifetimeMin;
                }
                else
                {
                    type.LifetimeMax = type.LifetimeMin;
                }
            }
            else if (ini.IsValue("explosion"))
            {
                type.Explosion = new IdString(ini.GetValueString());
            }
            else if (ini.IsValue("death_method"))
            {
                string method = ini.GetValueString() ?? "";
                if (string.Equals(method, "exploding", StringComparison.OrdinalIgnoreCase))
                {
                    type.DeathMethod = DebrisType.Exploding;
                }
                else if (string.Equals(method, "vanishing", StringComparison.OrdinalIgnoreCase))
                {
                    type.DeathMethod = DebrisType.Vanishing;
                }
            }
            else if (ini.IsValue("linear_drag"))
            {
                type.LinearDrag = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("angular_drag"))
            {
                float z = ini.GetValueFloat(2);
                float y = ini.GetValueFloat(1);
                float x = ini.GetValueFloat(0);
                type.AngularDrag = new Vector(x, y, z);
            }
        }

        if (nickname.IsEmpty())
        {
            return;
        }

        if (!s_types.TryAdd(nickname.Id, type))
        {
            if (!quiet)
            {
                GameLog.Warning($"Duplicate [Debris] name({nickname.GetString()}).  First kept, second ignored!");
            }
        }
    }
}
