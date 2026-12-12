using Liberty.Game.Content.MissionScripts;
using static System.FormattableString;

namespace Liberty.Game.Content.Missions;

public class Mission01a : MissionBase
{
    public const string Name = "Mission_01a";

    public bool Docked;

    public Mission01a(uint id, Controllers.CreateParameters? parameters) : base(id, parameters)
    {
        StoryState = 2;
        SaveTextId = 32000;
        HeartbeatSeconds = 1.0f / 30.0f;
        Controllers.SetHeartbeatInterval(this.Id, HeartbeatSeconds);
        NewStateNumber = 3;
        Docked = false;

        IniFileReader ini = new();
        ContentData.OpenIni("Missions\\M01a\\m01a.ini", ini);
        base.ReadIni(ini);
        ini.Close();

        GameApi.GetBaseId(ref ContentModule.Current._firstVisitBase, "Li01_01_Base");
    }

    public override void OnMessage(int message, object? data)
    {
        switch (message)
        {
        case (int)ControllerMessage.BaseEnter:
        {
            base.OnMessage(message, data);

            ControllerArguments arguments = (ControllerArguments)data!;
            if (arguments.Client == OwnerPlayer!.Client && arguments.Id == ContentModule.Current._firstVisitBase && !Docked)
            {
                Docked = true;
                UpdateResult();
            }
            break;
        }

        case (int)ControllerMessage.WriteSave:
        {
            ContentSaveData save = (ContentSaveData)data!;
            if (save.Client == OwnerPlayer!.Client && GameApi.SinglePlayer())
            {
                base.OnMessage(message, data);
                if (Docked)
                {
                    save.File!.WriteLine();
                    save.File!.WriteLine("[Mission01aSave]");
                    save.File!.WriteLine(Invariant($"MissionStateNum = {StateNumber}"));
                    save.File!.WriteLine();
                }
            }
            break;
        }

        case (int)ControllerMessage.CharacterLoaded:
        {
            ContentLoadData load = (ContentLoadData)data!;
            if (load.Client == OwnerPlayer!.Client)
            {
                base.OnMessage(message, data);

                IniFileReader ini = load.Ini!;
                IniFileReader.State state = new();
                ini.GetState(state);
                ini.Reset();
                while (ini.ReadHeader())
                {
                    if (!ini.IsHeader("Mission01aSave"))
                    {
                        continue;
                    }
                    while (ini.ReadValue())
                    {
                        if (ini.IsValue("MissionStateNum"))
                        {
                            int value = ini.GetValueInt(0);
                            StateNumber = value;
                            NewStateNumber = value;
                            if (value != 3)
                            {
                                UpdateObjectives();
                            }
                        }
                    }
                }
                ini.SetState(state);
            }
            break;
        }

        default:
            base.OnMessage(message, data);
            break;
        }
    }
}
