using System;
using Liberty.Engine.Scene;
using Liberty.Engine.Thorn;
using Liberty.Files;
using Liberty.Platform;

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
        Nickname = null;
        IniFile = null;
        for (int scriptIndex = 0; scriptIndex < AnimationScriptCount; scriptIndex++)
        {
            AnimationScripts[scriptIndex] = null;
        }
        GoodscartScript = null;
        Music.Clear();
        AmbientSound.Clear();
        CameraName = null;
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
        Nickname = nickname;
        IniFile = iniFile;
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

    public void Fixup(EngineInstance? instance)
    {
        SetupCamera();

        HardpointSummary summary = new HardpointSummary();
        if (instance != null)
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
        foreach (ThornEntity entity in engine.Entities)
        {
            Csys csys = new Csys();
            csys.Initialize(entity.Position, entity.Orientation);
            string? name = entity.Label;

            switch (entity.EntityType)
            {
                case ThornEntityType.Compound:
                    {
                        bool fog = entity.UserString("nofog") == null;
                        bool hardpoint = entity.UserString("hardpoint") != null;
                        string? categoryName = entity.UserString("category");
                        if (categoryName == null)
                        {
                            Log.Error($"Entity {name} in hardpoint script {script} does not have a category.\nIt might be incorrectly marked as a reference.");
                            break;
                        }

                        PetalCategory category = PetalInterfaceDatabase.GetCategory(categoryName);
                        string? loadout = entity.UserString("loadout");
                        if (loadout == null)
                        {
                            loadout = "";
                        }
                        uint priority = 0;
                        string? priorityName = entity.UserString("priority");
                        if (priorityName != null)
                        {
                            priority = NicknameId.Create(priorityName);
                        }
                        bool runningLights = entity.UserString("running_lights") != null;
                        AddSetScriptProp(entity.TemplateName, name, category, csys, entity.LitAmbient,
                            entity.LitDynamic, fog, hardpoint || category == PetalCategory.Room, entity.LightGroup, entity.SortGroup,
                            ThornScripts.GetRenderType(entity), loadout, priority, runningLights);
                    }
                    break;

                case ThornEntityType.Camera:
                    {
                        ThornCameraProperties properties = ((ThornCameraEntity)entity).Properties;
                        AddSetScriptCamera(csys, name, in properties);
                        AddSetScriptSetpoint(csys, ThornScripts.RequireLabel(entity));
                    }
                    break;

                case ThornEntityType.Light:
                    {
                        ThornLightProperties properties = ((ThornLightEntity)entity).Properties;
                        if (string.Equals(entity.Label, "LtShadowSource", StringComparison.OrdinalIgnoreCase))
                        {
                            HasShadowSource = true;
                        }
                        else if (string.Equals(entity.Label, "LtGlareSource", StringComparison.OrdinalIgnoreCase))
                        {
                            HasGlareSource = true;
                            if (properties.D3DLight.Type == LightType.Directional)
                            {
                                Vector direction = csys.Orientation * properties.Direction;
                                float scale = 1.0f / (float)Math.Sqrt(direction.X * direction.X +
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

                case ThornEntityType.Marker:
                    AddSetScriptSetpoint(csys, ThornScripts.RequireLabel(entity));
                    break;

                case ThornEntityType.Scene:
                    {
                        LightRgb ambient = ((ThornSceneEntity)entity).Properties.Ambient;
                        AmbientColor.X = (float)(ambient.R * (1.0 / 255.0));
                        AmbientColor.Y = (float)(ambient.G * (1.0 / 255.0));
                        AmbientColor.Z = (float)(ambient.B * (1.0 / 255.0));
                    }
                    break;

                default:
                    break;
            }
        }

        for (int setpointIndex = 0; setpointIndex < Setpoints.Count(); setpointIndex++)
        {
            SetpointInfo? setpoint = Setpoints[setpointIndex];
            if (setpoint.Properties.Valid)
            {
                CharacterPlacementInfo? place = Placements.Add();
                place.Name = setpoint.Name;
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
            Log.Error($"Invalid scene = specification in [Room] block in file {ini.FileName}\nExpecting: scene = ambient|traffic|once, script.thn, [priority]");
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
            Log.Warning($"traffic ambient is obsolete in room .ini {ini.FileName}");
        }
        else if (string.Equals(kind, "once", StringComparison.OrdinalIgnoreCase))
        {
            type = AmbientScriptType.OneShot;
        }
        else
        {
            Log.Error($"Invalid scene = specification in [Room] block in file {ini.FileName}\nExpecting: scene = ambient|traffic|once, script.thn");
            return;
        }

        uint priority = 0;
        if (priorityName != null)
        {
            priority = NicknameId.Create(priorityName);
        }

        AmbientScriptInfo? ambient = AmbientScripts.Add();
        ambient.Type = type;
        ambient.Name = script;
        ambient.Priority = priority;
    }

    private static readonly IniFields<RoomData> s_roomInfoFields = new()
    {
        ["set_script"] = (room, ini) => room.ReadSetScript(ini.GetValueString()),
        ["mesh"] = (room, ini) => Log.Warning($"mesh is obsolete in {ini.FileName}, use the setscript to specify the room mesh"),
        ["animation"] = (room, ini) =>
        {
            if (room.AnimationScriptCount < MaxAnimationScripts)
            {
                room.AnimationScripts[room.AnimationScriptCount] = ini.GetValueString();
                room.AnimationLoops[room.AnimationScriptCount] = ini.IsValue("animation");
                room.AnimationScriptCount++;
            }
            else
            {
                Log.Warning($"more than 32 animations in {ini.FileName}");
            }
        },
        ["animation_oneshot"] = (room, ini) =>
        {
            if (room.AnimationScriptCount < MaxAnimationScripts)
            {
                room.AnimationScripts[room.AnimationScriptCount] = ini.GetValueString();
                room.AnimationLoops[room.AnimationScriptCount] = ini.IsValue("animation");
                room.AnimationScriptCount++;
            }
            else
            {
                Log.Warning($"more than 32 animations in {ini.FileName}");
            }
        },
        ["background_script"] = (room, ini) => Log.Warning($"background_script is obsolete in {ini.FileName}, use scene"),
        ["background_script_oneshot"] = (room, ini) => Log.Warning($"background_script_oneshot is obsolete in {ini.FileName}, use scene"),
        ["mission_vendor_type"] = (room, ini) => Log.Warning($"mission_vendor_type is obsolete in {ini.FileName}"),
        ["goodscart_script"] = (room, ini) =>
        {
            room.GoodscartScript = ini.GetValueString();
            room.GoodscartPriority = 0;
            if (!ini.IsValueEmpty(1))
            {
                string? priorityName = ini.GetValueString(1);
                room.GoodscartPriority = NicknameId.Create(priorityName);
            }
        },
        ["goodscart_script_fighter"] = (room, ini) => Log.Warning($"goodscart_script_fighter is obsolete in {ini.FileName}, use goodscart_script"),
        ["goodscart_script_elite"] = (room, ini) => Log.Warning($"goodscart_script_elite is obsolete in {ini.FileName}, use goodscart_script"),
        ["goodscart_script_freighter"] = (room, ini) => Log.Warning($"goodscart_script_freighter is obsolete in {ini.FileName}, use goodscart_script"),
        ["news_material"] = (room, ini) => Log.Error($"news_material is obsolete in {ini.FileName}"),
        ["is_outside"] = (room, ini) => Log.Warning($"is_outside is obsolete in {ini.FileName}"),
        ["scene"] = (room, ini) => room.ReadAmbientScript(ini),
    };

    private void ReadRoomInfoBlock(IniFileReader ini)
    {
        while (ini.ReadValue())
        {
            s_roomInfoFields.Read(ini, this);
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

    private void AddSetScriptLight(Csys csys, in ThornLightProperties properties, byte lightGroup)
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
        prop.TemplateName = templateName;
        prop.Name = name;
        prop.Category = category;
        prop.Csys.CopyFrom(csys);
        prop.LitAmbient = litAmbient;
        prop.LitDynamic = litDynamic;
        prop.Fog = fog;
        prop.Hardpoint = hardpoint;
        prop.LightGroup = lightGroup;
        prop.SortGroup = sortGroup;
        prop.RenderType = renderType;
        prop.Loadout = loadout;
        prop.Priority = priority;
        prop.RunningLights = runningLights;
    }

    private void AddSetScriptCamera(Csys csys, string? name, in ThornCameraProperties properties)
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
        setpoint.Name = name;
        setpoint.Csys.CopyFrom(csys);
        setpoint.Properties.ExtractFromName(name);
    }

    private void ReadCameraBlock(IniFileReader ini)
    {
        while (ini.ReadValue())
        {
            if (ini.IsValue("name"))
            {
                CameraName = ini.GetValueString();
            }
            else if (ini.IsValue("index"))
            {
                Log.Warning($"index is obsolete in {ini.FileName}, use a camera name");
            }
            else if (ini.IsValue("near_plane"))
            {
                Log.Warning($"near_plane is obsolete in {ini.FileName}, use a camera name");
            }
            else if (ini.IsValue("far_plane"))
            {
                Log.Warning($"far_plane is obsolete in {ini.FileName}, use a camera name");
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
            Log.Warning($"script {script} calls for camera {name} which does not exist in room .ini = {IniFile}");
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
            Log.Error($"script {script} calls for a camera name matching */{generic}/*, but none exist in room .ini = {IniFile}");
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
            Log.Error($"script {script} calls for setpoint {name} which does not exist in room .ini = {IniFile}");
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
            Log.Error($"script {script} calls for setpoint {name} which does not exist in room .ini = {IniFile}");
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
            setpointName = setpoint.Name;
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
                name = ini.GetValueString();
            }
            else if (ini.IsValue("start_script"))
            {
                startScript = ini.GetValueString();
            }
            else if (ini.IsValue("zoom_in"))
            {
                Log.Error($"zoom_in in file {ini.FileName} is obsolete");
            }
            else if (ini.IsValue("zoom_out"))
            {
                Log.Error($"zoom_out in file {ini.FileName} is obsolete");
            }
        }

        if (name == null)
        {
            Log.Error($"[CharacterPlacement] in file {ini.FileName} did not supply name");
            startScript = null;
            return;
        }

        CharacterPlacementInfo? place = FindCharacterPlacement(name);
        if (place != null)
        {
            place.StartScript = startScript;
        }
        else
        {
            Log.Error($"[CharacterPlacement] in file {ini.FileName} refers to setpoint {name} which does not exist");
        }
        name = null;
        startScript = null;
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
                ApplySetpoint(ini.GetValueString(), ref place.SetpointName, place.Csys, ini.FileName);
            }
            else if (ini.IsValue("landing_script"))
            {
                place.LandingScript = ini.GetValueString();
            }
            else if (ini.IsValue("launching_script"))
            {
                place.LaunchingScript = ini.GetValueString();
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
                ApplySetpoint(ini.GetValueString(), ref place.SetpointName, place.Csys, ini.FileName);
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

    private static readonly IniFields<RoomButtonInfo> s_hotspotFields = new()
    {
        ["name"] = (hotspot, ini) => hotspot.Name = ini.GetValueString(),
        ["behavior"] = (hotspot, ini) => hotspot.Behavior = TextConversions.SelectOption(ini.GetValueString(), s_hotspotBehaviors, HotspotBehavior.None),
        ["zoom_in"] = (hotspot, ini) => Log.Error($"zoom_in is obsolete in ini file {ini.GetName()}"),
        ["zoom_out"] = (hotspot, ini) => Log.Error($"zoom_out is obsolete in ini file {ini.GetName()}"),
        ["room_switch"] = (hotspot, ini) => hotspot.RoomSwitch = ini.GetValueString(),
        ["virtual_room"] = (hotspot, ini) => hotspot.VirtualRoom = ini.GetValueString(),
        ["set_virtual_room"] = (hotspot, ini) => hotspot.SetVirtualRoom = ini.GetValueString(),
        ["state_read"] = (hotspot, ini) => hotspot.StateRead |= (uint)FloatToInt(ini.GetValueFloat(0)),
    };

    private void ReadHotspotBlock(IniFileReader ini)
    {
        RoomButtonInfo? hotspot = Hotspots.Add();
        while (ini.ReadValue())
        {
            if (ini.IsValue("state_transition"))
            {
                for (int transitionIndex = 0; transitionIndex < hotspot.StateTransitions.Length; transitionIndex++)
                {
                    ref string? transition = ref hotspot.StateTransitions[transitionIndex];
                    if (transition == null)
                    {
                        transition = ini.GetValueString();
                        break;
                    }
                }
            }
            else
            {
                s_hotspotFields.Read(ini, hotspot);
            }
        }
    }

    private static readonly IniFields<FlashLightSetInfo> s_flashLightSetFields = new()
    {
        ["color"] = (set, ini) => set.Color = ini.GetVector(),
        ["icolor"] = (set, ini) => set.Color = ini.GetVector() / 255.0f,
        ["scale"] = (set, ini) => set.Scale = ini.GetValueFloat(0),
        ["gap"] = (set, ini) => set.Gap = ini.GetValueFloat(0),
        ["blink"] = (set, ini) => set.Blink = ini.GetValueFloat(0),
        ["endpause"] = (set, ini) => set.EndPause = ini.GetValueFloat(0),
        ["hardpoint"] = (set, ini) =>
        {
            set.Hardpoints[set.PointCount] = ini.GetValueString();
            set.PointCount++;
        },
        ["setpoint"] = (set, ini) =>
        {
            set.Setpoints[set.PointCount] = ini.GetValueString();
            set.PointCount++;
        },
    };

    private void ReadFlashLightSetBlock(IniFileReader ini)
    {
        FlashLightSetInfo? set = FlashlightSets.Add();
        set.Kind = FlashLightSetInfo.AtPoints;
        while (ini.ReadValue())
        {
            if ((ini.IsValue("hardpoint") || ini.IsValue("setpoint")) && set.PointCount == FlashLightSetInfo.MaxPoints)
            {
                Log.Warning($"more than 64 points in a [FlashlightSet] in {ini.FileName}");
            }
            else
            {
                s_flashLightSetFields.Read(ini, set);
            }
        }
    }

    private static readonly IniFields<FlashLightSetInfo> s_flashLightLineFields = new(s_flashLightSetFields)
    {
        ["numlights"] = (set, ini) => set.LineLights = FloatToInt(ini.GetValueFloat(0)),
    };

    private void ReadFlashLightLineBlock(IniFileReader ini)
    {
        FlashLightSetInfo? set = FlashlightSets.Add();
        set.Kind = FlashLightSetInfo.AlongLine;
        while (ini.ReadValue())
        {
            if ((ini.IsValue("hardpoint") || ini.IsValue("setpoint")) && set.PointCount == FlashLightSetInfo.MaxPoints)
            {
                Log.Warning($"more than 64 points in a [FlashlightLine] in {ini.FileName}");
            }
            else
            {
                s_flashLightLineFields.Read(ini, set);
            }
        }

        if (set.PointCount < 2 || set.LineLights < 2)
        {
            Log.Warning($"a [FlashlightLine] in {ini.FileName} needs two points and numlights of 2 or more");
            set.LineLights = 0;
        }
        else if (set.LineLights > FlashLightSetInfo.MaxLineLights)
        {
            Log.Warning($"more than 64 lights in a [FlashlightLine] in {ini.FileName}");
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
        string path = DataFolder.Path(file);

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
                Log.Warning($"[Cloud] is obsolete in {path}");
            }
            else if (ini.IsHeader("Room_Sound") || ini.IsHeader("Sound"))
            {
                ReadSoundBlock(ini);
            }
            else if (ini.IsHeader("Fog"))
            {
                Log.Warning($"[Fog] is obsolete in {path}, fog settings should be in scripts");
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
                Log.Warning($"[GoodsCartPlacement] is obsolete in {path}");
            }
            else if (ini.IsHeader("RepairRobotPlacement"))
            {
                Log.Warning($"[RepairRobotPlacement] is obsolete in {path}");
            }
            else if (ini.IsHeader("GoodsPilePlacement"))
            {
                Log.Warning($"[GoodsPilePlacement] is obsolete in {path}");
            }
            else if (ini.IsHeader("ShipPlacement"))
            {
                Log.Warning("[ShipPlacement] is obsolete");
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
                Log.Warning("[MonitorPlacement] is obsolete");
            }
            else if (ini.IsHeader("Effect"))
            {
                Log.Warning("[Effect] is obsolete");
            }
            else if (ini.IsHeader("AvailableShip"))
            {
                Log.Warning("[AvailableShip] is obsolete");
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
                Log.Warning("[Billboard] is obsolete");
            }
            else if (ini.IsHeader("Light"))
            {
                Log.Warning("[Light] is obsolete");
            }
            else if (ini.IsHeader("Lighting"))
            {
                Log.Warning("[Lighting] is obsolete");
            }
        }
        ini.Close();
    }
}
