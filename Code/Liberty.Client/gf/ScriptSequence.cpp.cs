
namespace Liberty.Client;
using static Liberty.Client.ScriptSequence_cpp;

public partial class SequenceScript
{
    public SequenceScript()
    {
        script = null;
        engine = null;
        name = null;
        csys.set_identity();
        type = SCRIPT_NEXT;
    }

    protected virtual void Destruct()
    {
        if (script != null)
        {
            script.stop();
        }
        malloc_strfree(ref name);
        ThornScriptDestroy(ref engine);
        script?.Delete();
    }

    public void Delete() => Destruct();

    public ThornScript? load(RoomObject? room, ScriptSequence? sequence)
    {
        if (script != null)
        {
            ThornScriptDestroy(ref engine);
            script.Delete();
            script = null;
            engine = ThornScriptLoad(name);
        }
        script = new ThornScript();
        script.set_owner(room, sequence);
        script.csys.CopyFrom(csys);
        return script;
    }
}

public partial class ScriptSequence
{
    public ScriptSequence()
    {
        binding_method = 0;
        looping = false;
        keep_script = false;
        letterbox = true;
        fade_out = false;
        place_entities = true;
        restore_camera = true;
        fade_ambience = false;
        fade_music = false;
        fixed_fade = false;
        sequence_volume = false;
        restore_player = true;
        freeze_time = true;
        camera_priority = 0;
        room_props = false;
        skippable = true;
        transition = false;
        location = 0;
        rtc = 0;
        callback = null;
        user1 = 0;
        user2 = 0;
        referable = false;
        started = false;
        skipping = false;
        ended = true;
        player_bound = false;
        player = null;
        player_csys.set_identity();
        player_floor_height = 0;
        deformable = null;
        plays_ambient = false;
        plays_music = false;
        room = null;
        scripts = null;
        capacity = 0;
        count = 0;
        current = -1;
        running = false;
        offer_type = 0;
        mission = 0;
        response_type = 0;
        offer_open = false;
        offer_answered = false;
        offer_accepted = false;
        offer_dialog = null;
        info_open = false;
        info_closed = false;
        info_dialog = null;
        name = null;
    }

    protected virtual void Destruct()
    {
        if (!ended)
        {
            end(true);
        }

        if (scripts != null)
        {
            for (int i = scripts.Length - 1; i >= 0; i--)
            {
                scripts[i].Delete();
            }
        }
        scripts = null;

        offer_dialog?.Delete();
        offer_dialog = null;
        malloc_strfree(ref name);

        release_objects();
        foreach (SequenceObject character in characters)
        {
            character.@object?.Delete();
            character.@object = null;
        }
        characters.clear();
    }

    public void Delete() => Destruct();

    public void set_name(string? name)
    {
        malloc_strfree(ref this.name);
        malloc_strcpy(ref this.name, name);
    }

    public void add_script(string? name, int type, Csys csys, global::Liberty.Engine.Thorn.ThornPlayer? engine)
    {
        if (count == capacity)
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: Too many scripts in a sequence, %s skipped\n", "Lancer/gf/ScriptSequence.cpp", 285, name);
            return;
        }
        SequenceScript script = scripts[count];
        malloc_strcpy(ref script.name, name);
        script.type = type;
        script.csys.CopyFrom(csys);
        script.engine = engine != null ? engine : ThornScriptLoad(script.name);
        scriptDuration = script.engine.Duration;
        count++;
    }

    public void set_offer(int type, uint mission, uint response, FmtStr text, FmtStr info)
    {
        offer_type = type;
        this.mission = mission;
        response_type = response;
        offer_text.CopyFrom(text);
        offer_info.CopyFrom(info);
    }

    public void start()
    {
        RefreshLoadingProgress();
        started = true;
        begin();
        start_script(0);
        running = true;
    }

    public void start_script(int index)
    {
        RefreshLoadingProgress();
        current = index;
        SequenceScript entry = scripts[index];
        entry.load(room, this);
        entry.script.bindings = bindings;

        bool last = fade_out;
        if (location != 0 && next_index() >= count)
        {
            last = true;
        }

        entry.script.start(entry.engine, entry.name, binding_method, looping, keep_script, place_entities, camera_priority,
            last, name, room_props, sequence_volume);

        if (transition && skipTransitionScripts && started && skippable)
        {
            skipping = true;
        }

        if (freeze_time)
        {
            Support_FreezeTime();
        }

        if (!player_bound && entry.script.player_bound)
        {
            player_bound = true;
            player_csys.CopyFrom(entry.script.player_csys);
            player_floor_height = entry.script.get_player_floor_height();
            deformable = entry.script.deformable;
            player = entry.script.player;
        }

        if (entry.type == SCRIPT_OFFER)
        {
            bool accept = false;
            bool decline = false;
            for (int i = current + 1; i < count; i++)
            {
                int type = scripts[i].type;
                if (type != SCRIPT_ACCEPTED && type != SCRIPT_DECLINED && type != SCRIPT_INFO && type != SCRIPT_GROUP)
                {
                    break;
                }
                if (type == SCRIPT_ACCEPTED || type == SCRIPT_INFO)
                {
                    accept = true;
                }
                else if (type == SCRIPT_DECLINED)
                {
                    decline = true;
                }
            }
            if (!accept && !decline)
            {
                accept = true;
                decline = true;
            }

            if (!offer_open)
            {
                open_offer(accept, decline);
                if (letterbox)
                {
                    SetLetterbox(false);
                }
                offer_open = true;
                offer_answered = false;
                offer_accepted = false;
            }
        }

        if (entry.type == SCRIPT_INFO && !info_open)
        {
            byte flags = 0;
            int id = 0;
            if (KnowledgeMap_FindObject(offer_info, ref id, ref flags))
            {
                NavMap_SetPendingSystem(id, (flags & KNOWLEDGE_ZONE) != 0);
            }
            info_dialog = (NN_OfferDialog?)Win3D_CreateWindow("ScriptSequence_InfoDialog", "NN_OfferDialog", null, 0);
            info_dialog.open(4, offer_info, true, InfoClosed, this);
            if (letterbox)
            {
                SetLetterbox(false);
            }
            info_open = true;
            info_closed = false;
        }
    }

    public void begin()
    {
        RefreshLoadingProgress();

        BaseCamera camera = room.camera;
        camera_csys.set_transform(camera.get_transform());
        camera_fov = camera.get_fovx();
        camera_znear = camera.get_znear();
        camera_zfar = camera.get_zfar();

        plays_ambient = false;
        plays_music = false;
        for (int i = 0; i < count; i++)
        {
            global::Liberty.Engine.Thorn.ThornPlayer? engine = scripts[i].engine;
            bool ambient = false;
            bool music = false;
            ThornScript_RequestMotionScripts(engine, true);
            ThornScript_FindBackgroundSounds(engine, ref ambient, ref music);
            ThornScript_VisitEntities(engine, true);
            if (ambient)
            {
                plays_ambient = true;
            }
            if (music)
            {
                plays_music = true;
            }
        }

        RefreshLoadingProgress();
        CharacterInfo_GetManager().load_requested_scripts();

        if (fade_ambience && !plays_ambient)
        {
            if (fixed_fade)
            {
                Sound_FadeAmbience(3, FADE_LEVEL, FADE_TIME);
                scriptSequences.set_fade(FADE_LEVEL, FADE_TIME);
            }
            else
            {
                Sound_FadeAmbience(3, DUCKING, DUCKING);
                float level = 0;
                Sound_GetDefaults(ref level, ref global::System.Runtime.CompilerServices.Unsafe.NullRef<float>(), ref global::System.Runtime.CompilerServices.Unsafe.NullRef<float>());
                scriptSequences.fade_volume(level, -1.0f);
            }
        }

        if (fade_music && !plays_music)
        {
            if (fixed_fade)
            {
                Sound_FadeMusic(3, FADE_LEVEL, FADE_TIME);
            }
            else
            {
                Sound_FadeMusic(3, DUCKING, DUCKING);
            }
        }

        if (letterbox)
        {
            Letterbox_Set(1.0f, 3.0f);
            SupportHandler_Set();
            Mouse_SetEnabled(false);
        }
        ended = false;
    }

    public void end(bool aborted)
    {
        if (ended)
        {
            return;
        }

        RefreshLoadingProgress();

        bool leaving = false;
        if (location != 0)
        {
            if (location != SpaceflightLocationID.id)
            {
                if (locationController.is_room_loaded(location))
                {
                    locationController.play_room_sounds(location);
                    locationController.go_to_location_later(location, 0, false);
                }
                else
                {
                    locationController.go_to_location_later(location, 0, true);
                }
            }
            else
            {
                Support_EndInSpaceflight();
            }
            FadeToBlack_SetAlpha(1.0f);
            Support_FreezeTime();
            leaving = true;
        }

        if (restore_player && !leaving && player_bound)
        {
            deformable?.SetPosition(player_csys.pos);
            deformable?.SetOrientation(player_csys.orient);
            player.set_floor_height(player_floor_height);
        }

        if (letterbox && !leaving)
        {
            Letterbox_Set(0.0f, 3.0f);
            SupportHandler_Clear();
            Mouse_SetEnabled(true);
            room.on_sequence_ended();
        }

        if (fade_ambience && !leaving)
        {
            if (fixed_fade)
            {
                Sound_FadeAmbience(3, 0.0f, FADE_TIME);
                scriptSequences.set_fade(0.0f, FADE_TIME);
            }
            else
            {
                Sound_FadeAmbience(3, 0.0f, DUCKING);
                scriptSequences.fade_volume(0.0f, -1.0f);
            }
        }
        if (fade_music && !leaving)
        {
            Sound_FadeMusic(3, 0.0f, fixed_fade ? FADE_TIME : DUCKING);
        }

        if (restore_camera && !leaving)
        {
            BaseCamera_SetTransform(room.camera, camera_csys.get_transform());
            BaseCamera_SetFov(room.camera, camera_fov);
            BaseCamera_SetZNear(room.camera, camera_znear);
            BaseCamera_SetZFar(room.camera, camera_zfar);
        }

        for (int i = 0; i < count; i++)
        {
            global::Liberty.Engine.Thorn.ThornPlayer? engine = scripts[i].engine;
            ThornScript_VisitEntities(engine, false);
            ThornScript_RequestMotionScripts(engine, false);
        }

        ended = true;
        if (rtc != 0)
        {
            Globals.g_pServer.RTCDone(clientID, rtc);
        }
        if (callback != null)
        {
            callback(user1, user2, aborted);
        }
    }

    public void close_offer_dialog()
    {
        if (!offer_open)
        {
            return;
        }

        offer_dialog?.Delete();
        offer_dialog = null;
        if (letterbox)
        {
            SetLetterbox(true);
        }
        scripts[current].script.finish();
        offer_open = false;
    }

    public void close_offer()
    {
        groupMissionSequence = null;
        close_offer_dialog();
    }

    public void open_offer(bool accept, bool decline)
    {
        offer_dialog = (NN_OfferDialog?)Win3D_CreateWindow("ScriptSequence_OfferDialog", "NN_OfferDialog", null, 0);

        FmtStr text = new FmtStr();
        int mode = 0;
        switch (offer_type)
        {
            case 1:
                mode = 1;
                text.CopyFrom(offer_text);
                break;
            case 2:
                mode = 2;
                text.CopyFrom(offer_info);
                break;
            case OFFER_GROUP_MISSION:
                mode = 0;
                text.CopyFrom(offer_text);
                break;
            case 4:
                mode = 3;
                text.CopyFrom(offer_text);
                break;
            default:
                text.CopyFrom(offer_text);
                Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: Invalid offer type %d\n", "Lancer/gf/ScriptSequence.cpp", 629, offer_type);
                break;
        }

        offer_dialog.open(mode, text, !decline, OfferAnswered, this);
    }

    public void add_object(SupportObject? @object, string? name)
    {
        objects.push_back(new SequenceObject { @object = @object, name = name != null ? name : "" });
    }

    public void release_objects()
    {
        foreach (SequenceObject entry in objects)
        {
            entry.@object?.Delete();
            entry.@object = null;
        }
        objects.clear();
    }

    public void set_object_connected(int instance, bool connected)
    {
        foreach (SequenceObject entry in objects)
        {
            if (entry.@object.get_instance() == instance)
            {
                ((PropObject)entry.@object).connected = connected;
                return;
            }
        }
    }

    public void add_character(SupportObject? character, string? name)
    {
        characters.push_back(new SequenceObject { @object = character, name = name != null ? name : "" });
    }

    public SupportObject? find_character(string? name)
    {
        if (name == null)
        {
            return null;
        }

        foreach (SequenceObject entry in characters)
        {
            if (CRuntime.StrICmp(entry.name, name) == 0)
            {
                return entry.@object;
            }
        }
        return null;
    }

    public int find_next(global::System.ReadOnlySpan<int> types, int count)
    {
        int remaining = this.count - current - 1;
        for (int i = 1; i <= remaining; i++)
        {
            int type = scripts[current + i].type;
            for (int j = 0; j < count; j++)
            {
                if (type == types[j])
                {
                    return i;
                }
            }
        }
        return remaining + 1;
    }

    private static int[] next_index_accepted = new int[] { SCRIPT_NEXT, SCRIPT_ACCEPTED, SCRIPT_INFO };

    private static int[] next_index_declined = new int[] { SCRIPT_NEXT, SCRIPT_DECLINED };

    private static int[] next_index_group = new int[] { SCRIPT_NEXT, SCRIPT_GROUP };

    public int next_index()
    {
        int step = 0;
        switch (scripts[current].type)
        {
            case SCRIPT_NEXT:
                step = 1;
                break;

            case SCRIPT_OFFER:
                if (offer_answered)
                {
                    if (!offer_accepted)
                    {
                        step = find_next(next_index_declined, 2);
                    }
                    else if (SinglePlayer() || offer_type != OFFER_GROUP_MISSION)
                    {
                        step = find_next(next_index_accepted, 3);
                    }
                    else if (groupMissionOffer != 0)
                    {
                        step = groupMissionLeader != clientID ? find_next(next_index_group, 2) : find_next(next_index_accepted, 3);
                    }
                }
                break;

            case SCRIPT_ACCEPTED:
                step = find_next(next_index_accepted, 3);
                break;

            case SCRIPT_DECLINED:
                step = find_next(next_index_declined, 2);
                break;

            case SCRIPT_INFO:
                if (info_closed)
                {
                    step = find_next(next_index_accepted, 3);
                }
                break;

            case SCRIPT_GROUP:
                step = find_next(next_index_group, 2);
                break;

            default:
                break;
        }
        return current + step;
    }

    public bool update(int ms)
    {
        if (!started)
        {
            return false;
        }
        if (!running)
        {
            return true;
        }

        bool done = false;
        while (skipping && !done)
        {
            scripts[current].script.finish();
            scripts[current].script.update(0);
            done = NextScript(this);
            if (!done)
            {
                int type = scripts[current].type;
                if (type == SCRIPT_OFFER || type == SCRIPT_INFO)
                {
                    skipping = false;
                }
                start_script(current);
            }
        }

        if (!done && scripts[current].script.update(ms))
        {
            done = NextScript(this);
            if (!done)
            {
                start_script(current);
            }
        }

        if (done)
        {
            end(false);
            current = -1;
            running = false;
        }
        return !running;
    }

    public void restart()
    {
        scripts[current].script.restart();
        started = true;
    }

    public void advance(float fraction)
    {
        if (started)
        {
            scripts[current].script.advance(fraction);
        }
    }
}

public partial class ScriptSequenceController
{
    protected virtual void Destruct()
    {
        clear();
        Event.Handler.Destruct(this);
    }

    public void Delete() => Destruct();

    public void init()
    {
        ((Event.Handler)this).add(USER_CANCEL);
    }

    public void shutdown()
    {
        clear();
        ((Event.Handler)this).remove(USER_CANCEL);
    }

    public ScriptSequence? create(RoomObject? room, bool referable)
    {
        ScriptSequence sequence = new ScriptSequence();
        sequence.scripts = Arrays.New<SequenceScript>(MAX_SEQUENCE_SCRIPTS);
        sequence.capacity = MAX_SEQUENCE_SCRIPTS;
        sequence.count = 0;
        sequence.room = room;
        sequence.referable = referable;
        sequences.push_back(sequence);
        return sequence;
    }

    public void update(int ms)
    {
        for (StdList<ScriptSequence?>.Iterator it = sequences.begin(); it != sequences.end();)
        {
            ScriptSequence? sequence = it.Value;
            if (sequence.update(ms))
            {
                sequence.Delete();
                it = sequences.erase(it);
            }
            else
            {
                ++it;
            }
        }

        if (!update_volume((float)(ms * 0.001)))
        {
            return;
        }

        foreach (ScriptSequence? sequence in sequences)
        {
            if (!sequence.sequence_volume || sequence.current == -1)
            {
                continue;
            }

            ThornScript? script = sequence.scripts[sequence.current].script;
            if (script == null)
            {
                continue;
            }
            for (int i = 0; i < script.component_count; i++)
            {
                if (script.components[i] != null)
                {
                    script.components[i].update_sound();
                }
            }
        }
    }

    public void draw(RoomObject? room, global::Liberty.Engine.Cameras.IRenderCamera? camera)
    {
        foreach (ScriptSequence? sequence in sequences)
        {
            if (sequence.room == room && sequence.started)
            {
                sequence.scripts[sequence.current].script.draw(camera);
            }
        }
    }

    public Thorn_Component? find(global::Liberty.Engine.Thorn.ThornEntityType type, string? label)
    {
        foreach (ScriptSequence? sequence in sequences)
        {
            if (!sequence.referable || sequence.current == -1)
            {
                continue;
            }

            ThornScript? script = sequence.scripts[sequence.current].script;
            if (script == null)
            {
                continue;
            }
            Thorn_Component? component = script.find(type, label);
            if (component != null)
            {
                return component;
            }
        }
        return null;
    }

    public virtual bool handle(int @event)
    {
        if (@event != USER_CANCEL)
        {
            return false;
        }

        bool skipped = false;
        foreach (ScriptSequence? sequence in sequences)
        {
            if (sequence.letterbox)
            {
                if (sequence.started && sequence.skippable)
                {
                    sequence.skipping = true;
                }
                skipped = true;
            }
        }
        if (!skipped)
        {
            return false;
        }

        ArrivalText_Finish();
        return true;
    }

    public bool all_skippable()
    {
        foreach (ScriptSequence? sequence in sequences)
        {
            if (sequence.letterbox && !sequence.skippable)
            {
                return false;
            }
        }
        return true;
    }

    public void destroy(ScriptSequence? sequence)
    {
        for (StdList<ScriptSequence?>.Iterator it = sequences.begin(); it != sequences.end(); ++it)
        {
            if (it.Value == sequence)
            {
                sequence.Delete();
                sequences.erase(it);
                return;
            }
        }
    }

    public void clear()
    {
        for (StdList<ScriptSequence?>.Iterator it = sequences.begin(); it != sequences.end();)
        {
            it.Value.Delete();
            it = sequences.erase(it);
        }
    }

    public static float default_fade_time()
    {
        float time = 0;
        Sound_GetDefaults(ref global::System.Runtime.CompilerServices.Unsafe.NullRef<float>(), ref global::System.Runtime.CompilerServices.Unsafe.NullRef<float>(), ref time);
        return time;
    }

    public void set_volume(float volume)
    {
        this.volume = volume;
        target_volume = volume;
        fade_rate = 0;
        volume_changed = true;
    }

    public void fade_volume(float target, float seconds)
    {
        if (seconds < 0.0)
        {
            Sound_GetDefaults(ref global::System.Runtime.CompilerServices.Unsafe.NullRef<float>(), ref seconds, ref global::System.Runtime.CompilerServices.Unsafe.NullRef<float>());
        }
        target_volume = target;
        if (seconds > 0.0)
        {
            fade_rate = (float)(global::System.Math.Abs((double)(target - volume)) / seconds);
        }
        else
        {
            fade_rate = 1000000.0f;
        }
    }

    public bool update_volume(float dt)
    {
        if (volume != target_volume && fade_rate != 0.0)
        {
            if (volume < target_volume)
            {
                volume += dt * fade_rate;
                if (volume > target_volume)
                {
                    volume = target_volume;
                }
            }
            else if (volume > target_volume)
            {
                volume -= dt * fade_rate;
                if (volume < target_volume)
                {
                    volume = target_volume;
                }
            }
        }

        bool changed = volume != last_volume || volume_changed;
        last_volume = volume;
        volume_changed = false;
        return changed;
    }
}

public static partial class Globals
{
    public static void ScriptSequence_SetTransitions(float value)
    {
        skipTransitionScripts = !(value >= 0.5);
    }

    public static bool ScriptSequence_GetTransitions()
    {
        return skipTransitionScripts;
    }
}

internal static partial class ScriptSequence_cpp
{
    internal const int MAX_SEQUENCE_SCRIPTS = 32;
    internal const float FADE_LEVEL = -20.0f;
    internal const float FADE_TIME = 2.5f;
    internal const float DUCKING = 1e10f;
    internal const byte KNOWLEDGE_ZONE = 0x20;
    internal const int OFFER_GROUP_MISSION = 3;
    internal static bool skipTransitionScripts = false;

    internal static void SetLetterbox(bool on)
    {
        Letterbox_Set(on ? 1.0f : 0.0f, 3.0f);
        Mouse_SetEnabled(!on);
    }

    internal static void OfferAnswered(object? user, int result)
    {
        ScriptSequence sequence = (ScriptSequence)user;
        bool group_mission = !SinglePlayer() && sequence.offer_type == OFFER_GROUP_MISSION;

        if (result == 0)
        {
            if (!sequence.offer_answered)
            {
                sequence.offer_answered = true;
                sequence.offer_accepted = true;
                if (!group_mission || groupMissionOffer == 0)
                {
                    if (group_mission)
                    {
                        groupMissionSequence = sequence;
                    }
                    Globals.g_pServer.MissionResponse(sequence.mission, sequence.response_type, sequence.offer_accepted, clientID);
                }
            }
            if (!group_mission || groupMissionOffer != 0)
            {
                sequence.close_offer_dialog();
            }
        }
        else if (result == 1)
        {
            if (!sequence.offer_answered)
            {
                sequence.offer_answered = true;
                sequence.offer_accepted = false;
                Globals.g_pServer.MissionResponse(sequence.mission, sequence.response_type, false, clientID);
            }
            sequence.close_offer_dialog();
        }
    }

    internal static void InfoClosed(object? user, int result)
    {
        ScriptSequence sequence = (ScriptSequence)user;
        sequence.info_closed = true;
        if (sequence.info_open)
        {
            sequence.info_dialog?.Delete();
            sequence.info_dialog = null;
            if (sequence.letterbox)
            {
                SetLetterbox(true);
            }
            sequence.scripts[sequence.current].script.finish();
            sequence.info_open = false;
        }
    }

    internal static bool NextScript(ScriptSequence sequence)
    {
        sequence.scripts[sequence.current].stop();
        sequence.current = sequence.next_index();
        if (sequence.current >= sequence.count)
        {
            sequence.current = -1;
            return true;
        }
        return false;
    }
}
