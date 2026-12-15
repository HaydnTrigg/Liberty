using System.IO;
using static System.FormattableString;

namespace Liberty.Game.Content.MissionScripts;

public class TetherBrokeCondition : TriggerCondition
{
    public TetherBrokeCondition(MissionBase mission) : base(mission)
    {
        Ship = "";
        OtherShip = "";
        ShipId = ObjectId.None;
        OtherShipId = ObjectId.None;
        Tethered = false;
        DistanceSquared = 0.0f;
        InnerDistanceSquared = 0.0f;
        Duration = 0.0f;
        TimeApart = 0.0f;
    }

    public string Ship { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public string OtherShip { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public ObjectId ShipId;

    public ObjectId OtherShipId;

    public bool Tethered;

    public float DistanceSquared;

    public float InnerDistanceSquared;

    public float LastDistanceSquared;

    public float Duration;

    public float TimeApart;

    public float LastTestTime;

    public override void Read(IniFileReader ini)
    {
        Ship = ini.GetValueString(0);
        OtherShip = ini.GetValueString(1);

        DistanceSquared = ini.GetValueFloat(2);
        if (DistanceSquared > 0.0f)
        {
            DistanceSquared = DistanceSquared * DistanceSquared;
        }

        Duration = ini.GetValueFloat(3);

        if (!ini.IsValueEmpty(4))
        {
            InnerDistanceSquared = ini.GetValueFloat(4);
            if (!(InnerDistanceSquared < 0.0f))
            {
                InnerDistanceSquared = InnerDistanceSquared * InnerDistanceSquared;
            }
        }
    }

    public override void Activate()
    {
        TimeApart = 0.0f;
        LastDistanceSquared = 0.0f;
        LastTestTime = 0.0f;
        ShipId = Mission.FindShipId(Ship);
        OtherShipId = Mission.FindShipId(OtherShip);
    }

    public override bool Test(ControllerMessage? message)
    {
        bool result = false;

        if (!TriggerCondition.IsInSpace(Mission))
        {
            return false;
        }

        ShipId = Mission.FindShipId(Ship);
        OtherShipId = Mission.FindShipId(OtherShip);

        if (ShipId.IsValid && OtherShipId.IsValid)
        {
            float distance = SpaceGeometry.GetDistanceSquared(ShipId, OtherShipId);

            if (message is ShipTetherMessage tether && ShipId == tether.Ship && OtherShipId == tether.Object)
            {
                Tethered = true;
            }

            if (Tethered && DistanceSquared <= distance)
            {
                float time = Mission.ScriptTime;
                float elapsed = LastTestTime == 0.0f ? 0.0f : time - LastTestTime;

                LastTestTime = time;

                float change = LastDistanceSquared == 0.0f ? 0.0f : distance - LastDistanceSquared;

                LastDistanceSquared = distance;
                if (InnerDistanceSquared <= distance || (InnerDistanceSquared > distance && change >= 0.0f))
                {
                    TimeApart += elapsed;
                    if (TimeApart >= Duration)
                    {
                        result = true;
                    }
                }
            }

            if (!Tethered)
            {
                TimeApart = 0.0f;
            }
        }
        return result;
    }

    public override void Save(TextWriter file)
    {
        file.WriteLine(Invariant($"Cnd_TetherBroke = {TimeApart:F6}, {LastDistanceSquared:F6}"));
    }

    public override void Load(IniFileReader ini)
    {
        while (ini.ReadValue())
        {
            if (ini.IsValue("Cnd_TetherBroke"))
            {
                TimeApart = ini.GetValueFloat(0);
                LastDistanceSquared = ini.GetValueFloat(1);
            }
        }
    }
}
