using Liberty.Game.Server.Players;

namespace Liberty.Game.Content.MissionScripts;

public class PlayNeuroNetAction : TriggerAction
{
    public uint Message;

    public PlayNeuroNetAction(MissionBase? mission) : base(mission)
    {
        Message = 0;
    }

    public override void Read(IniFileReader ini)
    {
        Message = GameApi.GetNicknameId(ini.GetValueString(0));
    }

    public override void Execute()
    {
        Player.SendNeuralNetMessage(Mission.OwnerClient, Message);
    }
}
