using System;

namespace Liberty.Game.Common;
using static Liberty.Game.Common.RoomData_cpp;

public partial class RoomCameraInfo
{
    public RoomCameraInfo()
    {
        clear();
    }

    public void clear()
    {
        name = "";
        csys.set_identity();
        fov = CAMERA_FOV;
        znear = CAMERA_NEAR;
        zfar = CAMERA_FAR;
    }
}

public partial class RoomLightInfo
{
    public RoomLightInfo()
    {
        clear();
    }

    protected virtual void Destruct()
    {
    }

    public void Delete() => Destruct();

    public void clear()
    {
        csys.set_identity();
        dir = new Vector(0.0f, 0.0f, -1.0f);
        lightGroup = 0;
    }
}

public partial class RoomPropInfo
{
    public RoomPropInfo()
    {
        clear();
    }

    protected virtual void Destruct()
    {
        destroy();
    }

    public void Delete() => Destruct();

    public void clear()
    {
        templateName = null;
        name = null;
        category = -1;
        csys.set_identity();
        thornFlag2 = true;
        thornFlag4 = true;
        fog = true;
        hardpoint = false;
        lightGroup = 0;
        sortGroup = 0;
        renderType = 0;
        loadout = null;
        priority = 0;
        runningLights = false;
    }

    public void destroy()
    {
        malloc_strfree(ref templateName);
        malloc_strfree(ref name);
        malloc_strfree(ref loadout);
    }
}

public partial class SetpointInfo
{
    public SetpointInfo()
    {
        clear();
    }

    protected virtual void Destruct()
    {
        destroy();
    }

    public void Delete() => Destruct();

    public void clear()
    {
        name = null;
        csys.set_identity();
        properties.clear();
    }

    public void destroy()
    {
        malloc_strfree(ref name);
        clear();
    }
}

public partial class CharPlaceInfo
{
    public CharPlaceInfo()
    {
        clear();
    }

    protected virtual void Destruct()
    {
        destroy();
    }

    public void Delete() => Destruct();

    public void clear()
    {
        name = null;
        startScript = null;
        csys.set_identity();
        occupancy = unchecked((uint)-1);
        posture = -1;
    }

    public void destroy()
    {
        malloc_strfree(ref name);
        malloc_strfree(ref startScript);
        clear();
    }

    public bool is_named(string? placement_name)
    {
        return name != null && string.Equals(name, placement_name, StringComparison.OrdinalIgnoreCase);
    }
}

public partial class ShipPlaceInfo
{
    public ShipPlaceInfo()
    {
        clear();
    }

    protected virtual void Destruct()
    {
        destroy();
    }

    public void Delete() => Destruct();

    public void clear()
    {
        name = null;
        player = false;
        forSale = false;
        landingScript = null;
        launchingScript = null;
        csys.set_identity();
    }

    public void destroy()
    {
        malloc_strfree(ref name);
        malloc_strfree(ref landingScript);
        malloc_strfree(ref launchingScript);
        clear();
    }
}

public partial class RoomButtonInfo
{
    public RoomButtonInfo()
    {
        clear();
    }

    protected virtual void Destruct()
    {
        destroy();
    }

    public void Delete() => Destruct();

    public void clear()
    {
        name = null;
        behavior = -1;
        roomSwitch = null;
        virtualRoom = null;
        setVirtualRoom = null;
        stateRead = 0;
        for (int i = 0; i < stateTransitions.Length; i++)
        {
            stateTransitions[i] = null;
        }
    }

    public void destroy()
    {
        malloc_strfree(ref name);
        malloc_strfree(ref roomSwitch);
        malloc_strfree(ref virtualRoom);
        malloc_strfree(ref setVirtualRoom);
        for (int i = 0; i < stateTransitions.Length; i++)
        {
            ref string? transition = ref stateTransitions[i];
            malloc_strfree(ref transition);
        }
        clear();
    }
}

public partial class FlashLightSetInfo
{
    public FlashLightSetInfo()
    {
        clear();
    }

    protected virtual void Destruct()
    {
        destroy();
    }

    public void Delete() => Destruct();

    public void clear()
    {
        color = new Vector(1.0f, 1.0f, 1.0f);
        scale = 2.0f;
        gap = 0.1f;
        blink = 0.2f;
        endPause = 1.0f;
        kind = 0;
        for (int i = 0; i < 64; i++)
        {
            hardpoints[i] = null;
            setpoints[i] = null;
            points[i].set_identity();
        }
        pointCount = 0;
        lineLights = 0;
        lightCount = 0;
        foreach (Csys light in lightCsys)
        {
            light.set_identity();
        }
    }

    public void destroy()
    {
        for (int i = 0; i < 64; i++)
        {
            malloc_strfree(ref hardpoints[i]);
            malloc_strfree(ref setpoints[i]);
        }
        clear();
    }

    private void add_light_csys(Csys csys)
    {
        lightCsys[lightCount].CopyFrom(csys);
        lightCount++;
    }

    public void fixup(HardpointSummary? summary, RoomData? room)
    {
        unfixup();
        for (int i = 0; i < pointCount; i++)
        {
            if (hardpoints[i] != null)
            {
                global::Liberty.Engine.Scene.HardpointInfo? info = summary.get_info_by_name(hardpoints[i]);
                if (info != null)
                {
                    int instance = summary.find_name_instance(hardpoints[i]);
                    points[i].set_transform(EngineHost.Engine.GetTransform(instance) * new Transform(info.Value.Orientation, info.Value.Point));
                }
                else
                {
                    COMMON_ERROR("Common/RoomData.cpp", 329, $"Cannot find hardpoint {hardpoints[i]} in the ONE room object\n");
                }
            }
            if (setpoints[i] != null)
            {
                SetpointInfo? setpoint = room.find_setpoint(setpoints[i], "");
                if (setpoint != null)
                {
                    points[i].CopyFrom(setpoint.csys);
                }
                else
                {
                    COMMON_ERROR("Common/RoomData.cpp", 341, $"Cannot find setpoint {setpoints[i]}\n");
                }
            }
        }

        if (kind == FLASHLIGHT_SET)
        {
            for (int i = 0; i < pointCount; i++)
            {
                add_light_csys(points[i]);
            }
        }
        else if (kind == FLASHLIGHT_LINE)
        {
            for (int i = 0; i < lineLights; i++)
            {
                float t = (float)i / (float)(lineLights - 1);
                add_light_csys(Csys_interpolate(points[0], points[1], t));
            }
        }
    }

    public void unfixup()
    {
        lightCount = 0;
    }
}

public partial class AmbientScriptInfo
{
    public AmbientScriptInfo()
    {
        clear();
    }

    protected virtual void Destruct()
    {
        destroy();
    }

    public void Delete() => Destruct();

    public void clear()
    {
        type = 0;
        name = null;
        priority = 0;
    }

    public void destroy()
    {
        malloc_strfree(ref name);
    }
}

public partial class RoomData
{
    public RoomData()
    {
        clear();
    }

    protected virtual void Destruct()
    {
        destroy();
    }

    public void Delete() => Destruct();

    public void clear()
    {
        baseID = 0;
        roomID = 0;
        nickname = null;
        iniFile = null;
        loaded = false;
        for (int i = 0; i < 32; i++)
        {
            scripts[i] = null;
            scriptLoops[i] = false;
        }
        numScripts = 0;
        goodscartScript = null;
        goodscartID = 0;
        music.clear();
        musicLooped = true;
        ambientSound.clear();
        ambientColor = new Vector(1.0f, 1.0f, 1.0f);
        glareSourcePosition = new Vector(0.0f, 0.0f, 0.0f);
        glareSourceDirection = new Vector(0.0f, 1.0f, 0.0f);
        ambientSoundLooped = true;
        hasShadowSource = false;
        hasGlareSource = false;
        glareSourceDirectional = true;
        cameraName = null;
        camera.clear();
        cameras.clear();
        lights.clear();
        props.clear();
        setpoints.clear();
        placements.clear();
        shipPlacements.clear();
        hotspots.clear();
        flashlightSets.clear();
        ambientScripts.clear();
    }

    public void destroy()
    {
        malloc_strfree(ref nickname);
        malloc_strfree(ref iniFile);
        for (int i = 0; i < numScripts; i++)
        {
            malloc_strfree(ref scripts[i]);
        }
        malloc_strfree(ref goodscartScript);
        music.clear();
        ambientSound.clear();
        malloc_strfree(ref cameraName);
        camera.clear();
        cameras.destroy();
        lights.destroy();
        props.destroy();
        setpoints.destroy();
        placements.destroy();
        shipPlacements.destroy();
        hotspots.destroy();
        flashlightSets.destroy();
        ambientScripts.destroy();
        clear();
    }

    public void init(uint @base, uint room, string? name, string? file)
    {
        baseID = @base;
        roomID = room;
        malloc_strcpy(ref nickname, name);
        malloc_strcpy(ref iniFile, file);
        loaded = false;
    }

    public void load()
    {
        if (!loaded)
        {
            read_from_ini(iniFile);
        }
        loaded = true;
    }

    public void fixup(int instance)
    {
        setup_Camera();

        HardpointSummary summary = new HardpointSummary();
        if (instance != -1)
        {
            summary.analyze_instance(instance);
        }
        fixup_FlashLight_list(summary);
        summary.destroy();
        summary.Delete();
    }

    public void unfixup()
    {
        unsetup_Camera();
        unfixup_FlashLight_list();
    }

    private void read_set_script(string? script)
    {
        var engine = ThornScriptLoad(script);
        if (engine == null)
        {
            return;
        }
        global::Liberty.Engine.Thorn.ThornPlayer player = (global::Liberty.Engine.Thorn.ThornPlayer)engine;

        int count = player.EntityCount;
        for (int i = 0; i < count; i++)
        {
            global::Liberty.Engine.Thorn.ThornEntity? entity = player.GetEntityData(i);
            Csys csys = new Csys();
            csys.init(entity.Position, entity.Orientation);
            string? name = entity.Label;

            switch (entity.EntityType)
            {
                case global::Liberty.Engine.Thorn.ThornEntityType.Compound:
                    {
                        bool fog = ThornGetUserString(engine, i, "nofog") == null;
                        bool hardpoint = ThornGetUserString(engine, i, "hardpoint") != null;
                        string? categoryName = ThornGetUserString(engine, i, "category");
                        if (categoryName == null)
                        {
                            COMMON_ERROR("Common/RoomData.cpp", 552, $"Entity {name} in hardpoint script {script} does not have a category.\nIt might be incorrectly marked as a reference.");
                            break;
                        }

                        int category = PetalInterfaceDatabase.get_category(categoryName);
                        string? loadout = ThornGetUserString(engine, i, "loadout");
                        if (loadout == null)
                        {
                            loadout = "";
                        }
                        uint priority = 0;
                        string? priorityName = ThornGetUserString(engine, i, "priority");
                        if (priorityName != null)
                        {
                            priority = CreateID(priorityName);
                        }
                        bool runningLights = ThornGetUserString(engine, i, "running_lights") != null;
                        add_set_script_Prop(entity.TemplateName, name, category, csys, (entity.Flags & global::Liberty.Engine.Thorn.ThornEntityFlags.LitAmbient) != 0,
                            (entity.Flags & global::Liberty.Engine.Thorn.ThornEntityFlags.LitDynamic) != 0, fog, hardpoint || category == 0, entity.LightGroup, entity.SortGroup,
                            ThornGetRenderType(entity), loadout, priority, runningLights);
                    }
                    break;

                case global::Liberty.Engine.Thorn.ThornEntityType.Camera:
                    {
                        global::Liberty.Engine.Thorn.ThornCameraProperties properties = ((global::Liberty.Engine.Thorn.ThornCameraEntity)entity).Props;
                        add_set_script_Camera(csys, name, in properties);
                        add_set_script_Setpoint(csys, name);
                    }
                    break;

                case global::Liberty.Engine.Thorn.ThornEntityType.Light:
                    {
                        global::Liberty.Engine.Thorn.ThornLightProperties properties = ((global::Liberty.Engine.Thorn.ThornLightEntity)entity).Props;
                        if (string.Equals(entity.Label, "LtShadowSource", StringComparison.OrdinalIgnoreCase))
                        {
                            hasShadowSource = true;
                        }
                        else if (string.Equals(entity.Label, "LtGlareSource", StringComparison.OrdinalIgnoreCase))
                        {
                            hasGlareSource = true;
                            if (properties.D3DLight.Type == global::Liberty.Engine.Thorn.D3DLightType.Directional)
                            {
                                Vector direction = csys.orient * properties.Direction;
                                float scale = 1.0f / (float)global::System.Math.Sqrt(direction.X * direction.X +
                                    (direction.Y * direction.Y + direction.Z * direction.Z));
                                direction.X *= scale;
                                direction.Y *= scale;
                                direction.Z *= scale;
                                glareSourceDirectional = true;
                                glareSourceDirection = direction;
                            }
                            else
                            {
                                glareSourceDirectional = false;
                                glareSourcePosition = csys.pos;
                            }
                        }
                        else if (properties.On)
                        {
                            add_set_script_light(csys, in properties, entity.LightGroup);
                        }
                    }
                    break;

                case global::Liberty.Engine.Thorn.ThornEntityType.Marker:
                    add_set_script_Setpoint(csys, name);
                    break;

                case global::Liberty.Engine.Thorn.ThornEntityType.Scene:
                    {
                        global::Liberty.Engine.Thorn.LightRgb ambient = ((global::Liberty.Engine.Thorn.ThornSceneEntity)entity).Props.Ambient;
                        ambientColor.X = (float)(ambient.R * (1.0 / 255.0));
                        ambientColor.Y = (float)(ambient.G * (1.0 / 255.0));
                        ambientColor.Z = (float)(ambient.B * (1.0 / 255.0));
                    }
                    break;

                default:
                    break;
            }
        }
        ThornScriptDestroy(ref engine);

        for (int i = 0; i < setpoints.count(); i++)
        {
            SetpointInfo? setpoint = setpoints[i];
            if (setpoint.properties.valid)
            {
                CharPlaceInfo? place = placements.add();
                malloc_strcpy(ref place.name, setpoint.name);
                place.csys.CopyFrom(setpoint.csys);
                place.occupancy = (uint)setpoint.properties.occupancy;
                place.posture = setpoint.properties.posture;
            }
        }
    }

    private void read_ambient_script(INI_Reader? ini)
    {
        string[] values = new string[4];
        int count = 0;
        for (; count < 4 && !ini.is_value_empty((uint)count); count++)
        {
            values[count] = ini.get_value_string((uint)count)!;
        }

        int first = count >= 1 && string.Equals(values[0], "all", StringComparison.OrdinalIgnoreCase) ? 1 : 0;
        count -= first;
        if (count != 2 && count != 3)
        {
            COMMON_ERROR("Common/RoomData.cpp", 682, $"Invalid scene = specification in [Room] block in file {ini.get_file_name()}\nExpecting: scene = ambient|traffic|once, script.thn, [priority]\n");
            return;
        }

        string kind = values[first];
        string script = values[first + 1];
        string? priorityName = count == 3 ? values[first + 2] : null;

        uint type;
        if (string.Equals(kind, "ambient", StringComparison.OrdinalIgnoreCase))
        {
            type = AMBIENT_SCRIPT_AMBIENT;
        }
        else if (string.Equals(kind, "traffic", StringComparison.OrdinalIgnoreCase))
        {
            type = AMBIENT_SCRIPT_TRAFFIC;
            COMMON_WARNING("Common/RoomData.cpp", 698, $"traffic ambient is obsolete in room .ini {ini.get_file_name()}\n");
        }
        else if (string.Equals(kind, "once", StringComparison.OrdinalIgnoreCase))
        {
            type = AMBIENT_SCRIPT_ONCE;
        }
        else
        {
            COMMON_ERROR("Common/RoomData.cpp", 707, $"Invalid scene = specification in [Room] block in file {ini.get_file_name()}\nExpecting: scene = ambient|traffic|once, script.thn\n");
            return;
        }

        uint priority = 0;
        if (priorityName != null)
        {
            priority = CreateID(priorityName);
        }

        AmbientScriptInfo? ambient = ambientScripts.add();
        ambient.type = type;
        malloc_strcpy(ref ambient.name, script);
        ambient.priority = priority;
    }

    private void read_RoomInfo_block(INI_Reader? ini)
    {
        while (ini.read_value())
        {
            if (ini.is_value("set_script"))
            {
                read_set_script(ini.get_value_string());
            }
            else if (ini.is_value("mesh"))
            {
                COMMON_WARNING("Common/RoomData.cpp", 734, $"mesh is obsolete in {ini.get_file_name()}, use the setscript to specify the room mesh\n");
            }
            else if (ini.is_value("animation") || ini.is_value("animation_oneshot"))
            {
                if (numScripts < 32)
                {
                    malloc_strcpy(ref scripts[numScripts], ini.get_value_string());
                    scriptLoops[numScripts] = ini.is_value("animation");
                    numScripts++;
                }
                else
                {
                    COMMON_WARNING("Common/RoomData.cpp", 746, $"more than 32 animations in {ini.get_file_name()}\n");
                }
            }
            else if (ini.is_value("background_script"))
            {
                COMMON_WARNING("Common/RoomData.cpp", 751, $"background_script is obsolete in {ini.get_file_name()}, use scene\n");
            }
            else if (ini.is_value("background_script_oneshot"))
            {
                COMMON_WARNING("Common/RoomData.cpp", 755, $"background_script_oneshot is obsolete in {ini.get_file_name()}, use scene\n");
            }
            else if (ini.is_value("mission_vendor_type"))
            {
                COMMON_WARNING("Common/RoomData.cpp", 759, $"mission_vendor_type is obsolete in {ini.get_file_name()}\n");
            }
            else if (ini.is_value("goodscart_script"))
            {
                malloc_strcpy(ref goodscartScript, ini.get_value_string());
                goodscartID = 0;
                if (!ini.is_value_empty(1))
                {
                    string? priorityName = ini.get_value_string(1);
                    goodscartID = CreateID(priorityName);
                }
            }
            else if (ini.is_value("goodscart_script_fighter"))
            {
                COMMON_WARNING("Common/RoomData.cpp", 774, $"goodscart_script_fighter is obsolete in {ini.get_file_name()}, use goodscart_script\n");
            }
            else if (ini.is_value("goodscart_script_elite"))
            {
                COMMON_WARNING("Common/RoomData.cpp", 778, $"goodscart_script_elite is obsolete in {ini.get_file_name()}, use goodscart_script\n");
            }
            else if (ini.is_value("goodscart_script_freighter"))
            {
                COMMON_WARNING("Common/RoomData.cpp", 782, $"goodscart_script_freighter is obsolete in {ini.get_file_name()}, use goodscart_script\n");
            }
            else if (ini.is_value("news_material"))
            {
                COMMON_ERROR("Common/RoomData.cpp", 795, $"news_material is obsolete in {ini.get_file_name()}\n");
            }
            else if (ini.is_value("is_outside"))
            {
                COMMON_WARNING("Common/RoomData.cpp", 799, $"is_outside is obsolete in {ini.get_file_name()}\n");
            }
            else if (ini.is_value("scene"))
            {
                read_ambient_script(ini);
            }
        }
    }

    private void read_Sound_block(INI_Reader? ini)
    {
        while (ini.read_value())
        {
            if (ini.is_value("music"))
            {
                music.CopyFrom(ini.get_value_string(0));
                musicLooped = ini.is_value_empty(1) || !string.Equals(ini.get_value_string(1), "oneshot", StringComparison.OrdinalIgnoreCase);
            }
            else if (ini.is_value("ambient"))
            {
                ambientSound.CopyFrom(ini.get_value_string(0));
                ambientSoundLooped = ini.is_value_empty(1) || !string.Equals(ini.get_value_string(1), "oneshot", StringComparison.OrdinalIgnoreCase);
            }
        }
    }

    private void add_set_script_light(Csys csys, in global::Liberty.Engine.Thorn.ThornLightProperties properties, byte lightGroup)
    {
        RoomLightInfo? light = lights.add();
        light.csys.CopyFrom(csys);
        light.dir = properties.Direction;
        light.d3dLight = properties.D3DLight;
        light.lightGroup = lightGroup;
    }

    private void add_set_script_Prop(string? templateName, string? name, int category, Csys csys, bool flag2, bool flag4, bool fog, bool hardpoint, byte lightGroup, sbyte sortGroup, uint renderType, string? loadout, uint priority, bool runningLights)
    {
        RoomPropInfo? prop = props.add();
        malloc_strcpy(ref prop.templateName, templateName);
        malloc_strcpy(ref prop.name, name);
        prop.category = category;
        prop.csys.CopyFrom(csys);
        prop.thornFlag2 = flag2;
        prop.thornFlag4 = flag4;
        prop.fog = fog;
        prop.hardpoint = hardpoint;
        prop.lightGroup = lightGroup;
        prop.sortGroup = sortGroup;
        prop.renderType = renderType;
        malloc_strcpy(ref prop.loadout, loadout);
        prop.priority = priority;
        prop.runningLights = runningLights;
    }

    private void add_set_script_Camera(Csys csys, string? name, in global::Liberty.Engine.Thorn.ThornCameraProperties properties)
    {
        RoomCameraInfo? info = cameras.add();
        info.name = name != null ? name : "";
        info.csys.CopyFrom(csys);
        info.fov = properties.HFov;
        info.znear = properties.NearPlane;
        info.zfar = properties.FarPlane;
    }

    private void add_set_script_Setpoint(Csys csys, string? name)
    {
        SetpointInfo? setpoint = setpoints.add();
        malloc_strcpy(ref setpoint.name, name);
        setpoint.csys.CopyFrom(csys);
        setpoint.properties.extract_from_name(name);
    }

    private void read_Camera_block(INI_Reader? ini)
    {
        while (ini.read_value())
        {
            if (ini.is_value("name"))
            {
                malloc_strcpy(ref cameraName, ini.get_value_string());
            }
            else if (ini.is_value("index"))
            {
                COMMON_WARNING("Common/RoomData.cpp", 895, $"index is obsolete in {ini.get_file_name()}, use a camera name\n");
            }
            else if (ini.is_value("near_plane"))
            {
                COMMON_WARNING("Common/RoomData.cpp", 899, $"near_plane is obsolete in {ini.get_file_name()}, use a camera name\n");
            }
            else if (ini.is_value("far_plane"))
            {
                COMMON_WARNING("Common/RoomData.cpp", 903, $"far_plane is obsolete in {ini.get_file_name()}, use a camera name\n");
            }
        }
    }

    private void setup_Camera()
    {
        camera.clear();
        if (cameraName == null)
        {
            return;
        }

        if (string.Equals(cameraName, "debug_detailtest", StringComparison.OrdinalIgnoreCase))
        {
            camera.csys.pos = new Vector(-1.002f, 1.418f, 2.807f);
            camera.csys.orient = default;
            camera.csys.orient.SetI(new Vector(0.985f, -0.0013f, -0.1724f));
            camera.csys.orient.SetJ(new Vector(-0.0308f, 0.9826f, -0.1828f));
            camera.csys.orient.SetK(new Vector(0.1696f, 0.1853f, 0.9679f));
        }
        else if (string.Equals(cameraName, "debug_straight_up", StringComparison.OrdinalIgnoreCase))
        {
            camera.csys.pos = new Vector(0.0f, 0.0f, 0.0f);
            camera.csys.orient = default;
            camera.csys.orient.SetI(new Vector(1.0f, 0.0f, 0.0f));
            camera.csys.orient.SetJ(new Vector(0.0f, 0.0f, 1.0f));
            camera.csys.orient.SetK(new Vector(0.0f, -1.0f, 0.0f));
        }
        else if (string.Equals(cameraName, "debug_anim", StringComparison.OrdinalIgnoreCase))
        {
            camera.csys.pos = new Vector(-2.816f, 1.19f, 4.999f);
            camera.csys.orient = default;
            camera.csys.orient.SetI(new Vector(0.040315f, -0.10296f, -0.99387f));
            camera.csys.orient.SetJ(new Vector(-0.17504f, 0.97857f, -0.10848f));
            camera.csys.orient.SetK(new Vector(0.98374f, 0.17834f, 0.021429f));
        }
        else
        {
            for (int i = 0; i < cameras.count(); i++)
            {
                if (string.Equals(cameraName, cameras[i].name, StringComparison.OrdinalIgnoreCase))
                {
                    camera.CopyFrom(cameras[i]);
                    break;
                }
            }
        }
    }

    private void unsetup_Camera()
    {
        camera.clear();
    }

    public RoomCameraInfo? find_camera(string? name, string? script)
    {
        RoomCameraInfo? found = null;
        for (int i = 0; i < cameras.count(); i++)
        {
            if (string.Equals(name, cameras[i].name, StringComparison.OrdinalIgnoreCase))
            {
                found = cameras[i];
            }
        }
        if (found == null)
        {
            COMMON_WARNING("Common/RoomData.cpp", 971, $"script {script} calls for camera {name} which does not exist in room .ini = {iniFile}\n");
        }
        return found;
    }

    public RoomCameraInfo? find_camera_generic(string? name, string? script)
    {
        string generic = "";
        make_setpoint_name_generic(name, ref generic);

        RoomCameraInfo? found = null;
        for (int i = 0; i < cameras.count(); i++)
        {
            string cameraGeneric = "";
            make_setpoint_name_generic(cameras[i].name, ref cameraGeneric);
            if (string.Equals(generic, cameraGeneric, StringComparison.OrdinalIgnoreCase))
            {
                found = cameras[i];
            }
        }
        if (found == null)
        {
            COMMON_ERROR("Common/RoomData.cpp", 996, $"script {script} calls for a camera name matching */{generic}/*, but none exist in room .ini = {iniFile}\n");
        }
        return found;
    }

    public SetpointInfo? find_setpoint(string? name, string? script)
    {
        SetpointInfo? found = null;
        for (int i = 0; i < setpoints.count(); i++)
        {
            if (string.Equals(name, setpoints[i].name, StringComparison.OrdinalIgnoreCase))
            {
                found = setpoints[i];
            }
        }
        if (found == null)
        {
            COMMON_ERROR("Common/RoomData.cpp", 1014, $"script {script} calls for setpoint {name} which does not exist in room .ini = {iniFile}\n");
        }
        return found;
    }

    public SetpointInfo? find_setpoint_generic(string? name, string? script)
    {
        string generic = "";
        make_setpoint_name_generic(name, ref generic);

        SetpointInfo? found = null;
        for (int i = 0; i < setpoints.count(); i++)
        {
            string setpointGeneric = "";
            make_setpoint_name_generic(setpoints[i].name, ref setpointGeneric);
            if (string.Equals(generic, setpointGeneric, StringComparison.OrdinalIgnoreCase))
            {
                found = setpoints[i];
            }
        }
        if (found == null)
        {
            COMMON_ERROR("Common/RoomData.cpp", 1037, $"script {script} calls for setpoint {name} which does not exist in room .ini = {iniFile}\n");
        }
        return found;
    }

    private CharPlaceInfo? find_CharacterPlacement(string? name)
    {
        CharPlaceInfo? found = null;
        for (int i = 0; i < placements.count(); i++)
        {
            if (string.Equals(name, placements[i].name, StringComparison.OrdinalIgnoreCase))
            {
                found = placements[i];
            }
        }
        return found;
    }

    private void apply_setpoint(string? name, ref string? setpointName, Csys? csys, string? script)
    {
        SetpointInfo? setpoint = find_setpoint(name, script);
        if (setpoint == null)
        {
            return;
        }
        if (setpointName == null)
        {
            malloc_strcpy(ref setpointName, setpoint.name);
        }
        csys.CopyFrom(setpoint.csys);
    }

    private static void make_setpoint_name_generic(string? name, ref string generic)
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

    private void read_CharacterPlacement_block(INI_Reader? ini)
    {
        string? name = null;
        string? startScript = null;
        while (ini.read_value())
        {
            if (ini.is_value("name"))
            {
                malloc_strcpy(ref name, ini.get_value_string());
            }
            else if (ini.is_value("start_script"))
            {
                malloc_strcpy(ref startScript, ini.get_value_string());
            }
            else if (ini.is_value("zoom_in"))
            {
                COMMON_ERROR("Common/RoomData.cpp", 1108, $"zoom_in in file {ini.get_file_name()} is obsolete\n");
            }
            else if (ini.is_value("zoom_out"))
            {
                COMMON_ERROR("Common/RoomData.cpp", 1112, $"zoom_out in file {ini.get_file_name()} is obsolete\n");
            }
        }

        if (name == null)
        {
            COMMON_ERROR("Common/RoomData.cpp", 1122, $"[CharacterPlacement] in file {ini.get_file_name()} did not supply name\n");
            malloc_strfree(ref startScript);
            return;
        }

        CharPlaceInfo? place = find_CharacterPlacement(name);
        if (place != null)
        {
            malloc_strcpy(ref place.startScript, startScript);
        }
        else
        {
            COMMON_ERROR("Common/RoomData.cpp", 1134, $"[CharacterPlacement] in file {ini.get_file_name()} refers to setpoint {name} which does not exist\n");
        }
        malloc_strfree(ref name);
        malloc_strfree(ref startScript);
    }

    private void read_PlayerShipPlacement_block(INI_Reader? ini)
    {
        ShipPlaceInfo? place = shipPlacements.add();
        place.player = true;
        place.forSale = false;
        while (ini.read_value())
        {
            if (ini.is_value("name"))
            {
                apply_setpoint(ini.get_value_string(), ref place.name, place.csys, ini.get_file_name());
            }
            else if (ini.is_value("landing_script"))
            {
                malloc_strcpy(ref place.landingScript, ini.get_value_string());
            }
            else if (ini.is_value("launching_script"))
            {
                malloc_strcpy(ref place.launchingScript, ini.get_value_string());
            }
        }
    }

    private void read_ForSaleShipPlacement_block(INI_Reader? ini)
    {
        ShipPlaceInfo? place = shipPlacements.add();
        place.player = false;
        place.forSale = true;
        while (ini.read_value())
        {
            if (ini.is_value("name"))
            {
                apply_setpoint(ini.get_value_string(), ref place.name, place.csys, ini.get_file_name());
            }
        }
    }

    private void read_Hotspot_block(INI_Reader? ini)
    {
        RoomButtonInfo? hotspot = hotspots.add();
        while (ini.read_value())
        {
            if (ini.is_value("name"))
            {
                malloc_strcpy(ref hotspot.name, ini.get_value_string());
            }
            else if (ini.is_value("behavior"))
            {
                hotspot.behavior = (int)select_option_from_string(ini.get_value_string()!, HotspotBehaviors);
            }
            else if (ini.is_value("zoom_in"))
            {
                COMMON_ERROR("Common/RoomData.cpp", 1205, $"zoom_in is obsolete in ini file {ini.get_name()}\n");
            }
            else if (ini.is_value("zoom_out"))
            {
                COMMON_ERROR("Common/RoomData.cpp", 1209, $"zoom_out is obsolete in ini file {ini.get_name()}\n");
            }
            else if (ini.is_value("room_switch"))
            {
                malloc_strcpy(ref hotspot.roomSwitch, ini.get_value_string());
            }
            else if (ini.is_value("virtual_room"))
            {
                malloc_strcpy(ref hotspot.virtualRoom, ini.get_value_string());
            }
            else if (ini.is_value("set_virtual_room"))
            {
                malloc_strcpy(ref hotspot.setVirtualRoom, ini.get_value_string());
            }
            else if (ini.is_value("state_read"))
            {
                hotspot.stateRead |= (uint)FloatToInt(ini.get_value_float(0));
            }
            else if (ini.is_value("state_transition"))
            {
                for (int i = 0; i < hotspot.stateTransitions.Length; i++)
                {
                    ref string? transition = ref hotspot.stateTransitions[i];
                    if (transition == null)
                    {
                        malloc_strcpy(ref transition, ini.get_value_string());
                        break;
                    }
                }
            }
        }
    }

    private void read_FlashLightSet_block(INI_Reader? ini)
    {
        FlashLightSetInfo? set = flashlightSets.add();
        set.kind = FLASHLIGHT_SET;
        while (ini.read_value())
        {
            if (ini.is_value("color"))
            {
                set.color = ini.get_vector();
            }
            else if (ini.is_value("icolor"))
            {
                set.color = ini.get_vector() / 255.0f;
            }
            else if (ini.is_value("scale"))
            {
                set.scale = ini.get_value_float(0);
            }
            else if (ini.is_value("gap"))
            {
                set.gap = ini.get_value_float(0);
            }
            else if (ini.is_value("blink"))
            {
                set.blink = ini.get_value_float(0);
            }
            else if (ini.is_value("endpause"))
            {
                set.endPause = ini.get_value_float(0);
            }
            else if ((ini.is_value("hardpoint") || ini.is_value("setpoint")) && set.pointCount == 64)
            {
                COMMON_WARNING("Common/RoomData.cpp", 1284, $"more than 64 points in a [FlashlightSet] in {ini.get_file_name()}\n");
            }
            else if (ini.is_value("hardpoint"))
            {
                malloc_strcpy(ref set.hardpoints[set.pointCount], ini.get_value_string());
                set.pointCount++;
            }
            else if (ini.is_value("setpoint"))
            {
                malloc_strcpy(ref set.setpoints[set.pointCount], ini.get_value_string());
                set.pointCount++;
            }
        }
    }

    private void read_FlashLightLine_block(INI_Reader? ini)
    {
        FlashLightSetInfo? set = flashlightSets.add();
        set.kind = FLASHLIGHT_LINE;
        while (ini.read_value())
        {
            if (ini.is_value("color"))
            {
                set.color = ini.get_vector();
            }
            else if (ini.is_value("icolor"))
            {
                set.color = ini.get_vector() / 255.0f;
            }
            else if (ini.is_value("scale"))
            {
                set.scale = ini.get_value_float(0);
            }
            else if (ini.is_value("gap"))
            {
                set.gap = ini.get_value_float(0);
            }
            else if (ini.is_value("blink"))
            {
                set.blink = ini.get_value_float(0);
            }
            else if (ini.is_value("endpause"))
            {
                set.endPause = ini.get_value_float(0);
            }
            else if ((ini.is_value("hardpoint") || ini.is_value("setpoint")) && set.pointCount == 64)
            {
                COMMON_WARNING("Common/RoomData.cpp", 1335, $"more than 64 points in a [FlashlightLine] in {ini.get_file_name()}\n");
            }
            else if (ini.is_value("hardpoint"))
            {
                malloc_strcpy(ref set.hardpoints[set.pointCount], ini.get_value_string());
                set.pointCount++;
            }
            else if (ini.is_value("setpoint"))
            {
                malloc_strcpy(ref set.setpoints[set.pointCount], ini.get_value_string());
                set.pointCount++;
            }
            else if (ini.is_value("numlights"))
            {
                set.lineLights = FloatToInt(ini.get_value_float(0));
            }
        }

        if (set.pointCount < 2 || set.lineLights < 2)
        {
            COMMON_WARNING("Common/RoomData.cpp", 1360, $"a [FlashlightLine] in {ini.get_file_name()} needs two points and numlights of 2 or more\n");
            set.lineLights = 0;
        }
        else if (set.lineLights > 64)
        {
            COMMON_WARNING("Common/RoomData.cpp", 1365, $"more than 64 lights in a [FlashlightLine] in {ini.get_file_name()}\n");
            set.lineLights = 64;
        }
    }

    private void fixup_FlashLight_list(HardpointSummary? summary)
    {
        for (int i = 0; i < flashlightSets.count(); i++)
        {
            flashlightSets[i].fixup(summary, this);
        }
    }

    private void unfixup_FlashLight_list()
    {
        for (int i = 0; i < flashlightSets.count(); i++)
        {
            flashlightSets[i].unfixup();
        }
    }

    private void read_from_ini(string? file)
    {
        string path = "";
        GetFileSysPath(ref path, file, global::Liberty.Files.FileSystems.DataFolder.Files);

        INI_Reader ini = new INI_Reader();
        if (!ini.open(path))
        {
            return;
        }

        while (ini.read_header())
        {
            if (ini.is_header("Room") || ini.is_header("Room_Info"))
            {
                read_RoomInfo_block(ini);
            }
            else if (ini.is_header("Cloud"))
            {
                COMMON_WARNING("Common/RoomData.cpp", 1410, $"[Cloud] is obsolete in {path}");
            }
            else if (ini.is_header("Room_Sound") || ini.is_header("Sound"))
            {
                read_Sound_block(ini);
            }
            else if (ini.is_header("Fog"))
            {
                COMMON_WARNING("Common/RoomData.cpp", 1418, $"[Fog] is obsolete in {path}, fog settings should be in scripts");
            }
            else if (ini.is_header("Camera"))
            {
                read_Camera_block(ini);
            }
            else if (ini.is_header("CharacterPlacement"))
            {
                read_CharacterPlacement_block(ini);
            }
            else if (ini.is_header("GoodsCartPlacement"))
            {
                COMMON_WARNING("Common/RoomData.cpp", 1430, $"[GoodsCartPlacement] is obsolete in {path}");
            }
            else if (ini.is_header("RepairRobotPlacement"))
            {
                COMMON_WARNING("Common/RoomData.cpp", 1434, $"[RepairRobotPlacement] is obsolete in {path}");
            }
            else if (ini.is_header("GoodsPilePlacement"))
            {
                COMMON_WARNING("Common/RoomData.cpp", 1438, $"[GoodsPilePlacement] is obsolete in {path}");
            }
            else if (ini.is_header("ShipPlacement"))
            {
                COMMON_WARNING("Common/RoomData.cpp", 1442, "[ShipPlacement] is obsolete");
            }
            else if (ini.is_header("PlayerShipPlacement"))
            {
                read_PlayerShipPlacement_block(ini);
            }
            else if (ini.is_header("ForSaleShipPlacement"))
            {
                read_ForSaleShipPlacement_block(ini);
            }
            else if (ini.is_header("MonitorPlacement"))
            {
                COMMON_WARNING("Common/RoomData.cpp", 1454, "[MonitorPlacement] is obsolete");
            }
            else if (ini.is_header("Effect"))
            {
                COMMON_WARNING("Common/RoomData.cpp", 1458, "[Effect] is obsolete");
            }
            else if (ini.is_header("AvailableShip"))
            {
                COMMON_WARNING("Common/RoomData.cpp", 1462, "[AvailableShip] is obsolete");
            }
            else if (ini.is_header("Hotspot"))
            {
                read_Hotspot_block(ini);
            }
            else if (ini.is_header("FlashlightSet"))
            {
                read_FlashLightSet_block(ini);
            }
            else if (ini.is_header("FlashlightLine"))
            {
                read_FlashLightLine_block(ini);
            }
            else if (ini.is_header("Billboard"))
            {
                COMMON_WARNING("Common/RoomData.cpp", 1478, "[Billboard] is obsolete");
            }
            else if (ini.is_header("Light"))
            {
                COMMON_WARNING("Common/RoomData.cpp", 1482, "[Light] is obsolete");
            }
            else if (ini.is_header("Lighting"))
            {
                COMMON_WARNING("Common/RoomData.cpp", 1486, "[Lighting] is obsolete");
            }
        }
        ini.close();
    }
}

internal static partial class RoomData_cpp
{
    internal static option_spec[] HotspotBehaviors =
    {
        new option_spec { name = "ExitDoor", value = 1 },
        new option_spec { name = "NewsVendor", value = 2 },
        new option_spec { name = "MissionVendor", value = 3 },
        new option_spec { name = "Launch", value = 4 },
        new option_spec { name = "StartDealer", value = 5 },
        new option_spec { name = "StartShipDealer", value = 7 },
        new option_spec { name = "FrontDesk", value = 6 },
        new option_spec { name = "StartEquipDealer", value = 8 },
        new option_spec { name = "MoveRight", value = 9 },
        new option_spec { name = "MoveLeft", value = 10 },
        new option_spec { name = "VirtualRoom", value = 11 },
        new option_spec { name = "Repair", value = 12 },
    };
    internal const uint AMBIENT_SCRIPT_AMBIENT = 1;
    internal const uint AMBIENT_SCRIPT_TRAFFIC = 2;
    internal const uint AMBIENT_SCRIPT_ONCE = 3;
    internal const int FLASHLIGHT_SET = 1;
    internal const int FLASHLIGHT_LINE = 2;
    internal const float CAMERA_FOV = 35.0f;
    internal const float CAMERA_NEAR = 0.25f;
    internal const float CAMERA_FAR = 1000000.0f;
}
