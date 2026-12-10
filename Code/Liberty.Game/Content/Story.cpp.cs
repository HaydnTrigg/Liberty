
namespace Liberty.Game.Content;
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
        mission = NO_MISSION!;
        Pub.Player.SetMoneyNeededToNextRank(client, 0);
        Pub.Controller.SetHeartbeatInterval(this.id, 5.0f);
    }

    protected override void Destruct()
    {
        base.Destruct();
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
                        s_mission = CreateMission(this.mission, parms, Pub.Controller.PRIORITY.PRIORITY_ABOVE_NORMAL);
                        SendContentMessage(s_mission, CONTENT_MSG_MISSION_START, null);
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

    public void save(CFile? file)
    {
        CFile.fprintf(file!, "[%s]\n", KEY_STORYINFO);
        CFile.fprintf(file!, "%s = %s\n", KEY_SHIP_BOUGHT, ship_bought ? "true" : "false");

        if (state != 0 || CRuntime.StrICmp(mission, NO_MISSION) != 0)
        {
            CFile.fprintf(file!, "%s = %s\n", KEY_MISSION, mission);
            CFile.fprintf(file!, "%s = %d\n", KEY_MISSIONNUM, state);
            CFile.fprintf(file!, "%s = %f\n", KEY_DELTA_WORTH, next_worth);
        }

        CFile.fprintf(file!, "%s = %d\n", KEY_DEBUG, g_story_debug ? 1 : 0);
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
                    mission = Text.Fit(ini.get_value_string(0), 31);
                    if (CRuntime.StrICmp(mission, NO_MISSION) != 0)
                    {
                        GenericMissionCreateParms parms = new();
                        if (CRuntime.StrICmp(mission, GenericMission.NAME) == 0)
                        {
                            parms.file = Text.Fit(ini.get_value_string(1), 63);
                        }
                        parms.owner = this;
                        parms.client = client;
                        s_mission = CreateMission(mission, parms, Pub.Controller.PRIORITY.PRIORITY_NORMAL);
                    }
                }
                else if (ini.is_value(KEY_MISSIONNUM))
                {
                    set_state(ini.get_value_int(0), false);

                    if (!IsNullID(s_mission))
                    {
                        ContentLoadData message = new();
                        message.client = client;
                        message.ini = ini;
                        Pub.Controller._SendMessage(s_mission, (int)CONTROLLER_MSG_CHARACTER_LOADED, message);
                        SendContentMessage(s_mission, CONTENT_MSG_MISSION_START, null);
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
                else if (ini.is_value(KEY_DEBUG))
                {
                    g_story_debug = ini.get_value_bool(0);
                }
            }
        }

        ini.set_state(position);
    }

    public void start_mission(int state, string? name)
    {
        mission = Text.Fit(name, 31);
        next_worth = NO_WORTH;
        Pub.Player.SetMoneyNeededToNextRank(client, 0);
        set_state(state, true);

        MissionCreateParms parms = new();
        parms.owner = this;
        parms.client = client;
        s_mission = CreateMission(mission, parms, Pub.Controller.PRIORITY.PRIORITY_ABOVE_NORMAL);
        SendContentMessage(s_mission, CONTENT_MSG_MISSION_START, null);
    }

    public void end_mission(uint mission, int state)
    {
        this.mission = NO_MISSION!;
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
    internal static readonly string? KEY_STORYINFO = "StoryInfo";
    internal static readonly string? KEY_SHIP_BOUGHT = "ship_bought";
    internal static readonly string? KEY_MISSION = "Mission";
    internal static readonly string? KEY_MISSIONNUM = "MissionNum";
    internal static readonly string? KEY_DELTA_WORTH = "delta_worth";
    internal static readonly string? KEY_DEBUG = "debug";
    internal static readonly string? NO_MISSION = "No_Mission";
    internal const float NO_WORTH = -1.0f;
    internal const float BOUNTY_HUNTER_PENALTY = -0.2f;
    internal static uint s_mission = 0;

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
