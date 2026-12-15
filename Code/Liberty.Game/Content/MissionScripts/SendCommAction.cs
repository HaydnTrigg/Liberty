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

    public StringId SenderNameIds;

    public int Delay;

    public SendCommAction(MissionBase mission) : base(mission)
    {
        Sender = "";
        Receiver = "";
        Line = 0;
        Voice = 0;
        SenderNameIds = StringId.None;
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
                SenderNameIds = (StringId)ini.GetValueInt(5);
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
        ObjectId senderId = Mission.FindObjectId(Sender);
        ObjectId receiverId = Mission.FindObjectId(Receiver);

        if (!senderId.IsValid || (!receiverId.IsValid && !anyone))
        {
            return;
        }

        if (ContentPlayer.Find(Mission.OwnerClient) == null)
        {
            return;
        }

        SystemInfo? system = Mission.RequiredOwnerPlayer.GetSystem();
        if (system == null)
        {
            return;
        }

        float time = TriggerAction.CommDelay;
        if (Delay != -1)
        {
            time = (float)Delay;
        }
        else if (receiverId == Mission.RequiredOwnerPlayer.GetShipId() && receiverId.IsValid)
        {
            time = TriggerAction.CommDelayPlayer;
        }

        if (Costume.Head != 0)
        {
            system.SendComm(senderId, receiverId, Line, Voice, SenderNameIds, Costume, time);
        }
        else
        {
            system.SendComm(senderId, receiverId, Line, 0, StringId.None, null, time);
        }
    }
}
