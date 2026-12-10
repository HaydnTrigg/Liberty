
namespace Liberty.Game.Content;
using static Liberty.Game.Content.ActionsMission_cpp;

public partial class Act_ChangeState
{
    public Act_ChangeState(MissionBase? mission) : base(mission)
    {
        state = -1;
        text = 1;
    }

    public override void read(INI_Reader ini)
    {
        state = mission.parse_state(ini.get_value_string(0));
        if (!ini.is_value_empty(1))
        {
            text = ini.get_value_int(1);
        }
    }

    public override bool execute()
    {
        mission.set_result(state, text);
        return true;
    }
}

public partial class Act_Save
{
    public Act_Save(MissionBase? mission) : base(mission)
    {
        text = 1;
    }

    public override void read(INI_Reader ini)
    {
        save.id = CreateID(ini.get_value_string(0));
        if (!ini.is_value_empty(1))
        {
            text = (uint)ini.get_value_int(1);
        }
    }

    public override bool execute()
    {
        mission.at_save_point = true;
        mission.save_trigger = save;

        FmtStr message = new();
        message.begin_mad_lib(IDS_GAME_SAVED);
        message.end_mad_lib();
        Pub.Player.DisplayMissionMessage(mission.owner_client, message, MISSION_MESSAGE_OBJECTIVE, true);
        Pub.Save(mission.owner_client, text);
        return true;
    }
}

public partial class Act_ActTrig
{
    public Act_ActTrig(MissionBase? mission) : base(mission)
    {
        target = new("");
    }

    public override void read(INI_Reader ini)
    {
        target.id = CreateID(ini.get_value_string(0));
    }

    public override bool execute()
    {
        mission.pending_triggers.insert(new StdPair<uint, uint>(target.id, trigger.id));
        return true;
    }
}

public partial class Act_DeactTrig
{
    public Act_DeactTrig(MissionBase? mission) : base(mission)
    {
        target = new("");
    }

    public override void read(INI_Reader ini)
    {
        target.id = CreateID(ini.get_value_string(0));
    }

    public override bool execute()
    {
        mission.deactivate_trigger(target.id);
        return true;
    }
}

public partial class Act_DebugMsg
{
    public Act_DebugMsg(MissionBase? mission) : base(mission)
    {
        text = "";
    }

    public override void read(INI_Reader ini)
    {
        text = ini.get_value_string();
    }

    public override bool execute()
    {
        return true;
    }
}

public partial class Act_AddAmbient
{
    public Act_AddAmbient(MissionBase? mission) : base(mission)
    {
    }

    public override void read(INI_Reader ini)
    {
        scene.script = Text.Fit(ini.get_value_string(0), 127);
        Pub.GetBaseID(ref scene.@base, ini.get_value_string(2));
        scene.room = Pub.GF.FindLocation(scene.@base, ini.get_value_string(1));
    }

    public override bool execute()
    {
        AmbientScriptDescription description = new();
        description.room = scene.room;
        description.loop = false;
        description.name = scene.script;
        description.client = mission.owner_client;

        scene.ambient = Pub.GF.AmbientScriptCreate(description);
        mission.ambi_scenes.push_back(scene.Clone());
        return true;
    }
}

public partial class Act_RemoveAmbient
{
    public Act_RemoveAmbient(MissionBase? mission) : base(mission)
    {
    }

    public override void read(INI_Reader ini)
    {
        script = ini.get_value_string(0);
    }

    public override bool execute()
    {
        for (StdList<MissionAmbiScene>.Iterator it = mission.ambi_scenes.begin(); it != mission.ambi_scenes.end(); ++it)
        {
            if (CRuntime.StrICmp(it.Value.script, script) == 0)
            {
                Pub.GF.AmbientScriptDestroy(ref it.Value.ambient);
                mission.ambi_scenes.erase(it);
                break;
            }
        }
        return true;
    }
}

public partial class Act_AddRTC
{
    public Act_AddRTC(MissionBase? mission) : base(mission)
    {
        file = "";
        repeatable = false;
    }

    public override void read(INI_Reader ini)
    {
        file = ini.get_value_string(0);
        if (!ini.is_value_empty(1) && CRuntime.StrICmp(ini.get_value_string(1), "repeatable") == 0)
        {
            repeatable = true;
        }
    }

    public override bool execute()
    {
        MissionRtc rtc = new();
        rtc.file = Text.Fit(file, 127);
        rtc.repeatable = repeatable;
        mission.start_rtc(rtc);
        mission.rtcs.push_back(rtc);
        return true;
    }
}

public partial class Act_RemoveRTC
{
    public Act_RemoveRTC(MissionBase? mission) : base(mission)
    {
        rtc = "";
    }

    public override void read(INI_Reader ini)
    {
        rtc = ini.get_value_string(0);
    }

    public override bool execute()
    {
        mission.end_rtc(rtc);
        return true;
    }
}

public partial class Act_DisableFriendlyFire
{
    public Act_DisableFriendlyFire(MissionBase? mission) : base(mission)
    {
    }

    public override void read(INI_Reader ini)
    {
        for (uint i = 0; !ini.is_value_empty(i); i++)
        {
            names.push_back(Text.Fit(ini.get_value_string(i), 47));
        }
    }

    public override bool execute()
    {
        StdList<string> excused = mission.friendly_fire_excused;
        foreach (string name in names)
        {
            bool same(string other) => CRuntime.StrCmp(other, name) == 0;
            if (Std.find_if(excused.begin(), excused.end(), same) == excused.end())
            {
                excused.push_back(name);
            }
        }
        return true;
    }
}

public partial class Act_DisableEnc
{
    public Act_DisableEnc(MissionBase? mission) : base(mission)
    {
        encounter = "";
    }

    public override void read(INI_Reader ini)
    {
        encounter = ini.get_value_string(0);
    }

    public override bool execute()
    {
        foreach (MissionRandomEncounter random in mission.random_encounters)
        {
            if (CRuntime.StrCmp(random.name, encounter) == 0)
            {
                random.enabled = false;
            }
        }
        return true;
    }
}

public partial class Act_EnableEnc
{
    public Act_EnableEnc(MissionBase? mission) : base(mission)
    {
        encounter = "";
    }

    public override void read(INI_Reader ini)
    {
        encounter = ini.get_value_string(0);
    }

    public override bool execute()
    {
        foreach (MissionRandomEncounter random in mission.random_encounters)
        {
            if (CRuntime.StrCmp(random.name, encounter) == 0)
            {
                random.pzr.ptr.reset(random.@params.ptr);
                random.enabled = true;
            }
        }
        return true;
    }
}

public partial class Act_RepChangeRequest
{
    public Act_RepChangeRequest(MissionBase? mission) : base(mission)
    {
    }

    public override void read(INI_Reader ini)
    {
        Pub.GetSystemID(ref request.system, ini.get_value_string(0));

        for (uint i = 1; !ini.is_value_empty(i) && i < 50; i++)
        {
            uint group = unchecked((uint)-1);
            Pub.Reputation.GetReputationGroup(ref group, ini.get_value_string(i));
            request.groups.insert(group);
        }
        request.pending = true;
    }

    public override bool execute()
    {
        mission.rep_request.CopyFrom(request);
        return true;
    }
}

public partial class Act_SetNNHidden
{
    public Act_SetNNHidden(MissionBase? mission) : base(mission)
    {
        show = false;
        objective = new("");
    }

    public override void read(INI_Reader ini)
    {
        objective.id = CreateID(ini.get_value_string(0));
        show = !ini.get_value_bool(1);
    }

    public override bool execute()
    {
        if (objective.id == CreateID("all"))
        {
            mission.hide_objectives();
            return true;
        }

        mission.nav_path.reset();
        return mission.show_objective(objective, show);
    }
}

public partial class Act_SetNNObj
{
    public Act_SetNNObj(MissionBase? mission) : base(mission)
    {
        objective = new("");
        state = 0x3A;
    }

    public override void read(INI_Reader ini)
    {
        objective.id = CreateID(ini.get_value_string(0));
        if (!ini.is_value_empty(1))
        {
            string? kind = ini.get_value_string(1);
            if (CRuntime.StrICmp(kind, "HISTORY") == 0)
            {
                state = 0x12A;
            }
            else if (CRuntime.StrICmp(kind, "OBJECTIVE") == 0)
            {
                state = 0x11A;
            }
            else if (CRuntime.StrICmp(kind, "OBJECTIVE_HISTORY") == 0)
            {
                state = 0x13A;
            }
        }
    }

    public override bool execute()
    {
        mission.nav_path.reset();
        mission.hide_objectives();
        mission.set_objective_state(objective, state);
        mission.show_objective(objective, true);
        mission.update_objectives();
        return true;
    }
}

public partial class Act_SetNNState
{
    public Act_SetNNState(MissionBase? mission) : base(mission)
    {
        objective = new("");
        state = 4;
    }

    public override void read(INI_Reader ini)
    {
        objective.id = CreateID(ini.get_value_string(0));

        string? value = ini.get_value_string(1);
        if (CRuntime.StrICmp("ACTIVE", value) == 0)
        {
            state = 1;
        }
        else if (CRuntime.StrICmp("INACTIVE", value) == 0)
        {
            state = 4;
        }
        else if (CRuntime.StrICmp("COMPLETE", value) == 0)
        {
            state = 3;
        }
        else if (CRuntime.StrICmp("FAILED", value) == 0)
        {
            state = 2;
        }
    }

    public override bool execute()
    {
        mission.set_objective_state(objective, state);
        return true;
    }
}

public partial class Act_GiveNNObjs
{
    public Act_GiveNNObjs(MissionBase? mission) : base(mission)
    {
    }

    public override bool execute()
    {
        mission.update_objectives();
        return true;
    }
}

public partial class Act_NNIds
{
    public Act_NNIds(MissionBase? mission) : base(mission)
    {
        ids = 1;
        type = MISSION_MESSAGE_OBJECTIVE_HISTORY;
    }

    public override void read(INI_Reader ini)
    {
        ids = (uint)ini.get_value_int(0);

        if (!ini.is_value_empty(1))
        {
            string? kind = ini.get_value_string(1);
            if (CRuntime.StrICmp(kind, "OBJECTIVE") == 0)
            {
                type = MISSION_MESSAGE_OBJECTIVE;
            }
            else if (CRuntime.StrICmp(kind, "HISTORY") == 0)
            {
                type = MISSION_MESSAGE_HISTORY;
            }
            else if (CRuntime.StrICmp(kind, "OBJECTIVE_HISTORY") == 0)
            {
                type = MISSION_MESSAGE_OBJECTIVE_HISTORY;
            }
        }
    }

    public override bool execute()
    {
        FmtStr text = new();
        text.begin_mad_lib(ids);
        text.end_mad_lib();
        Pub.Player.DisplayMissionMessage(mission.owner_client, text, type, true);
        return true;
    }
}

public partial class Act_NNPath
{
    public Act_NNPath(MissionBase? mission) : base(mission)
    {
        position = new Vector(0.0f, 0.0f, 0.0f);
        system = 0;
    }

    public override void read(INI_Reader ini)
    {
        path_ids = ini.get_value_int(0);
        arrival_ids = ini.get_value_int(1);

        if (!ini.is_value_empty(4))
        {
            position.X = ini.get_value_float(2);
            position.Y = ini.get_value_float(3);
            position.Z = ini.get_value_float(4);
            if (!ini.is_value_empty(5))
            {
                Pub.GetSystemID(ref system, ini.get_value_string(5));
            }
        }
        else if (!ini.is_value_empty(2))
        {
            @object = ini.get_value_string(2);
            if (!ini.is_value_empty(3))
            {
                Pub.GetSystemID(ref system, ini.get_value_string(3));

                NNPathObjectFinder finder = new(@object);
                if (Pub.System.EnumerateObjects(system, finder) == 0)
                {
                    position = finder.found ? finder.position : new Vector(0.0f, 0.0f, 0.0f);
                }
            }
        }
    }

    public override bool execute()
    {
        if (FindPlayer(mission.owner_client) == null)
        {
            return false;
        }

        SystemInfo? player_system = mission.owner_player.get_system();
        if (player_system == null)
        {
            return false;
        }

        MissionNavPath path = mission.nav_path;
        path.reset();
        path.target_position = position;
        path.owner = mission;
        path.path_ids = path_ids;
        path.arrival_ids = arrival_ids;
        path.target_system = !IsNullID(system) ? system : player_system.get_id();
        if (@object.Length != 0)
        {
            path.target_name = Text.Fit(@object, 47);
        }
        path.path_state = 1;
        path.active = true;
        return true;
    }
}

public partial class Act_SetTitle
{
    public Act_SetTitle(MissionBase? mission) : base(mission)
    {
        text = 0;
    }

    public override void read(INI_Reader ini)
    {
        text = (uint)ini.get_value_int(0);
    }

    public override bool execute()
    {
        mission.mission_title.clear();
        mission.mission_title.begin_mad_lib(text);
        mission.mission_title.end_mad_lib();
        mission.update_objectives();
        return true;
    }
}

public partial class Act_SetOffer
{
    public Act_SetOffer(MissionBase? mission) : base(mission)
    {
        text = 0;
    }

    public override void read(INI_Reader ini)
    {
        text = (uint)ini.get_value_int(0);
    }

    public override bool execute()
    {
        FmtStr offer = mission.mission_offer;
        offer.clear();
        offer.begin_mad_lib(text);
        offer.end_mad_lib();
        if (offer.strid != 1 && offer.strid != 0)
        {
            Pub.Player.DisplayMissionMessage(mission.owner_client, offer, MISSION_MESSAGE_HISTORY, true);
        }
        mission.update_objectives();
        return true;
    }
}

public partial class Act_GCSClamp
{
    public Act_GCSClamp(MissionBase? mission) : base(mission)
    {
        clamp = false;
    }

    public override void read(INI_Reader ini)
    {
        clamp = ini.get_value_bool(0);
    }

    public override bool execute()
    {
        SetGcsDisabled(clamp);
        return true;
    }
}

public partial class Act_HostileClamp
{
    public Act_HostileClamp(MissionBase? mission) : base(mission)
    {
        clamp = true;
    }

    public override void read(INI_Reader ini)
    {
        clamp = !ini.get_value_bool(0);
    }

    public override bool execute()
    {
        SetHostileClamp(clamp);
        return true;
    }
}

public partial class Act_RandomPop
{
    public Act_RandomPop(MissionBase? mission) : base(mission)
    {
    }

    public override void read(INI_Reader ini)
    {
        on = ini.get_value_bool(0);
    }

    public override bool execute()
    {
        SetRandomPop(on);
        return true;
    }
}

public partial class Act_RandomPopSphere
{
    public Act_RandomPopSphere(MissionBase? mission) : base(mission)
    {
        state = 0;
    }

    public override void read(INI_Reader ini)
    {
        center.X = ini.get_value_float(0);
        center.Y = ini.get_value_float(1);
        center.Z = ini.get_value_float(2);
        radius = ini.get_value_float(3);

        string? value = ini.get_value_string(4);
        if (CRuntime.StrICmp(value, "on") == 0)
        {
            state = 0;
        }
        else if (CRuntime.StrICmp(value, "off") == 0)
        {
            state = 1;
        }
    }

    public override bool execute()
    {
        if (state == 0)
        {
            RemoveEncounterZone(0, center, radius);
        }
        else if (state == 1)
        {
            AddEncounterZone(0, center, radius);
        }
        return true;
    }
}

public partial class Act_RpopAttClamp
{
    public Act_RpopAttClamp(MissionBase? mission) : base(mission)
    {
    }

    public override void read(INI_Reader ini)
    {
        on = ini.get_value_bool(0);
    }

    public override bool execute()
    {
        g_att_clamp = on;
        return true;
    }
}

public partial class Act_RpopTLAttacksEnabled
{
    public Act_RpopTLAttacksEnabled(MissionBase? mission) : base(mission)
    {
    }

    public override void read(INI_Reader ini)
    {
        on = ini.get_value_bool(0);
    }

    public override bool execute()
    {
        SetTradelaneAttacks(on);
        return true;
    }
}

internal static partial class ActionsMission_cpp
{
    internal const uint IDS_GAME_SAVED = 0x762;

    public partial class NNPathObjectFinder : Pub.System.SysObjEnumerator
    {
        public NNPathObjectFinder(string name)
        {
            this.name = Text.Fit(name, 47);
            found = false;
        }

        public override bool Invoke(Pub.System.SysObj @object)
        {
            if (found || CRuntime.StrICmp(@object.nickname, name) != 0)
            {
                return true;
            }

            position = @object.position;
            found = true;
            return false;
        }

        public string name;
        public Vector position;
        public bool found;
    }
}
