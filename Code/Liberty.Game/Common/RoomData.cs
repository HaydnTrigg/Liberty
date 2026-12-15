using System;

namespace Liberty.Game.Common;

public class RoomData
{
    public const int MaxAnimationScripts = 32;

    public RoomCameraInfo GetCameraInfo()
    {
        return Camera;
    }

    public BaseId BaseId;

    public RoomId RoomId;

    public bool Loaded;
    public string? Nickname;
    public string? IniFile;

    public string?[] AnimationScripts = new string?[MaxAnimationScripts];

    public bool[] AnimationLoops = new bool[MaxAnimationScripts];

    public int AnimationScriptCount;
    public string? GoodscartScript;

    public uint GoodscartPriority;

    public IdString Music = new();
    public IdString AmbientSound = new();
    public bool MusicLooped;
    public bool AmbientSoundLooped;

    public Vector AmbientColor;

    public bool HasShadowSource;

    public bool HasGlareSource;

    public bool GlareSourceDirectional;
    public Vector GlareSourcePosition;
    public Vector GlareSourceDirection;
    public OwnerVector<RoomCameraInfo> Cameras = new();
    public OwnerVector<RoomLightInfo> Lights = new();
    public OwnerVector<RoomPropInfo> Props = new();
    public OwnerVector<SetpointInfo> Setpoints = new();

    public OwnerVector<CharacterPlacementInfo> Placements = new();

    public OwnerVector<ShipPlacementInfo> ShipPlacements = new();
    public OwnerVector<RoomButtonInfo> Hotspots = new();
    public OwnerVector<FlashLightSetInfo> FlashlightSets = new();
    public OwnerVector<AmbientScriptInfo> AmbientScripts = new();

    public string? CameraName;

    public RoomCameraInfo Camera = new();

    public RoomData()
    {
        Clear();
    }

    protected virtual void Destruct()
    {
        Destroy();
    }

    public void Delete() => Destruct();

    public void Clear()
    {
        BaseId = BaseId.None;
        RoomId = RoomId.None;
        Nickname = null;
        IniFile = null;
        Loaded = false;
        for (int scriptIndex = 0; scriptIndex < MaxAnimationScripts; scriptIndex++)
        {
            AnimationScripts[scriptIndex] = null;
            AnimationLoops[scriptIndex] = false;
        }
        AnimationScriptCount = 0;
        GoodscartScript = null;
        GoodscartPriority = 0;
        Music.Clear();
        MusicLooped = true;
        AmbientSound.Clear();
        AmbientColor = new Vector(1.0f, 1.0f, 1.0f);
        GlareSourcePosition = new Vector(0.0f, 0.0f, 0.0f);
        GlareSourceDirection = new Vector(0.0f, 1.0f, 0.0f);
        AmbientSoundLooped = true;
        HasShadowSource = false;
        HasGlareSource = false;
        GlareSourceDirectional = true;
        CameraName = null;
        Camera.Clear();
        Cameras.Clear();
        Lights.Clear();
        Props.Clear();
        Setpoints.Clear();
        Placements.Clear();
        ShipPlacements.Clear();
        Hotspots.Clear();
        FlashlightSets.Clear();
        AmbientScripts.Clear();
    }

    public void Destroy()
    {
        HeapStrings.Free(ref Nickname);
        HeapStrings.Free(ref IniFile);
        for (int scriptIndex = 0; scriptIndex < AnimationScriptCount; scriptIndex++)
        {
            HeapStrings.Free(ref AnimationScripts[scriptIndex]);
        }
        HeapStrings.Free(ref GoodscartScript);
        Music.Clear();
        AmbientSound.Clear();
        HeapStrings.Free(ref CameraName);
        Camera.Clear();
        Cameras.Destroy();
        Lights.Destroy();
        Props.Destroy();
        Setpoints.Destroy();
        Placements.Destroy();
        ShipPlacements.Destroy();
        Hotspots.Destroy();
        FlashlightSets.Destroy();
        AmbientScripts.Destroy();
        Clear();
    }

    public void Initialize(BaseId baseId, RoomId roomId, string? nickname, string? iniFile)
    {
        BaseId = baseId;
        RoomId = roomId;
        HeapStrings.Copy(ref Nickname, nickname);
        HeapStrings.Copy(ref IniFile, iniFile);
        Loaded = false;
    }

    public void Load()
    {
        if (!Loaded)
        {
            ReadFromIni(IniFile);
        }
        Loaded = true;
    }

    public void Fixup(int instance)
    {
        SetupCamera();

        HardpointSummary summary = new HardpointSummary();
        if (instance != -1)
        {
            summary.AnalyzeInstance(instance);
        }
        FixupFlashLightList(summary);
        summary.Destroy();
        summary.Delete();
    }

    public void Unfixup()
    {
        UnsetupCamera();
        UnfixupFlashLightList();
    }

    private void ReadSetScript(string? script)
    {
        var engine = ThornScripts.Load(script);
        if (engine == null)
        {
            return;
        }
        global::Liberty.Engine.Thorn.ThornPlayer player = (global::Liberty.Engine.Thorn.ThornPlayer)engine;

        int count = player.EntityCount;
        for (int entityIndex = 0; entityIndex < count; entityIndex++)
        {
            global::Liberty.Engine.Thorn.ThornEntity entity = ThornScripts.RequireEntity(player, entityIndex);
            Csys csys = new Csys();
            csys.Initialize(entity.Position, entity.Orientation);
            string? name = entity.Label;

            switch (entity.EntityType)
            {
                case global::Liberty.Engine.Thorn.ThornEntityType.Compound:
                    {
                        bool fog = ThornScripts.GetUserString(engine, entityIndex, "nofog") == null;
                        bool hardpoint = ThornScripts.GetUserString(engine, entityIndex, "hardpoint") != null;
                        string? categoryName = ThornScripts.GetUserString(engine, entityIndex, "category");
                        if (categoryName == null)
                        {
                            GameLog.Error($"Entity {name} in hardpoint script {script} does not have a category.\nIt might be incorrectly marked as a reference.");
                            break;
                        }

                        PetalCategory category = PetalInterfaceDatabase.GetCategory(categoryName);
                        string? loadout = ThornScripts.GetUserString(engine, entityIndex, "loadout");
                        if (loadout == null)
                        {
                            loadout = "";
                        }
                        uint priority = 0;
                        string? priorityName = ThornScripts.GetUserString(engine, entityIndex, "priority");
                        if (priorityName != null)
                        {
                            priority = NicknameId.Create(priorityName);
                        }
                        bool runningLights = ThornScripts.GetUserString(engine, entityIndex, "running_lights") != null;
                        AddSetScriptProp(entity.TemplateName, name, category, csys, entity.LitAmbient,
                            entity.LitDynamic, fog, hardpoint || category == PetalCategory.Room, entity.LightGroup, entity.SortGroup,
                            ThornScripts.GetRenderType(entity), loadout, priority, runningLights);
                    }
                    break;

                case global::Liberty.Engine.Thorn.ThornEntityType.Camera:
                    {
                        global::Liberty.Engine.Thorn.ThornCameraProperties properties = ((global::Liberty.Engine.Thorn.ThornCameraEntity)entity).Properties;
                        AddSetScriptCamera(csys, name, in properties);
                        AddSetScriptSetpoint(csys, ThornScripts.RequireLabel(entity));
                    }
                    break;

                case global::Liberty.Engine.Thorn.ThornEntityType.Light:
                    {
                        global::Liberty.Engine.Thorn.ThornLightProperties properties = ((global::Liberty.Engine.Thorn.ThornLightEntity)entity).Properties;
                        if (string.Equals(entity.Label, "LtShadowSource", StringComparison.OrdinalIgnoreCase))
                        {
                            HasShadowSource = true;
                        }
                        else if (string.Equals(entity.Label, "LtGlareSource", StringComparison.OrdinalIgnoreCase))
                        {
                            HasGlareSource = true;
                            if (properties.D3DLight.Type == global::Liberty.Platform.LightType.Directional)
                            {
                                Vector direction = csys.Orientation * properties.Direction;
                                float scale = 1.0f / (float)global::System.Math.Sqrt(direction.X * direction.X +
                                    (direction.Y * direction.Y + direction.Z * direction.Z));
                                direction.X *= scale;
                                direction.Y *= scale;
                                direction.Z *= scale;
                                GlareSourceDirectional = true;
                                GlareSourceDirection = direction;
                            }
                            else
                            {
                                GlareSourceDirectional = false;
                                GlareSourcePosition = csys.Position;
                            }
                        }
                        else if (properties.IsOn)
                        {
                            AddSetScriptLight(csys, in properties, entity.LightGroup);
                        }
                    }
                    break;

                case global::Liberty.Engine.Thorn.ThornEntityType.Marker:
                    AddSetScriptSetpoint(csys, ThornScripts.RequireLabel(entity));
                    break;

                case global::Liberty.Engine.Thorn.ThornEntityType.Scene:
                    {
                        global::Liberty.Engine.Thorn.LightRgb ambient = ((global::Liberty.Engine.Thorn.ThornSceneEntity)entity).Properties.Ambient;
                        AmbientColor.X = (float)(ambient.R * (1.0 / 255.0));
                        AmbientColor.Y = (float)(ambient.G * (1.0 / 255.0));
                        AmbientColor.Z = (float)(ambient.B * (1.0 / 255.0));
                    }
                    break;

                default:
                    break;
            }
        }
        ThornScripts.Destroy(ref engine);

        for (int setpointIndex = 0; setpointIndex < Setpoints.Count(); setpointIndex++)
        {
            SetpointInfo? setpoint = Setpoints[setpointIndex];
            if (setpoint.Properties.Valid)
            {
                CharacterPlacementInfo? place = Placements.Add();
                HeapStrings.Copy(ref place.Name, setpoint.Name);
                place.Csys.CopyFrom(setpoint.Csys);
                place.Occupancy = setpoint.Properties.Occupancy;
                place.Posture = setpoint.Properties.Posture;
            }
        }
    }

    private void ReadAmbientScript(IniFileReader ini)
    {
        string[] values = new string[4];
        int count = 0;
        for (; count < 4 && !ini.IsValueEmpty((uint)count); count++)
        {
            values[count] = ini.GetValueString((uint)count);
        }

        int first = count >= 1 && string.Equals(values[0], "all", StringComparison.OrdinalIgnoreCase) ? 1 : 0;
        count -= first;
        if (count != 2 && count != 3)
        {
            GameLog.Error($"Invalid scene = specification in [Room] block in file {ini.GetFileName()}\nExpecting: scene = ambient|traffic|once, script.thn, [priority]");
            return;
        }

        string kind = values[first];
        string script = values[first + 1];
        string? priorityName = count == 3 ? values[first + 2] : null;

        AmbientScriptType type;
        if (string.Equals(kind, "ambient", StringComparison.OrdinalIgnoreCase))
        {
            type = AmbientScriptType.Ambient;
        }
        else if (string.Equals(kind, "traffic", StringComparison.OrdinalIgnoreCase))
        {
            type = AmbientScriptType.Traffic;
            GameLog.Warning($"traffic ambient is obsolete in room .ini {ini.GetFileName()}");
        }
        else if (string.Equals(kind, "once", StringComparison.OrdinalIgnoreCase))
        {
            type = AmbientScriptType.OneShot;
        }
        else
        {
            GameLog.Error($"Invalid scene = specification in [Room] block in file {ini.GetFileName()}\nExpecting: scene = ambient|traffic|once, script.thn");
            return;
        }

        uint priority = 0;
        if (priorityName != null)
        {
            priority = NicknameId.Create(priorityName);
        }

        AmbientScriptInfo? ambient = AmbientScripts.Add();
        ambient.Type = type;
        HeapStrings.Copy(ref ambient.Name, script);
        ambient.Priority = priority;
    }

    private void ReadRoomInfoBlock(IniFileReader ini)
    {
        while (ini.ReadValue())
        {
            if (ini.IsValue("set_script"))
            {
                ReadSetScript(ini.GetValueString());
            }
            else if (ini.IsValue("mesh"))
            {
                GameLog.Warning($"mesh is obsolete in {ini.GetFileName()}, use the setscript to specify the room mesh");
            }
            else if (ini.IsValue("animation") || ini.IsValue("animation_oneshot"))
            {
                if (AnimationScriptCount < MaxAnimationScripts)
                {
                    HeapStrings.Copy(ref AnimationScripts[AnimationScriptCount], ini.GetValueString());
                    AnimationLoops[AnimationScriptCount] = ini.IsValue("animation");
                    AnimationScriptCount++;
                }
                else
                {
                    GameLog.Warning($"more than 32 animations in {ini.GetFileName()}");
                }
            }
            else if (ini.IsValue("background_script"))
            {
                GameLog.Warning($"background_script is obsolete in {ini.GetFileName()}, use scene");
            }
            else if (ini.IsValue("background_script_oneshot"))
            {
                GameLog.Warning($"background_script_oneshot is obsolete in {ini.GetFileName()}, use scene");
            }
            else if (ini.IsValue("mission_vendor_type"))
            {
                GameLog.Warning($"mission_vendor_type is obsolete in {ini.GetFileName()}");
            }
            else if (ini.IsValue("goodscart_script"))
            {
                HeapStrings.Copy(ref GoodscartScript, ini.GetValueString());
                GoodscartPriority = 0;
                if (!ini.IsValueEmpty(1))
                {
                    string? priorityName = ini.GetValueString(1);
                    GoodscartPriority = NicknameId.Create(priorityName);
                }
            }
            else if (ini.IsValue("goodscart_script_fighter"))
            {
                GameLog.Warning($"goodscart_script_fighter is obsolete in {ini.GetFileName()}, use goodscart_script");
            }
            else if (ini.IsValue("goodscart_script_elite"))
            {
                GameLog.Warning($"goodscart_script_elite is obsolete in {ini.GetFileName()}, use goodscart_script");
            }
            else if (ini.IsValue("goodscart_script_freighter"))
            {
                GameLog.Warning($"goodscart_script_freighter is obsolete in {ini.GetFileName()}, use goodscart_script");
            }
            else if (ini.IsValue("news_material"))
            {
                GameLog.Error($"news_material is obsolete in {ini.GetFileName()}");
            }
            else if (ini.IsValue("is_outside"))
            {
                GameLog.Warning($"is_outside is obsolete in {ini.GetFileName()}");
            }
            else if (ini.IsValue("scene"))
            {
                ReadAmbientScript(ini);
            }
        }
    }

    private void ReadSoundBlock(IniFileReader ini)
    {
        while (ini.ReadValue())
        {
            if (ini.IsValue("music"))
            {
                Music.CopyFrom(ini.GetValueString(0));
                MusicLooped = ini.IsValueEmpty(1) || !string.Equals(ini.GetValueString(1), "oneshot", StringComparison.OrdinalIgnoreCase);
            }
            else if (ini.IsValue("ambient"))
            {
                AmbientSound.CopyFrom(ini.GetValueString(0));
                AmbientSoundLooped = ini.IsValueEmpty(1) || !string.Equals(ini.GetValueString(1), "oneshot", StringComparison.OrdinalIgnoreCase);
            }
        }
    }

    private void AddSetScriptLight(Csys csys, in global::Liberty.Engine.Thorn.ThornLightProperties properties, byte lightGroup)
    {
        RoomLightInfo? light = Lights.Add();
        light.Csys.CopyFrom(csys);
        light.Direction = properties.Direction;
        light.D3dLight = properties.D3DLight;
        light.LightGroup = lightGroup;
    }

    private void AddSetScriptProp(string? templateName, string? name, PetalCategory category, Csys csys, bool litAmbient, bool litDynamic, bool fog, bool hardpoint, byte lightGroup, sbyte sortGroup, ThornRenderType renderType, string? loadout, uint priority, bool runningLights)
    {
        RoomPropInfo? prop = Props.Add();
        HeapStrings.Copy(ref prop.TemplateName, templateName);
        HeapStrings.Copy(ref prop.Name, name);
        prop.Category = category;
        prop.Csys.CopyFrom(csys);
        prop.LitAmbient = litAmbient;
        prop.LitDynamic = litDynamic;
        prop.Fog = fog;
        prop.Hardpoint = hardpoint;
        prop.LightGroup = lightGroup;
        prop.SortGroup = sortGroup;
        prop.RenderType = renderType;
        HeapStrings.Copy(ref prop.Loadout, loadout);
        prop.Priority = priority;
        prop.RunningLights = runningLights;
    }

    private void AddSetScriptCamera(Csys csys, string? name, in global::Liberty.Engine.Thorn.ThornCameraProperties properties)
    {
        RoomCameraInfo? camera = Cameras.Add();
        camera.Name = name != null ? name : "";
        camera.Csys.CopyFrom(csys);
        camera.Fov = properties.HorizontalFov;
        camera.NearPlane = properties.NearPlane;
        camera.FarPlane = properties.FarPlane;
    }

    private void AddSetScriptSetpoint(Csys csys, string name)
    {
        SetpointInfo? setpoint = Setpoints.Add();
        HeapStrings.Copy(ref setpoint.Name, name);
        setpoint.Csys.CopyFrom(csys);
        setpoint.Properties.ExtractFromName(name);
    }

    private void ReadCameraBlock(IniFileReader ini)
    {
        while (ini.ReadValue())
        {
            if (ini.IsValue("name"))
            {
                HeapStrings.Copy(ref CameraName, ini.GetValueString());
            }
            else if (ini.IsValue("index"))
            {
                GameLog.Warning($"index is obsolete in {ini.GetFileName()}, use a camera name");
            }
            else if (ini.IsValue("near_plane"))
            {
                GameLog.Warning($"near_plane is obsolete in {ini.GetFileName()}, use a camera name");
            }
            else if (ini.IsValue("far_plane"))
            {
                GameLog.Warning($"far_plane is obsolete in {ini.GetFileName()}, use a camera name");
            }
        }
    }

    private void SetupCamera()
    {
        Camera.Clear();
        if (CameraName == null)
        {
            return;
        }

        if (string.Equals(CameraName, "debug_detailtest", StringComparison.OrdinalIgnoreCase))
        {
            Camera.Csys.Position = new Vector(-1.002f, 1.418f, 2.807f);
            Camera.Csys.Orientation = default;
            Camera.Csys.Orientation.SetI(new Vector(0.985f, -0.0013f, -0.1724f));
            Camera.Csys.Orientation.SetJ(new Vector(-0.0308f, 0.9826f, -0.1828f));
            Camera.Csys.Orientation.SetK(new Vector(0.1696f, 0.1853f, 0.9679f));
        }
        else if (string.Equals(CameraName, "debug_straight_up", StringComparison.OrdinalIgnoreCase))
        {
            Camera.Csys.Position = new Vector(0.0f, 0.0f, 0.0f);
            Camera.Csys.Orientation = default;
            Camera.Csys.Orientation.SetI(new Vector(1.0f, 0.0f, 0.0f));
            Camera.Csys.Orientation.SetJ(new Vector(0.0f, 0.0f, 1.0f));
            Camera.Csys.Orientation.SetK(new Vector(0.0f, -1.0f, 0.0f));
        }
        else if (string.Equals(CameraName, "debug_anim", StringComparison.OrdinalIgnoreCase))
        {
            Camera.Csys.Position = new Vector(-2.816f, 1.19f, 4.999f);
            Camera.Csys.Orientation = default;
            Camera.Csys.Orientation.SetI(new Vector(0.040315f, -0.10296f, -0.99387f));
            Camera.Csys.Orientation.SetJ(new Vector(-0.17504f, 0.97857f, -0.10848f));
            Camera.Csys.Orientation.SetK(new Vector(0.98374f, 0.17834f, 0.021429f));
        }
        else
        {
            for (int cameraIndex = 0; cameraIndex < Cameras.Count(); cameraIndex++)
            {
                if (string.Equals(CameraName, Cameras[cameraIndex].Name, StringComparison.OrdinalIgnoreCase))
                {
                    Camera.CopyFrom(Cameras[cameraIndex]);
                    break;
                }
            }
        }
    }

    private void UnsetupCamera()
    {
        Camera.Clear();
    }

    public RoomCameraInfo? FindCamera(string? name, string? script)
    {
        RoomCameraInfo? found = null;
        for (int cameraIndex = 0; cameraIndex < Cameras.Count(); cameraIndex++)
        {
            if (string.Equals(name, Cameras[cameraIndex].Name, StringComparison.OrdinalIgnoreCase))
            {
                found = Cameras[cameraIndex];
            }
        }
        if (found == null)
        {
            GameLog.Warning($"script {script} calls for camera {name} which does not exist in room .ini = {IniFile}");
        }
        return found;
    }

    public RoomCameraInfo? FindCameraGeneric(string name, string? script)
    {
        string generic = "";
        MakeSetpointNameGeneric(name, ref generic);

        RoomCameraInfo? found = null;
        for (int cameraIndex = 0; cameraIndex < Cameras.Count(); cameraIndex++)
        {
            string cameraGeneric = "";
            MakeSetpointNameGeneric(Cameras[cameraIndex].Name, ref cameraGeneric);
            if (string.Equals(generic, cameraGeneric, StringComparison.OrdinalIgnoreCase))
            {
                found = Cameras[cameraIndex];
            }
        }
        if (found == null)
        {
            GameLog.Error($"script {script} calls for a camera name matching */{generic}/*, but none exist in room .ini = {IniFile}");
        }
        return found;
    }

    public SetpointInfo? FindSetpoint(string? name, string? script)
    {
        SetpointInfo? found = null;
        for (int setpointIndex = 0; setpointIndex < Setpoints.Count(); setpointIndex++)
        {
            if (string.Equals(name, Setpoints[setpointIndex].Name, StringComparison.OrdinalIgnoreCase))
            {
                found = Setpoints[setpointIndex];
            }
        }
        if (found == null)
        {
            GameLog.Error($"script {script} calls for setpoint {name} which does not exist in room .ini = {IniFile}");
        }
        return found;
    }

    public SetpointInfo? FindSetpointGeneric(string name, string? script)
    {
        string generic = "";
        MakeSetpointNameGeneric(name, ref generic);

        SetpointInfo? found = null;
        for (int setpointIndex = 0; setpointIndex < Setpoints.Count(); setpointIndex++)
        {
            string setpointGeneric = "";
            MakeSetpointNameGeneric(Setpoints[setpointIndex].Name ?? throw new InvalidOperationException("The setpoint has no name."), ref setpointGeneric);
            if (string.Equals(generic, setpointGeneric, StringComparison.OrdinalIgnoreCase))
            {
                found = Setpoints[setpointIndex];
            }
        }
        if (found == null)
        {
            GameLog.Error($"script {script} calls for setpoint {name} which does not exist in room .ini = {IniFile}");
        }
        return found;
    }

    private CharacterPlacementInfo? FindCharacterPlacement(string? name)
    {
        CharacterPlacementInfo? found = null;
        for (int placementIndex = 0; placementIndex < Placements.Count(); placementIndex++)
        {
            if (string.Equals(name, Placements[placementIndex].Name, StringComparison.OrdinalIgnoreCase))
            {
                found = Placements[placementIndex];
            }
        }
        return found;
    }

    private void ApplySetpoint(string? name, ref string? setpointName, Csys csys, string? script)
    {
        SetpointInfo? setpoint = FindSetpoint(name, script);
        if (setpoint == null)
        {
            return;
        }
        if (setpointName == null)
        {
            HeapStrings.Copy(ref setpointName, setpoint.Name);
        }
        csys.CopyFrom(setpoint.Csys);
    }

    private static void MakeSetpointNameGeneric(string name, ref string generic)
    {
        int first = name.IndexOf('/');
        if (first != -1)
        {
            generic = name.Substring(first + 1);
            int last = generic.LastIndexOf('/');
            if (last != -1)
            {
                generic = generic.Substring(0, last);
                return;
            }
        }
        generic = "";
    }

    private void ReadCharacterPlacementBlock(IniFileReader ini)
    {
        string? name = null;
        string? startScript = null;
        while (ini.ReadValue())
        {
            if (ini.IsValue("name"))
            {
                HeapStrings.Copy(ref name, ini.GetValueString());
            }
            else if (ini.IsValue("start_script"))
            {
                HeapStrings.Copy(ref startScript, ini.GetValueString());
            }
            else if (ini.IsValue("zoom_in"))
            {
                GameLog.Error($"zoom_in in file {ini.GetFileName()} is obsolete");
            }
            else if (ini.IsValue("zoom_out"))
            {
                GameLog.Error($"zoom_out in file {ini.GetFileName()} is obsolete");
            }
        }

        if (name == null)
        {
            GameLog.Error($"[CharacterPlacement] in file {ini.GetFileName()} did not supply name");
            HeapStrings.Free(ref startScript);
            return;
        }

        CharacterPlacementInfo? place = FindCharacterPlacement(name);
        if (place != null)
        {
            HeapStrings.Copy(ref place.StartScript, startScript);
        }
        else
        {
            GameLog.Error($"[CharacterPlacement] in file {ini.GetFileName()} refers to setpoint {name} which does not exist");
        }
        HeapStrings.Free(ref name);
        HeapStrings.Free(ref startScript);
    }

    private void ReadPlayerShipPlacementBlock(IniFileReader ini)
    {
        ShipPlacementInfo? place = ShipPlacements.Add();
        place.Player = true;
        place.ForSale = false;
        while (ini.ReadValue())
        {
            if (ini.IsValue("name"))
            {
                ApplySetpoint(ini.GetValueString(), ref place.SetpointName, place.Csys, ini.GetFileName());
            }
            else if (ini.IsValue("landing_script"))
            {
                HeapStrings.Copy(ref place.LandingScript, ini.GetValueString());
            }
            else if (ini.IsValue("launching_script"))
            {
                HeapStrings.Copy(ref place.LaunchingScript, ini.GetValueString());
            }
        }
    }

    private void ReadForSaleShipPlacementBlock(IniFileReader ini)
    {
        ShipPlacementInfo? place = ShipPlacements.Add();
        place.Player = false;
        place.ForSale = true;
        while (ini.ReadValue())
        {
            if (ini.IsValue("name"))
            {
                ApplySetpoint(ini.GetValueString(), ref place.SetpointName, place.Csys, ini.GetFileName());
            }
        }
    }

    private static readonly Archetype.NameValue<HotspotBehavior>[] s_hotspotBehaviors =
    [
        new() { Name = "ExitDoor", Value = HotspotBehavior.ExitDoor },
        new() { Name = "NewsVendor", Value = HotspotBehavior.NewsVendor },
        new() { Name = "MissionVendor", Value = HotspotBehavior.MissionVendor },
        new() { Name = "Launch", Value = HotspotBehavior.Launch },
        new() { Name = "StartDealer", Value = HotspotBehavior.StartDealer },
        new() { Name = "StartShipDealer", Value = HotspotBehavior.StartShipDealer },
        new() { Name = "FrontDesk", Value = HotspotBehavior.FrontDesk },
        new() { Name = "StartEquipDealer", Value = HotspotBehavior.StartEquipDealer },
        new() { Name = "MoveRight", Value = HotspotBehavior.MoveRight },
        new() { Name = "MoveLeft", Value = HotspotBehavior.MoveLeft },
        new() { Name = "VirtualRoom", Value = HotspotBehavior.VirtualRoom },
        new() { Name = "Repair", Value = HotspotBehavior.Repair },
    ];

    private void ReadHotspotBlock(IniFileReader ini)
    {
        RoomButtonInfo? hotspot = Hotspots.Add();
        while (ini.ReadValue())
        {
            if (ini.IsValue("name"))
            {
                HeapStrings.Copy(ref hotspot.Name, ini.GetValueString());
            }
            else if (ini.IsValue("behavior"))
            {
                hotspot.Behavior = TextConversions.SelectOption(ini.GetValueString(), s_hotspotBehaviors, HotspotBehavior.None);
            }
            else if (ini.IsValue("zoom_in"))
            {
                GameLog.Error($"zoom_in is obsolete in ini file {ini.GetName()}");
            }
            else if (ini.IsValue("zoom_out"))
            {
                GameLog.Error($"zoom_out is obsolete in ini file {ini.GetName()}");
            }
            else if (ini.IsValue("room_switch"))
            {
                HeapStrings.Copy(ref hotspot.RoomSwitch, ini.GetValueString());
            }
            else if (ini.IsValue("virtual_room"))
            {
                HeapStrings.Copy(ref hotspot.VirtualRoom, ini.GetValueString());
            }
            else if (ini.IsValue("set_virtual_room"))
            {
                HeapStrings.Copy(ref hotspot.SetVirtualRoom, ini.GetValueString());
            }
            else if (ini.IsValue("state_read"))
            {
                hotspot.StateRead |= (uint)FloatToInt(ini.GetValueFloat(0));
            }
            else if (ini.IsValue("state_transition"))
            {
                for (int transitionIndex = 0; transitionIndex < hotspot.StateTransitions.Length; transitionIndex++)
                {
                    ref string? transition = ref hotspot.StateTransitions[transitionIndex];
                    if (transition == null)
                    {
                        HeapStrings.Copy(ref transition, ini.GetValueString());
                        break;
                    }
                }
            }
        }
    }

    private void ReadFlashLightSetBlock(IniFileReader ini)
    {
        FlashLightSetInfo? set = FlashlightSets.Add();
        set.Kind = FlashLightSetInfo.AtPoints;
        while (ini.ReadValue())
        {
            if (ini.IsValue("color"))
            {
                set.Color = ini.GetVector();
            }
            else if (ini.IsValue("icolor"))
            {
                set.Color = ini.GetVector() / 255.0f;
            }
            else if (ini.IsValue("scale"))
            {
                set.Scale = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("gap"))
            {
                set.Gap = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("blink"))
            {
                set.Blink = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("endpause"))
            {
                set.EndPause = ini.GetValueFloat(0);
            }
            else if ((ini.IsValue("hardpoint") || ini.IsValue("setpoint")) && set.PointCount == FlashLightSetInfo.MaxPoints)
            {
                GameLog.Warning($"more than 64 points in a [FlashlightSet] in {ini.GetFileName()}");
            }
            else if (ini.IsValue("hardpoint"))
            {
                HeapStrings.Copy(ref set.Hardpoints[set.PointCount], ini.GetValueString());
                set.PointCount++;
            }
            else if (ini.IsValue("setpoint"))
            {
                HeapStrings.Copy(ref set.Setpoints[set.PointCount], ini.GetValueString());
                set.PointCount++;
            }
        }
    }

    private void ReadFlashLightLineBlock(IniFileReader ini)
    {
        FlashLightSetInfo? set = FlashlightSets.Add();
        set.Kind = FlashLightSetInfo.AlongLine;
        while (ini.ReadValue())
        {
            if (ini.IsValue("color"))
            {
                set.Color = ini.GetVector();
            }
            else if (ini.IsValue("icolor"))
            {
                set.Color = ini.GetVector() / 255.0f;
            }
            else if (ini.IsValue("scale"))
            {
                set.Scale = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("gap"))
            {
                set.Gap = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("blink"))
            {
                set.Blink = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("endpause"))
            {
                set.EndPause = ini.GetValueFloat(0);
            }
            else if ((ini.IsValue("hardpoint") || ini.IsValue("setpoint")) && set.PointCount == FlashLightSetInfo.MaxPoints)
            {
                GameLog.Warning($"more than 64 points in a [FlashlightLine] in {ini.GetFileName()}");
            }
            else if (ini.IsValue("hardpoint"))
            {
                HeapStrings.Copy(ref set.Hardpoints[set.PointCount], ini.GetValueString());
                set.PointCount++;
            }
            else if (ini.IsValue("setpoint"))
            {
                HeapStrings.Copy(ref set.Setpoints[set.PointCount], ini.GetValueString());
                set.PointCount++;
            }
            else if (ini.IsValue("numlights"))
            {
                set.LineLights = FloatToInt(ini.GetValueFloat(0));
            }
        }

        if (set.PointCount < 2 || set.LineLights < 2)
        {
            GameLog.Warning($"a [FlashlightLine] in {ini.GetFileName()} needs two points and numlights of 2 or more");
            set.LineLights = 0;
        }
        else if (set.LineLights > FlashLightSetInfo.MaxLineLights)
        {
            GameLog.Warning($"more than 64 lights in a [FlashlightLine] in {ini.GetFileName()}");
            set.LineLights = FlashLightSetInfo.MaxLineLights;
        }
    }

    private void FixupFlashLightList(HardpointSummary summary)
    {
        for (int setIndex = 0; setIndex < FlashlightSets.Count(); setIndex++)
        {
            FlashlightSets[setIndex].Fixup(summary, this);
        }
    }

    private void UnfixupFlashLightList()
    {
        for (int setIndex = 0; setIndex < FlashlightSets.Count(); setIndex++)
        {
            FlashlightSets[setIndex].Unfixup();
        }
    }

    private void ReadFromIni(string? file)
    {
        string path = "";
        GamePaths.GetFileSystemPath(ref path, file, global::Liberty.Files.FileSystems.DataFolder.Files);

        IniFileReader ini = new IniFileReader();
        if (!ini.Open(path))
        {
            return;
        }

        while (ini.ReadHeader())
        {
            if (ini.IsHeader("Room") || ini.IsHeader("Room_Info"))
            {
                ReadRoomInfoBlock(ini);
            }
            else if (ini.IsHeader("Cloud"))
            {
                GameLog.Warning($"[Cloud] is obsolete in {path}");
            }
            else if (ini.IsHeader("Room_Sound") || ini.IsHeader("Sound"))
            {
                ReadSoundBlock(ini);
            }
            else if (ini.IsHeader("Fog"))
            {
                GameLog.Warning($"[Fog] is obsolete in {path}, fog settings should be in scripts");
            }
            else if (ini.IsHeader("Camera"))
            {
                ReadCameraBlock(ini);
            }
            else if (ini.IsHeader("CharacterPlacement"))
            {
                ReadCharacterPlacementBlock(ini);
            }
            else if (ini.IsHeader("GoodsCartPlacement"))
            {
                GameLog.Warning($"[GoodsCartPlacement] is obsolete in {path}");
            }
            else if (ini.IsHeader("RepairRobotPlacement"))
            {
                GameLog.Warning($"[RepairRobotPlacement] is obsolete in {path}");
            }
            else if (ini.IsHeader("GoodsPilePlacement"))
            {
                GameLog.Warning($"[GoodsPilePlacement] is obsolete in {path}");
            }
            else if (ini.IsHeader("ShipPlacement"))
            {
                GameLog.Warning("[ShipPlacement] is obsolete");
            }
            else if (ini.IsHeader("PlayerShipPlacement"))
            {
                ReadPlayerShipPlacementBlock(ini);
            }
            else if (ini.IsHeader("ForSaleShipPlacement"))
            {
                ReadForSaleShipPlacementBlock(ini);
            }
            else if (ini.IsHeader("MonitorPlacement"))
            {
                GameLog.Warning("[MonitorPlacement] is obsolete");
            }
            else if (ini.IsHeader("Effect"))
            {
                GameLog.Warning("[Effect] is obsolete");
            }
            else if (ini.IsHeader("AvailableShip"))
            {
                GameLog.Warning("[AvailableShip] is obsolete");
            }
            else if (ini.IsHeader("Hotspot"))
            {
                ReadHotspotBlock(ini);
            }
            else if (ini.IsHeader("FlashlightSet"))
            {
                ReadFlashLightSetBlock(ini);
            }
            else if (ini.IsHeader("FlashlightLine"))
            {
                ReadFlashLightLineBlock(ini);
            }
            else if (ini.IsHeader("Billboard"))
            {
                GameLog.Warning("[Billboard] is obsolete");
            }
            else if (ini.IsHeader("Light"))
            {
                GameLog.Warning("[Light] is obsolete");
            }
            else if (ini.IsHeader("Lighting"))
            {
                GameLog.Warning("[Lighting] is obsolete");
            }
        }
        ini.Close();
    }
}
