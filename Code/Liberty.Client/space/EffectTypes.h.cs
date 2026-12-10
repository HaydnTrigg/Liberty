global using static Liberty.Client.EffectTypes_h;

namespace Liberty.Client;

public partial class EffectTypeInfo
{
    public string? nickname;
    public float priority;
    public float generic_priority;
    public int lod_type;
    public float radius;
    public bool exist_offscreen;
    public bool update_offscreen;
    public float run_time;
    public float fps;
    public float[] pbubble = new float[2];
}

public static partial class EffectTypes_h
{
    public const int EFT_NONE = 0;
    public const int EFT_EXPLOSION_SMALL = 1;
    public const int EFT_EXPLOSION_MEDIUM = 2;
    public const int EFT_EXPLOSION_LARGE = 3;
    public const int EFT_EXPLOSION_DEBRIS = 4;
    public const int EFT_EXPLOSION_SHIP = 5;
    public const int EFT_EXPLOSION_MISSILE = 6;
    public const int EFT_EXPLOSION_MINE = 7;
    public const int EFT_MUZZLE_FLASH = 8;
    public const int EFT_MUZZLE_LARGE_FLASH = 9;
    public const int EFT_MISSILE_DRIVE = 10;
    public const int EFT_WEAPON_PROJ = 11;
    public const int EFT_WEAPON_LARGE_PROJ = 12;
    public const int EFT_WEAPON_IMPACT = 13;
    public const int EFT_WEAPON_LARGE_IMPACT = 14;
    public const int EFT_WEAPON_COUNTER_MEASURE = 15;
    public const int EFT_WEAPON_MINE = 16;
    public const int EFT_DAMAGE_HULL = 17;
    public const int EFT_DAMAGE_LARGE_SHIELD = 18;
    public const int EFT_DAMAGE_SHIELD = 19;
    public const int EFT_DAMAGE_CRUISE = 20;
    public const int EFT_DAMAGE_SMOKE = 21;
    public const int EFT_DAMAGE_LARGE_SMOKE = 22;
    public const int EFT_DEBRIS_TRAIL = 23;
    public const int EFT_ENGINE_CONTRAIL = 24;
    public const int EFT_ENGINE_TRAIL = 25;
    public const int EFT_ENGINE_LARGE_TRAIL = 26;
    public const int EFT_ENGINE_FIRE = 27;
    public const int EFT_ENGINE_LARGE_FIRE = 28;
    public const int EFT_ENGINE_THRUSTER = 29;
    public const int EFT_EQUIP_CLOAK = 30;
    public const int EFT_EQUIP_LARGE_CLOAK = 31;
    public const int EFT_EQUIP_ATTACHED = 32;
    public const int EFT_EQUIP_ATTACHED_LARGE = 33;
    public const int EFT_EQUIP_ATTACHED_INSANELY_LARGE = 34;
    public const int EFT_MISC_DUST = 35;
    public const int EFT_MOTION_DUST = 36;
    public const int EFT_JUMP_EFFECTS = 37;
    public const int EFT_JUMP_GATE_EFFECTS = 38;
    public const int EFT_LANE_ACTIVE = 39;
    public const int EFT_LANE_TUBE = 40;
    public const int EFT_LANE_SHIP = 41;
    public const int EFT_LANE_SHIP_TRAVEL = 42;
    public const int EFT_CUSTOM_EFFECTS = 43;
    public const int EFT_CODE_PROJ_EFFECT = 44;
    public const int EFT_TRACTORBEAM = 45;
    public const int EFT_FLASHLIGHT = 46;
    public const int EFT_NUMTYPES = 47;
    public const int EFT_LOD_NONE = 0;
    public const int EFT_LOD_TRAIL = 1;
    public const int EFT_LOD_WEAPON = 2;
    public const int EFT_LOD_SMALL = 3;
    public const int EFT_LOD_MEDIUM = 4;
    public const int EFT_LOD_LARGE = 5;
    public const int EFT_LOD_SMALL_DISTANT = 6;
    public const int EFT_LOD_NUM_TYPES = 7;
}
