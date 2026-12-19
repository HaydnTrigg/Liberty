using Liberty.Game.Content.MissionScripts;
using static System.FormattableString;
using Liberty.Files.Ini;

namespace Liberty.Game.Content.Missions;

public class Mission01b : MissionBase
{
    public const string Name = "Mission_01b";

    public bool Started;

    public Mission01b(uint id, Controllers.CreateParameters? parameters) : base(id, parameters)
    {
        State = MissionState.Mission01b;
        NewState = MissionState.Mission01b;
        Started = false;
        StoryState = StoryState.Mission01bAccepted;
        SaveTextId = (StringId)32100;

        IniReader ini = new();
        ContentData.OpenIni("Missions\\M01b\\m01b.ini", ini);
        base.ReadIni(ini);
        ini.Close();
    }

    public override void OnMessage(ControllerMessage message)
    {
        switch (message)
        {
        case BaseEnterMessage arguments:
        {
            base.OnMessage(message);

            if (RequiredOwnerPlayer.Client == arguments.Client && !Started)
            {
                IdString npc = new();
                RequiredOwnerPlayer.StartMission(Id, BaseId.None, in npc, false, StringId.None);
                RequiredStory.MissionEvent(MissionOwnerEvent.State, StoryState, Id);
                ContentModule.Current._attackClamp = true;
                Started = true;

                MissionRtc rtc = new();
                rtc.File = "missions\\m01a\\M001a_s006x_Li01_02_nrml.ini";
                StartRtc(rtc);
                Rtcs.Add(rtc);
            }
            break;
        }

        case WriteSaveMessage save:
        {
            if (save.Client == RequiredOwnerPlayer.Client && GameApi.SinglePlayer())
            {
                base.OnMessage(message);
                save.File.WriteLine();
                save.File.WriteLine("[Mission01bSave]");
                save.File.WriteLine(Invariant($"MissionStateNum = {(int)State}"));
                save.File.WriteLine();
            }
            break;
        }

        case CharacterLoadedMessage saved:
        {
            if (saved.Client == RequiredOwnerPlayer.Client)
            {
                base.OnMessage(message);

                IniReader ini = saved.Ini;
                IniPosition state = IniPosition.Start;
                state = ini.Position;
                ini.Reset();
                Load(ini);
                ini.Position = state;
                Started = true;
            }
            break;
        }

        default:
            base.OnMessage(message);
            break;
        }
    }

    public new void Load(IniReader ini)
    {
        Started = true;

        IdString npc = new();
        RequiredOwnerPlayer.StartMission(Id, BaseId.None, in npc, false, StringId.None);
        RequiredStory.MissionEvent(MissionOwnerEvent.State, StoryState, Id);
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
                    NewState = (MissionState)ini.GetInt(0);
                }
            }
        }
    }
}
