using Liberty.Client.Common;
using Liberty.Files.Ini;

namespace Liberty.Client;

public class ClientConfig
{
    public const int MaxMovieFiles = 3;

    public readonly DisplayMode Display = new();
    public readonly int[] DebugOptionValues = new int[(int)ConfigOption.Count];
    public string IniFile = "";
    public string DataPath = "";
    public readonly string[] MovieFiles = Arrays.Text(MaxMovieFiles);
    public string GateTunnels = "";
    public string JumpEffect = "";
    public bool RunInactive;

    public static readonly ClientConfig Current = new();
    public static readonly string? RegistryKey = Product.RegistryKey;

    public static void WriteCensus(CensusWriter census)
    {
        census.Section("client.config");
        using CensusScope scope = new(census, "config");
        census.Text("ini_file", Current.IniFile);
        census.Text("data_path", Current.DataPath);
        for (int movieIndex = 0; movieIndex < MaxMovieFiles; movieIndex++)
        {
            census.Text($"movie_file[{movieIndex}]", Current.MovieFiles[movieIndex]);
        }
        census.Text("gate_tunnels", Current.GateTunnels);
        census.Text("jump_effect", Current.JumpEffect);
        census.Flag("run_inactive", Current.RunInactive);
        foreach (DebugOption option in s_debugOptions)
        {
            using CensusScope element = new(census, $"option {option.Name}");
            census.Integer("value", Current.DebugOptionValues[(int)option.Id]);
        }
    }

    public class DebugOption
    {
        public ConfigOption Id;
        public string? Name;
        public int DefaultValue;
    }

    internal static readonly DebugOption[] s_debugOptions =
    [
        new() { Id = ConfigOption.Interface, Name = "[INTERFACE]", DefaultValue = 1 },
        new() { Id = ConfigOption.Text, Name = "TEXT", DefaultValue = 1 },
        new() { Id = ConfigOption.NeuroNet, Name = "NEURONET", DefaultValue = 2 },
        new() { Id = ConfigOption.Hud, Name = "HUD", DefaultValue = 1 },
        new() { Id = ConfigOption.TargetWindowLock, Name = "TARGET WINDOW LOCK", DefaultValue = 0 },
        new() { Id = ConfigOption.DrawMouse, Name = "DRAW MOUSE", DefaultValue = 1 },
        new() { Id = ConfigOption.ShipWires, Name = "SHIP WIRES", DefaultValue = 1 },
        new() { Id = ConfigOption.DrawTextControls, Name = "DRAW TEXT CONTROLS", DefaultValue = 1 },
        new() { Id = ConfigOption.DrawButtonControls, Name = "DRAW BUTTON CONTROLS", DefaultValue = 1 },
        new() { Id = ConfigOption.DrawStaticControls, Name = "DRAW STATIC CONTROLS", DefaultValue = 1 },
        new() { Id = ConfigOption.DrawScrollBarControls, Name = "DRAW SCROLL BAR CONTROLS", DefaultValue = 1 },
        new() { Id = ConfigOption.InverseMouse, Name = "INVERSE MOUSE", DefaultValue = 0 },
        new() { Id = ConfigOption.Lighting, Name = "LIGHTING", DefaultValue = 2 },
        new() { Id = ConfigOption.Background, Name = "[BACKGROUND]", DefaultValue = 1 },
        new() { Id = ConfigOption.Stars, Name = "STARS", DefaultValue = 1 },
        new() { Id = ConfigOption.Objects, Name = "[OBJECTS]", DefaultValue = 1 },
        new() { Id = ConfigOption.Characters, Name = "CHARACTERS", DefaultValue = 1 },
        new() { Id = ConfigOption.Ships, Name = "SHIPS", DefaultValue = 1 },
        new() { Id = ConfigOption.Projectiles, Name = "PROJECTILES", DefaultValue = 1 },
        new() { Id = ConfigOption.Debris, Name = "DEBRIS", DefaultValue = 1 },
        new() { Id = ConfigOption.Solar, Name = "SOLAR", DefaultValue = 1 },
        new() { Id = ConfigOption.Asteroids, Name = "ASTEROIDS", DefaultValue = 1 },
        new() { Id = ConfigOption.DynamicAsteroids, Name = "DYN_ASTEROIDS", DefaultValue = 1 },
        new() { Id = ConfigOption.Planets, Name = "PLANETS", DefaultValue = 1 },
        new() { Id = ConfigOption.Sun, Name = "SUN", DefaultValue = 1 },
        new() { Id = ConfigOption.Effects, Name = "[EFFECTS]", DefaultValue = 1 },
        new() { Id = ConfigOption.Particles, Name = "PARTICLES", DefaultValue = 1 },
        new() { Id = ConfigOption.Nebula, Name = "NEBULA", DefaultValue = 1 },
        new() { Id = ConfigOption.SunEffects, Name = "SUN_EFFECTS", DefaultValue = 1 },
        new() { Id = ConfigOption.FlashLights, Name = "FLASHLIGHTS", DefaultValue = 1 },
        new() { Id = ConfigOption.TradeLanes, Name = "TRADE_LANES", DefaultValue = 1 },
        new() { Id = ConfigOption.Shadows, Name = "SHADOWS", DefaultValue = 1 },
        new() { Id = ConfigOption.AsteroidExt, Name = "ASTEROID_EXT", DefaultValue = 2 },
        new() { Id = ConfigOption.Audio, Name = "[AUDIO]", DefaultValue = 1 },
        new() { Id = ConfigOption.PitchBendSounds, Name = "PITCH_BEND_SOUNDS", DefaultValue = 1 },
        new() { Id = ConfigOption.Player, Name = "[PLAYER]", DefaultValue = 0 },
        new() { Id = ConfigOption.AutoAim, Name = "AUTO_AIM", DefaultValue = 0 },
        new() { Id = ConfigOption.DisableCollide, Name = "DISABLE_COLLIDE", DefaultValue = 0 },
        new() { Id = ConfigOption.SurfaceHitEffects, Name = "SURFACE_HIT_EFFECTS", DefaultValue = 1 },
        new() { Id = ConfigOption.SplashHitEffects, Name = "SPLASH_HIT_EFFECTS", DefaultValue = 0 },
        new() { Id = ConfigOption.Ambient, Name = "AMBIENT", DefaultValue = 0 },
        new() { Id = ConfigOption.LikePetal, Name = "LIKE_PETAL", DefaultValue = 0 },
        new() { Id = ConfigOption.AlchemyLod, Name = "ALCHEMY_LOD", DefaultValue = 1 },
        new() { Id = ConfigOption.BatchParticles, Name = "BATCH_PARTICLES", DefaultValue = 0 },
    ];

    public static int GetOption(ConfigOption option)
    {
        if (option < ConfigOption.Count)
        {
            return ClientConfig.Current.DebugOptionValues[(int)option];
        }
        return 0;
    }

    public static bool IsOptionOn(ConfigOption option) => GetOption(option) != 0;

    public void Load()
    {
        foreach (DebugOption option in s_debugOptions)
        {
            DebugOptionValues[(int)option.Id] = option.DefaultValue;
        }

        IniFile = Product.IniFile;
        DataPath = "..\\Data";
        RunInactive = true;

        Display.ColorBpp = -1;
        Display.DepthBpp = -1;
        Display.StencilBpp = 0;
        Display.Width = 1024;
        Display.Height = 768;
        Display.PresentInterval = 1;
        Display.BufferCount = 2;
        Display.Flip = true;
        Display.Fullscreen = true;

        int movieCount = 0;
        IniReader ini = new();
        if (ini.Open(IniFile))
        {
            while (ini.ReadHeader())
            {
                if (ini.IsHeader(Product.Name))
                {
                    while (ini.ReadValue())
                    {
                        if (ini.IsValue("data path"))
                        {
                            DataPath = ini.Value;
                        }
                    }
                }
                else if (ini.IsHeader("Startup"))
                {
                    while (ini.ReadValue())
                    {
                        if (ini.IsValue("movie_file") && movieCount < MaxMovieFiles)
                        {
                            MovieFiles[movieCount++] = ini.Value;
                        }
                    }
                }
                else if (ini.IsHeader("Data"))
                {
                    while (ini.ReadValue())
                    {
                        if (ini.IsValue("gate_tunnels"))
                        {
                            GateTunnels = ini.Value;
                        }
                        else if (ini.IsValue("jump_effect"))
                        {
                            JumpEffect = ini.Value;
                        }
                    }
                }
            }
        }
        else
        {
            Log.Error($"Unable to read Liberty config file ({IniFile})");
        }
    }
}
