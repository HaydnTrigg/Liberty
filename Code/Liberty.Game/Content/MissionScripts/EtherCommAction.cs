using Liberty.Game.Content.Players;
using Liberty.Game.Server.Space;
using Liberty.Files.Ini;

namespace Liberty.Game.Content.MissionScripts;

public class EtherCommAction : TriggerAction
{
    public string Sender { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public Costume Costume = new();

    public uint Voice;

    public StringId SenderNameIds;

    public uint Line;

    public int Priority;

    public EtherCommAction(MissionBase mission) : base(mission)
    {
        Sender = "";
        Voice = 0;
        SenderNameIds = StringId.None;
        Line = 0;
        Priority = -1;
    }

    public override void Read(IniReader ini)
    {
        GameApi.GetVoiceId(ref Voice, ini.GetString(0));
        SenderNameIds = (StringId)ini.GetInt(1);
        Sender = ini.GetString(2);
        Line = GameApi.GetNicknameId(ini.GetString(3));

        Priority = ini.GetInt(4);
        if (Priority < -1 || Priority == 0 || Priority > 10)
        {
            Priority = -1;
        }

        TriggerAction.ReadCommCostume(ini, 5, ref Costume);
        Mission.PlayerCostumes.AddUnique(Costume);
    }

    public override void Execute()
    {
        ObjectId ship = Mission.FindShipId(Sender);
        float time = TriggerAction.CommDelay;

        if (Priority != -1)
        {
            time = (float)Priority;
        }
        else if (ContentPlayer.Find(Mission.OwnerClient) != null && ship == Mission.RequiredOwnerPlayer.GetShipId() && ship.IsValid)
        {
            time = TriggerAction.CommDelayPlayer;
        }

        SpaceObjects.SendComm(ObjectId.None, ship, Voice, Costume, SenderNameIds, [Line], StringId.None, time, true);
    }
}
