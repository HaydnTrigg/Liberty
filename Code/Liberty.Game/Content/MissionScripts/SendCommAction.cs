using System;
using Liberty.Game.Content.Players;
using Liberty.Game.Content.Systems;

namespace Liberty.Game.Content.MissionScripts;

public class SendCommAction : TriggerAction
{
    public string Sender { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public string Receiver { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public uint Line;

    public Costume Costume = new();

    public uint Voice;

    public uint SenderNameIds;

    public int Delay;

    public SendCommAction(MissionBase? mission) : base(mission)
    {
        Sender = "";
        Receiver = "";
        Line = 0;
        Voice = 0;
        SenderNameIds = 0;
        Delay = -1;
    }

    public override void Read(IniFileReader ini)
    {
        Sender = ini.GetValueString(0);
        Receiver = ini.GetValueString(1);
        Line = GameApi.GetNicknameId(ini.GetValueString(2));

        if (!ini.IsValueEmpty(3))
        {
            Delay = ini.GetValueInt(3);
            if (Delay < -1 || Delay == 0 || Delay > 10)
            {
                Delay = -1;
            }
        }

        if (!ini.IsValueEmpty(4))
        {
            GameApi.GetVoiceId(ref Voice, ini.GetValueString(4));
            if (!ini.IsValueEmpty(5))
            {
                SenderNameIds = (uint)ini.GetValueInt(5);
            }

            if (!ini.IsValueEmpty(6))
            {
                TriggerAction.ReadCommCostume(ini, 6, ref Costume);
                if (string.Equals(Receiver, PlayerShip.ScriptNickname, StringComparison.OrdinalIgnoreCase))
                {
                    Mission.PlayerCostumes.AddUnique(Costume);
                }
            }
        }

        if (ini.IsValueEmpty(6) && string.Equals(Receiver, PlayerShip.ScriptNickname, StringComparison.OrdinalIgnoreCase))
        {
            if (Mission.FindCostume(Sender) is Costume found)
            {
                Mission.PlayerCostumes.AddUnique(found);
            }
        }
    }

    public override void Execute()
    {
        bool anyone = string.Equals(Receiver, "anyone", StringComparison.OrdinalIgnoreCase);
        uint senderId = Mission.FindObjectId(Sender);
        uint receiverId = Mission.FindObjectId(Receiver);

        if (NicknameId.IsNull(senderId) || (NicknameId.IsNull(receiverId) && !anyone))
        {
            return;
        }

        if (ContentPlayer.Find(Mission.OwnerClient) == null)
        {
            return;
        }

        SystemInfo? system = Mission.OwnerPlayer.GetSystem();
        if (system == null)
        {
            return;
        }

        float time = TriggerAction.CommDelay;
        if (Delay != -1)
        {
            time = (float)Delay;
        }
        else if (receiverId == Mission.OwnerPlayer.GetShipId() && !NicknameId.IsNull(receiverId))
        {
            time = TriggerAction.CommDelayPlayer;
        }

        if (Costume.Head != 0)
        {
            system.SendComm(senderId, receiverId, Line, Voice, SenderNameIds, Costume, time);
        }
        else
        {
            system.SendComm(senderId, receiverId, Line, 0, 0, null, time);
        }
    }
}
