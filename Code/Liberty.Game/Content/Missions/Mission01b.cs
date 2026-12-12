using Liberty.Game.Content.MissionScripts;
using static System.FormattableString;

namespace Liberty.Game.Content.Missions;

public class Mission01b : MissionBase
{
    public const string Name = "Mission_01b";

    public bool Started;

    public Mission01b(uint id, Controllers.CreateParameters? parameters) : base(id, parameters)
    {
        StateNumber = 4;
        NewStateNumber = 4;
        Started = false;
        StoryState = 4;
        SaveTextId = 32100;

        IniFileReader ini = new();
        ContentData.OpenIni("Missions\\M01b\\m01b.ini", ini);
        base.ReadIni(ini);
        ini.Close();
    }

    public override void OnMessage(int message, object? data)
    {
        switch (message)
        {
        case (int)ControllerMessage.BaseEnter:
        {
            base.OnMessage(message, data);

            ControllerArguments arguments = (ControllerArguments)data!;
            if (OwnerPlayer!.Client == arguments.Client && !Started)
            {
                IdString npc = new();
                OwnerPlayer.StartMission(Id, 0, in npc, false, 0);
                Story!.MissionEvent(MissionOwnerEvent.State, StoryState, Id);
                ContentModule.Current._attackClamp = true;
                Started = true;

                MissionRtc rtc = new();
                rtc.File = "missions\\m01a\\M001a_s006x_Li01_02_nrml.ini";
                StartRtc(rtc);
                Rtcs.Add(rtc);
            }
            break;
        }

        case (int)ControllerMessage.WriteSave:
        {
            ContentSaveData save = (ContentSaveData)data!;
            if (save.Client == OwnerPlayer!.Client && GameApi.SinglePlayer())
            {
                base.OnMessage(message, data);
                save.File!.WriteLine();
                save.File!.WriteLine("[Mission01bSave]");
                save.File!.WriteLine(Invariant($"MissionStateNum = {StateNumber}"));
                save.File!.WriteLine();
            }
            break;
        }

        case (int)ControllerMessage.CharacterLoaded:
        {
            ContentLoadData saved = (ContentLoadData)data!;
            if (saved.Client == OwnerPlayer!.Client)
            {
                base.OnMessage(message, data);

                IniFileReader ini = saved.Ini!;
                IniFileReader.State state = new();
                ini.GetState(state);
                ini.Reset();
                Load(ini);
                ini.SetState(state);
                Started = true;
            }
            break;
        }

        default:
            base.OnMessage(message, data);
            break;
        }
    }

    public new void Load(IniFileReader ini)
    {
        Started = true;

        IdString npc = new();
        OwnerPlayer!.StartMission(Id, 0, in npc, false, 0);
        Story!.MissionEvent(MissionOwnerEvent.State, StoryState, Id);
        ContentModule.Current._attackClamp = true;

        EndRtc("missions\\m01a\\rtc_success.ini");

        while (ini.ReadHeader())
        {
            if (!ini.IsHeader("Mission01bSave"))
            {
                continue;
            }
            while (ini.ReadValue())
            {
                if (ini.IsValue("MissionStateNum"))
                {
                    NewStateNumber = ini.GetValueInt(0);
                }
            }
        }
    }
}
