using System;
using Liberty.Game.Content.Players;
using Liberty.Game.Server.Space;

namespace Liberty.Game.Content.MissionScripts;

public class NagDistanceTowardsAction : TriggerAction
{
    public IdString Nag = new();

    public string Speaker { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public string Target { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public float Distance;

    public int Failure;

    public Vector Position;

    public bool InCombat;

    public bool OutOfCombat;

    public NagDistanceTowardsAction(MissionBase? mission) : base(mission)
    {
        Distance = MissionNags.NagDistance;
        Failure = 1;
        Position = new Vector(0.0f, 0.0f, 0.0f);
        InCombat = false;
        OutOfCombat = true;
    }

    public override void Read(IniFileReader ini)
    {
        bool toObject = string.Equals(ini.GetValueString(0), "OBJ", StringComparison.OrdinalIgnoreCase);

        Nag.Id = NicknameId.Create(ini.GetValueString(1));
        Speaker = ini.GetValueString(2);

        if (toObject)
        {
            Target = ini.GetValueString(3);

            if (!ini.IsValueEmpty(4))
            {
                Failure = ini.GetValueInt(4);
            }

            if (!ini.IsValueEmpty(5))
            {
                Distance = ini.GetValueFloat(5);
                if (Distance == -1.0f)
                {
                    Distance = MissionNags.NagDistance;
                }
            }

            MissionNags.ReadNagCombat(ini, 6, ref InCombat, ref OutOfCombat);
        }
        else
        {
            float z = ini.GetValueFloat(5);
            float y = ini.GetValueFloat(4);
            float x = ini.GetValueFloat(3);
            Position = new Vector(x, y, z);

            if (!ini.IsValueEmpty(6))
            {
                Failure = ini.GetValueInt(6);
            }

            if (!ini.IsValueEmpty(7))
            {
                Distance = ini.GetValueFloat(7);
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
        if (ContentPlayer.Find(Mission!.OwnerClient) == null)
        {
            return;
        }

        SpaceNpc? npc = MissionNags.FindNagNpc(Mission, Speaker);

        MissionDistanceNag nagObject = new MissionDistanceNag();
        nagObject.Speaker = !string.Equals(Speaker, "none", StringComparison.OrdinalIgnoreCase) ? Mission.FindObjectId(Speaker) : 0;
        MissionNags.SetNagSpeaker(nagObject, Mission, npc);
        nagObject.Mission = Mission;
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
            nagObject.Target = 0;
        }

        nagObject.Distance = Distance;
        nagObject.FailureText = Failure;
        Mission.Nags.Add(Nag.Id, nagObject);
    }
}
