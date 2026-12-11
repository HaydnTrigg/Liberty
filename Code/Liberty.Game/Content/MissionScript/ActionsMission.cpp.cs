
namespace Liberty.Game.Content;
using System;
using System.Collections.Generic;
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

    public override void execute()
    {
        mission.set_result(state, text);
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

    public override void execute()
    {
        mission.at_save_point = true;
        mission.save_trigger = save;

        FmtStr message = new();
        message.begin_mad_lib(IDS_GAME_SAVED);
        Pub.Player.DisplayMissionMessage(mission.owner_client, message, MISSION_MESSAGE_OBJECTIVE, true);
        Pub.Save(mission.owner_client, text);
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

    public override void execute()
    {
        mission.pending_triggers.TryAdd(target.id, trigger.id);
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

    public override void execute()
    {
        mission.deactivate_trigger(target.id);
    }
}

public partial class Act_DebugMsg
{
    public Act_DebugMsg(MissionBase? mission) : base(mission)
    {
    }

    public override void read(INI_Reader ini)
    {
    }

    public override void execute()
    {
    }
}

public partial class Act_AddAmbient
{
    public Act_AddAmbient(MissionBase? mission) : base(mission)
    {
    }

    public override void read(INI_Reader ini)
    {
        scene.script = CutText(ini.get_value_string(0), MaxFileNameLength);
        Pub.GetBaseID(ref scene.@base, ini.get_value_string(2));
        scene.room = Pub.GF.FindLocation(scene.@base, ini.get_value_string(1));
    }

    public override void execute()
    {
        AmbientScriptDescription description = new();
        description.room = scene.room;
        description.name = scene.script;
        description.client = mission.owner_client;

        scene.ambient = Pub.GF.AmbientScriptCreate(description);
        mission.ambi_scenes.Add(scene.Clone());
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

    public override void execute()
    {
        for (int index = 0; index < mission.ambi_scenes.Count; ++index)
        {
            if (string.Equals(mission.ambi_scenes[index].script, script, StringComparison.OrdinalIgnoreCase))
            {
                Pub.GF.AmbientScriptDestroy(ref mission.ambi_scenes[index].ambient);
                mission.ambi_scenes.RemoveAt(index);
                break;
            }
        }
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
        if (!ini.is_value_empty(1) && string.Equals(ini.get_value_string(1), "repeatable", StringComparison.OrdinalIgnoreCase))
        {
            repeatable = true;
        }
    }

    public override void execute()
    {
        MissionRtc rtc = new();
        rtc.file = file;
        rtc.repeatable = repeatable;
        mission.start_rtc(rtc);
        mission.rtcs.Add(rtc);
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

    public override void execute()
    {
        mission.end_rtc(rtc);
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
            names.Add(CutText(ini.get_value_string(i), MaxNicknameLength));
        }
    }

    public override void execute()
    {
        List<string> excused = mission.friendly_fire_excused;
        foreach (string name in names)
        {
            if (!excused.Contains(name))
            {
                excused.Add(name);
            }
        }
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

    public override void execute()
    {
        foreach (MissionRandomEncounter random in mission.random_encounters)
        {
            if (random.name == encounter)
            {
                random.enabled = false;
            }
        }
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

    public override void execute()
    {
        foreach (MissionRandomEncounter random in mission.random_encounters)
        {
            if (random.name == encounter)
            {
                random.pzr.reset(random.@params);
                random.enabled = true;
            }
        }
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
            request.groups.AddUnique(group);
        }
        request.pending = true;
    }

    public override void execute()
    {
        mission.rep_request.CopyFrom(request);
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

    public override void execute()
    {
        if (objective.id == CreateID("all"))
        {
            mission.hide_objectives();
            return;
        }

        mission.nav_path.reset();
        mission.show_objective(objective, show);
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
            if (string.Equals(kind, "HISTORY", StringComparison.OrdinalIgnoreCase))
            {
                state = 0x12A;
            }
            else if (string.Equals(kind, "OBJECTIVE", StringComparison.OrdinalIgnoreCase))
            {
                state = 0x11A;
            }
            else if (string.Equals(kind, "OBJECTIVE_HISTORY", StringComparison.OrdinalIgnoreCase))
            {
                state = 0x13A;
            }
        }
    }

    public override void execute()
    {
        mission.nav_path.reset();
        mission.hide_objectives();
        mission.set_objective_state(objective, state);
        mission.show_objective(objective, true);
        mission.update_objectives();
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
        if (string.Equals("ACTIVE", value, StringComparison.OrdinalIgnoreCase))
        {
            state = 1;
        }
        else if (string.Equals("INACTIVE", value, StringComparison.OrdinalIgnoreCase))
        {
            state = 4;
        }
        else if (string.Equals("COMPLETE", value, StringComparison.OrdinalIgnoreCase))
        {
            state = 3;
        }
        else if (string.Equals("FAILED", value, StringComparison.OrdinalIgnoreCase))
        {
            state = 2;
        }
    }

    public override void execute()
    {
        mission.set_objective_state(objective, state);
    }
}

public partial class Act_GiveNNObjs
{
    public Act_GiveNNObjs(MissionBase? mission) : base(mission)
    {
    }

    public override void execute()
    {
        mission.update_objectives();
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
            if (string.Equals(kind, "OBJECTIVE", StringComparison.OrdinalIgnoreCase))
            {
                type = MISSION_MESSAGE_OBJECTIVE;
            }
            else if (string.Equals(kind, "HISTORY", StringComparison.OrdinalIgnoreCase))
            {
                type = MISSION_MESSAGE_HISTORY;
            }
            else if (string.Equals(kind, "OBJECTIVE_HISTORY", StringComparison.OrdinalIgnoreCase))
            {
                type = MISSION_MESSAGE_OBJECTIVE_HISTORY;
            }
        }
    }

    public override void execute()
    {
        FmtStr text = new();
        text.begin_mad_lib(ids);
        Pub.Player.DisplayMissionMessage(mission.owner_client, text, type, true);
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
                if (Pub.System.EnumerateObjects(system, finder))
                {
                    position = finder.found ? finder.position : new Vector(0.0f, 0.0f, 0.0f);
                }
            }
        }
    }

    public override void execute()
    {
        if (FindPlayer(mission.owner_client) == null)
        {
            return;
        }

        SystemInfo? player_system = mission.owner_player.get_system();
        if (player_system == null)
        {
            return;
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
            path.target_name = @object;
        }
        path.path_state = 1;
        path.active = true;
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

    public override void execute()
    {
        mission.mission_title.clear();
        mission.mission_title.begin_mad_lib(text);
        mission.update_objectives();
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

    public override void execute()
    {
        FmtStr offer = mission.mission_offer;
        offer.clear();
        offer.begin_mad_lib(text);
        if (offer.strid != 1 && offer.strid != 0)
        {
            Pub.Player.DisplayMissionMessage(mission.owner_client, offer, MISSION_MESSAGE_HISTORY, true);
        }
        mission.update_objectives();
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

    public override void execute()
    {
        SetGcsDisabled(clamp);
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

    public override void execute()
    {
        SetHostileClamp(clamp);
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

    public override void execute()
    {
        SetRandomPop(on);
    }
}

public partial class Act_RandomPopSphere
{
    public Act_RandomPopSphere(MissionBase? mission) : base(mission)
    {
        on = true;
    }

    public override void read(INI_Reader ini)
    {
        center.X = ini.get_value_float(0);
        center.Y = ini.get_value_float(1);
        center.Z = ini.get_value_float(2);
        radius = ini.get_value_float(3);

        string? value = ini.get_value_string(4);
        if (string.Equals(value, "on", StringComparison.OrdinalIgnoreCase))
        {
            on = true;
        }
        else if (string.Equals(value, "off", StringComparison.OrdinalIgnoreCase))
        {
            on = false;
        }
    }

    public override void execute()
    {
        if (on)
        {
            RemoveEncounterZone(0, center, radius);
        }
        else
        {
            AddEncounterZone(0, center, radius);
        }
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

    public override void execute()
    {
        ContentModule.Current.g_att_clamp = on;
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

    public override void execute()
    {
        SetTradelaneAttacks(on);
    }
}

internal static partial class ActionsMission_cpp
{
    internal const uint IDS_GAME_SAVED = 0x762;

    public partial class NNPathObjectFinder : Pub.System.SysObjEnumerator
    {
        public NNPathObjectFinder(string name)
        {
            this.name = CutText(name, MaxNicknameLength);
            found = false;
        }

        public override bool Invoke(Pub.System.SysObj @object)
        {
            if (found || !string.Equals(@object.nickname, name, StringComparison.OrdinalIgnoreCase))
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
