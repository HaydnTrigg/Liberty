
namespace Liberty.Client;
using static Liberty.Client.Script_cpp;

public partial class ThornScript
{
    public ThornScript()
    {
        reset();
    }

    protected virtual void Destruct()
    {
        for (int i = 0; i < component_count; i++)
        {
            components[i]?.Delete();
            components[i] = null;
        }
        components = null;
    }

    public void Delete() => Destruct();

    public void reset()
    {
        csys.set_identity();
        room = null;
        bindings = null;
        engine = null;
        duration = 0;
        finished = false;
        stopped = false;
        components = null;
        component_count = 0;
        done = false;
        player_bound = false;
        player = null;
        player_csys.set_identity();
        player_floor_height = 0;
        deformable = null;
        binding_method = 0;
        looping = false;
        keep_script = false;
        place_entities = true;
        camera_priority = 0;
        fade_out = false;
        faded = false;
        trigger = null;
        name = null;
    }

    public void set_owner(RoomObject? room, ScriptSequence? sequence)
    {
        this.room = room;
        this.sequence = sequence;
    }

    public void stop()
    {
        if (stopped)
        {
            return;
        }

        stop_sounds();
        for (int i = 0; i < component_count; i++)
        {
            if (components[i] != null)
            {
                components[i].set_scene(null);
                components[i].stop();
                engine.Release(i);
            }
        }
        engine = null;
        sequence.release_objects();
        bindings = null;
        malloc_strfree(ref trigger);
        malloc_strfree(ref name);
        stopped = true;
    }

    public Thorn_Component? create_scene(int index, global::Liberty.Engine.Thorn.ThornEntity entity)
    {
        return new Thorn_Scene(csys, this, entity);
    }

    public void place_marker(global::Liberty.Engine.Thorn.ThornEntity entity, Thorn_Component? marker)
    {
        string? label = entity.Label;
        if (!HasPrefix(label, SpecialMarkerPrefix))
        {
            return;
        }

        SetpointProperties properties = new SetpointProperties();
        properties.extract_from_name(trigger);
        properties.set_segment(label.Substring(SpecialMarkerPrefix.Length));
        string? setpoint = properties.combine_to_name();
        SetpointInfo? info = room.room_data.find_setpoint_generic(setpoint, name);
        if (info == null)
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: Generic script %s applied on trigger %s uses special marker %s mapping to %s which not exist in setpoint layer\n",
                "Lancer/gf/Script.cpp", 179, name, trigger, label, setpoint);
            return;
        }

        Csys frame = csys.trans_to_frame(info.csys);
        marker.SetPosition(frame.pos);
        marker.SetOrientation(frame.orient);
        if (CRuntime.StrICmp(label, "special/p") == 0)
        {
            SupportObject? player = room.find_player_character();
            if (player != null)
            {
                player.set_floor_height(frame.pos.Y);
            }
        }
    }

    public Thorn_Component? create_marker(int index, global::Liberty.Engine.Thorn.ThornEntity entity)
    {
        if (!IsReference(entity))
        {
            Thorn_Marker marker = new Thorn_Marker(csys, this, entity);
            marker.SetPosition(entity.Position);
            marker.SetOrientation(entity.Orientation);
            return marker;
        }

        Thorn_Component? found = scriptSequences.find(global::Liberty.Engine.Thorn.ThornEntityType.Marker, entity.Label);
        if (found != null)
        {
            Thorn_MarkerReference marker2 = new Thorn_MarkerReference(csys, this, entity);
            marker2.reference = found;
            return marker2;
        }

        Thorn_Marker marker3 = new Thorn_Marker(csys, this, entity);
        SetpointInfo? info = room.room_data.find_setpoint(entity.Label, name);
        if (info != null)
        {
            Csys frame = csys.trans_to_frame(info.csys);
            marker3.SetPosition(frame.pos);
            marker3.SetOrientation(frame.orient);
        }
        else
        {
            marker3.SetPosition(entity.Position);
            marker3.SetOrientation(entity.Orientation);
        }
        return marker3;
    }

    public Thorn_Component? create_monitor(int index, global::Liberty.Engine.Thorn.ThornEntity entity)
    {
        if (IsReference(entity))
        {
            return null;
        }

        Thorn_Camera camera = new Thorn_Camera(csys, this, entity);
        camera.create(room.camera, camera_priority, true);
        return camera;
    }

    public void place_camera(global::Liberty.Engine.Thorn.ThornEntity entity, Thorn_Component? camera, global::Liberty.Engine.Thorn.ThornCameraProperties props)
    {
        string? label = entity.Label;
        if (!HasPrefix(label, SpecialCameraPrefix))
        {
            return;
        }

        SetpointProperties properties = new SetpointProperties();
        properties.extract_from_name(trigger);
        properties.set_segment(label.Substring(SpecialCameraPrefix.Length));
        string? remapped = properties.combine_to_name();
        RoomCameraInfo? info = room.room_data.find_camera_generic(remapped, name);
        if (info == null)
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: Cannot find remapped special camera %s implied by special camera name %s and character hardpoint name %s\n",
                "Lancer/gf/Script.cpp", 258, remapped, label, trigger);
            return;
        }

        Csys frame = csys.trans_to_frame(info.csys);
        camera.SetPosition(frame.pos);
        camera.SetOrientation(frame.orient);
        camera.SetHFov(props.HFov);
        camera.SetNearPlaneDistance(props.NearPlane);
        camera.SetFarPlaneDistance(props.FarPlane);
    }

    public Thorn_Component? create_camera(int index, global::Liberty.Engine.Thorn.ThornEntity entity)
    {
        Thorn_Camera camera = new Thorn_Camera(csys, this, entity);
        camera.create(room.camera, camera_priority, false);
        return camera;
    }

    public Thorn_Component? create_camera_reference(int index, global::Liberty.Engine.Thorn.ThornEntity entity)
    {
        Thorn_Component? found = scriptSequences.find(global::Liberty.Engine.Thorn.ThornEntityType.Camera, entity.Label);
        if (found != null)
        {
            Thorn_CameraReference camera = new Thorn_CameraReference(csys, this, entity);
            camera.reference = found;
            return camera;
        }

        RoomCameraInfo? info = room.room_data.find_camera(entity.Label, name);
        if (info != null)
        {
            Thorn_Camera camera2 = new Thorn_Camera(csys, this, entity);
            camera2.create(room.camera, camera_priority, false);
            global::Liberty.Engine.Thorn.ThornCameraProperties props = ((global::Liberty.Engine.Thorn.ThornCameraEntity)entity).Props;
            Csys frame = csys.trans_to_frame(info.csys);
            camera2.SetPosition(frame.pos);
            camera2.SetOrientation(frame.orient);
            camera2.SetHFov(props.HFov);
            camera2.SetNearPlaneDistance(props.NearPlane);
            camera2.SetFarPlaneDistance(props.FarPlane);
            return camera2;
        }

        Thorn_CameraReference camera3 = new Thorn_CameraReference(csys, this, entity);
        camera3.reference = null;
        return camera3;
    }

    public Thorn_Component? create_compound(int index, global::Liberty.Engine.Thorn.ThornEntity entity)
    {
        int category = PetalInterfaceDatabase.get_category(ThornGetUserString(engine, index, "category"));
        if (category == PROP_SHIP && CRuntime.StrICmp(entity.TemplateName, PlayerShip) == 0 && ShipObject_GetPlayer() == null)
        {
            return null;
        }

        SupportObject? @object = null;
        int instance = 0;
        global::Liberty.Engine.Scene.Animation.ScriptSet? scripts = null;
        int object_category = 0;
        Csys origin = new Csys();
        bool owned = false;
        load_compound(index, ref @object, ref instance, ref scripts, origin, ref object_category, ref owned);

        Thorn_Compound compound = new Thorn_Compound(csys, origin, this, entity);
        compound.@object = @object;
        compound.set_instance(instance);
        compound.scripts = scripts;
        compound.category = object_category;
        compound.owned = owned;
        if (@object != null)
        {
            @object.light_group = entity.LightGroup;
            @object.sort_group = entity.SortGroup;
            @object.render_type = ThornGetRenderType(entity, name);
        }
        return compound;
    }

    public Thorn_Component? create_deformable(int index, global::Liberty.Engine.Thorn.ThornEntity entity)
    {
        if (IsReference(entity))
        {
            return null;
        }

        string? actor = null;
        string? value = ThornGetUserString(engine, index, "Actor");
        if (value != null)
        {
            actor = CRuntime._strlwr(value);
        }

        CharacterObject? character = load_character(entity, actor);
        if (character == null)
        {
            return null;
        }

        Thorn_Deformable actor_entity = new Thorn_Deformable(csys, this, entity);
        actor_entity.character = character;
        character.light_group = entity.LightGroup;
        character.sort_group = entity.SortGroup;
        character.render_type = 0;
        malloc_strcpy(ref actor_entity.name, entity.Label);
        if (actor != null && CRuntime.StrICmp(actor, "player") == 0)
        {
            player_bound = true;
            player = character;
            player_csys.CopyFrom(actor_entity.get_frame());
            player_floor_height = character.get_floor_height();
            deformable = actor_entity.get_deformable();
        }
        return actor_entity;
    }

    public Thorn_Component? create_sound(int index, global::Liberty.Engine.Thorn.ThornEntity entity)
    {
        if (IsReference(entity))
        {
            return null;
        }

        Thorn_Sound sound = new Thorn_Sound(csys, this, entity);
        bool spatial = (entity.Flags & global::Liberty.Engine.Thorn.ThornFlags.Sound3D) != 0;

        string? template_name = entity.TemplateName;
        bool voice = HasPrefix(template_name, VoiceProfileName);
        if (voice)
        {
            template_name = template_name.Length > VoiceProfileName.Length ? template_name.Substring(VoiceProfileName.Length + 1) : "";
        }
        sound.init(template_name, voice);

        if (voice)
        {
            string? speaker = ThornGetUserString(engine, index, "speaker");
            if (speaker == null)
            {
                Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: Voice profile sound %s in script %s needs a speaker property",
                    "Lancer/gf/Script.cpp", 407, entity.TemplateName, name);
            }
            sound.set_speaker(speaker);
        }
        sound.sequence_volume = sequence_volume;
        sound.set_spatial(spatial);
        return sound;
    }

    public Thorn_Component? create_player_engine_sound(int index, global::Liberty.Engine.Thorn.ThornEntity entity)
    {
        return new Thorn_PlayerEngineSound(csys, this, entity);
    }

    public Thorn_Component? create_sound_reference(int index, global::Liberty.Engine.Thorn.ThornEntity entity)
    {
        return new Thorn_SoundReference(csys, this, entity);
    }

    public Thorn_Component? create_light(int index, global::Liberty.Engine.Thorn.ThornEntity entity)
    {
        return new Thorn_Light(csys, this, entity);
    }

    public Thorn_Component? create_light_reference(int index, global::Liberty.Engine.Thorn.ThornEntity entity)
    {
        return new Thorn_LightReference(csys, this, entity);
    }

    public Thorn_Component? create_psys(int index, global::Liberty.Engine.Thorn.ThornEntity entity)
    {
        if (IsReference(entity))
        {
            return null;
        }

        Thorn_Psys psys = new Thorn_Psys(csys, this, entity);
        psys.set_effect(entity.TemplateName);
        return psys;
    }

    public Thorn_Component? create_player_engine_psys(int index, global::Liberty.Engine.Thorn.ThornEntity entity)
    {
        return new Thorn_PlayerEnginePsys(csys, this, entity);
    }

    public void load_compound(int index, ref SupportObject? @object, ref int instance, ref Liberty.Engine.Scene.Animation.ScriptSet? scripts, Csys origin, ref int category, ref bool owned)
    {
        @object = null;
        instance = -1;
        scripts = null;
        origin.set_identity();
        owned = false;

        global::Liberty.Engine.Thorn.ThornEntity? entity = engine.GetEntityData(index);
        if (IsReference(entity))
        {
            category = PROP_PROP;
            PropObject? prop = room.find_prop(entity.Label);
            if (prop == null)
            {
                Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: Cannot find referenced prop %s in the set layer", "Lancer/gf/Script.cpp", 471, entity.Label);
                return;
            }
            @object = prop;
            instance = prop.get_instance();
            scripts = prop.get_script_set();
            return;
        }

        category = PetalInterfaceDatabase.get_category(ThornGetUserString(engine, index, "category"));
        if (category == PROP_SHIP && CRuntime.StrICmp(entity.TemplateName, PlayerShip) == 0)
        {
            ShipObject? ship = ShipObject_GetPlayer();
            if (ship == null)
            {
                Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : ERROR:General:%s", "Lancer/gf/Script.cpp", 488, "No player ship");
            }
            @object = ship;
            instance = ship.get_instance();
            scripts = null;
            int ship_instance = ship.get_instance();
            HardpointSummary? ship_hardpoints = ship.get_hardpoints();
            origin.CopyFrom(ShipObject_GetHardpointCsys(ship_hardpoints, "HpMount", ship_instance));
            return;
        }

        PropDesc desc = new PropDesc();
        desc.archetype = entity.TemplateName;
        desc.name = entity.Label;
        desc.category = category;
        desc.csys.pos = entity.Position;
        desc.csys.orient = entity.Orientation;
        string? loadout = ThornGetUserString(engine, index, "loadout");
        desc.loadout = loadout != null ? loadout : "";

        PropObject prop2 = new PropObject(room, desc);
        @object = prop2;
        instance = prop2.get_instance();
        scripts = prop2.get_script_set();
        category = PROP_PROP;
        owned = true;
        if (!room_props)
        {
            sequence.add_object(prop2, desc.name);
        }
        else
        {
            room.add_prop(prop2);
        }
    }

    public CharacterObject? load_character(global::Liberty.Engine.Thorn.ThornEntity entity, string? actor)
    {
        bool is_player = false;
        bool is_vendor = false;
        if (actor != null)
        {
            is_player = CRuntime.StrICmp(actor, "player") == 0;
            is_vendor = CRuntime.StrICmp(actor, "bartender") == 0 || CRuntime.StrICmp(actor, "trader") == 0 || CRuntime.StrICmp(actor, "shipdealer") == 0
                || CRuntime.StrICmp(actor, "equipment") == 0;
        }

        CharacterObject? character = null;
        if (is_player)
        {
            character = room.find_player_character();
            if (character == null)
            {
                Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : ERROR:General:%s", "Lancer/gf/Script.cpp", 543, "Player hardpoint is missing, so script cannot connect to the player.\n");
                return null;
            }
        }
        else if (is_vendor)
        {
            character = room.find_character_at(actor);
            if (character == null)
            {
                return null;
            }
        }
        else
        {
            if (binding_method == 1)
            {
                character = bindings.first();
            }
            else if (binding_method == 2)
            {
                if (actor != null)
                {
                    character = bindings.find(actor);
                }
            }
            else if (binding_method != 0)
            {
                Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : ERROR:General:%s", "Lancer/gf/Script.cpp", 570, "Invalid character binding method\n");
            }

            if (character == null)
            {
                character = (CharacterObject?)sequence.find_character(actor);
            }
            if (character == null)
            {
                CharacterProperties properties = new CharacterProperties();
                GetCostumeDescriptions().get_costume(entity.TemplateName, ref properties.costume);
                Csys frame = new Csys();
                frame.pos = entity.Position;
                frame.orient = entity.Orientation;
                character = CharacterInfo_Create(properties, null, -1, room, true, frame);
                sequence.add_character(character, actor);
            }
        }

        character.begin_scripted(keep_script);
        return character;
    }

    public void create_components()
    {
        int count = engine.EntityCount;
        components = new Thorn_Component?[count];
        component_count = count;
        for (int i = 0; i < count; i++)
        {
            components[i] = null;
        }

        Thorn_Component? scene = null;
        for (int i = 0; i < count; i++)
        {
            global::Liberty.Engine.Thorn.ThornEntity? entity = engine.GetEntityData(i);
            bool reference = IsReference(entity);
            bool lit_ambient = (entity.Flags & global::Liberty.Engine.Thorn.ThornFlags.LitAmbient) != 0;
            bool lit_dynamic = (entity.Flags & global::Liberty.Engine.Thorn.ThornFlags.LitDynamic) != 0;
            bool fog = ThornGetUserString(engine, i, "nofog") == null;
            bool running_lights = ThornGetUserString(engine, i, "running_lights") != null;
            string? priority = ThornGetUserString(engine, i, "priority");
            if (priority != null && !RtcSlider.is_enabled(priority))
            {
                continue;
            }

            Thorn_Component? component = null;
            switch (entity.EntityType)
            {
                case global::Liberty.Engine.Thorn.ThornEntityType.Scene:
                    {
                        float start = 0;
                        int @string = 0;
                        bool has_start = ThornGetUserFloat(engine, i, "TextStart", ref start);
                        bool has_string = ThornGetUserInt(engine, i, "TextString", ref @string);
                        if (has_start && has_string)
                        {
                            ArrivalText_ShowString(start, @string);
                        }
                        if (priority != null)
                        {
                            camera_priority = CRuntime.atoi(priority);
                        }
                        component = scene = create_scene(i, entity);
                    }
                    break;

                case global::Liberty.Engine.Thorn.ThornEntityType.Marker:
                    component = create_marker(i, entity);
                    break;

                case global::Liberty.Engine.Thorn.ThornEntityType.Sound:
                    if (reference)
                    {
                        component = create_sound_reference(i, entity);
                    }
                    else if (CRuntime.StrICmp(entity.TemplateName, PlayerShipSound) != 0)
                    {
                        component = create_sound(i, entity);
                    }
                    else
                    {
                        component = create_player_engine_sound(i, entity);
                    }
                    break;

                case global::Liberty.Engine.Thorn.ThornEntityType.Deformable:
                    component = create_deformable(i, entity);
                    break;

                case global::Liberty.Engine.Thorn.ThornEntityType.Compound:
                    component = create_compound(i, entity);
                    break;

                case global::Liberty.Engine.Thorn.ThornEntityType.Monitor:
                    component = create_monitor(i, entity);
                    break;

                case global::Liberty.Engine.Thorn.ThornEntityType.Camera:
                    component = reference ? create_camera_reference(i, entity) : create_camera(i, entity);
                    break;

                case global::Liberty.Engine.Thorn.ThornEntityType.Light:
                    component = reference ? create_light_reference(i, entity) : create_light(i, entity);
                    break;

                case global::Liberty.Engine.Thorn.ThornEntityType.PSys:
                    if (priority != null || RtcSlider.is_enabled("script_particles"))
                    {
                        string? template_name = entity.TemplateName;
                        if (CRuntime.StrICmp(template_name, PlayerShipEngines) == 0)
                        {
                            component = create_player_engine_psys(i, entity);
                        }
                        else if (CRuntime.StrICmp(template_name, PlayerShipHover) != 0 || ShipObject_GetPlayer() != null)
                        {
                            component = create_psys(i, entity);
                        }
                    }
                    break;

                default:
                    break;
            }

            if (component != null)
            {
                component.set_lighting(lit_ambient, lit_dynamic, fog, running_lights);
            }
            components[i] = component;
        }

        for (int i = 0; i < count; i++)
        {
            if (components[i] != null)
            {
                components[i].set_scene((Thorn_Scene?)scene);
                components[i].link(components, count);
            }
        }

        for (int i = 0; i < count; i++)
        {
            if (components[i] != null)
            {
                engine.Bind(i, components[i]);
                components[i].entity_index = i;
            }
        }

        for (int i = 0; i < count; i++)
        {
            Thorn_Component? component = components[i];
            if (component == null)
            {
                continue;
            }

            global::Liberty.Engine.Thorn.ThornEntity? entity = engine.GetEntityData(i);
            if (component.is_background() || IsReference(entity))
            {
                continue;
            }

            global::Liberty.Engine.Thorn.ThornEntityType type = entity.EntityType;
            if (type == global::Liberty.Engine.Thorn.ThornEntityType.Camera)
            {
                global::Liberty.Engine.Thorn.ThornCameraProperties props = ((global::Liberty.Engine.Thorn.ThornCameraEntity)entity).Props;
                component.SetHFov(props.HFov);
                component.SetNearPlaneDistance(props.NearPlane);
                component.SetFarPlaneDistance(props.FarPlane);
            }
            else if (type == global::Liberty.Engine.Thorn.ThornEntityType.Sound)
            {
                component.SetProperties(((global::Liberty.Engine.Thorn.ThornSoundEntity)entity).Props, unchecked((uint)-1));
            }

            if (place_entities)
            {
                if (type == global::Liberty.Engine.Thorn.ThornEntityType.Compound || type == global::Liberty.Engine.Thorn.ThornEntityType.Deformable || type == global::Liberty.Engine.Thorn.ThornEntityType.Camera || type == global::Liberty.Engine.Thorn.ThornEntityType.Sound
                    || type == global::Liberty.Engine.Thorn.ThornEntityType.PSys)
                {
                    component.SetPosition(entity.Position);
                    component.SetOrientation(entity.Orientation);
                }
                if (type == global::Liberty.Engine.Thorn.ThornEntityType.Deformable)
                {
                    component.SetFloorHeight(((global::Liberty.Engine.Thorn.ThornCompoundEntity)entity).FloorHeight);
                }
            }

            if (type == global::Liberty.Engine.Thorn.ThornEntityType.Marker)
            {
                place_marker(entity, component);
            }
            else if (type == global::Liberty.Engine.Thorn.ThornEntityType.Camera)
            {
                place_camera(entity, component, ((global::Liberty.Engine.Thorn.ThornCameraEntity)entity).Props);
            }
        }
    }

    public bool get_sound_info(int event_id, ScriptSoundInfo info)
    {
        if (engine == null)
        {
            return false;
        }

        global::Liberty.Engine.Thorn.ThornEvent? @event = engine.GetEventData(event_id);
        if (@event.EventType != global::Liberty.Engine.Thorn.ThornEventType.StartSound)
        {
            return false;
        }

        info.start = @event.EventTime;
        info.end = @event.EventTime + (uint)@event.Duration;
        info.loop = (@event.Flags & global::Liberty.Engine.Thorn.ThornFlags.LoopSound) != 0;

        int index = @event.EntityIndex1;
        global::Liberty.Engine.Thorn.ThornEntity? entity = engine.GetEntityData(index);
        if (entity.EntityType != global::Liberty.Engine.Thorn.ThornEntityType.Sound || IsReference(entity))
        {
            return false;
        }

        info.spatial = (entity.Flags & global::Liberty.Engine.Thorn.ThornFlags.Sound3D) != 0;
        if (CRuntime.StrICmp(entity.TemplateName, PlayerShipSound) == 0)
        {
            return false;
        }

        Thorn_Sound? sound = (Thorn_Sound?)components[index];
        if (sound == null)
        {
            return false;
        }
        info.arch = sound.arch;
        info.entity = sound;
        return true;
    }

    public void load_sounds()
    {
        if (engine == null)
        {
            return;
        }

        int count = engine.EventCount;
        for (int i = 0; i < count; i++)
        {
            global::Liberty.Engine.Thorn.ThornEvent? @event = engine.GetEventDataByIndex(i);
            ScriptSoundInfo info = new ScriptSoundInfo();
            info.entity = null;
            info.start = 0;
            info.end = 0;
            if (get_sound_info(@event.EventId, info))
            {
                ScriptSound sound = new ScriptSound();
                sound.info.CopyFrom(info);
                sound.event_id = @event.EventId;
                sound.instance = null;
                sound.loaded = false;
                sounds.push_back(sound);
            }
        }
    }

    public void start_sounds()
    {
        foreach (ScriptSound sound in sounds)
        {
            if (sound.loaded)
            {
                continue;
            }

            Archetype_Client.ISound? arch = sound.info.arch;
            if (arch != null)
            {
                if (!arch.is_streamed())
                {
                    arch.AddRef();
                }
                else
                {
                    SoundParams @params = GetSoundParams(sound.info, 0);
                    Sound.Source? instance = null;
                    Sound_Play(arch, @params, ref instance, true);
                    sound.instance = instance;
                }
            }
            sound.loaded = true;
        }
    }

    public int get_sound_overrun()
    {
        int overrun = 0;
        uint time = engine.CurrentTime;
        foreach (ScriptSound sound in sounds)
        {
            if (sound.info.entity != null && sound.info.entity.is_finished())
            {
                int left = (int)(sound.info.end - time);
                if (left > overrun)
                {
                    overrun = left;
                }
            }
        }
        return overrun;
    }

    public void stop_sounds()
    {
        foreach (ScriptSound sound in sounds)
        {
            if (!sound.loaded)
            {
                continue;
            }

            Archetype_Client.ISound? arch = sound.info.arch;
            if (arch != null)
            {
                if (!arch.is_streamed())
                {
                    arch.Release();
                }
                else if (sound.instance != null)
                {
                    sound.instance.stop();
                    sound.instance.Release();
                    sound.instance = null;
                }
            }
            sound.loaded = false;
        }
    }

    public void remove_sound(Sound.Source? sound)
    {
        if (sound == null)
        {
            return;
        }

        for (StdList<ScriptSound>.Iterator it = sounds.begin(); it != sounds.end(); ++it)
        {
            if (it.Value.instance == sound)
            {
                sounds.erase(it);
                break;
            }
        }
    }

    public Sound.Source? play_sound(uint id, int offset)
    {
        foreach (ScriptSound sound in sounds)
        {
            if (sound.event_id == (int)id)
            {
                if (sound.instance == null)
                {
                    break;
                }
                ((Sound.StreamedSource)sound.instance).start(sound.info.arch, offset);
                sound.loaded = false;
                return sound.instance;
            }
        }

        Sound.Source? instance = null;
        ScriptSoundInfo info = new ScriptSoundInfo();
        if (get_sound_info((int)id, info))
        {
            SoundParams @params = GetSoundParams(info, offset);
            Sound_Play(info.arch, @params, ref instance, false);
        }
        return instance;
    }

    public void start(global::Liberty.Engine.Thorn.ThornPlayer? engine, string? name, int binding_method, bool looping, bool keep_script, bool place_entities, int camera_priority, bool fade_out, string? trigger, bool room_props, bool sequence_volume)
    {
        this.engine = engine;
        this.binding_method = binding_method;
        this.looping = looping;
        this.keep_script = keep_script;
        this.place_entities = place_entities;
        this.camera_priority = camera_priority;
        this.room_props = room_props;
        this.fade_out = fade_out;
        faded = false;
        this.sequence_volume = sequence_volume;
        malloc_strcpy(ref this.trigger, trigger);
        malloc_strfree(ref this.name);
        malloc_strcpy(ref this.name, name);

        if (engine != null)
        {
            duration = engine.Duration;
            create_components();
            load_sounds();
            start_sounds();
            engine.Looping = looping;
            engine.Start(0);
            engine.Update(0);
        }
    }

    public bool update(int ms)
    {
        if (engine == null)
        {
            done = true;
            return done;
        }

        if (!done)
        {
            if (!finished)
            {
                engine.Update(ms + get_sound_overrun());
                uint time = engine.CurrentTime;
                if (!looping && time >= duration)
                {
                    done = true;
                }
                if (fade_out && !faded)
                {
                    float seconds = (float)((duration - time) * 0.001);
                    if (seconds <= fadeTime)
                    {
                        if (seconds > 0.0)
                        {
                            FadeToBlack_Fade(1.0f, (float)(1.0 / seconds));
                        }
                        else
                        {
                            FadeToBlack_SetAlpha(1.0f);
                        }
                        faded = true;
                    }
                }
            }
            else
            {
                engine.Update((int)(duration - engine.CurrentTime));
                if (fade_out)
                {
                    FadeToBlack_SetAlpha(1.0f);
                    faded = true;
                }
                done = true;
                finished = false;
            }
        }

        if (done)
        {
            engine.Update(100);
            if (fade_out)
            {
                FadeToBlack_SetAlpha(1.0f);
                faded = true;
            }
        }
        return done;
    }

    public void restart()
    {
        if (engine != null)
        {
            engine.Stop();
            engine.Start(0);
        }
    }

    public void draw(global::Liberty.Engine.Cameras.IRenderCamera? camera)
    {
        for (int i = 0; i < component_count; i++)
        {
            if (components[i] != null)
            {
                components[i].draw(camera);
            }
        }
    }

    public void set_connected(int entity, bool connected)
    {
        sequence.set_object_connected(components[entity].get_instance(), connected);
    }

    public void finish()
    {
        finished = true;
    }

    public void advance(float fraction)
    {
        uint left = duration - engine.CurrentTime;
        if (left != 0)
        {
            int ms = DoubleToInt(global::System.Math.Floor(left * fraction + 0.5));
            if (fraction >= 1.0)
            {
                ms++;
            }
            update(ms);
        }
    }
}

public static partial class Globals
{
    public static int ThornScript_GetAncestor(int instance, int levels)
    {
        for (; levels > 0; levels--)
        {
            instance = DALib.Engine.GetInstanceParent(instance);
        }
        return instance;
    }

    public static void ThornScript_RequestMotionScripts(global::Liberty.Engine.Thorn.ThornPlayer? engine, bool request)
    {
        if (engine == null)
        {
            return;
        }

        int count = engine.EventCount;
        for (int i = 0; i < count; i++)
        {
            global::Liberty.Engine.Thorn.ThornEvent? @event = engine.GetEventDataByIndex(i);
            if (@event.EventType == global::Liberty.Engine.Thorn.ThornEventType.StartMotion)
            {
                string? script_name = ((global::Liberty.Engine.Thorn.ThornMotionEvent)@event).ScriptName;
                if (request)
                {
                    CharacterInfo_GetManager().request_scripts(script_name);
                }
                else
                {
                    CharacterInfo_GetManager().release_scripts(script_name);
                }
            }
        }
    }

    public static void ThornScript_FindBackgroundSounds(global::Liberty.Engine.Thorn.ThornPlayer? engine, ref bool ambient, ref bool music)
    {
        if (!global::System.Runtime.CompilerServices.Unsafe.IsNullRef(ref ambient))
        {
            ambient = false;
        }
        if (!global::System.Runtime.CompilerServices.Unsafe.IsNullRef(ref music))
        {
            music = false;
        }
        if (engine == null)
        {
            return;
        }

        int count = engine.EntityCount;
        for (int i = 0; i < count; i++)
        {
            global::Liberty.Engine.Thorn.ThornEntity? entity = engine.GetEntityData(i);
            if (entity.EntityType != global::Liberty.Engine.Thorn.ThornEntityType.Sound)
            {
                continue;
            }
            if (CRuntime.StrICmp(entity.TemplateName, BackgroundAmbient) == 0)
            {
                if (!global::System.Runtime.CompilerServices.Unsafe.IsNullRef(ref ambient))
                {
                    ambient = true;
                }
            }
            else if (CRuntime.StrICmp(entity.TemplateName, BackgroundMusic) == 0)
            {
                if (!global::System.Runtime.CompilerServices.Unsafe.IsNullRef(ref music))
                {
                    music = true;
                }
            }
        }
    }

    public static void ThornScript_VisitEntities(global::Liberty.Engine.Thorn.ThornPlayer? engine, bool value)
    {
        if (engine == null)
        {
            return;
        }

        int count = engine.EntityCount;
        for (int i = 0; i < count; i++)
        {
            engine.GetEntityData(i);
        }
    }
}

internal static partial class Script_cpp
{
    internal const string SpecialMarkerPrefix = "special/";
    internal const string SpecialCameraPrefix = "camera/";

    internal static bool IsReference(global::Liberty.Engine.Thorn.ThornEntity entity)
    {
        return (entity.Flags & global::Liberty.Engine.Thorn.ThornFlags.EntityReference) != 0;
    }

    internal static bool HasPrefix(string? text, string? prefix)
    {
        return CRuntime.StrICmp(text, prefix, prefix.Length) == 0;
    }

    internal static SoundParams GetSoundParams(ScriptSoundInfo info, int offset)
    {
        SoundParams @params = new SoundParams();
        @params.streamed = info.arch.is_streamed() ? (byte)1 : (byte)0;
        @params.is_3d = info.spatial ? (byte)1 : (byte)0;
        @params.loop = info.loop ? (byte)1 : (byte)0;
        @params.offset = offset;
        return @params;
    }
}
