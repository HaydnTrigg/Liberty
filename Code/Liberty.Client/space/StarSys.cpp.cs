
namespace Liberty.Client;
using static Liberty.Client.StarSys_cpp;

public partial class StarSphere
{
    public void draw(global::Liberty.Engine.Cameras.IRenderCamera? camera)
    {
        if (GetConfigOption((int)CONFIG_BACKGROUND) == 0)
        {
            return;
        }

        update();

        global::Liberty.Rendering.Materials.Appearance.FLAppearance? appearance = ClientDALib.Appearance;
        if (appearance == null)
        {
            return;
        }
        if (basicStars.is_valid())
        {
            appearance.RenderStarsphere(camera!, basicStars.instance);
        }
        if (complexStars.is_valid())
        {
            appearance.RenderStarsphere(camera!, complexStars.instance);
        }
        if (nebulae.is_valid())
        {
            appearance.RenderStarsphere(camera!, nebulae.instance);
        }
    }
}

public static partial class Globals
{

    public static void StarSys_DrawBackground(global::Liberty.Engine.Cameras.IRenderCamera? camera)
    {
        if (GetConfigOption((int)CONFIG_BACKGROUND) != 0 && GetConfigOption((int)CONFIG_STARS) != 0)
        {
            starSphere.draw(camera);
        }
    }

    public static void StarSys_OnShipDamaged(GameObject? ship, DamageList? damage)
    {
        GameObject? player = Space_GetPlayer();
        if (player == null)
        {
            return;
        }

        uint id = player.get_id();
        uint inflictor = damage!.get_inflictor_id();
        bool battle = false;
        if (ship!.get_id() == id && IsHostile(ObjDB_FindByID(inflictor, (int)OBJDB_ANY)))
        {
            battle = true;
        }
        if (inflictor == id && IsHostile(ship))
        {
            battle = true;
        }
        if (battle)
        {
            battleTrigger = true;
        }
    }

    public static void StarSys_OnPlayerFired(uint ship)
    {
        GameObject? player = Space_GetPlayer();
        if (player == null || ship != player.get_id())
        {
            return;
        }

        CShip? cship = CShip.cast(ObjDB_FindByID(ship, (int)OBJDB_ANY));
        if (cship == null)
        {
            return;
        }
        IObjRW? target = cship.get_target();
        if (target != null && IsHostile((GameObject?)target))
        {
            battleTrigger = true;
        }
    }

    public static void StarSys_SetMusicOverride(uint space, uint danger, uint battle, uint special, float fade, bool once)
    {
        overrideSpace = space;
        overrideDanger = danger;
        overrideBattle = battle;
        overrideSpecial = special;
        musicFade = fade;
        musicLoop = !once;
    }

    public static void StarSys_ClearMusicOverride()
    {
        overrideSpecial = 0;
        overrideBattle = 0;
        overrideDanger = 0;
        overrideSpace = 0;
        musicFade = -1.0f;
        musicLoop = true;
    }

    public static void StarSys_PreloadVoiceLine(uint voice, uint line)
    {
        VoiceProfile? profile = Voice_Find(voice);
        if (profile == null)
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: Voice %u is invalid\n", "Lancer/space/StarSys.cpp", 726, voice);
            return;
        }

        Archetype_Client.ISound? sound = profile.find_line(line);
        if (sound == null)
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: Voice message %u is invalid for voice %u\n",
                "Lancer/space/StarSys.cpp", 734, line, voice);
            return;
        }

        sound.AddRef();
        voiceLines.push_back(new VoiceLine { voice = voice, line = line });
    }

    public static bool StarSys_IsVoiceLinePreloaded(uint voice, uint line)
    {
        foreach (VoiceLine entry in voiceLines)
        {
            if (entry.line == line && entry.voice == voice)
            {
                return true;
            }
        }
        return false;
    }

    public static void StarSys_SetCollisionDelay(double seconds)
    {
        collisionTime = Timing_GetTotalTime() + seconds;
    }

    public static void StarSys_Load(uint system)
    {
        RefreshLoadingProgress();

        string file = "";
        currentSystem = Universe.get_system(system);
        if (currentSystem == null)
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: %s", "Lancer/space/StarSys.cpp", 770,
                "Player trying to ENTER invalid system");
        }
        else
        {
            Universe.get_filename(ref file, currentSystem.get_file());
        }

        musicSpecial = overrideSpecial = 0;
        musicBattle = overrideBattle = 0;
        musicDanger = overrideDanger = 0;
        musicSpace = overrideSpace = 0;
        musicLoop = true;
        musicFade = -1.0f;

        musicCategory = (int)MusicCategory.MUSIC_SPACE;
        currentMusic = 0;
        crossfading = false;
        crossfadeTime = 0.0f;
        battleTrigger = false;
        dangerTimer = DANGER_NOW;
        danger = false;

        PreloadSolars(file);

        PhySys.m_pCollisionFilter = CollisionFilter;
        PhySys.Startup(system);

        RefreshLoadingProgress();
        LoadSystemFile(file);
        RefreshLoadingProgress();

        ReleaseList(solarArchetypes);

        RefreshLoadingProgress();

        CEqObj? player = CEqObj.cast(Space_GetPlayer());
        if (player != null)
        {
            player.connect(clientObjDB);
        }

        ReleaseList(switchArchetypes);
    }

    public static void StarSys_Unload(GameObject? keep)
    {
        if (keep != null)
        {
            SystemSwitchArchEnumerator enumerator = new();
            Archetype.EnumSimples(enumerator);
            Archetype.EnumShips(enumerator);
            Archetype.EnumSolars(enumerator);
            Archetype.EnumAsteroids(enumerator);
            Archetype.EnumDynamicAsteroids(enumerator);
            Archetype.EnumEquipment(enumerator);
        }

        MetaList<GameObject> kept = new();
        kept.append(keep);
        if (keep != null)
        {
            keep.reset_zone();
        }

        RefreshLoadingProgress();
        CliAsteroid_DestroyFields();
        if (!global::Liberty.Game.Common.Globals.SinglePlayer())
        {
            CmnAsteroid.Unload(StarSys_GetSystem());
        }

        RefreshLoadingProgress();
        Tradelane_ReleaseAll();
        ObjDB_RemoveAll(kept);
        GameLight_ClearTree();
        GameLight_Restart();
        PhySys.Shutdown(StarSys_GetSystem());

        RefreshLoadingProgress();
        starSphere.release();

        RefreshLoadingProgress();
        SpaceDust_Shutdown();

        RefreshLoadingProgress();
        StarEffects_DestroyAll();

        foreach (INebula? nebula in nebulae)
        {
            Nebula_Destroy(nebula);
        }
        nebulae.clear();

        PlanetRing_DestroyAll();
        texturePanels.unload();
        ReleaseArchetypes();

        RefreshLoadingProgress();

        kept.Delete();
    }

    public static void StarSys_Shutdown()
    {
        StarSys_Unload(null);
    }

    public static uint StarSys_GetSystem()
    {
        return currentSystem != null ? currentSystem.get_id() : 0;
    }

    public static Universe.ISystem? StarSys_GetCurrentSystem()
    {
        return currentSystem;
    }

    public static void StarSys_Update(float dt)
    {
        global::Liberty.Engine.Cameras.IRenderCamera? camera = GetCurrentCamera();
        if (camera != null)
        {
            SpaceDust_Update(currentSystem, camera);
        }
        else
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: %s", "Lancer/space/StarSys.cpp", 896,
                "No active camera available upon StarSys update");
        }

        if (GetConfigOption((int)CONFIG_EFFECTS) != 0)
        {
            if (GetConfigOption((int)CONFIG_NEBULA) != 0)
            {
                foreach (INebula? nebula in nebulae)
                {
                    nebula!.update(camera, dt);
                }
            }

            foreach (IPlanetRing? ring in PlanetRing_GetRings())
            {
                ring!.update(camera, dt);
            }
        }

        if (CliAsteroid_GetFieldCount() > 0)
        {
            if (!global::Liberty.Game.Common.Globals.SinglePlayer() && GetConfigOption((int)CONFIG_ASTEROIDS) != 0)
            {
                CmnAsteroid.Update(clientObjDB, dt);
            }
            CliAsteroid_Update(camera, dt);
        }

        Sound.Source? music = null;
        if (Sound_GetMusic(ref music))
        {
            if (music!.is_finished())
            {
                StarSys_ClearMusicOverride();
            }
            music.Release();
        }

        uint space = overrideSpace == 0 ? musicSpace : overrideSpace;
        uint dangerMusic = overrideDanger == 0 ? musicDanger : overrideDanger;
        uint battleMusic = overrideBattle == 0 ? musicBattle : overrideBattle;
        uint special = overrideSpecial == 0 ? musicSpecial : overrideSpecial;

        if (overrideSpace == 0)
        {
            GameObject? player2 = Space_GetPlayer();
            if (currentSystem != null && player2 != null)
            {
                Universe.IZone? zone = currentSystem.find_zone_with_properties(player2.get_position(), ZONE_MUSIC);
                if (zone != null)
                {
                    ID_String zoneMusic = zone.get_music();
                    if (!zoneMusic.IsEmpty())
                    {
                        space = zoneMusic.id;
                    }
                }
            }
        }

        bool battle = musicCategory == (int)MusicCategory.MUSIC_BATTLE;
        bool triggered = battleTrigger;
        battleTrigger = false;

        GameObject? player = Space_GetPlayer();
        bool jumping = player != null && ((Ship)player).jumpState != 0;

        if (battle && triggered)
        {
            crossfading = true;
            crossfadeTime = 0.0f;
        }

        if (crossfading)
        {
            crossfadeTime += dt;
            if (crossfadeTime >= MUSIC_CROSS_FADE_DELAY)
            {
                crossfading = false;
                crossfadeTime = 0.0f;
                dangerTimer = DANGER_NOW;
            }
        }

        if (special != 0)
        {
            crossfading = false;
        }

        if (crossfading)
        {
            return;
        }

        dangerTimer += dt;
        if (dangerTimer >= DANGER_INTERVAL)
        {
            danger = HostileOnScanner();
            dangerTimer = 0.0f;
        }

        int category;
        if (triggered)
        {
            category = (int)MusicCategory.MUSIC_BATTLE;
        }
        else if (danger)
        {
            category = (int)MusicCategory.MUSIC_DANGER;
        }
        else
        {
            category = jumping ? (int)MusicCategory.MUSIC_NONE : (int)MusicCategory.MUSIC_SPACE;
        }
        if (special != 0)
        {
            category = (int)MusicCategory.MUSIC_SPECIAL;
        }

        if (category != musicCategory)
        {
            musicCategory = category;
            crossfading = true;
            crossfadeTime = 0.0f;
        }

        uint id = 0;
        switch (musicCategory)
        {
            case (int)MusicCategory.MUSIC_SPACE:
                id = space;
                break;
            case (int)MusicCategory.MUSIC_DANGER:
                id = dangerMusic;
                break;
            case (int)MusicCategory.MUSIC_BATTLE:
                id = battleMusic;
                break;
            case (int)MusicCategory.MUSIC_SPECIAL:
                id = special;
                break;
            default:
                break;
        }

        if (currentMusic != id)
        {
            ID_String music2 = new();
            music2.id = id;
            Sound_PlayMusic(music2, musicLoop, musicFade);
            currentMusic = id;
        }
    }

    public static void StarSys_GetClearColor(in Vector position, byte[] color)
    {
        float immersion = 0.0f;
        INebula? nebula = StarSys_FindZone(position, ref immersion, null);
        if (nebula != null && immersion >= 1.0f)
        {
            Vector fog = nebula.get_fog_color();
            color[0] = (byte)FloatToInt(fog.X * 255.0f);
            color[1] = (byte)FloatToInt(fog.Y * 255.0f);
            color[2] = (byte)FloatToInt(fog.Z * 255.0f);
        }
        else
        {
            color[0] = spaceColor.r;
            color[1] = spaceColor.g;
            color[2] = spaceColor.b;
        }
    }

    public static StdList<INebula?> StarSys_GetNebulae()
    {
        return nebulae;
    }

    public static INebula? StarSys_FindZone(in Vector position, ref float immersion, INebula? first)
    {
        if (GetConfigOption((int)CONFIG_EFFECTS) != 0 && GetConfigOption((int)CONFIG_NEBULA) != 0)
        {
            if (first != null)
            {
                float value = first.get_immersion(position);
                if (value > 0.0f)
                {
                    if (!global::System.Runtime.CompilerServices.Unsafe.IsNullRef(ref immersion))
                    {
                        immersion = value;
                    }
                    return first;
                }
            }

            foreach (INebula? nebula in nebulae)
            {
                float value = nebula!.get_immersion(position);
                if (value > 0.0f)
                {
                    if (!global::System.Runtime.CompilerServices.Unsafe.IsNullRef(ref immersion))
                    {
                        immersion = value;
                    }
                    return nebula;
                }
            }
        }

        if (!global::System.Runtime.CompilerServices.Unsafe.IsNullRef(ref immersion))
        {
            immersion = 0.0f;
        }
        return null;
    }

    public static global::Liberty.Client.RGB StarSys_GetBackgroundColor()
    {
        return spaceColor;
    }

    public static global::Liberty.Client.RGB StarSys_GetAmbient()
    {
        int brightness = GetConfigOption((int)CONFIG_AMBIENT);
        int r = systemAmbient[0] + brightness;
        int g = systemAmbient[1] + brightness;
        int b = systemAmbient[2] + brightness;
        ambient.r = (byte)(r < 255 ? r : 255);
        ambient.g = (byte)(g < 255 ? g : 255);
        ambient.b = (byte)(b < 255 ? b : 255);
        return ambient;
    }

    public static void StarSys_LightObject(in Vector position, float radius, global::Liberty.Engine.Cameras.IRenderCamera? camera, INebula? zone, float immersion, bool all)
    {
        glDisable(GL_FOG);

        if (GetConfigOption((int)CONFIG_LIGHTING) == 0)
        {
            EngineLight.disable_all();
            global::Liberty.Client.RGB white = new() { r = 255, g = 255, b = 255 };
            EngineLight.set_ambient(white);
            return;
        }

        global::Liberty.Client.RGB light = StarSys_GetAmbient();
        if (zone != null)
        {
            global::Liberty.Client.RGB? color = zone.get_ambient();
            if (color != null)
            {
                zoneAmbient.r = (byte)DoubleToInt((color.Value.r - ambient.r) * immersion + ambient.r + 0.5);
                zoneAmbient.g = (byte)DoubleToInt((color.Value.g - ambient.g) * immersion + ambient.g + 0.5);
                zoneAmbient.b = (byte)DoubleToInt((color.Value.b - ambient.b) * immersion + ambient.b + 0.5);
                light = zoneAmbient;
            }
            Vector fog = zone.get_color();
            global::System.Span<float> fogColor = stackalloc float[3];
            fog.CopyTo(fogColor);
            float fogEnd = zone.get_fog_end(position);
            float fogStart = zone.get_fog_start();
            glFog(fogColor, fogStart, fogEnd);
        }

        EngineLight.set_ambient(light);

        global::System.Span<EngineLight?> lights = new EngineLight?[MAX_OBJECT_LIGHTS];
        int count = GameLight_Find(lights, MAX_OBJECT_LIGHTS, position, radius, all);
        EngineLight.update_all(lights, (uint)count, camera, position);
    }
}

internal static partial class StarSys_cpp
{
    public enum MusicCategory
    {
        MUSIC_SPACE = 0,
        MUSIC_DANGER = 1,
        MUSIC_BATTLE = 2,
        MUSIC_SPECIAL = 3,
        MUSIC_NONE = 4,
    }

    internal const uint ZONE_MUSIC = 0x00400000;
    internal const float DANGER_INTERVAL = 2.0f;
    internal const float DANGER_NOW = 1000.0f;
    internal const int IDS_STAR_SPHERE = 1403;
    internal const int MAX_OBJECT_LIGHTS = 128;

    public partial class VoiceLine
    {
        public uint voice;
        public uint line;
    }

    internal static StdList<Archetype.Root?> switchArchetypes = new();

    public partial class SystemSwitchArchEnumerator : Archetype.ArchEnumerator
    {
        public virtual bool enumerate(Archetype.Root? arch)
        {
            if (arch!.GetRef() > 0)
            {
                arch.AddRef();
                switchArchetypes.push_back(arch);
            }
            return true;
        }
    }

    internal static global::Liberty.Client.RGB spaceColor = new() { r = 0, g = 0, b = 64 };
    internal static byte[] systemAmbient = new byte[3];
    internal static global::Liberty.Client.RGB ambient;
    internal static global::Liberty.Client.RGB zoneAmbient;
    internal static Universe.ISystem? currentSystem;
    internal static uint musicSpace;
    internal static uint musicDanger;
    internal static uint musicBattle;
    internal static uint musicSpecial;
    internal static uint overrideSpace;
    internal static uint overrideDanger;
    internal static uint overrideBattle;
    internal static uint overrideSpecial;
    internal static float musicFade;
    internal static bool musicLoop;
    internal static int musicCategory = (int)MusicCategory.MUSIC_SPACE;
    internal static uint currentMusic = 0;
    internal static bool crossfading = false;
    internal static float crossfadeTime = 0.0f;
    internal static bool battleTrigger = false;
    internal static float dangerTimer = 0.0f;
    internal static bool danger = false;
    internal static double collisionTime = 0.0;
    internal static StarSphere starSphere = new();
    internal static StdList<INebula?> nebulae = new();
    internal static ShapeMap texturePanels = new();
    internal static StdList<Archetype.Root?> solarArchetypes = new();
    internal static StdList<Archetype.Root?> preloadedArchetypes = new();
    internal static StdList<ID_String> sounds = new();
    internal static StdList<VoiceLine> voiceLines = new(() => new VoiceLine());

    internal static void SetStarSphereDetail(float value)
    {
        if (value > 0.75f)
        {
            starSphere.detail = 3;
        }
        else if (value > 0.5f)
        {
            starSphere.detail = 2;
        }
        else if (value > 0.001f)
        {
            starSphere.detail = 1;
        }
        else
        {
            starSphere.detail = 0;
        }
    }

    internal static PerfOptions.Registrar starSphereOption;

    internal static void PreloadArchetype(string? name, Archetype.AClassType type)
    {
        Archetype.Root? arch = null;

        switch (type)
        {
            case Archetype.AClassType.ROOT:
                arch = Archetype.GetSimple(Archetype.GetSimpleID(new ID_String(name)));
                break;

            case Archetype.AClassType.SOLAR:
            {
                uint id = Archetype.GetSolarID(new ID_String(name));
                if (IsNullID(id))
                {
                    Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: unknown Solar archetype (%s)\n", "Lancer/space/StarSys.cpp",
                        215, name);
                    break;
                }
                arch = Archetype.GetSolar(id);
                break;
            }

            case Archetype.AClassType.ASTEROID:
            {
                uint id = Archetype.GetAsteroidID(new ID_String(name));
                if (IsNullID(id))
                {
                    Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: unknown Asteroid archetype (%s)\n", "Lancer/space/StarSys.cpp",
                        228, name);
                    break;
                }
                arch = Archetype.GetAsteroid(id);
                break;
            }

            default:
                break;
        }

        if (arch == null)
        {
            return;
        }

        ((Archetype_Client.CliRoot)arch.cliObj!).InitMaterials(false);
        arch.AddRef();
        solarArchetypes.push_back(arch);
    }

    internal static void PreloadSolars(string? file)
    {
        using INI_Reader ini = new();
        if (!ini.open(file, false))
        {
            return;
        }
        while (ini.read_header())
        {
            if (!ini.is_header("Object"))
            {
                continue;
            }
            while (ini.read_value())
            {
                if (ini.is_value("archetype"))
                {
                    PreloadArchetype(ini.get_value_string(), Archetype.AClassType.SOLAR);
                }
            }
        }
    }

    internal static void ReleaseList(StdList<Archetype.Root?> archetypes)
    {
        foreach (Archetype.Root? arch in archetypes)
        {
            arch!.Release();
        }
        archetypes.clear();
    }

    internal static void PreloadArchetypes(INI_Reader ini)
    {
        while (ini.read_value())
        {
            string? name = ini.get_value_string();
            if (ini.is_value("snd"))
            {
                Sound_AddRef(new ID_String(name), 1);
                sounds.push_back(new ID_String(name));
                continue;
            }
            if (ini.is_value("voice"))
            {
                uint voice = CreateID(ini.get_value_string(0));
                uint line = CreateID(ini.get_value_string(1));
                StarSys_PreloadVoiceLine(voice, line);
                continue;
            }

            ID_String id = new(name);
            Archetype.Root? arch = null;
            if (ini.is_value("ship"))
            {
                arch = Archetype.GetShipByName(id);
            }
            else if (ini.is_value("equipment"))
            {
                arch = Archetype.GetEquipmentByName(id);
            }
            else if (ini.is_value("simple"))
            {
                arch = Archetype.GetSimpleByName(id);
            }
            else if (ini.is_value("solar"))
            {
                arch = Archetype.GetSolarByName(id);
            }
            else if (ini.is_value("asteroid"))
            {
                arch = Archetype.GetAsteroidByName(id);
            }
            else
            {
                Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: unknown (or old-style) preload archetype\n  (%s)",
                    "Lancer/space/StarSys.cpp", 329, ini.get_line_ptr());
            }

            if (arch != null)
            {
                arch.load();
                if (arch.cliObj != null)
                {
                    arch.cliObj.load(true);
                }
                preloadedArchetypes.push_back(arch);
            }
            else
            {
                Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: Failed to preload archetype\n  %s", "Lancer/space/StarSys.cpp",
                    344, ini.get_line_ptr());
            }
        }
    }

    internal static void LoadSystemFile(string? file)
    {
        ObjDB_FreeSpatial();
        ResetCameraFarDistance();

        bool asteroidsLoaded = false;

        using INI_Reader ini = new();
        if (!ini.open(file, false))
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: unknown system (%s)\n", "Lancer/space/StarSys.cpp", 360, file);
            ObjDB_BuildSpatial();
            return;
        }

        while (ini.read_header())
        {
            if (ini.is_header("System") || ini.is_header("SystemInfo"))
            {
                while (ini.read_value())
                {
                    if (ini.is_value("space_color"))
                    {
                        spaceColor.r = (byte)FloatToInt(ini.get_value_float(0));
                        spaceColor.g = (byte)FloatToInt(ini.get_value_float(1));
                        spaceColor.b = (byte)FloatToInt(ini.get_value_float(2));
                    }
                    else if (ini.is_value("space_farclip"))
                    {
                        SetCameraFarDistance(ini.get_value_float(0));
                    }
                }
            }
            else if (ini.is_header("Music"))
            {
                while (ini.read_value())
                {
                    if (ini.is_value("space"))
                    {
                        musicSpace = CreateID(ini.get_value_string());
                    }
                    else if (ini.is_value("danger"))
                    {
                        musicDanger = CreateID(ini.get_value_string());
                    }
                    else if (ini.is_value("battle"))
                    {
                        musicBattle = CreateID(ini.get_value_string());
                    }
                    else if (ini.is_value("explore"))
                    {
                        Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: explore music is obsolete in system file %s, valid types are space, danger and battle",
                            "Lancer/space/StarSys.cpp", 402, file);
                    }
                }
            }
            else if (ini.is_header("Archetype"))
            {
                PreloadArchetypes(ini);
            }
            else if (ini.is_header("Ambient"))
            {
                while (ini.read_value())
                {
                    if (ini.is_value("color"))
                    {
                        systemAmbient[0] = (byte)FloatToInt(ini.get_value_float(0));
                        systemAmbient[1] = (byte)FloatToInt(ini.get_value_float(1));
                        systemAmbient[2] = (byte)FloatToInt(ini.get_value_float(2));
                    }
                }
            }
            else if (ini.is_header("Background"))
            {
                starSphere.read(ini);
            }
            else if (ini.is_header("Dust"))
            {
                CacheString dust = new();
                while (ini.read_value())
                {
                    if (ini.is_value("spacedust"))
                    {
                        dust = ini.get_value_string();
                    }
                }
                SpaceDust_SetSystem(dust);
            }
            else if (ini.is_header("LightSource"))
            {
                GameLight light = new GameLight();
                light.read(ini);
                light.release();
            }
            else if (ini.is_header("Object"))
            {
                Solar_Create(ini);
            }
            else if (ini.is_header("TexturePanels"))
            {
                while (ini.read_value())
                {
                    if (ini.is_value("file"))
                    {
                        texturePanels.load(GetFullFilename(ini.get_value_string()), null);
                    }
                }
            }
            else if (ini.is_header("Asteroids"))
            {
                if (!asteroidsLoaded)
                {
                    CmnAsteroid.Load(currentSystem != null ? currentSystem.get_id() : 0);
                    asteroidsLoaded = true;
                }

                string field = "";
                string zone = "";
                while (ini.read_value())
                {
                    if (ini.is_value("file"))
                    {
                        field = Text.Fit(ini.get_value_string() ?? "", 255);
                    }
                    else if (ini.is_value("zone"))
                    {
                        zone = Text.Fit(ini.get_value_string() ?? "", 63);
                    }
                }
                CliAsteroid_CreateField(field, zone);
            }
            else if (ini.is_header("Nebula"))
            {
                INebula? nebula = null;
                string field = "";
                string zone = "";
                while (ini.read_value())
                {
                    if (ini.is_value("file"))
                    {
                        field = Text.Fit(ini.get_value_string() ?? "", 255);
                        if (nebula == null)
                        {
                            nebula = Nebula_Create();
                        }
                    }
                    else if (ini.is_value("zone"))
                    {
                        zone = Text.Fit(ini.get_value_string() ?? "", 63);
                    }
                }
                if (nebula != null)
                {
                    nebula.load(field, zone);
                    if (nebula.get_zone() != null)
                    {
                        nebulae.push_back(nebula);
                    }
                    else
                    {
                        Nebula_Destroy(nebula);
                    }
                }
            }
        }
        ini.close();

        ObjDB_BuildSpatial();
    }

    internal static bool CollisionFilter(CObject? objectA, CObject? objectB)
    {
        if (global::Liberty.Game.Common.Globals.SinglePlayer())
        {
            return true;
        }

        if (CBeam.cast(objectA) != null || CBeam.cast(objectB) != null)
        {
            return true;
        }

        CSimple? simpleA = CSimple.cast(objectA);
        CSimple? simpleB = CSimple.cast(objectB);
        uint ownerA = simpleA != null ? simpleA.ownerPlayer : 0;
        uint ownerB = simpleB != null ? simpleB.ownerPlayer : 0;
        if (ownerA == clientID || ownerB == clientID)
        {
            return Timing_GetTotalTime() > collisionTime;
        }
        return false;
    }

    internal static void ReleaseArchetypes()
    {
        ReleaseList(preloadedArchetypes);

        foreach (ref ID_String sound in sounds)
        {
            Sound_Release(sound);
        }
        sounds.clear();

        foreach (VoiceLine line in voiceLines)
        {
            VoiceProfile? profile = Voice_Find(line.voice);
            if (profile == null)
            {
                Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: Voice %u is invalid\n", "Lancer/space/StarSys.cpp", 563,
                    line.voice);
                continue;
            }

            Archetype_Client.ISound? sound = profile.find_line(line.line);
            if (sound != null)
            {
                sound.Release();
            }
            else
            {
                Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: Voice message %u is invalid for voice %u\n",
                    "Lancer/space/StarSys.cpp", 576, line.line, line.voice);
            }
        }
        voiceLines.clear();
    }

    internal static bool IsHostile(GameObject? @object)
    {
        return NeuroNet_GetAttitude(Space_GetPlayer(), @object) == -1;
    }

    internal static bool HostileOnScanner()
    {
        CShip? ship = CShip.cast(Space_GetPlayer());
        if (ship == null)
        {
            return false;
        }

        CEScanner? scanner = (CEScanner?)ship.equipManager.FindFirst(CEquip.SCANNER_TYPE);
        if (scanner == null)
        {
            return false;
        }

        for (int i = 0; i < scanner.scanList.count; i++)
        {
            IObjRW? @object = scanner.scanList.list[i].get();
            if (@object != null && IsHostile((GameObject?)@object))
            {
                return true;
            }
        }
        return false;
    }
}
