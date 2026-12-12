namespace Liberty.Game.Common;

public static class Collision
{
    public static float ComputeDamage(float impact, float mass, float otherMass)
    {
        float damage = GameConstants.CollisionDamageFactor * impact;
        return (float)(damage * (mass > otherMass ? otherMass / mass : 1.0));
    }
}
