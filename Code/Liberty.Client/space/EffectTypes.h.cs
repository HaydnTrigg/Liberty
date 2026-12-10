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
    public float[] pbubble = new float[2];
}

public static partial class EffectTypes_h
{
    public const int EFT_ENGINE_FIRE = 27;
    public const int EFT_JUMP_EFFECTS = 37;
    public const int EFT_LANE_TUBE = 40;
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
