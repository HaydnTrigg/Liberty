using Liberty.Game.Server.Players;
using Liberty.Files.Ini;

namespace Liberty.Game.Content.MissionScripts;

public class PlayNeuroNetAction : TriggerAction
{
    public uint Message;

    public PlayNeuroNetAction(MissionBase mission) : base(mission)
    {
    }

    public override void Read(IniReader ini)
    {
        Message = GameApi.GetNicknameId(ini.GetString(0));
    }

    public override void Execute()
    {
        Player.SendNeuralNetMessage(Mission.OwnerClient, Message);
    }
}
