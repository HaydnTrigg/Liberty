
namespace Liberty.Game.Content;
using static Liberty.Game.Content.ActionsComm_cpp;

public partial class Act_SendComm
{
    public Act_SendComm(MissionBase? mission) : base(mission)
    {
        sender = "";
        receiver = "";
        line = 0;
        voice = 0;
        name = 0;
        delay = -1;
    }

    public override void read(INI_Reader ini)
    {
        sender = ini.get_value_string(0);
        receiver = ini.get_value_string(1);
        line = Pub.GetNicknameId(ini.get_value_string(2));

        if (!ini.is_value_empty(3))
        {
            delay = ini.get_value_int(3);
            if (delay < -1 || delay == 0 || delay > 10)
            {
                delay = -1;
            }
        }

        if (!ini.is_value_empty(4))
        {
            Pub.GetVoiceID(ref voice, ini.get_value_string(4));
            if (!ini.is_value_empty(5))
            {
                name = (uint)ini.get_value_int(5);
            }

            if (!ini.is_value_empty(6))
            {
                ReadCommCostume(ini, 6, ref costume);
                if (CRuntime.StrICmp(receiver, PLAYER_NICKNAME) == 0)
                {
                    mission.player_costumes.insert(costume);
                }
            }
        }

        if (ini.is_value_empty(6) && CRuntime.StrICmp(receiver, PLAYER_NICKNAME) == 0)
        {
            ref Costume found = ref mission.find_costume(sender);
            if (!global::System.Runtime.CompilerServices.Unsafe.IsNullRef(ref found))
            {
                mission.player_costumes.insert(found);
            }
        }
    }

    public override bool execute()
    {
        bool anyone = CRuntime.StrICmp(receiver, "anyone") == 0;
        uint sender_id = mission.find_object_id(sender);
        uint receiver_id = mission.find_object_id(receiver);

        if (IsNullID(sender_id) || (IsNullID(receiver_id) && !anyone))
        {
            return false;
        }

        if (FindPlayer(mission.owner_client) == null)
        {
            return true;
        }

        SystemInfo? system = mission.owner_player.get_system();
        if (system == null)
        {
            return true;
        }

        float time = COMM_DELAY;
        if (delay != -1)
        {
            time = (float)delay;
        }
        else if (receiver_id == mission.owner_player.get_ship_id() && !IsNullID(receiver_id))
        {
            time = COMM_DELAY_PLAYER;
        }

        if (costume.head != 0)
        {
            system.send_comm(sender_id, receiver_id, line, voice, name, in costume, time);
        }
        else
        {
            system.send_comm(sender_id, receiver_id, line, 0, 0, in global::System.Runtime.CompilerServices.Unsafe.NullRef<Costume>(), time);
        }
        return true;
    }
}

public partial class Act_EtherComm
{
    public Act_EtherComm(MissionBase? mission) : base(mission)
    {
        sender = "";
        voice = 0;
        name = 0;
        line = 0;
        priority = -1;
    }

    public override void read(INI_Reader ini)
    {
        Pub.GetVoiceID(ref voice, ini.get_value_string(0));
        name = (uint)ini.get_value_int(1);
        sender = ini.get_value_string(2);
        line = Pub.GetNicknameId(ini.get_value_string(3));

        priority = ini.get_value_int(4);
        if (priority < -1 || priority == 0 || priority > 10)
        {
            priority = -1;
        }

        ReadCommCostume(ini, 5, ref costume);
        mission.player_costumes.insert(costume);
    }

    public override bool execute()
    {
        uint ship = mission.find_ship_id(sender);
        float time = COMM_DELAY;

        if (priority != -1)
        {
            time = (float)priority;
        }
        else if (FindPlayer(mission.owner_client) != null && ship == mission.owner_player.get_ship_id() && !IsNullID(ship))
        {
            time = COMM_DELAY_PLAYER;
        }

        Pub.SpaceObj.SendComm(0, ship, voice, in costume, name, ref line, 1, 0, time, true);
        return true;
    }
}

public partial class Act_StartDialog
{
    public Act_StartDialog(MissionBase? mission) : base(mission)
    {
        repeat = -1;
        waiting = false;
    }

    public override void read(INI_Reader ini)
    {
        dialog.id = CreateID(ini.get_value_string(0));

        if (!ini.is_value_empty(1))
        {
            repeat = ini.get_value_int(1);
            if (repeat >= -1 && repeat != 0 && repeat <= 10)
            {
                waiting = true;
            }
            else
            {
                repeat = -1;
            }
        }
    }

    public override bool execute()
    {
        if (waiting)
        {
            MissionTimer timer = new();
            timer.time = (float)repeat;
            timer.action = this;
            mission.timers.push_back(timer);
            waiting = false;
            return true;
        }

        bool started = StartDialog(dialog.id, mission.owner_client);
        if (repeat != -1)
        {
            waiting = true;
        }
        return started;
    }
}

public partial class Act_PlayNN
{
    public Act_PlayNN(MissionBase? mission) : base(mission)
    {
        message = 0;
    }

    public override void read(INI_Reader ini)
    {
        message = Pub.GetNicknameId(ini.get_value_string(0));
    }

    public override bool execute()
    {
        Pub.Player.SendNNMessage(mission.owner_client, message);
        return true;
    }
}

public partial class Act_PopUpDialog
{
    public Act_PopUpDialog(MissionBase? mission) : base(mission)
    {
        title = 1;
        message = 1;
        buttons = 0;
    }

    public override void read(INI_Reader ini)
    {
        title = (uint)ini.get_value_int(0);
        message = (uint)ini.get_value_int(1);

        if (!ini.is_value_empty(2))
        {
            string? kind = ini.get_value_string(2);
            if (CRuntime.StrICmp(kind, "YES_NO") == 0)
            {
                buttons = 3;
            }
            else if (CRuntime.StrICmp(kind, "YES_NO_LATER") == 0)
            {
                buttons = 7;
            }
            else if (CRuntime.StrICmp(kind, "CLOSE") == 0)
            {
                buttons = 8;
            }
        }
    }

    public override bool execute()
    {
        FmtStr title_text = new();
        title_text.begin_mad_lib(title);
        title_text.end_mad_lib();

        FmtStr message_text = new();
        message_text.begin_mad_lib(message);
        message_text.end_mad_lib();

        Pub.Player.PopUpDialog(mission.owner_client, title_text, message_text, buttons);
        return true;
    }
}

public partial class Act_PlayMusic
{
    public Act_PlayMusic(MissionBase? mission) : base(mission)
    {
        cancel = false;
    }

    public override void read(INI_Reader ini)
    {
        if (ini.is_value_empty(0) || CRuntime.StrICmp(ini.get_value_string(0), "no_params") == 0)
        {
            cancel = true;
            return;
        }

        ref uint tracks(uint index)
        {
            switch (index)
            {
                case 0:
                    return ref music.spaceMusic;
                case 1:
                    return ref music.dangerMusic;
                case 2:
                    return ref music.battleMusic;
                default:
                    return ref music.overrideMusic;
            }
        }
        for (uint i = 0; i < 4; i++)
        {
            if (!ini.is_value_empty(i) && CRuntime.StrICmp(ini.get_value_string(i), "none") != 0)
            {
                tracks(i) = Pub.GetNicknameId(ini.get_value_string(i));
            }
        }

        if (!ini.is_value_empty(4) && CRuntime.StrICmp(ini.get_value_string(4), "none") != 0)
        {
            music.crossFadeDuration = ini.get_value_float(4);
        }
        if (!ini.is_value_empty(5) && CRuntime.StrICmp(ini.get_value_string(5), "none") != 0)
        {
            music.playOnce = ini.get_value_bool(5);
        }
    }

    public override bool execute()
    {
        if (cancel)
        {
            Pub.Audio.CancelMusic(mission.owner_client);
        }
        else
        {
            Pub.Audio.SetMusic(mission.owner_client, music);
        }
        return true;
    }
}

public partial class Act_PlaySoundEffect
{
    public Act_PlaySoundEffect(MissionBase? mission) : base(mission)
    {
        sound = 0;
    }

    public override void read(INI_Reader ini)
    {
        sound = Pub.GetNicknameId(ini.get_value_string(0));
    }

    public override bool execute()
    {
        Pub.Audio.PlaySoundEffect(mission.owner_client, sound);
        return true;
    }
}

internal static partial class ActionsComm_cpp
{
    internal const float COMM_DELAY = 0.5f;
    internal const float COMM_DELAY_PLAYER = 1.0f;

    internal static void ReadCommCostume(INI_Reader ini, uint index, ref Costume costume)
    {
        if (CRuntime.StrICmp(ini.get_value_string(index), "NO_HEAD") != 0)
        {
            costume.head = (uint)Pub.GF.GetBodyPart(ini.get_value_string(index), 1);
        }
        else
        {
            costume.head = 0;
        }
        costume.body = (uint)Pub.GF.GetBodyPart(ini.get_value_string(index + 1), 0);

        for (uint i = index + 2; !ini.is_value_empty(i) && costume.accessories < 8; i++)
        {
            costume.accessory[costume.accessories++] = (uint)Pub.GF.GetAccessory(ini.get_value_string(i));
        }
    }
}
