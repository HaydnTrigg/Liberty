using System;
using System.Collections.Generic;
using Liberty.Client.Common;
using Liberty.Client.Screens;
using Liberty.Engine.Cameras;
using Liberty.Files;

namespace Liberty.Client.Flight;

public static class CurrentSystem
{
    public static void DrawBackground(IRenderCamera? camera)
    {
        if (ClientConfig.IsOptionOn(ConfigOption.Background) && ClientConfig.IsOptionOn(ConfigOption.Stars))
        {
            s_starSphere.Draw(camera);
        }
    }

    public static void OnShipDamaged(ClientGameObject ship, DamageList damage)
    {
        if (Space.GetPlayer() is not { } player)
        {
            return;
        }

        ObjectId id = player.GetId();
        ObjectId inflictor = damage.InflictorId;
        bool battle = false;
        if (ship.GetId() == id && IsHostile(ObjectDatabase.FindById(inflictor, ObjectKind.Any)))
        {
            battle = true;
        }
        if (inflictor == id && IsHostile(ship))
        {
            battle = true;
        }
        if (battle)
        {
            s_battleTrigger = true;
        }
    }

    public static void OnPlayerFired(ObjectId ship)
    {
        ClientGameObject? player = Space.GetPlayer();
        if (player == null || ship != player.GetId())
        {
            return;
        }

        if (Ship.Cast(ObjectDatabase.FindById(ship, ObjectKind.Any)) is not { } commonShip)
        {
            return;
        }
        SpaceObject? target = commonShip.GetTarget();
        if (target != null && IsHostile((ClientGameObject?)target))
        {
            s_battleTrigger = true;
        }
    }

    public static void SetMusicOverride(uint spaceMusic, uint dangerMusic, uint battleMusic, uint specialMusic, float fadeTime, bool once)
    {
        s_overrideSpace = spaceMusic;
        s_overrideDanger = dangerMusic;
        s_overrideBattle = battleMusic;
        s_overrideSpecial = specialMusic;
        s_musicFadeTime = fadeTime;
        s_musicLoop = !once;
    }

    public static void ClearMusicOverride()
    {
        s_overrideSpecial = 0;
        s_overrideBattle = 0;
        s_overrideDanger = 0;
        s_overrideSpace = 0;
        s_musicFadeTime = -1.0f;
        s_musicLoop = true;
    }

    public static void PreloadVoiceLine(uint voice, uint line)
    {
        if (VoiceProfile.Find(voice) is not { } profile)
        {
            Log.Warning($"Voice {voice} is invalid");
            return;
        }

        if (profile.FindLine(line) is not { } sound)
        {
            Log.Warning($"Voice message {line} is invalid for voice {voice}");
            return;
        }

        sound.AddRef();
        s_preloadedVoiceLines.Add(new VoiceLine { Voice = voice, Line = line });
    }

    public static bool IsVoiceLinePreloaded(uint voice, uint line)
    {
        foreach (VoiceLine entry in s_preloadedVoiceLines)
        {
            if (entry.Line == line && entry.Voice == voice)
            {
                return true;
            }
        }
        return false;
    }

    public static void SetCollisionDelay(double seconds) => s_collisionDelayEnd = FrameTiming.TotalTime + seconds;

    public static void Load(SystemId system)
    {
        LoadingProgress.Refresh();

        string file = "";
        System = Universe.GetSystem(system);
        if (System == null)
        {
            Log.Error("Player trying to ENTER invalid system");
        }
        else
        {
            Universe.GetFilename(ref file, System.GetFile());
        }

        s_musicSpecial = s_overrideSpecial = 0;
        s_musicBattle = s_overrideBattle = 0;
        s_musicDanger = s_overrideDanger = 0;
        s_musicSpace = s_overrideSpace = 0;
        s_musicLoop = true;
        s_musicFadeTime = -1.0f;

        s_musicCategory = MusicCategory.Space;
        s_currentMusic = 0;
        s_crossfading = false;
        s_crossfadeTime = 0.0f;
        s_battleTrigger = false;
        s_timeSinceScannerCheck = ScannerCheckDue;
        s_hostileOnScanner = false;

        PreloadSolars(file);

        PhysicsSystem.CollisionFilter = CollisionFilter;
        PhysicsSystem.Startup(system);

        LoadingProgress.Refresh();
        LoadFile(file);
        LoadingProgress.Refresh();

        ReleaseList(s_solarArchetypes);

        LoadingProgress.Refresh();

        EquippedObject.Cast(Space.GetPlayer())?.Connect(ObjectDatabase.Instance);

        ReleaseList(s_switchArchetypes);
    }

    public static void Unload(ClientGameObject? keep)
    {
        if (keep != null)
        {
            SwitchArchetypeEnumerator enumerator = new();
            Archetype.EnumerateSimples(enumerator);
            Archetype.EnumerateShips(enumerator);
            Archetype.EnumerateSolars(enumerator);
            Archetype.EnumerateAsteroids(enumerator);
            Archetype.EnumerateDynamicAsteroids(enumerator);
            Archetype.EnumerateEquipment(enumerator);
        }

        List<ClientGameObject> kept = [];
        if (keep != null)
        {
            kept.Add(keep);
            keep.ResetZone();
        }

        LoadingProgress.Refresh();
        AsteroidFields.DestroyAll();
        if (!GameMode.IsSinglePlayer())
        {
            CommonAsteroids.Unload(GetId());
        }

        LoadingProgress.Refresh();
        TradeLane.ReleaseAll();
        ObjectDatabase.RemoveAll(kept);
        GameLight.ClearTree();
        GameLight.RestartLights();
        PhysicsSystem.Shutdown(GetId());

        LoadingProgress.Refresh();
        s_starSphere.Release();

        LoadingProgress.Refresh();
        SpaceDust.Shutdown();

        LoadingProgress.Refresh();
        StarEffects.DestroyAll();

        foreach (Nebulae.Nebula? nebula in s_nebulae)
        {
            Nebulae.Destroy(nebula);
        }
        s_nebulae.Clear();

        PlanetaryRings.DestroyAll();
        s_texturePanels.Unload();
        ReleaseArchetypes();

        LoadingProgress.Refresh();
    }

    public static void Shutdown() => Unload(null);

    public static void Update(float delta)
    {
        IRenderCamera? camera = EngineCamera.Current;
        if (camera != null)
        {
            SpaceDust.Update(System, camera);
        }
        else
        {
            Log.Error("No active camera in CurrentSystem.Update");
        }

        if (ClientConfig.IsOptionOn(ConfigOption.Effects))
        {
            if (ClientConfig.IsOptionOn(ConfigOption.Nebula))
            {
                foreach (Nebulae.Nebula? nebula in s_nebulae)
                {
                    nebula.Update(camera, delta);
                }
            }

            foreach (PlanetaryRings.PlanetRing? ring in PlanetaryRings.Rings)
            {
                ring.Update(camera, delta);
            }
        }

        if (AsteroidFields.GetCount() > 0)
        {
            if (!GameMode.IsSinglePlayer() && ClientConfig.IsOptionOn(ConfigOption.Asteroids))
            {
                CommonAsteroids.Update(ObjectDatabase.Instance, delta);
            }
            AsteroidFields.Update(Require(camera), delta);
        }

        Sound.Source? music = null;
        if (Sound.GetMusic(ref music))
        {
            if (music.IsFinished())
            {
                ClearMusicOverride();
            }
            music.Release();
        }

        uint spaceMusic = s_overrideSpace == 0 ? s_musicSpace : s_overrideSpace;
        uint dangerMusic = s_overrideDanger == 0 ? s_musicDanger : s_overrideDanger;
        uint battleMusic = s_overrideBattle == 0 ? s_musicBattle : s_overrideBattle;
        uint specialMusic = s_overrideSpecial == 0 ? s_musicSpecial : s_overrideSpecial;

        if (s_overrideSpace == 0)
        {
            ClientGameObject? ship = Space.GetPlayer();
            if (System != null && ship != null)
            {
                if (System.FindZoneWithProperties(ship.GetPosition(), ZoneProperties.Music) is { } zone)
                {
                    IdString zoneMusic = zone.GetMusic();
                    if (!zoneMusic.IsEmpty())
                    {
                        spaceMusic = zoneMusic.Id;
                    }
                }
            }
        }

        bool battle = s_musicCategory == MusicCategory.Battle;
        bool triggered = s_battleTrigger;
        s_battleTrigger = false;

        ClientGameObject? player = Space.GetPlayer();
        bool jumping = player != null && ((ClientShip)player).JumpState != JumpState.None;

        if (battle && triggered)
        {
            s_crossfading = true;
            s_crossfadeTime = 0.0f;
        }

        if (s_crossfading)
        {
            s_crossfadeTime += delta;
            if (s_crossfadeTime >= GameConstants.MusicCrossFadeDelay)
            {
                s_crossfading = false;
                s_crossfadeTime = 0.0f;
                s_timeSinceScannerCheck = ScannerCheckDue;
            }
        }

        if (specialMusic != 0)
        {
            s_crossfading = false;
        }

        if (s_crossfading)
        {
            return;
        }

        s_timeSinceScannerCheck += delta;
        if (s_timeSinceScannerCheck >= ScannerCheckInterval)
        {
            s_hostileOnScanner = HostileOnScanner();
            s_timeSinceScannerCheck = 0.0f;
        }

        MusicCategory category;
        if (triggered)
        {
            category = MusicCategory.Battle;
        }
        else if (s_hostileOnScanner)
        {
            category = MusicCategory.Danger;
        }
        else
        {
            category = jumping ? MusicCategory.None : MusicCategory.Space;
        }
        if (specialMusic != 0)
        {
            category = MusicCategory.Special;
        }

        if (category != s_musicCategory)
        {
            s_musicCategory = category;
            s_crossfading = true;
            s_crossfadeTime = 0.0f;
        }

        uint id = 0;
        switch (s_musicCategory)
        {
            case MusicCategory.Space:
                id = spaceMusic;
                break;
            case MusicCategory.Danger:
                id = dangerMusic;
                break;
            case MusicCategory.Battle:
                id = battleMusic;
                break;
            case MusicCategory.Special:
                id = specialMusic;
                break;
            default:
                break;
        }

        if (s_currentMusic != id)
        {
            IdString musicName = new();
            musicName.Id = id;
            Sound.PlayMusic(musicName, s_musicLoop, s_musicFadeTime);
            s_currentMusic = id;
        }
    }

    public static void GetClearColor(in Vector position, byte[] color)
    {
        float immersion = 0.0f;
        Nebulae.Nebula? nebula = FindNebula(position, out immersion, null);
        if (nebula != null && immersion >= 1.0f)
        {
            Vector fog = nebula.GetFlashingFogColor();
            color[0] = (byte)FloatToInt(fog.X * 255.0f);
            color[1] = (byte)FloatToInt(fog.Y * 255.0f);
            color[2] = (byte)FloatToInt(fog.Z * 255.0f);
        }
        else
        {
            color[0] = s_spaceColor.R;
            color[1] = s_spaceColor.G;
            color[2] = s_spaceColor.B;
        }
    }

    public static List<Nebulae.Nebula> GetNebulae() => s_nebulae;

    public static Nebulae.Nebula? FindNebula(in Vector position, out float immersion, Nebulae.Nebula? first)
    {
        if (ClientConfig.IsOptionOn(ConfigOption.Effects) && ClientConfig.IsOptionOn(ConfigOption.Nebula))
        {
            if (first != null)
            {
                float value = first.GetImmersion(position);
                if (value > 0.0f)
                {
                    immersion = value;
                    return first;
                }
            }

            foreach (Nebulae.Nebula? nebula in s_nebulae)
            {
                float value = nebula.GetImmersion(position);
                if (value > 0.0f)
                {
                    immersion = value;
                    return nebula;
                }
            }
        }

        immersion = 0.0f;
        return null;
    }

    public static Rgb GetBackgroundColor() => s_spaceColor;

    public static Rgb GetAmbient()
    {
        int brightness = ClientConfig.GetOption(ConfigOption.Ambient);
        int red = s_systemAmbient[0] + brightness;
        int green = s_systemAmbient[1] + brightness;
        int blue = s_systemAmbient[2] + brightness;
        s_ambient.R = (byte)(red < 255 ? red : 255);
        s_ambient.G = (byte)(green < 255 ? green : 255);
        s_ambient.B = (byte)(blue < 255 ? blue : 255);
        return s_ambient;
    }

    public static void LightObject(in Vector position, float radius, IRenderCamera? camera, Nebulae.Nebula? nebula, float immersion, bool includeEffectLights)
    {
        OpenGl.Disable(GlCapability.Fog);

        if (!ClientConfig.IsOptionOn(ConfigOption.Lighting))
        {
            EngineLight.DisableAll();
            Rgb white = new() { R = 255, G = 255, B = 255 };
            EngineLight.SetAmbient(white);
            return;
        }

        Rgb light = GetAmbient();
        if (nebula != null)
        {
            Rgb? color = nebula.GetAmbient();
            if (color != null)
            {
                s_zoneAmbient.R = (byte)DoubleToInt((color.Value.R - s_ambient.R) * immersion + s_ambient.R + 0.5);
                s_zoneAmbient.G = (byte)DoubleToInt((color.Value.G - s_ambient.G) * immersion + s_ambient.G + 0.5);
                s_zoneAmbient.B = (byte)DoubleToInt((color.Value.B - s_ambient.B) * immersion + s_ambient.B + 0.5);
                light = s_zoneAmbient;
            }
            Vector fog = nebula.FogColor;
            Span<float> fogColor = stackalloc float[3];
            fog.CopyTo(fogColor);
            float fogEnd = nebula.GetFogEnd(position);
            float fogStart = nebula.FogStart;
            OpenGl.SetFog(fogColor, fogStart, fogEnd);
        }

        EngineLight.SetAmbient(light);

        Span<EngineLight?> lights = new EngineLight?[MaxObjectLights];
        int count = GameLight.FindNear(lights, MaxObjectLights, position, radius, includeEffectLights);
        EngineLight.UpdateAll(lights, (uint)count, camera, position);
    }

    public static SystemId GetId() => System != null ? System.GetId() : SystemId.None;

    public enum MusicCategory
    {
        Space,
        Danger,
        Battle,
        Special,
        None,
    }

    internal const float ScannerCheckInterval = 2.0f;
    internal const float ScannerCheckDue = 1000.0f;
    internal const StringId StarSphereNameTextId = (StringId)1403;
    internal const int MaxObjectLights = 128;

    public class VoiceLine
    {
        public uint Voice;
        public uint Line;
    }

    internal static readonly List<Archetype.Root> s_switchArchetypes = [];

    internal static Rgb s_spaceColor = new() { R = 0, G = 0, B = 64 };
    internal static readonly byte[] s_systemAmbient = new byte[3];
    internal static Rgb s_ambient;
    internal static Rgb s_zoneAmbient;

    internal static uint s_musicSpace;
    internal static uint s_musicDanger;
    internal static uint s_musicBattle;
    internal static uint s_musicSpecial;
    internal static uint s_overrideSpace;
    internal static uint s_overrideDanger;
    internal static uint s_overrideBattle;
    internal static uint s_overrideSpecial;
    internal static float s_musicFadeTime;
    internal static bool s_musicLoop;
    internal static MusicCategory s_musicCategory;
    internal static uint s_currentMusic;
    internal static bool s_crossfading;
    internal static float s_crossfadeTime;
    internal static bool s_battleTrigger;
    internal static float s_timeSinceScannerCheck;
    internal static bool s_hostileOnScanner;
    internal static double s_collisionDelayEnd;
    internal static readonly StarSphere s_starSphere = new();
    internal static readonly List<Nebulae.Nebula> s_nebulae = [];
    internal static readonly ShapeMap s_texturePanels = new();
    internal static readonly List<Archetype.Root> s_solarArchetypes = [];
    internal static readonly List<Archetype.Root> s_preloadedArchetypes = [];
    internal static readonly List<IdString> s_preloadedSounds = [];
    internal static readonly List<VoiceLine> s_preloadedVoiceLines = [];

    internal static void SetStarSphereDetail(float value)
    {
        if (value > 0.75f)
        {
            s_starSphere.WantedDetail = 3;
        }
        else if (value > 0.5f)
        {
            s_starSphere.WantedDetail = 2;
        }
        else if (value > 0.001f)
        {
            s_starSphere.WantedDetail = 1;
        }
        else
        {
            s_starSphere.WantedDetail = 0;
        }
    }

    internal static void PreloadArchetype(string? name, Archetype.ClassType type)
    {
        Archetype.Root? archetype = null;

        switch (type)
        {
            case Archetype.ClassType.Root:
                archetype = Archetype.GetSimple(Archetype.GetSimpleId(new IdString(name)));
                break;

            case Archetype.ClassType.Solar:
            {
                ArchetypeId id = Archetype.GetSolarId(new IdString(name));
                if (!id.IsValid)
                {
                    Log.Error($"unknown Solar archetype ({name})");
                    break;
                }
                archetype = Archetype.GetSolar(id);
                break;
            }

            case Archetype.ClassType.Asteroid:
            {
                ArchetypeId id = Archetype.GetAsteroidId(new IdString(name));
                if (!id.IsValid)
                {
                    Log.Error($"unknown Asteroid archetype ({name})");
                    break;
                }
                archetype = Archetype.GetAsteroid(id);
                break;
            }

            default:
                break;
        }

        if (archetype == null)
        {
            return;
        }

        ((ArchetypeClient.Root)archetype.RequiredClientObject).InitMaterials(false);
        archetype.AddReference();
        s_solarArchetypes.Add(archetype);
    }

    internal static void PreloadSolars(string file)
    {
        IniFileReader ini = new();
        if (!ini.Open(file))
        {
            return;
        }
        while (ini.ReadHeader())
        {
            if (!ini.IsHeader("Object"))
            {
                continue;
            }
            while (ini.ReadValue())
            {
                if (ini.IsValue("archetype"))
                {
                    PreloadArchetype(ini.GetValueString(), Archetype.ClassType.Solar);
                }
            }
        }
    }

    internal static void ReleaseList(List<Archetype.Root> archetypes)
    {
        foreach (Archetype.Root archetype in archetypes)
        {
            archetype.Release();
        }
        archetypes.Clear();
    }

    internal static void PreloadArchetypes(IniFileReader ini)
    {
        while (ini.ReadValue())
        {
            string? name = ini.GetValueString();
            if (ini.IsValue("snd"))
            {
                Sound.AddArchetypeReference(new IdString(name));
                s_preloadedSounds.Add(new IdString(name));
                continue;
            }
            if (ini.IsValue("voice"))
            {
                uint voice = NicknameId.Create(ini.GetValueString(0));
                uint line = NicknameId.Create(ini.GetValueString(1));
                CurrentSystem.PreloadVoiceLine(voice, line);
                continue;
            }

            IdString id = new(name);
            Archetype.Root? archetype = null;
            if (ini.IsValue("ship"))
            {
                archetype = Archetype.GetShipByName(id);
            }
            else if (ini.IsValue("equipment"))
            {
                archetype = Archetype.GetEquipmentByName(id);
            }
            else if (ini.IsValue("simple"))
            {
                archetype = Archetype.GetSimpleByName(id);
            }
            else if (ini.IsValue("solar"))
            {
                archetype = Archetype.GetSolarByName(id);
            }
            else if (ini.IsValue("asteroid"))
            {
                archetype = Archetype.GetAsteroidByName(id);
            }
            else
            {
                Log.Warning($"unknown (or old-style) preload archetype\n  ({ini.GetLine()})");
            }

            if (archetype != null)
            {
                archetype.Load();
                archetype.ClientObject?.Load();
                s_preloadedArchetypes.Add(archetype);
            }
            else
            {
                Log.Warning($"Failed to preload archetype\n  {ini.GetLine()}");
            }
        }
    }

    internal static bool CollisionFilter(GameObject? objectA, GameObject? objectB)
    {
        if (GameMode.IsSinglePlayer())
        {
            return true;
        }

        if (Beam.Cast(objectA) != null || Beam.Cast(objectB) != null)
        {
            return true;
        }

        SimpleObject? simpleA = SimpleObject.Cast(objectA);
        SimpleObject? simpleB = SimpleObject.Cast(objectB);
        ClientId ownerA = simpleA != null ? simpleA.OwnerPlayer : ClientId.None;
        ClientId ownerB = simpleB != null ? simpleB.OwnerPlayer : ClientId.None;
        if (ownerA == Player.ClientId || ownerB == Player.ClientId)
        {
            return FrameTiming.TotalTime > s_collisionDelayEnd;
        }
        return false;
    }

    internal static void ReleaseArchetypes()
    {
        ReleaseList(s_preloadedArchetypes);

        foreach (IdString sound in s_preloadedSounds)
        {
            Sound.ReleaseArchetype(sound);
        }
        s_preloadedSounds.Clear();

        foreach (VoiceLine line in s_preloadedVoiceLines)
        {
            if (VoiceProfile.Find(line.Voice) is not { } profile)
            {
                Log.Warning($"Voice {line.Voice} is invalid");
                continue;
            }

            if (profile.FindLine(line.Line) is { } sound)
            {
                sound.Release();
            }
            else
            {
                Log.Warning($"Voice message {line.Line} is invalid for voice {line.Voice}");
            }
        }
        s_preloadedVoiceLines.Clear();
    }

    internal static bool IsHostile(ClientGameObject? @object) => NeuroNet.GetStanding(Space.GetPlayer(), @object) == Standing.Hostile;

    internal static bool HostileOnScanner()
    {
        if (Ship.Cast(Space.GetPlayer()) is not { } ship)
        {
            return false;
        }

        if ((ScannerEquip?)ship.EquipManager.FindFirst(EquipType.Scanner) is not { } scanner)
        {
            return false;
        }

        for (int scanIndex = 0; scanIndex < scanner.ScanList.Count; scanIndex++)
        {
            SpaceObject? @object = scanner.ScanList.Objects[scanIndex].Get();
            if (@object != null && IsHostile((ClientGameObject?)@object))
            {
                return true;
            }
        }
        return false;
    }

    public class SwitchArchetypeEnumerator : Archetype.IArchetypeEnumerator
    {
        public virtual bool Enumerate(Archetype.Root archetype)
        {
            if (archetype.GetReferenceCount() > 0)
            {
                archetype.AddReference();
                s_switchArchetypes.Add(archetype);
            }
            return true;
        }
    }

    public static Universe.StarSystem? System { get; internal set; }

    internal static void LoadFile(string file)
    {
        ObjectDatabase.ReleaseSpatialIndex();
        CameraDistances.ResetFarDistance();

        bool asteroidsLoaded = false;

        IniFileReader ini = new();
        if (!ini.Open(file))
        {
            Log.Warning($"unknown system ({file})");
            ObjectDatabase.BuildSpatialIndex();
            return;
        }

        while (ini.ReadHeader())
        {
            if (ini.IsHeader("System") || ini.IsHeader("SystemInfo"))
            {
                while (ini.ReadValue())
                {
                    if (ini.IsValue("space_color"))
                    {
                        s_spaceColor.R = (byte)FloatToInt(ini.GetValueFloat(0));
                        s_spaceColor.G = (byte)FloatToInt(ini.GetValueFloat(1));
                        s_spaceColor.B = (byte)FloatToInt(ini.GetValueFloat(2));
                    }
                    else if (ini.IsValue("space_farclip"))
                    {
                        CameraDistances.SetFarDistance(ini.GetValueFloat(0));
                    }
                }
            }
            else if (ini.IsHeader("Music"))
            {
                while (ini.ReadValue())
                {
                    if (ini.IsValue("space"))
                    {
                        s_musicSpace = NicknameId.Create(ini.GetValueString());
                    }
                    else if (ini.IsValue("danger"))
                    {
                        s_musicDanger = NicknameId.Create(ini.GetValueString());
                    }
                    else if (ini.IsValue("battle"))
                    {
                        s_musicBattle = NicknameId.Create(ini.GetValueString());
                    }
                    else if (ini.IsValue("explore"))
                    {
                        Log.Warning($"explore music is obsolete in system file {file}, valid types are space, danger and battle");
                    }
                }
            }
            else if (ini.IsHeader("Archetype"))
            {
                PreloadArchetypes(ini);
            }
            else if (ini.IsHeader("Ambient"))
            {
                while (ini.ReadValue())
                {
                    if (ini.IsValue("color"))
                    {
                        s_systemAmbient[0] = (byte)FloatToInt(ini.GetValueFloat(0));
                        s_systemAmbient[1] = (byte)FloatToInt(ini.GetValueFloat(1));
                        s_systemAmbient[2] = (byte)FloatToInt(ini.GetValueFloat(2));
                    }
                }
            }
            else if (ini.IsHeader("Background"))
            {
                s_starSphere.Read(ini);
            }
            else if (ini.IsHeader("Dust"))
            {
                CacheString dust = new();
                while (ini.ReadValue())
                {
                    if (ini.IsValue("spacedust"))
                    {
                        dust = ini.GetValueString();
                    }
                }
                SpaceDust.SetSystem(dust);
            }
            else if (ini.IsHeader("LightSource"))
            {
                GameLight light = new GameLight();
                light.Read(ini);
                light.Release();
            }
            else if (ini.IsHeader("Object"))
            {
                ClientSolar.Create(ini);
            }
            else if (ini.IsHeader("TexturePanels"))
            {
                while (ini.ReadValue())
                {
                    if (ini.IsValue("file"))
                    {
                        s_texturePanels.Load(DataFolder.FullPath(ini.GetValueString()));
                    }
                }
            }
            else if (ini.IsHeader("Asteroids"))
            {
                if (!asteroidsLoaded)
                {
                    CommonAsteroids.Load(System != null ? System.GetId() : SystemId.None);
                    asteroidsLoaded = true;
                }

                string fieldName = "";
                string zone = "";
                while (ini.ReadValue())
                {
                    if (ini.IsValue("file"))
                    {
                        fieldName = ini.GetValueString() ?? "";
                    }
                    else if (ini.IsValue("zone"))
                    {
                        zone = ini.GetValueString() ?? "";
                    }
                }
                AsteroidFields.Create(fieldName, zone);
            }
            else if (ini.IsHeader("Nebula"))
            {
                Nebulae.Nebula? nebula = null;
                string fieldName = "";
                string zone = "";
                while (ini.ReadValue())
                {
                    if (ini.IsValue("file"))
                    {
                        fieldName = ini.GetValueString() ?? "";
                        if (nebula == null)
                        {
                            nebula = Nebulae.Create();
                        }
                    }
                    else if (ini.IsValue("zone"))
                    {
                        zone = ini.GetValueString() ?? "";
                    }
                }
                if (nebula != null)
                {
                    nebula.Load(fieldName, zone);
                    if (nebula.Zone != null)
                    {
                        s_nebulae.Add(nebula);
                    }
                    else
                    {
                        Nebulae.Destroy(nebula);
                    }
                }
            }
        }
        ini.Close();

        ObjectDatabase.BuildSpatialIndex();
    }
}
