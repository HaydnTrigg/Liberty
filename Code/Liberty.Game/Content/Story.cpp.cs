
namespace Liberty.Game.Content;
using System;
using System.IO;
using static System.FormattableString;
using static Liberty.Game.Content.Story_cpp;

public partial class Story
{
    public Story(uint id, Pub.Controller.CreateParms? parms)
    {
        this.id = id;
        client = ((MissionCreateParms)parms!).client;
        set_state(0, false);
        next_worth = NO_WORTH;
        ship_bought = false;
        mission = NO_MISSION;
        Pub.Player.SetMoneyNeededToNextRank(client, 0);
        Pub.Controller.SetHeartbeatInterval(this.id, 5.0f);
    }

    public void check_next_mission()
    {
        MPlayer? player = FindPlayer(client);
        if (player == null || player.get_worth() < next_worth || !IsNullID(player.get_mission()))
        {
            return;
        }

        switch (state)
        {
            case 5:
                start_mission(7, "Mission_02");
                break;
            case 9:
                start_mission(10, "Mission_03");
                break;
            case 12:
                start_mission(13, "Mission_04");
                break;
            case 15:
                start_mission(16, "Mission_05");
                break;
            case 18:
                start_mission(19, "Mission_06");
                break;
            case 21:
                start_mission(22, "Mission_07");
                break;
            case 24:
                start_mission(25, "Mission_08");
                break;
            case 27:
                start_mission(28, "Mission_09");
                break;
            case 30:
                start_mission(31, "Mission_10");
                break;
            case 33:
                start_mission(34, "Mission_11");
                break;
            case 36:
                start_mission(37, "Mission_12");
                break;
            case 39:
                start_mission(40, "Mission_13");
                break;
        }
    }

    public override void handle_message(int message, object? data)
    {
        switch (message)
        {
            case (int)CONTROLLER_MSG_PLAYER_CHANGED:
                if (next_worth != NO_WORTH && state != STORY_STATE_END && client == (uint)data!)
                {
                    check_next_mission();
                }
                break;

            case (int)CONTROLLER_MSG_WRITE_SAVE:
            {
                ContentSaveData save_data = (ContentSaveData)data!;
                if (save_data.client == client)
                {
                    save(save_data.file);
                }
                break;
            }

            case (int)CONTROLLER_MSG_CHARACTER_LOADED:
            {
                ContentLoadData load_data = (ContentLoadData)data!;
                if (load_data.client == client)
                {
                    load(load_data.ini!);
                }
                break;
            }

            case (int)CONTROLLER_MSG_SHIP_CHANGED:
                if (FindPlayer(client) != null && state >= 15 && state < 23 && client == (uint)data!
                    && !ship_bought)
                {
                    set_ship_bought();
                }
                break;

            case CONTENT_MSG_MISSION_STARTED:
            {
                ControllerArgs args = (ControllerArgs)data!;
                if (next_worth != NO_WORTH && state != STORY_STATE_END && args.client == client && IsNullID(args.id))
                {
                    check_next_mission();
                }
                break;
            }
        }
    }

    public virtual void mission_event(int @event, int state, uint mission)
    {
        switch (@event)
        {
            case MISSION_EVENT_STATE:
                set_state(state, true);
                if (state == 23)
                {
                    set_ship_bought();
                }
                break;

            case MISSION_EVENT_END:
                switch (state)
                {
                    case 2:
                    {
                        Pub.Controller.Destroy(mission);
                        set_state(3, true);
                        set_state(4, true);
                        this.mission = "Mission_01b";

                        MissionCreateParms parms = new();
                        parms.owner = this;
                        parms.client = client;
                        ContentModule.Current.s_mission = CreateMission(this.mission, parms, Pub.Controller.PRIORITY.PRIORITY_ABOVE_NORMAL);
                        SendContentMessage(ContentModule.Current.s_mission, CONTENT_MSG_MISSION_START, null);
                        break;
                    }
                    case 4:
                        end_mission(mission, 5);
                        break;
                    case 8:
                        end_mission(mission, 9);
                        break;
                    case 11:
                        end_mission(mission, 12);
                        break;
                    case 14:
                        end_mission(mission, 15);
                        break;
                    case 17:
                        end_mission(mission, 18);
                        break;
                    case 20:
                        end_mission(mission, 21);
                        start_mission(22, "Mission_07");
                        break;
                    case 23:
                        end_mission(mission, 24);
                        break;
                    case 26:
                        end_mission(mission, 27);
                        break;
                    case 29:
                        end_mission(mission, 30);
                        start_mission(31, "Mission_10");
                        break;
                    case 32:
                        end_mission(mission, 33);
                        start_mission(34, "Mission_11");
                        break;
                    case 35:
                        end_mission(mission, 36);
                        start_mission(37, "Mission_12");
                        break;
                    case 38:
                        end_mission(mission, 39);
                        start_mission(40, "Mission_13");
                        break;
                    case 41:
                        end_mission(mission, STORY_STATE_END);
                        break;
                }
                break;
        }
    }

    public void save(TextWriter? file)
    {
        file!.WriteLine(Invariant($"[{KEY_STORYINFO}]"));
        file!.WriteLine(Invariant($"{KEY_SHIP_BOUGHT} = {(ship_bought ? "true" : "false")}"));

        if (state != 0 || !string.Equals(mission, NO_MISSION, StringComparison.OrdinalIgnoreCase))
        {
            file!.WriteLine(Invariant($"{KEY_MISSION} = {mission}"));
            file!.WriteLine(Invariant($"{KEY_MISSIONNUM} = {state}"));
            file!.WriteLine(Invariant($"{KEY_DELTA_WORTH} = {next_worth:F6}"));
        }
    }

    public void load(INI_Reader ini)
    {
        INI_Reader.State position = new();
        ini.get_state(position);
        ini.reset();

        set_state(0, false);

        while (ini.read_header())
        {
            if (!ini.is_header(KEY_STORYINFO))
            {
                continue;
            }

            while (ini.read_value())
            {
                if (ini.is_value(KEY_MISSION))
                {
                    mission = ini.get_value_string(0);
                    if (!string.Equals(mission, NO_MISSION, StringComparison.OrdinalIgnoreCase))
                    {
                        GenericMissionCreateParms parms = new();
                        if (string.Equals(mission, GenericMission.NAME, StringComparison.OrdinalIgnoreCase))
                        {
                            parms.file = ini.get_value_string(1);
                        }
                        parms.owner = this;
                        parms.client = client;
                        ContentModule.Current.s_mission = CreateMission(mission, parms, Pub.Controller.PRIORITY.PRIORITY_NORMAL);
                    }
                }
                else if (ini.is_value(KEY_MISSIONNUM))
                {
                    set_state(ini.get_value_int(0), false);

                    if (!IsNullID(ContentModule.Current.s_mission))
                    {
                        ContentLoadData message = new();
                        message.client = client;
                        message.ini = ini;
                        Pub.Controller._SendMessage(ContentModule.Current.s_mission, (int)CONTROLLER_MSG_CHARACTER_LOADED, message);
                        SendContentMessage(ContentModule.Current.s_mission, CONTENT_MSG_MISSION_START, null);
                    }
                }
                else if (ini.is_value(KEY_DELTA_WORTH))
                {
                    next_worth = ini.get_value_float(0);
                    Pub.Player.SetMoneyNeededToNextRank(client, FloatToInt(next_worth));
                }
                else if (ini.is_value(KEY_SHIP_BOUGHT))
                {
                    ship_bought = ini.get_value_bool(0);
                }
            }
        }

        ini.set_state(position);
    }

    public void start_mission(int state, string? name)
    {
        mission = name;
        next_worth = NO_WORTH;
        Pub.Player.SetMoneyNeededToNextRank(client, 0);
        set_state(state, true);

        MissionCreateParms parms = new();
        parms.owner = this;
        parms.client = client;
        ContentModule.Current.s_mission = CreateMission(mission, parms, Pub.Controller.PRIORITY.PRIORITY_ABOVE_NORMAL);
        SendContentMessage(ContentModule.Current.s_mission, CONTENT_MSG_MISSION_START, null);
    }

    public void end_mission(uint mission, int state)
    {
        this.mission = NO_MISSION;
        Pub.Controller.Destroy(mission);
        set_state(state, true);

        MPlayer? player = FindPlayer(client);
        if (player == null)
        {
            return;
        }

        if (state != STORY_STATE_END)
        {
            next_worth = player.get_worth() + GetWorthDelta(state);
            Pub.Player.SetMoneyNeededToNextRank(client, FloatToInt(next_worth));
        }
        else
        {
            player.update_rank();
        }
    }

    public void set_state(int state, bool advance)
    {
        this.state = state;

        MPlayer? player = FindPlayer(client);
        if (player != null)
        {
            player.set_mission_state(state, advance);
        }
    }

    public void set_ship_bought()
    {
        ship_bought = true;

        int rep = -1;
        Pub.Player.GetRep(client, ref rep);
        uint group = unchecked((uint)-1);
        Pub.Reputation.GetReputationGroup(ref group, "gd_bh_grp");
        Pub.Reputation.SetReputation(rep, group, BOUNTY_HUNTER_PENALTY);
    }
}

internal static partial class Story_cpp
{
    internal const string KEY_STORYINFO = "StoryInfo";
    internal const string KEY_SHIP_BOUGHT = "ship_bought";
    internal const string KEY_MISSION = "Mission";
    internal const string KEY_MISSIONNUM = "MissionNum";
    internal const string KEY_DELTA_WORTH = "delta_worth";
    internal const string NO_MISSION = "No_Mission";
    internal const float NO_WORTH = -1.0f;
    internal const float BOUNTY_HUNTER_PENALTY = -0.2f;

    internal static float GetWorthDelta(int state)
    {
        switch (state)
        {
            case 5:
                return 3500.0f;
            case 9:
                return 5200.0f;
            case 12:
                return 7000.0f;
            case 15:
                return 10000.0f;
            case 18:
                return 16000.0f;
            case 24:
                return 36000.0f;
            case 27:
                return 30000.0f;
            default:
                return 0.0f;
        }
    }

    internal static uint CreateMission(string? name, MissionCreateParms parms, Pub.Controller.PRIORITY priority)
    {
        return Pub.Controller.Create("Content.dll", name, parms, priority);
    }
}

public sealed partial class ContentModule
{
    internal uint s_mission = 0;
}
