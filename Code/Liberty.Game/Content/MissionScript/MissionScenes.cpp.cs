
namespace Liberty.Game.Content;
using static Liberty.Game.Content.MissionScenes_cpp;

public partial class MissionBase
{
    public void start_rtc(MissionRtc rtc)
    {
        SceneInfo? scene = new SceneInfo();
        BaseInfo? @base;

        if (FindPlayer(owner_client) != null && (@base = owner_player!.get_base()) != null && scene.load(rtc.file) &&
            @base.@base == scene.@base)
        {
            if (scene.text != 0 && IsNullID(owner_player.get_mission()))
            {
                scene.text = scene.mission_text;
            }
            scene.rtc = NextSerialNumber();
            rtc.scene = @base.start_scene(scene, owner_client, id);
            rtc.info = scene;
        }
        else
        {
        }
    }

    public void end_rtcs()
    {
        BaseInfo? @base = null;

        if (FindPlayer(owner_client) != null)
        {
            @base = owner_player!.get_base();
        }

        foreach (MissionRtc rtc in rtcs)
        {
            if (rtc.info != null)
            {
                if (@base != null && rtc.scene != -1)
                {
                    @base.end_scene(rtc.scene, null);
                    rtc.scene = -1;
                }
                rtc.info = null;
            }
        }

        rtcs.clear();
    }

    public void base_enter(ControllerArgs args)
    {
        foreach (MissionRtc rtc in rtcs)
        {
            if (rtc.scene == -1)
            {
                start_rtc(rtc);
            }
        }

        foreach (MissionAmbiScene script in ambi_scenes)
        {
            if (script.@base == args.id)
            {
                AmbientScriptDescription description = new();

                description.room = script.room;
                description.name = script.script;
                description.loop = false;
                description.client = owner_client;
                script.ambient = Pub.GF.AmbientScriptCreate(description);
            }
        }

        if (!state_loaded && nav_path.active)
        {
            nav_path.plan_path();
            nav_path.send_path_objectives(false, false);
        }
        else if (state_loaded)
        {
            update_objectives();
            state_loaded = false;
        }

        fire_event((int)CONTROLLER_MSG_BASE_ENTER, args);
    }

    public void base_exit(ControllerArgs args)
    {
        BaseInfo? @base = FindBaseInfo(args.id);

        if (@base != null)
        {
            for (StdList<MissionRtc>.Iterator rtc = rtcs.begin(); rtc != rtcs.end();)
            {
                if (rtc.Value.info != null)
                {
                    @base.end_scene(rtc.Value.scene, null);
                    rtc.Value.scene = -1;
                    rtc.Value.info = null;
                }

                if (rtc.Value.played)
                {
                    rtc = rtcs.erase(rtc);
                }
                else
                {
                    ++rtc;
                }
            }
        }

        foreach (MissionAmbiScene script in ambi_scenes)
        {
            script.end_ambient_script();
        }

        fire_event((int)CONTROLLER_MSG_BASE_EXIT, args);
    }

    public void obj_select(ControllerArgs args)
    {
        foreach (MissionRtc rtc in rtcs)
        {
            if (!rtc.played && !rtc.repeatable && FindPlayer(owner_client) != null && rtc.info != null && !rtc.info.actors.empty())
            {
                BaseInfo? @base = owner_player!.get_base();

                if (@base != null)
                {
                    RoomInfo? room = @base.find_room(location);
                    StdList<Character>.Iterator character = default;

                    if (room != null && room.find_character(rtc.info.actors.front().fixture, owner_client, ref character) &&
                        character.Value.handle == args.id)
                    {
                        character.Value.set_behavior(unchecked((uint)-1));
                        rtc.played = true;
                    }
                }
            }
        }

        fire_event((int)CONTROLLER_MSG_GF_OBJ_SELECTED, args);
    }

    public void end_rtc(string file)
    {
        foreach (MissionRtc rtc in rtcs)
        {
            if (CRuntime.StrCmp(rtc.file, file) == 0 && FindPlayer(owner_client) != null)
            {
                BaseInfo? @base = owner_player!.get_base();

                if (@base != null)
                {
                    RoomInfo? room = @base.find_room(location);
                    StdList<Character>.Iterator character = default;

                    if (room != null && rtc.info != null && !rtc.info.actors.empty() && FindPlayer(owner_client) != null &&
                        room.find_character(rtc.info.actors.front().fixture, owner_client, ref character))
                    {
                        character.Value.set_behavior(unchecked((uint)-1));
                    }
                }
                rtc.played = true;
            }
        }
    }

    public void location_exit(ControllerArgs args)
    {
        if (FindPlayer(owner_client) == null)
        {
            return;
        }

        BaseInfo? @base = owner_player!.get_base();

        if (@base != null)
        {
            StdVector<SceneActor> keep = new(() => new SceneActor());

            foreach (MissionRtc rtc in rtcs)
            {
                if (!rtc.played && rtc.info != null && rtc.info.location == args.id)
                {
                    keep.insert(keep.end(), rtc.info.actors.begin(), rtc.info.actors.end());
                }
            }

            for (StdList<MissionRtc>.Iterator rtc = rtcs.begin(); rtc != rtcs.end();)
            {
                if (rtc.Value.played == true && rtc.Value.info != null)
                {
                    @base.end_scene(rtc.Value.scene, keep);
                    rtc.Value.scene = -1;
                    rtc.Value.info = null;
                    rtc = rtcs.erase(rtc);
                }
                else
                {
                    ++rtc;
                }
            }
        }

        fire_event((int)CONTROLLER_MSG_LOCATION_EXIT, args);
    }

    public void on_player_launched(object? data)
    {
        if (((PlayerLaunchedMessage)data!).client != owner_client)
        {
            return;
        }

        foreach (ref Costume costume in player_costumes)
        {
            CostumeHint hint = new();

            hint.costume = costume;
            Pub.Player.LoadHint(owner_client, hint);
        }

        fire_event((int)CONTROLLER_MSG_PLAYER_LAUNCHED, data);
        if (!nav_path.active)
        {
            update_objectives();
        }
        else
        {
            nav_path.plan_path();
            hide_objectives();
            nav_path.send_path_objectives(false, false);
        }
        state_loaded = false;
    }

    public void on_mission_started(object? data)
    {
        uint mission = ((ControllerArgs)data!).id;

        if (FindPlayer(owner_client) != null && owner_player!.ship != null && mission != id)
        {
            MissionRtc replay = new();

            for (StdList<MissionRtc>.Iterator rtc = rtcs.begin(); rtc != rtcs.end(); ++rtc)
            {
                BaseInfo? @base;

                if (rtc.Value.info != null && rtc.Value.info.text != 0 && !rtc.Value.played && (@base = owner_player.get_base()) != null)
                {
                    replay.file = Text.Fit(rtc.Value.file, 127);
                    replay.repeatable = rtc.Value.repeatable;
                    @base.end_scene(rtc.Value.scene, null);
                    rtc.Value.scene = -1;
                    rtc.Value.info = null;
                    rtcs.erase(rtc);
                    break;
                }
            }

            if (!string.IsNullOrEmpty(replay.file))
            {
                start_rtc(replay);
                rtcs.push_back(replay);
            }
        }

        if (mission == 0)
        {
            MissionPlayer? player = find_player(owner_client);

            if (player != null && !player.objectives.empty())
            {
                MissionObjective? objective = player.objectives.front();
                int type = (int)objective!.objective.unknown00;

                objective.set_type(type | 0x30);
                player.set_resending(true);
                player.send_objectives();
                player.set_resending(false);
                objective.set_type(type);
            }
        }
    }
}

internal static partial class MissionScenes_cpp
{
}
