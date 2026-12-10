
namespace Liberty.Game.Common;

public static partial class Collision
{
    public static float CalcCollisionDamage(float impact, float mass, float other_mass)
    {
        float damage = COLLISION_DAMAGE_FACTOR * impact;
        return (float)(damage * (mass > other_mass ? other_mass / mass : 1.0));
    }
}
