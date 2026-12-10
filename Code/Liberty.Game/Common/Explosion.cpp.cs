
namespace Liberty.Game.Common;
using static Liberty.Game.Common.Explosion_cpp;

public static partial class Archetype
{
    public partial class Explosion
    {
        public Explosion(in ID_String nickname)
        {
            id = nickname;
            radius = 0;
            impulse = 0;
            hullDamage = 0;
            energyDamage = 0;
            process = 1;
            lifetimeMin = 0;
            lifetimeMax = 10000.0f;
            numChildPieces = 0;
            debrisImpulse = 5.0f;
            innardsDebrisStartTime = -1.0f;
            innardsDebrisNum = 0;
            innardsDebrisRadius = 0;
        }

        public bool read(INI_Reader ini)
        {
            if (ini.is_value("radius"))
            {
                radius = (float)ini.value_num(0);
            }
            else if (ini.is_value("impulse"))
            {
                impulse = (float)ini.value_num(0);
            }
            else if (ini.is_value("hull_damage"))
            {
                hullDamage = (float)ini.value_num(0);
            }
            else if (ini.is_value("energy_damage"))
            {
                energyDamage = (float)ini.value_num(0);
            }
            else if (ini.is_value("lifetime"))
            {
                lifetimeMin = (float)ini.value_num(0);
                lifetimeMax = ini.is_value_empty(1) ? lifetimeMin : (float)ini.value_num(1);
            }
            else if (ini.is_value("effect"))
            {
                effects.push_back(new Effect());
                Effect effect = effects.back();
                effect.effect = new ID_String(ini.get_value_string(0));
                effect.time = ini.is_value_empty(1) ? -1.0f : (float)ini.value_num(1);
            }
            else if (ini.is_value("process"))
            {
                string? name = ini.get_value_string();
                foreach (ProcessName entry in PROCESS_NAMES)
                {
                    if (CRuntime.StrICmp(name, entry.name) == 0)
                    {
                        process = entry.process;
                        break;
                    }
                }
            }
            else if (ini.is_value("debris_type"))
            {
                debris.push_back(new Debris());
                Debris entry = debris.back();
                entry.type = new ID_String(ini.get_value_string(0));
                if (!ini.is_value_empty(1))
                {
                    entry.count = (float)ini.get_value_int(1);
                }
            }
            else if (ini.is_value("num_child_pieces"))
            {
                numChildPieces = DoubleToInt(ini.value_num(0));
            }
            else if (ini.is_value("debris_impulse"))
            {
                debrisImpulse = (float)ini.value_num(0);
            }
            else if (ini.is_value("innards_debris_object"))
            {
                innardsDebrisObjects.push_back(new ID_String(ini.get_value_string()));
            }
            else if (ini.is_value("innards_debris_radius"))
            {
                innardsDebrisRadius = (float)ini.value_num(0);
            }
            else if (ini.is_value("innards_debris_start_time"))
            {
                innardsDebrisStartTime = (float)ini.value_num(0);
            }
            else if (ini.is_value("innards_debris_num"))
            {
                innardsDebrisNum = (float)ini.value_num(0);
            }
            return true;
        }

        public void reset()
        {
            radius = 0;
            impulse = 0;
            hullDamage = 0;
            energyDamage = 0;
            lifetimeMin = 0;
            lifetimeMax = 10000.0f;
            process = 1;
            debrisImpulse = 5.0f;
            numChildPieces = 0;
            innardsDebrisStartTime = -1.0f;
            innardsDebrisNum = 0;
            innardsDebrisRadius = 0;
            effects.clear();
            innardsDebrisObjects.clear();
            debris.clear();
        }
    }
}

public static partial class Archetype
{
    public static Archetype.Explosion? GetExplosion(in ID_String id)
    {
        StdMap<uint, Archetype.Explosion>.Iterator it = explosions.find(id.id);
        return it != explosions.end() ? it.Value.second : null;
    }

    public static bool LoadExplosion(INI_Reader ini, bool reset)
    {
        Explosion? explosion = null;

        while (ini.read_value())
        {
            if (ini.is_value("nickname"))
            {
                if (explosion == null)
                {
                    ID_String id = new ID_String(ini.get_value_string());
                    StdPair<StdMap<uint, Archetype.Explosion>.Iterator, bool> added = explosions.insert(new StdPair<uint, Archetype.Explosion>(id.id, new Explosion(id)));
                    explosion = added.first.Value.second;
                    if (!added.second && reset)
                    {
                        explosion.reset();
                        explosion.id = id;
                    }
                }
            }
            else if (explosion != null)
            {
                explosion.read(ini);
            }
        }
        return explosion != null;
    }

    public static void FreeExplosions()
    {
        explosions.clear();
    }
}

public static partial class Globals
{
    public static StdMap<uint, Archetype.Explosion> CensusExplosions()
    {
        return explosions;
    }
}

internal static partial class Explosion_cpp
{
    public partial class ProcessName
    {
        public string? name;
        public int process;
    }

    internal static readonly ProcessName[] PROCESS_NAMES =
    [
        new ProcessName { name = "none", process = 2 },
        new ProcessName { name = "shatter", process = 0 },
        new ProcessName { name = "disappear", process = 1 },
    ];
    internal static StdMap<uint, Archetype.Explosion> explosions = new();
}
