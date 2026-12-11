
namespace Liberty.Game.Content;
using System.Collections.Generic;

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

        rtcs.Clear();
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
            for (int rtcIndex = 0; rtcIndex < rtcs.Count;)
            {
                if (rtcs[rtcIndex].info != null)
                {
                    @base.end_scene(rtcs[rtcIndex].scene, null);
                    rtcs[rtcIndex].scene = -1;
                    rtcs[rtcIndex].info = null;
                }

                if (rtcs[rtcIndex].played)
                {
                    rtcs.RemoveAt(rtcIndex);
                }
                else
                {
                    ++rtcIndex;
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
            if (!rtc.played && !rtc.repeatable && FindPlayer(owner_client) != null && rtc.info != null && rtc.info.actors.Count != 0)
            {
                BaseInfo? @base = owner_player!.get_base();

                if (@base != null)
                {
                    RoomInfo? room = @base.find_room(location);
                    Character? character = default;

                    if (room != null && room.find_character(rtc.info.actors[0].fixture, owner_client, ref character) &&
                        character.handle == args.id)
                    {
                        character.set_behavior(unchecked((uint)-1));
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
            if (rtc.file == file && FindPlayer(owner_client) != null)
            {
                BaseInfo? @base = owner_player!.get_base();

                if (@base != null)
                {
                    RoomInfo? room = @base.find_room(location);
                    Character? character = default;

                    if (room != null && rtc.info != null && rtc.info.actors.Count != 0 && FindPlayer(owner_client) != null &&
                        room.find_character(rtc.info.actors[0].fixture, owner_client, ref character))
                    {
                        character.set_behavior(unchecked((uint)-1));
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
            List<SceneActor> keep = new();

            foreach (MissionRtc rtc in rtcs)
            {
                if (!rtc.played && rtc.info != null && rtc.info.location == args.id)
                {
                    keep.AddRange(rtc.info.actors);
                }
            }

            for (int rtcIndex = 0; rtcIndex < rtcs.Count;)
            {
                if (rtcs[rtcIndex].played == true && rtcs[rtcIndex].info != null)
                {
                    @base.end_scene(rtcs[rtcIndex].scene, keep);
                    rtcs[rtcIndex].scene = -1;
                    rtcs[rtcIndex].info = null;
                    rtcs.RemoveAt(rtcIndex);
                }
                else
                {
                    ++rtcIndex;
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

        foreach (Costume costume in player_costumes)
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

            for (int rtcIndex = 0; rtcIndex < rtcs.Count; ++rtcIndex)
            {
                BaseInfo? @base;

                if (rtcs[rtcIndex].info != null && rtcs[rtcIndex].info.text != 0 && !rtcs[rtcIndex].played && (@base = owner_player.get_base()) != null)
                {
                    replay.file = rtcs[rtcIndex].file;
                    replay.repeatable = rtcs[rtcIndex].repeatable;
                    @base.end_scene(rtcs[rtcIndex].scene, null);
                    rtcs[rtcIndex].scene = -1;
                    rtcs[rtcIndex].info = null;
                    rtcs.RemoveAt(rtcIndex);
                    break;
                }
            }

            if (!string.IsNullOrEmpty(replay.file))
            {
                start_rtc(replay);
                rtcs.Add(replay);
            }
        }

        if (mission == 0)
        {
            MissionPlayer? player = find_player(owner_client);

            if (player != null && player.objectives.Count > 0)
            {
                MissionObjective? objective = player.objectives.front();
                Pub.Player.ObjectiveKind kind = objective!.objective.kind;
                Pub.Player.ObjectiveChanges changes = objective.objective.changes;

                objective.objective.changes |= Pub.Player.ObjectiveChanges.Queued | Pub.Player.ObjectiveChanges.Logged;
                player.set_resending(true);
                player.send_objectives();
                player.set_resending(false);
                objective.objective.kind = kind;
                objective.objective.changes = changes;
            }
        }
    }
}
