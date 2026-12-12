using Liberty.Game.Content.Players;
using Liberty.Game.Server.Space;

namespace Liberty.Game.Content.MissionScripts;

public class EtherCommAction : TriggerAction
{
    public string Sender { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public Costume Costume = new();

    public uint Voice;

    public uint SenderNameIds;

    public uint Line;

    public int Priority;

    public EtherCommAction(MissionBase? mission) : base(mission)
    {
        Sender = "";
        Voice = 0;
        SenderNameIds = 0;
        Line = 0;
        Priority = -1;
    }

    public override void Read(IniFileReader ini)
    {
        GameApi.GetVoiceId(ref Voice, ini.GetValueString(0));
        SenderNameIds = (uint)ini.GetValueInt(1);
        Sender = ini.GetValueString(2);
        Line = GameApi.GetNicknameId(ini.GetValueString(3));

        Priority = ini.GetValueInt(4);
        if (Priority < -1 || Priority == 0 || Priority > 10)
        {
            Priority = -1;
        }

        TriggerAction.ReadCommCostume(ini, 5, ref Costume);
        Mission.PlayerCostumes.AddUnique(Costume);
    }

    public override void Execute()
    {
        uint ship = Mission.FindShipId(Sender);
        float time = TriggerAction.CommDelay;

        if (Priority != -1)
        {
            time = (float)Priority;
        }
        else if (ContentPlayer.Find(Mission.OwnerClient) != null && ship == Mission.OwnerPlayer.GetShipId() && !NicknameId.IsNull(ship))
        {
            time = TriggerAction.CommDelayPlayer;
        }

        SpaceObjects.SendComm(0, ship, Voice, Costume, SenderNameIds, [Line], 0, time, true);
    }
}
