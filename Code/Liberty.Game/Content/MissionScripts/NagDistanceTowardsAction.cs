using System;
using Liberty.Game.Content.Players;
using Liberty.Game.Server.Space;
using Liberty.Files.Ini;

namespace Liberty.Game.Content.MissionScripts;

public class NagDistanceTowardsAction : TriggerAction
{
    public IdString Nag = new();

    public string Speaker { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public string Target { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public float Distance;

    public StringId Failure;

    public Vector Position;

    public bool InCombat;

    public bool OutOfCombat;

    public NagDistanceTowardsAction(MissionBase mission) : base(mission)
    {
        Distance = MissionNags.NagDistance;
        Failure = MissionBase.DefaultResultText;
        OutOfCombat = true;
    }

    public override void Read(IniReader ini)
    {
        bool toObject = string.Equals(ini.GetString(0), "OBJ", StringComparison.OrdinalIgnoreCase);

        Nag.Id = NicknameId.Create(ini.GetString(1));
        Speaker = ini.GetString(2);

        if (toObject)
        {
            Target = ini.GetString(3);

            if (!ini.IsEmpty(4))
            {
                Failure = (StringId)ini.GetInt(4);
            }

            if (!ini.IsEmpty(5))
            {
                Distance = ini.GetFloat(5);
                if (Distance == -1.0f)
                {
                    Distance = MissionNags.NagDistance;
                }
            }

            MissionNags.ReadNagCombat(ini, 6, ref InCombat, ref OutOfCombat);
        }
        else
        {
            float z = ini.GetFloat(5);
            float y = ini.GetFloat(4);
            float x = ini.GetFloat(3);
            Position = new Vector(x, y, z);

            if (!ini.IsEmpty(6))
            {
                Failure = (StringId)ini.GetInt(6);
            }

            if (!ini.IsEmpty(7))
            {
                Distance = ini.GetFloat(7);
                if (Distance == -1.0f)
                {
                    Distance = MissionNags.NagDistance;
                }
            }

            MissionNags.ReadNagCombat(ini, 8, ref InCombat, ref OutOfCombat);
        }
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
        nagObject.InCombat = InCombat;
        nagObject.OutOfCombat = OutOfCombat;
        nagObject.HasPosition = true;

        if (Target.Length != 0)
        {
            Matrix3 orientation = default;
            nagObject.Target = Mission.FindObjectId(Target);
            SpaceObjects.GetLocation(nagObject.Target, ref nagObject.TargetPosition, ref orientation);
        }
        else
        {
            nagObject.TargetPosition = Position;
            nagObject.Target = ObjectId.None;
        }

        nagObject.Distance = Distance;
        nagObject.FailureText = Failure;
        Mission.Nags.Add(Nag.Id, nagObject);
    }
}
