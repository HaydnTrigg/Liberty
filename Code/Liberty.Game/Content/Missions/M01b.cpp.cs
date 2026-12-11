
namespace Liberty.Game.Content;
using System.IO;
using static System.FormattableString;

public partial class Mission01b
{
    public Mission01b(uint id, Pub.Controller.CreateParms? parms) : base(id, parms)
    {
        state_num = 4;
        new_state_num = 4;
        started = false;
        story_state = 4;
        save_strid = 32100;

        INI_Reader ini = new();
        OpenDataIni("Missions\\M01b\\m01b.ini", ini);
        base.read_ini(ini);
        ini.close();
    }

    public override void on_message(int message, object? data)
    {
        switch (message)
        {
        case (int)CONTROLLER_MSG_BASE_ENTER:
        {
            base.on_message(message, data);

            ControllerArgs args = (ControllerArgs)data!;
            if (owner_player!.client == args.client && !started)
            {
                ID_String npc = new();
                owner_player.start_mission(id, 0, in npc, false, 0);
                story!.mission_event(MISSION_EVENT_STATE, story_state, id);
                ContentModule.Current.g_att_clamp = true;
                started = true;

                MissionRtc rtc = new();
                rtc.file = "missions\\m01a\\M001a_s006x_Li01_02_nrml.ini";
                start_rtc(rtc);
                rtcs.Add(rtc);
            }
            break;
        }

        case (int)CONTROLLER_MSG_WRITE_SAVE:
        {
            ContentSaveData save = (ContentSaveData)data!;
            if (save.client == owner_player!.client && Pub.SinglePlayer())
            {
                base.on_message(message, data);
                save.file!.WriteLine();
                save.file!.WriteLine("[Mission01bSave]");
                save.file!.WriteLine(Invariant($"MissionStateNum = {state_num}"));
                save.file!.WriteLine();
            }
            break;
        }

        case (int)CONTROLLER_MSG_CHARACTER_LOADED:
        {
            ContentLoadData saved = (ContentLoadData)data!;
            if (saved.client == owner_player!.client)
            {
                base.on_message(message, data);

                INI_Reader ini = saved.ini!;
                INI_Reader.State state = new();
                ini.get_state(state);
                ini.reset();
                load(ini);
                ini.set_state(state);
                started = true;
            }
            break;
        }

        default:
            base.on_message(message, data);
            break;
        }
    }

    public new void load(INI_Reader ini)
    {
        started = true;

        ID_String npc = new();
        owner_player!.start_mission(id, 0, in npc, false, 0);
        story!.mission_event(MISSION_EVENT_STATE, story_state, id);
        ContentModule.Current.g_att_clamp = true;

        end_rtc("missions\\m01a\\rtc_success.ini");

        while (ini.read_header())
        {
            if (!ini.is_header("Mission01bSave"))
            {
                continue;
            }
            while (ini.read_value())
            {
                if (ini.is_value("MissionStateNum"))
                {
                    new_state_num = ini.get_value_int(0);
                }
            }
        }
    }
}
