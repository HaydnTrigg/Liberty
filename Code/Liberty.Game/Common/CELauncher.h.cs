global using static Liberty.Game.Common.FireResult;

namespace Liberty.Game.Common;

public enum FireResult
{
    FIRE_OBJECT_DESTROYED = 0,
    FIRE_OBJECT_DISABLED = 1,
    FIRE_REFIRE_DELAY = 2,
    FIRE_AMMO_REQUIREMENTS = 3,
    FIRE_POWER_REQUIREMENTS = 4,
    FIRE_GUN_ANGLE = 5,
    FIRE_CRUISE_ACTIVE = 6,
    FIRE_TRADELANE = 7,
    FIRE_CLOAK_ACTIVE = 8,
    FIRE_SUCCESS = 9,
}

public partial class CELauncher : CAttachedEquip
{
    public partial class Barrel
    {
        public int hardpoint;
        public Matrix3 orientation;
        public Vector position;
    }

    public Archetype.Projectile? ProjectileArch()
    {
        return projectileArch;
    }

    public Archetype.Projectile? projectileArch;
    public float timeSinceFire;
    public StdVector<CELauncher.Barrel> barrels = new(() => new CELauncher.Barrel());
}
