
namespace Liberty.Client;
using static Liberty.Client.RoomControl_cpp;

public partial class RoomObject
{
    public RoomObject() : base(null)
    {
        @base = 0;
        room = 0;
        base_data = null;
        room_data = null;
        for (int i = 0; i < scripts.Length; i++)
        {
            scripts[i] = -1;
        }
        light_count = 0;
        for (int i = 0; i < lights.Length; i++)
        {
            lights[i] = null;
        }
        active_light_count = 0;
        for (int i = 0; i < active_lights.Length; i++)
        {
            active_lights[i] = null;
        }
        ambient = new Vector(0.0f, 0.0f, 0.0f);
        SceneFog_Reset();
        single_light = 0;
        use_single_light = false;
        camera = null;
        behavior_started = false;
        scripts_started = false;
        sequence_ended = false;
        character_selected = false;
        for (int i = 0; i < characters.Length; i++)
        {
            characters[i] = null;
        }
        prop_count = 0;
        for (int i = 0; i < props.Length; i++)
        {
            props[i] = null;
        }
        for (int i = 0; i < bulbs.Length; i++)
        {
            bulbs[i] = null;
        }
        bulb_count = 0;
        clear_buttons();
        foreach (RoomScriptList list in new RoomScriptList[] { ambient_scripts, ambient_scripts2, ambient_scripts3 })
        {
            for (int i = 0; i < 16; i++)
            {
                list.names[i] = null;
                list.loop[i] = true;
            }
            list.count = 0;
        }
        moving = false;
        track = 0;
        skippable_move = false;
    }

    protected override void Destruct()
    {
        scriptSequences.clear();

        FreeAmbientScripts(ambient_scripts);
        FreeAmbientScripts(ambient_scripts2);
        FreeAmbientScripts(ambient_scripts3);

        delete_buttons();

        if (room_data!.flashlightSets.count() > 0)
        {
            for (int i = 0; i < bulb_count; i++)
            {
                bulbs[i] = null;
            }
            bulb_count = 0;
        }

        for (int i = 0; i < prop_count; i++)
        {
            if (props[i]!.is_room_set())
            {
                animations.scripts = null;
                script_set = null;
            }
            props[i]!.Delete();
            props[i] = null;
        }
        prop_count = 0;

        for (int i = 0; i < 64; i++)
        {
            delete_character(i);
        }

        BaseCamera_Destroy(camera);
        camera = null;

        for (int i = 0; i < light_count; i++)
        {
            DestroySceneLight(ref lights[i]);
        }
        light_count = 0;
        active_light_count = 0;

        for (int i = 0; i < room_data.numScripts; i++)
        {
            animations.release_script(ref scripts[i]);
        }
        animations.release();
        instance = -1;
        script_set = null;
        room_data.unfixup();

        FadeToBlack_SetAlpha(1.0f);

        for (int i = 0; i < ships.ships.size(); i++)
        {
            ships.ships[i].Delete();
        }
        animations.Delete();
        Event.Handler.Destruct(this);
        base.Destruct();
    }

    public void init(uint base_id, uint room_id)
    {
        @base = base_id;
        room = room_id;
        base_data = locationController.get_base_data(base_id);
        room_data = locationController.get_room_data(room);
        instance = -1;
        script_set = null;
        create_props();
        room_data!.fixup(instance);
        if (script_set != null)
        {
            animations.set_scripts(script_set);
        }
        create_scripts();

        light_count = room_data.lights.count();
        if (light_count > lights.Length)
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: too many room lights, %d ignored", "Lancer/gf/RoomControl.cpp", 342,
                light_count - lights.Length);
            light_count = lights.Length;
        }
        for (int i = 0; i < light_count; i++)
        {
            RoomLightInfo? light = room_data.lights[i];
            lights[i] = CreateSceneLight(light!.csys, global::System.Runtime.InteropServices.MemoryMarshal.Read<global::Liberty.Engine.Thorn.D3DLight>(light.d3dLight),
                light.dir, light.lightGroup);
        }

        RoomCameraInfo? info = room_data.get_camera_info();
        camera = BaseCamera_CreateDefault();
        BaseCamera_SetTransform(camera, info!.csys.get_transform());
        BaseCamera_SetFov(camera, info.fov);
        BaseCamera_SetZNear(camera, info.znear);
        BaseCamera_SetZFar(camera, info.zfar);

        character_slots.init(room_data.placements);
        create_light_bulbs();
        ships.init(this, locationController.get_market(@base));
        create_buttons();

        FadeToBlack_Fade(0.0f, (float)(1.0 / fadeTime));
        Letterbox_Set(0.0f, 3.0f);
        Mouse_SetEnabled(true);
        ((Event.Handler)this).add(USER_CANCEL);
        Mouse_SetCursor("arrow", false);
        Support_FreezeTime();
        SupportHandler_ResetHotspot();
        SupportHandler_Clear();
    }

    public void create_scripts()
    {
        for (int i = 0; i < room_data!.numScripts; i++)
        {
            int index = animations.find(room_data.scripts[i]);
            if (index == -1)
            {
                Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: animation name %s is not present in room mesh", "Lancer/gf/RoomControl.cpp", 382,
                    room_data.scripts[i]);
                continue;
            }

            scripts[i] = animations.create(instance, index);
            uint flags = room_data.scriptLoops[i] ? global::Liberty.Engine.Scene.Animation.AnimationFlags.Loop : global::Liberty.Engine.Scene.Animation.AnimationFlags.Forward;
            DALib.Anim.ScriptStart(scripts[i], flags, -2.0f, 1.0f, 0, 1.0f, 1.0f, null);
        }
    }

    public void update_camera(float dt)
    {
        if (!moving)
        {
            return;
        }

        time += dt;
        if ((ScriptSequence_GetTransitions() && skippable_move) || time > duration)
        {
            moving = false;
            interfaceMoving = false;
            SetCameraState(camera, target);
            if (callback != null)
            {
                callback(user1, user2, false);
            }
            return;
        }

        float t = 1.0f - (global::System.MathF.Cos(time / duration * MathConstants.Pi) + 1.0f) * 0.5f;
        RoomCameraState state = new();
        state.pos = (target.pos - start.pos) * t + start.pos;
        state.orient = Quaternion.Slerp(start.orient, target.orient, t);
        state.fov = (target.fov - start.fov) * t + start.fov;
        state.znear = (target.znear - start.znear) * t + start.znear;
        state.zfar = (target.zfar - start.zfar) * t + start.zfar;
        SetCameraState(camera, state);
    }

    public CharacterObject? find_character(uint key)
    {
        int index = find_character_index(key);
        return index != -1 ? characters[index] : null;
    }

    public CharacterObject? find_player_character()
    {
        foreach (CharacterObject? character in characters)
        {
            if (character != null && character.place != null && character.place.occupancy == 1)
            {
                return character;
            }
        }
        return null;
    }

    public CharacterObject? find_character_by_type(int type)
    {
        foreach (CharacterObject? character in characters)
        {
            if (character != null && character.type == type)
            {
                return character;
            }
        }
        return null;
    }

    public CharacterObject? find_character_at(string? name)
    {
        foreach (CharacterObject? character in characters)
        {
            if (character == null || character.place == null)
            {
                continue;
            }

            SetpointProperties setpoint = new();
            setpoint.extract_from_name(character.place.name);
            if (CRuntime.StrICmp(setpoint.role, name) == 0)
            {
                return character;
            }
        }
        return null;
    }

    public void delete_character(int index)
    {
        if (characters[index] == null)
        {
            return;
        }

        if (characters[index]!.place_index != -1)
        {
            character_slots.release(characters[index]!.place_index);
        }
        characters[index]!.Delete();
        characters[index] = null;
    }

    public void update_character(CharacterProperties properties)
    {
        if (properties.room != room || !CharacterInfo_HasCostume(properties.costume))
        {
            return;
        }

        int index = find_character_index(properties);
        if (index == -1)
        {
            int free = find_free_character_index();
            if (free != -1)
            {
                characters[free] = character_slots.create(properties, this);
            }
        }
        else
        {
            CharacterObject? character = characters[index];
            character!.properties.CopyFrom(properties);
            character.update_hotspot();
            character.play_script(properties.script, false);
        }
    }

    public bool find_behavior(ref uint character, ref uint behavior)
    {
        character = 0;
        behavior = unchecked((uint)-1);
        bool found = false;
        MirrorDatabase<CharacterProperties>? properties = locationController.get_characters(room);
        MirrorDatabase<ScriptBehavior>? behaviors = locationController.get_script_behaviors(room);
        int count = properties!.count();
        for (int i = 0; i < count; i++)
        {
            CharacterProperties? props = properties.at(i);
            if (props!.behavior == -1)
            {
                continue;
            }

            ScriptBehavior? script = behaviors!.find((uint)props.behavior);
            if (script != null && script.autoplay)
            {
                character = props.get_key();
                behavior = script.get_key();
                found = true;
            }
        }
        return found;
    }

    public void create_props()
    {
        prop_count = 0;
        for (int i = 0; i < room_data!.props.count(); i++)
        {
            RoomPropInfo? info = room_data.props[i];
            if (!RtcSlider.is_enabled(info!.priority))
            {
                continue;
            }
            if (prop_count == props.Length)
            {
                Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: too many room props, %s ignored", "Lancer/gf/RoomControl.cpp", 554, info.name);
                continue;
            }

            PropDesc desc = new();
            desc.archetype = info.templateName;
            desc.name = info.name;
            desc.category = info.category;
            desc.csys.CopyFrom(info.csys);
            desc.loadout = info.loadout;
            PropObject prop = new PropObject(this, desc);
            prop.set_ambient_lit(info.thornFlag2);
            prop.set_lit(info.thornFlag4);
            prop.set_fog(info.fog);
            prop.set_room_set(info.hardpoint);
            prop.set_light_group(info.lightGroup);
            prop.set_sort_group(info.sortGroup);
            prop.set_render_type(info.renderType);
            prop.set_running_lights(info.runningLights);
            props[prop_count++] = prop;

            if (info.hardpoint)
            {
                instance = prop.get_instance();
                script_set = prop.get_script_set();
            }
        }
    }

    public PropObject? find_prop(string? name)
    {
        for (int i = 0; i < prop_count; i++)
        {
            if (CRuntime.StrCmp(props[i]!.name, name) == 0)
            {
                return props[i];
            }
        }
        return null;
    }

    public void add_prop(PropObject? prop)
    {
        if (prop_count == props.Length)
        {
            global::System.Array.Resize(ref props, props.Length * 2);
        }
        props[prop_count++] = prop;
    }

    public void create_light_bulbs()
    {
        for (int i = 0; i < room_data!.flashlightSets.count(); i++)
        {
            FlashLightSetInfo? set = room_data.flashlightSets[i];
            if (set!.lightCount <= 0)
            {
                continue;
            }

            float period = (set.lightCount - 1) * set.gap + set.endPause;
            float step = 0.0f;
            if (period > 0.0f)
            {
                step = set.gap / period;
            }
            for (int j = 0; j < set.lightCount; j++)
            {
                if (bulb_count == bulbs.Length)
                {
                    Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: too many flash lights", "Lancer/gf/RoomControl.cpp", 622);
                    return;
                }
                bulbs[bulb_count] = new LightBulb(set.color, new Vector(0.0f, 0.0f, 0.0f), period, -(j * step), set.blink, set.scale * 0.25f,
                    set.scale);
                bulbs[bulb_count]!.set_frame(set.lightCsys[j]);
                bulb_count++;
            }
        }
    }

    public void start_scripts()
    {
        for (int i = 0; i < room_data!.ambientScripts.count(); i++)
        {
            AmbientScriptInfo? info = room_data.ambientScripts[i];
            if (RtcSlider.is_enabled(info!.priority))
            {
                AddAmbientScript(this, info.type, info.name, true);
            }
        }

        MirrorDatabase<AmbientScriptProperties>? list = locationController.get_ambient_scripts(room);
        int count = list!.count();
        for (int i = 0; i < count; i++)
        {
            AmbientScriptProperties? script = list.at(i);
            AddAmbientScript(this, script!.type, script.name, script.loop);
        }

        StartAmbientScripts(this, ambient_scripts, true, 0, true);
        StartAmbientScripts(this, ambient_scripts2, false, 5, false);
        StartAmbientScripts(this, ambient_scripts3, false, 0, false);

        uint character = 0;
        uint behavior = 0;
        if (!find_behavior(ref character, ref behavior))
        {
            if (ships.play_landing_script())
            {
                scripts_started = true;
            }

            if (ShipObject_GetPlayer() != null)
            {
                string? script = room_data.goodscartScript;
                if (script != null && RtcSlider.is_enabled(room_data.goodscartID))
                {
                    ScriptSequence? sequence = scriptSequences.create(this, false);
                    sequence!.add_script(script);
                    sequence.set_room_props(true);
                    sequence.set_binding_method(0);
                    sequence.set_letterbox(true);
                    sequence.set_place_entities(true);
                    sequence.set_restore_camera(true);
                    sequence.set_camera_priority(0);
                    sequence.set_transition(true);
                    sequence.start();
                    scripts_started = true;
                }
            }

            foreach (CharacterObject? entry in characters)
            {
                if (entry == null || entry.place_index == -1)
                {
                    continue;
                }

                string? script = character_slots.placements[entry.place_index].place!.startScript;
                if (script == null || script.Length == 0)
                {
                    continue;
                }

                ScriptSequence? sequence = scriptSequences.create(this, false);
                if (sequence != null)
                {
                    sequence.add_script(script);
                    sequence.bindings.add(entry, null);
                    sequence.set_binding_method(1);
                    sequence.set_letterbox(true);
                    sequence.set_place_entities(true);
                    sequence.set_restore_player(false);
                    sequence.set_restore_camera(true);
                    sequence.set_camera_priority(0);
                    sequence.set_fade_ambience(false);
                    sequence.set_fade_music(false);
                    sequence.set_transition(true);
                    sequence.start();
                }
                scripts_started = true;
            }
        }
        RoomShips.set_landing(false);
    }

    public bool has_landing_script()
    {
        return ships.has_landing_script();
    }

    public override void update(double dt)
    {
        float delta = (float)dt;
        update_camera(delta);

        if (sequence_ended)
        {
            if (!behavior_started)
            {
                uint key = 0;
                uint behavior = unchecked((uint)-1);
                if (find_behavior(ref key, ref behavior))
                {
                    CharacterObject? character = find_character(key);
                    if (character != null)
                    {
                        CharacterInfo_StartBehavior(character, this, character.place, behavior, null, 0);
                        Globals.g_pServer!.GFObjSelect(key, clientID);
                        character_selected = true;
                    }
                }
                behavior_started = true;
            }
            sequence_ended = false;
        }

        if (AreBulbsDrawn())
        {
            for (int i = 0; i < bulb_count; i++)
            {
                bulbs[i]!.update(delta);
            }
        }
        update_buttons(delta);
    }

    public void enter()
    {
        start_scripts();

        if (!scripts_started && !behavior_started)
        {
            uint key = 0;
            uint behavior = unchecked((uint)-1);
            if (find_behavior(ref key, ref behavior))
            {
                CharacterObject? character = find_character(key);
                if (character != null)
                {
                    CharacterInfo_StartBehavior(character, this, character.place, behavior, null, 0);
                    Globals.g_pServer!.GFObjSelect(key, clientID);
                    character_selected = true;
                }
            }
            behavior_started = true;
        }
    }

    public void on_sequence_ended()
    {
        sequence_ended = true;
    }

    public virtual bool handle(int @event)
    {
        if (@event != USER_CANCEL || !moving)
        {
            return false;
        }

        moving = false;
        interfaceMoving = false;
        SetCameraState(camera, target);
        if (callback != null)
        {
            callback(user1, user2, false);
        }
        return true;
    }

    public void light_object(SupportObject? @object)
    {
        ClientDALib.Pipeline!.SetRenderState(global::Liberty.Graphics.RenderState.FogEnable, SceneFog_IsOn() && @object!.fog ? 1u : 0u);

        if (@object!.is_ambient_lit())
        {
            ref global::Liberty.Engine.Thorn.LightRgb color = ref @object.get_ambient_color();
            if (global::System.Runtime.CompilerServices.Unsafe.IsNullRef(ref color))
            {
                LightsCamera_SetAmbient(ambient.X, ambient.Y, ambient.Z);
            }
            else
            {
                LightsCamera_SetAmbient(color.R * (1.0f / 255), color.G * (1.0f / 255), color.B * (1.0f / 255));
            }
        }
        else
        {
            LightsCamera_SetAmbient(0.0f, 0.0f, 0.0f);
        }

        if (@object.lit)
        {
            LightsCamera_LightInstance(active_lights, active_light_count, @object.get_instance(), @object.light_group, camera);
        }
        else
        {
            LightsCamera_LightsOff();
        }
    }

    public void draw_object(SupportObject? @object)
    {
        int object_instance = @object!.get_instance();
        if (object_instance == -1)
        {
            return;
        }

        light_object(@object);

        global::Liberty.Rendering.Materials.Appearance.FLAppearance? appearance = null;
        bool has_appearance = GetAppearance(ref appearance);
        if (RtcSlider.is_enabled("shadow_glare") && room_data!.hasGlareSource)
        {
            Vector direction;
            if (room_data.glareSourceDirectional)
            {
                direction = room_data.glareSourceDirection;
            }
            else
            {
                direction = DALib.Engine.GetPosition(object_instance) - room_data.glareSourcePosition;
                direction.Normalize();
            }
            if (has_appearance)
            {
            }
        }
        else if (has_appearance)
        {
        }

        switch (@object.get_render_type())
        {
            case 0:
                {
                    global::Liberty.Rendering.Materials.IMaterial? material = null;
                    if (@object.envmap && PerfOptions.GetEnumOption(PerfOptions.EnumOptionType.USE_ENVIRONMENT_MAPS) > 0.0f && has_appearance &&
                        (material = appearance!.GetMaterial(global::Liberty.Rendering.Materials.Appearance.AppearanceMaterial.EnvironmentMap)) != null)
                    {
                        appearance.SetValue(@object.get_instance(), new global::Liberty.Rendering.Materials.Appearance.AppearanceValue(0, "envmapbasic"));
                    }
                    ClientDALib.Renderer!.RenderInstance(camera!, object_instance, 1.0f, global::Liberty.Rendering.Meshes.RenderFlags.RelativeLod, null, material);
                }
                break;
            case 1:
                if (has_appearance)
                {
                    appearance!.RenderStarsphere(camera!, object_instance);
                }
                break;
            case 2:
                if (has_appearance)
                {
                    appearance!.RenderBackdrop(camera!, object_instance);
                }
                break;
            default:
                Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: Invalid render type %d\n", "Lancer/gf/RoomControl.cpp", 908,
                    @object.get_render_type());
                break;
        }

        if (has_appearance)
        {
        }
    }

    public void draw_shadow(int shadow_instance, float floor_height, bool character)
    {
        if (GetConfigOption((int)CONFIG_SHADOWS) == 0 || !RtcSlider.is_enabled("shadow_glare") || !room_data!.hasShadowSource)
        {
            return;
        }

        global::Liberty.Rendering.Materials.Appearance.FLAppearance? appearance = null;
        if (GetAppearance(ref appearance))
        {
            global::Liberty.Rendering.Materials.Appearance.AppearanceInstance item = new(shadow_instance, floor_height);
            if (character)
            {
                appearance!.RenderCharacterShadows(camera!, new global::System.ReadOnlySpan<global::Liberty.Rendering.Materials.Appearance.AppearanceInstance>(in item));
            }
            else
            {
                appearance!.RenderObjectShadows(camera!, new global::System.ReadOnlySpan<global::Liberty.Rendering.Materials.Appearance.AppearanceInstance>(in item));
            }
        }
    }

    public void setup_lights(BaseCamera? camera)
    {
        if (GetConfigOption((int)CONFIG_LIGHTING) == 0)
        {
            return;
        }

        if (use_single_light)
        {
            ambient = new Vector(0.0f, 0.0f, 0.0f);
            active_lights[0] = lights[single_light];
            active_light_count = 1;
            return;
        }

        ambient = room_data!.ambientColor;
        active_light_count = 0;
        for (int i = 0; i < light_count; i++)
        {
            if (lights[i] != null && lights[i]!.light != null && active_light_count < 128)
            {
                active_lights[active_light_count++] = lights[i];
            }
        }
        int count = GetSceneLightCount();
        for (int i = 0; i < count; i++)
        {
            SceneLight? light = GetSceneLight(i);
            if (light != null && light.light != null && active_light_count < 128)
            {
                active_lights[active_light_count++] = light;
            }
        }
    }

    public void draw_room()
    {
        BatcherEvents_Enable();
        glViewportCamera(camera, "Lancer/gf/RoomControl.cpp", 982);
        glCamera(camera);
        SetDefaultStates();
        setup_lights(camera);
        SceneFog_Apply();

        StdList<SupportObject?>? all = SupportObject.all();
        StdSet<sbyte> groups = new();
        foreach (SupportObject? @object in all!)
        {
            if (@object!.room == this)
            {
                groups.insert(@object.get_sort_group());
            }
        }

        void for_each_object(global::System.Action<SupportObject?> draw)
        {
            foreach (sbyte group in groups)
            {
                foreach (SupportObject? @object in all)
                {
                    if (@object!.room == this && @object.get_sort_group() == group)
                    {
                        draw(@object);
                    }
                }
            }
        }

        for_each_object(@object =>
        {
            BatcherEvents_SetObject(this, @object);
            @object!.draw(camera);
            BatcherEvents_ClearObject();
        });
        BatcherEvents_Disable();

        for_each_object(@object =>
        {
            @object!.draw_lights(camera);
        });

        if (AreBulbsDrawn())
        {
            DrawLightBulbs(bulbs, bulb_count, camera);
        }

        SetDefaultStates();
        LightsCamera_SetAmbient(1.0f, 1.0f, 1.0f);
        LightsCamera_LightsOff();

        ScopedRenderState dither = new(ClientDALib.Pipeline, global::Liberty.Graphics.RenderState.DitherEnable, 0);
        if (ClientDALib.Alchemy!.Begin())
        {
            for_each_object(@object =>
            {
                @object!.draw_effects(camera);
            });
            scriptSequences.draw(this, camera);
            ClientDALib.Alchemy.End();
        }
        dither.Delete();
    }

    public bool move_camera(string? name, RoomCameraCallback? function, MsgArg value1, MsgArg value2)
    {
        if (moving)
        {
            return false;
        }

        RoomCameraInfo? info = find_camera(name);
        if (info == null)
        {
            return false;
        }

        moving = true;
        interfaceMoving = true;
        time = 0.0f;
        duration = 2.0f;
        target = GetCameraState(info);
        start = GetCameraState(camera);
        callback = function;
        user1 = value1;
        user2 = value2;

        if (IsSameCameraState(start, target))
        {
            moving = false;
            interfaceMoving = false;
        }
        return moving;
    }

    public bool is_camera_at(string? name)
    {
        RoomCameraInfo? info = find_camera(name);
        if (info == null)
        {
            return false;
        }
        RoomCameraState b = GetCameraState(info);
        RoomCameraState a = GetCameraState(camera);
        return IsSameCameraState(a, b);
    }

    public bool next_camera_track(bool forward, RoomCameraCallback? function, MsgArg value1, MsgArg value2, bool skip)
    {
        string name;
        if (track == 0)
        {
            track = 1;
        }
        else if (forward)
        {
            track++;
            name = Text.Fit(CFormat.Sprintf("Camera_Track_%d", track), 255);
            if (skip && is_camera_at(name))
            {
                return next_camera_track(forward, function, value1, value2, false);
            }
            if (move_camera(name, function, value1, value2))
            {
                return true;
            }
            track = 1;
        }
        else
        {
            track--;
            if (track == 0)
            {
                do
                {
                    track++;
                    name = Text.Fit(CFormat.Sprintf("Camera_Track_%d", track), 255);
                }
                while (find_camera(name) != null);
                track--;
            }
        }

        name = Text.Fit(CFormat.Sprintf("Camera_Track_%d", track), 255);
        if (skip && is_camera_at(name))
        {
            return next_camera_track(forward, function, value1, value2, false);
        }
        return move_camera(name, function, value1, value2);
    }

    public bool set_camera(string? name)
    {
        moving = false;
        interfaceMoving = false;
        RoomCameraInfo? info = find_camera(name);
        if (info == null)
        {
            return false;
        }

        target = GetCameraState(info);
        start = GetCameraState(camera);
        SetCameraState(camera, target);
        return true;
    }

    public void stop_camera()
    {
        moving = false;
        interfaceMoving = false;
    }

    public bool is_camera_moving()
    {
        return moving;
    }
}

internal static partial class RoomControl_cpp
{
    public enum AmbientScriptType
    {
        AMBIENT_SCRIPT = 1,
        AMBIENT_TRAFFIC = 2,
        AMBIENT_ONCE = 3,
    }

    internal static RoomCameraState GetCameraState(BaseCamera? camera)
    {
        RoomCameraState state = new();
        state.orient = new Quaternion(camera!.get_orientation());
        state.pos = camera.get_position();
        state.fov = camera.get_fovx();
        state.znear = camera.get_znear();
        state.zfar = camera.get_zfar();
        return state;
    }

    internal static RoomCameraState GetCameraState(RoomCameraInfo? info)
    {
        RoomCameraState state = new();
        state.orient = new Quaternion(info!.csys.orient);
        state.pos = info.csys.pos;
        state.fov = info.fov;
        state.znear = info.znear;
        state.zfar = info.zfar;
        return state;
    }

    internal static void SetCameraState(BaseCamera? camera, RoomCameraState state)
    {
        BaseCamera_SetTransform(camera, new Transform(new Matrix3(state.orient), state.pos));
        BaseCamera_SetFov(camera, state.fov);
        BaseCamera_SetZNear(camera, state.znear);
        BaseCamera_SetZFar(camera, state.zfar);
    }

    internal static bool IsSameCameraState(RoomCameraState a, RoomCameraState b)
    {
        Vector d = a.pos - b.pos;
        if (global::System.MathF.Abs(d.X) >= 1e-7f || global::System.MathF.Abs(d.Y) >= 1e-7f || global::System.MathF.Abs(d.Z) >= 1e-7f ||
            global::System.MathF.Abs(a.fov - b.fov) >= 1e-4f || global::System.MathF.Abs(a.znear - b.znear) >= 1e-7f ||
            global::System.MathF.Abs(a.zfar - b.zfar) >= 1e-7f)
        {
            return false;
        }
        Quaternion q = a.orient - b.orient;
        return global::System.MathF.Abs(q.X) < 1e-5f && global::System.MathF.Abs(q.Y) < 1e-5f && global::System.MathF.Abs(q.Z) < 1e-5f &&
            global::System.MathF.Abs(q.W) < 1e-5f;
    }

    internal static void AddAmbientScript(RoomObject? room, uint type, string? name, bool loop)
    {
        RoomScriptList list;
        switch (type)
        {
            case (uint)AmbientScriptType.AMBIENT_SCRIPT:
                list = room!.ambient_scripts;
                break;
            case (uint)AmbientScriptType.AMBIENT_TRAFFIC:
                list = room!.ambient_scripts2;
                break;
            case (uint)AmbientScriptType.AMBIENT_ONCE:
                list = room!.ambient_scripts3;
                break;
            default:
                return;
        }
        if (list.count == list.names.Length)
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: too many ambient scripts, %s ignored", "Lancer/gf/RoomControl.cpp", 144, name);
            return;
        }
        malloc_strcpy(ref list.names[list.count], name);
        list.loop[list.count] = loop;
        list.count++;
    }

    internal static void StartAmbientScripts(RoomObject? room, RoomScriptList list, bool referable, int type, bool looping)
    {
        for (int i = 0; i < list.count; i++)
        {
            ScriptSequence? sequence = scriptSequences.create(room, referable);
            sequence!.add_script(list.names[i], type);
            sequence.set_binding_method(0);
            sequence.set_looping(looping);
            sequence.set_letterbox(false);
            sequence.set_place_entities(true);
            sequence.set_restore_camera(false);
            sequence.set_camera_priority(0);
            sequence.set_sequence_volume(list.loop[i]);
            sequence.start();
        }
    }

    internal static void FreeAmbientScripts(RoomScriptList list)
    {
        for (int i = 0; i < list.count; i++)
        {
            malloc_strfree(ref list.names[i]);
        }
    }

    internal static void SetDefaultStates()
    {
        glDepthFunc(global::Liberty.Graphics.D3D8Values.CompareLess);
        glEnable(GL_DEPTH_TEST);
        glDepthMask(1);
        glEnable(GL_CULL_FACE);
        glEnable(GL_BLEND);
        glBlendFunc(GL_SRC_ALPHA, GL_ONE_MINUS_SRC_ALPHA);
    }

    internal static bool GetAppearance(ref global::Liberty.Rendering.Materials.Appearance.FLAppearance? appearance)
    {
        appearance = ClientDALib.Appearance;
        return appearance != null;
    }

    internal static bool AreBulbsDrawn()
    {
        return GetConfigOption((int)CONFIG_EFFECTS) != 0 && GetConfigOption((int)CONFIG_FLASHLIGHTS) > 0;
    }
}
