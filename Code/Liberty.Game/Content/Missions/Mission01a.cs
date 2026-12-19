using Liberty.Game.Content.MissionScripts;
using static System.FormattableString;
using Liberty.Files.Ini;

namespace Liberty.Game.Content.Missions;

public class Mission01a : MissionBase
{
    public const string Name = "Mission_01a";

    public bool Docked;

    public Mission01a(uint id, Controllers.CreateParameters? parameters) : base(id, parameters)
    {
        StoryState = StoryState.Mission01aAccepted;
        SaveTextId = (StringId)32000;
        HeartbeatSeconds = 1.0f / 30.0f;
        Controllers.SetHeartbeatInterval(this.Id, HeartbeatSeconds);
        NewState = MissionState.Mission01a;
        Docked = false;

        IniReader ini = new();
        ContentData.OpenIni("Missions\\M01a\\m01a.ini", ini);
        base.ReadIni(ini);
        ini.Close();

        GameApi.GetBaseId(ref ContentModule.Current._firstVisitBase, "Li01_01_Base");
    }

    public override void OnMessage(ControllerMessage message)
    {
        switch (message)
        {
        case BaseEnterMessage arguments:
        {
            base.OnMessage(message);

            if (arguments.Client == RequiredOwnerPlayer.Client && arguments.Base == ContentModule.Current._firstVisitBase && !Docked)
            {
                Docked = true;
                UpdateResult();
            }
            break;
        }

        case WriteSaveMessage save:
        {
            if (save.Client == RequiredOwnerPlayer.Client && GameApi.SinglePlayer())
            {
                base.OnMessage(message);
                if (Docked)
                {
                    save.File.WriteLine();
                    save.File.WriteLine("[Mission01aSave]");
                    save.File.WriteLine(Invariant($"MissionStateNum = {(int)State}"));
                    save.File.WriteLine();
                }
            }
            break;
        }

        case CharacterLoadedMessage load:
        {
            if (load.Client == RequiredOwnerPlayer.Client)
            {
                base.OnMessage(message);

                IniReader ini = load.Ini;
                IniPosition state = IniPosition.Start;
                state = ini.Position;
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
                            MissionState value = (MissionState)ini.GetInt(0);
                            State = value;
                            NewState = value;
                            if (value != MissionState.Mission01a)
                            {
                                UpdateObjectives();
                            }
                        }
                    }
                }
                ini.Position = state;
            }
            break;
        }

        default:
            base.OnMessage(message);
            break;
        }
    }
}
