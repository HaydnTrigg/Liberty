global using static Liberty.Client.ConfigOption;

namespace Liberty.Client;

public partial class DisplayMode : IClone<DisplayMode>
{
    public DisplayMode()
    {
        color_bpp = -1;
        depth_bpp = -1;
        stencil_bpp = 0;
        present_interval = 1;
        buffer_count = 2;
        unknown24 = true;
        fullscreen = false;
        refresh_rate = 60;
        adapter = -1;
        height = 0;
        width = 0;
    }

    public int adapter;
    public int refresh_rate;
    public uint width;
    public uint height;
    public int color_bpp;
    public int depth_bpp;
    public int stencil_bpp;
    public int present_interval;
    public int buffer_count;
    public bool unknown24;
    public bool fullscreen;

    public DisplayMode Clone()
    {
        DisplayMode copy = new();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(DisplayMode other)
    {
        adapter = other.adapter;
        refresh_rate = other.refresh_rate;
        width = other.width;
        height = other.height;
        color_bpp = other.color_bpp;
        depth_bpp = other.depth_bpp;
        stencil_bpp = other.stencil_bpp;
        present_interval = other.present_interval;
        buffer_count = other.buffer_count;
        unknown24 = other.unknown24;
        fullscreen = other.fullscreen;
    }
}

public enum ConfigOption
{
    CONFIG_OUTLINES = 0,
    CONFIG_PHYS_WIRES = 1,
    CONFIG_PHYS_SPHERES = 2,
    CONFIG_SHIELDS = 3,
    CONFIG_PHANTOMS = 4,
    CONFIG_HOTSPOTS = 5,
    CONFIG_INTERFACE = 6,
    CONFIG_BUTTONS = 7,
    CONFIG_TEXT = 8,
    CONFIG_NEURONET = 9,
    CONFIG_HUD = 10,
    CONFIG_SHIP_WIRES = 11,
    CONFIG_TARGET_WINDOW_LOCK = 12,
    CONFIG_AUTO_OPEN_TARGET_WINDOW = 13,
    CONFIG_DRAW_MOUSE = 14,
    CONFIG_DISPLAY_SHIP_IDS = 15,
    CONFIG_DISPLAY_INTERFACE_TIMING = 16,
    CONFIG_DISPLAY_PLAYER_STATS = 17,
    CONFIG_SWITCHING_TARGETS_CLEARS_MANEUVER = 18,
    CONFIG_DRAW_TEXT_CONTROLS = 19,
    CONFIG_DRAW_BUTTON_CONTROLS = 20,
    CONFIG_DRAW_STATIC_CONTROLS = 21,
    CONFIG_DRAW_SCROLL_BAR_CONTROLS = 22,
    CONFIG_INVERSE_MOUSE = 23,
    CONFIG_LIGHTING = 24,
    CONFIG_BACKGROUND = 25,
    CONFIG_STARS = 26,
    CONFIG_OBJECTS = 27,
    CONFIG_CHARACTERS = 28,
    CONFIG_SHIPS = 29,
    CONFIG_PROJECTILES = 30,
    CONFIG_DEBRIS = 31,
    CONFIG_SOLAR = 32,
    CONFIG_ASTEROIDS = 33,
    CONFIG_DYN_ASTEROIDS = 34,
    CONFIG_PLANETS = 35,
    CONFIG_SUN = 36,
    CONFIG_EFFECTS = 37,
    CONFIG_PARTICLES = 38,
    CONFIG_NEBULA = 39,
    CONFIG_SUN_EFFECTS = 40,
    CONFIG_FLASHLIGHTS = 41,
    CONFIG_TRADE_LANES = 42,
    CONFIG_SHADOWS = 43,
    CONFIG_ASTEROID_EXT = 44,
    CONFIG_AUDIO = 45,
    CONFIG_VOL_MUSIC = 46,
    CONFIG_VOL_VOICE = 47,
    CONFIG_VOL_SFX = 48,
    CONFIG_VOL_INTERFACE = 49,
    CONFIG_VOL_AMBIENCE = 50,
    CONFIG_VOICE_PROFILE_OFFSET = 51,
    CONFIG_PITCH_BEND_SOUNDS = 52,
    CONFIG_PLAYER = 53,
    CONFIG_AUTO_AIM = 54,
    CONFIG_DISABLE_COLLIDE = 55,
    CONFIG_SURFACE_HIT_EFFECTS = 56,
    CONFIG_SPLASH_HIT_EFFECTS = 57,
    CONFIG_MISC = 58,
    CONFIG_AMBIENT = 59,
    CONFIG_DETAIL_LEVELS = 60,
    CONFIG_CHAR_PLACES = 61,
    CONFIG_LIKE_PETAL = 62,
    CONFIG_LIGHTS_DEBUG = 63,
    CONFIG_ALCHEMY_LOD = 64,
    CONFIG_COMM_LOG = 65,
    CONFIG_ALCHEMY_DEBUG = 66,
    CONFIG_BATCH_PARTICLES = 67,
    CONFIG_USE_DYN_VB = 68,
    CONFIG_COPY_TO_DYN_VB = 69,
    CONFIG_OPTION_COUNT = 70,
}

public partial class ClientConfig
{
    public DisplayMode display = new();
    public int[] options = new int[70];
    public string ini_file { get; set => field = Text.Fit(value, 259); } = "";
    public string data_path { get; set => field = Text.Fit(value, 259); } = "";
    public string[] movie_files = Arrays.Text(3);
    public string gate_tunnels { get; set => field = Text.Fit(value, 259); } = "";
    public string jump_effect { get; set => field = Text.Fit(value, 259); } = "";
    public bool runInactive;
    public bool skipMachineWarnings;
}

public static partial class Globals
{
    public static ClientConfig clientConfig = new();
    public static string? registryKey = PRODUCT_REGISTRY_KEY;
}
