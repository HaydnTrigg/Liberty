
namespace Liberty.Game.Common;

public static partial class Globals
{

    public const ushort SUBOBJ_ID_NONE = 0;
    public const ushort SUBOBJ_ID_ROOT = 1;
    public const ushort SUBOBJ_ID_POWER = 2;

    public static bool IsNullID(uint id)
    {
        return (id & 0x3FFFFFFF) == 0;
    }

    public static float JETTISONED_CARGO_VELOCITY = 10.0f;
    public static float LOOT_OWNER_SAFE_TIME = 1.0f;
    public static float LOOT_UNSEEN_LIFE_TIME = 60.0f;
    public static float LOOT_UNSEEN_RADIUS = 2500.0f;
    public static float PLAYER_ATTACHED_EQUIP_HIT_PTS_SCALE = 1.0f;
    public static float PLAYER_COLLISION_GROUP_HIT_PTS_SCALE = 1.0f;
    public static float COLLISION_DAMAGE_FACTOR = 0.25f;
    public static int MAX_PLAYER_AMMO = 50;
    public static float MUZZLE_CONE_ANGLE = 90.0f;
    public static float FIRE_FAILED_DELAY = 1.0f;
    public static ID_String FIRE_FAILED_SOUND = new("fire_dry");
    public static ID_String SND_CARGO_JETTISONED = new("cargo_jettison");
    public static double DaysPerSecond = 1.0 / 60.0;

    public static float CHATTER_MAX_DIST = 2000.0f;
    public static float CHATTER_MAX_DIST_ATTEN = -20.0f;
    public static float CHATTER_START_ATTEN = -5.0f;
    public static int COMM_CONFLICT_PRIORITY_CUTOFF = -2;
    public static float COMM_PLAYER_FAR_DIST = 2000.0f;
    public static float COMM_PLAYER_FAR_DIST_ATTEN = -15.0f;
    public static float WALLA_MAX_DIST = 2500.0f;
    public static float WALLA_MAX_DIST_ATTEN = -26.0f;
    public static int WALLA_PRIORITY_CUTOFF = -4;
    public static float WALLA_START_ATTEN = -8.0f;
    public static float MUSIC_CROSS_FADE_DELAY = 30.0f;

    public static ID_String DEATH_COMM_FUSE = new("death_comm");
    public static ID_String SpaceflightLocationID = new("Spaceflight");

    public static uint SMM_CHANGE_STATE;
    public static uint SMM_TIMEOUT;

}
