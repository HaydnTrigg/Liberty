
namespace Liberty.Game.Common;
using static Liberty.Game.Common.CmnCollision_cpp;

public static partial class Collision
{
    public static bool Load(INI_Reader ini)
    {
        if (!ini.is_header("CollisionConsts"))
        {
            return false;
        }

        while (ini.read_value())
        {
            if (ini.is_value("damage"))
            {
                uint type = DecodeType(ini.get_value_string(0));
                float damage = ini.get_value_float(1);
                if (type != 0)
                {
                    impact_damage.insert(new StdPair<uint, float>(type, damage));
                }
            }
            else if (ini.is_value("max_impact_speed"))
            {
                max_impact_speed = ini.get_value_float(0);
            }
        }
        return true;
    }

    public static void Free()
    {
        impact_damage.clear();
    }

    public static float GetImpactDamageFromType(uint type)
    {
        StdMap<uint, float>.Iterator it = impact_damage.find(type);
        return it != impact_damage.end() ? it.Value.second : 0.0f;
    }

    public static float CalcCollisionDamage(uint type, in Vector normal, in Vector velocity)
    {
        float speed = velocity.Magnitude();
        if (speed <= 0.0f)
        {
            return 0.0f;
        }

        Vector direction = velocity;
        direction /= speed;

        float impact = global::System.MathF.Abs(Vector.Dot(direction, normal));
        float force = speed / max_impact_speed;
        return GetImpactDamageFromType(type) * (force * impact);
    }

    public static float CalcCollisionDamage(float impact, float mass, float other_mass)
    {
        float damage = COLLISION_DAMAGE_FACTOR * impact;
        return (float)(damage * (mass > other_mass ? other_mass / mass : 1.0));
    }
}

internal static partial class CmnCollision_cpp
{
    internal static StdMap<uint, float> impact_damage = new();
    internal static float max_impact_speed = 250.0f;
}
