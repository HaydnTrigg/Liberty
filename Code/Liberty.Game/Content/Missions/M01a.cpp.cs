
namespace Liberty.Game.Content;
using System.IO;
using static System.FormattableString;

public partial class Mission01a
{
    public Mission01a(uint id, Pub.Controller.CreateParms? parms) : base(id, parms)
    {
        story_state = 2;
        save_strid = 32000;
        heartbeat = 1.0f / 30.0f;
        Pub.Controller.SetHeartbeatInterval(this.id, heartbeat);
        new_state_num = 3;
        docked = false;

        INI_Reader ini = new();
        OpenDataIni("Missions\\M01a\\m01a.ini", ini);
        base.read_ini(ini);
        ini.close();

        Pub.GetBaseID(ref ContentModule.Current.li01_01_base, "Li01_01_Base");
    }

    public override void on_message(int message, object? data)
    {
        switch (message)
        {
        case (int)CONTROLLER_MSG_BASE_ENTER:
        {
            base.on_message(message, data);

            ControllerArgs args = (ControllerArgs)data!;
            if (args.client == owner_player!.client && args.id == ContentModule.Current.li01_01_base && !docked)
            {
                docked = true;
                update_result();
            }
            break;
        }

        case (int)CONTROLLER_MSG_WRITE_SAVE:
        {
            ContentSaveData save = (ContentSaveData)data!;
            if (save.client == owner_player!.client && Pub.SinglePlayer())
            {
                base.on_message(message, data);
                if (docked)
                {
                    save.file!.WriteLine();
                    save.file!.WriteLine("[Mission01aSave]");
                    save.file!.WriteLine(Invariant($"MissionStateNum = {state_num}"));
                    save.file!.WriteLine();
                }
            }
            break;
        }

        case (int)CONTROLLER_MSG_CHARACTER_LOADED:
        {
            ContentLoadData load = (ContentLoadData)data!;
            if (load.client == owner_player!.client)
            {
                base.on_message(message, data);

                INI_Reader ini = load.ini!;
                INI_Reader.State state = new();
                ini.get_state(state);
                ini.reset();
                while (ini.read_header())
                {
                    if (!ini.is_header("Mission01aSave"))
                    {
                        continue;
                    }
                    while (ini.read_value())
                    {
                        if (ini.is_value("MissionStateNum"))
                        {
                            int value = ini.get_value_int(0);
                            state_num = value;
                            new_state_num = value;
                            if (value != 3)
                            {
                                update_objectives();
                            }
                        }
                    }
                }
                ini.set_state(state);
            }
            break;
        }

        default:
            base.on_message(message, data);
            break;
        }
    }
}

public sealed partial class ContentModule
{
    internal uint li01_01_base;
}
