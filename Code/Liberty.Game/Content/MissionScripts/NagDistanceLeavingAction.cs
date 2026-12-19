using System;
using Liberty.Game.Content.Players;
using Liberty.Files.Ini;

namespace Liberty.Game.Content.MissionScripts;

public class NagDistanceLeavingAction : TriggerAction
{
    public IdString Nag = new();

    public string Speaker { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public string Target { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public Vector Position;

    public bool HasPosition;

    public float Distance;

    public StringId Failure;

    public bool InCombat;

    public bool OutOfCombat;

    public NagDistanceLeavingAction(MissionBase mission) : base(mission)
    {
        Distance = MissionNags.NagDistance;
        Failure = MissionBase.DefaultResultText;
        OutOfCombat = true;
    }

    public override void Read(IniReader ini)
    {
        Nag.Id = NicknameId.Create(ini.GetString(0));
        Speaker = ini.GetString(1);
        Target = ini.GetString(2);

        uint index = 3;
        if (string.Equals(Target, "position", StringComparison.OrdinalIgnoreCase))
        {
            float z = ini.GetFloat(5);
            float y = ini.GetFloat(4);
            float x = ini.GetFloat(3);
            Position = new Vector(x, y, z);
            HasPosition = true;
            index = 6;
        }

        if (!ini.IsEmpty(index))
        {
            Failure = (StringId)ini.GetInt(index);
        }

        if (!ini.IsEmpty(index + 1))
        {
            Distance = ini.GetFloat(index + 1);
            if (Distance == -1.0f)
            {
                Distance = MissionNags.NagDistance;
            }
        }

        MissionNags.ReadNagCombat(ini, index + 2, ref InCombat, ref OutOfCombat);
    }

    public override void Execute()
    {
        if (ContentPlayer.Find(Mission.OwnerClient) == null)
        {
            return;
        }

        SpaceNpc? npc = MissionNags.FindNagNpc(Mission, Speaker);

        MissionDistanceNag nagObject = new MissionDistanceNag(Mission);
        nagObject.Speaker = !string.Equals(Speaker, "none", StringComparison.OrdinalIgnoreCase) ? Mission.FindObjectId(Speaker) : ObjectId.None;
        MissionNags.SetNagSpeaker(nagObject, Mission, npc);

        if (Target.Length == 0 || string.Equals(Target, "position", StringComparison.OrdinalIgnoreCase))
        {
            nagObject.Speaker = ObjectId.None;
            nagObject.IsMissionAreaNag = true;
            nagObject.Target = ObjectId.None;
        }
        else
        {
            nagObject.Target = Mission.FindObjectId(Target);
        }

        nagObject.Distance = Distance;
        nagObject.FailureText = Failure;
        nagObject.InCombat = InCombat;
        nagObject.OutOfCombat = OutOfCombat;
        nagObject.HasPosition = HasPosition;
        if (HasPosition)
        {
            nagObject.TargetPosition = Position;
        }

        Mission.Nags.Add(Nag.Id, nagObject);
    }
}
