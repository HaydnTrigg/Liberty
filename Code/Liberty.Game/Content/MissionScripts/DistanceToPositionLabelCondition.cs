using System;
using System.Collections.Generic;
using System.IO;
using Liberty.Game.Server.Space;
using static System.FormattableString;

namespace Liberty.Game.Content.MissionScripts;

public class DistanceToPositionLabelCondition : TriggerCondition
{
    public DistanceToPositionLabelCondition(MissionBase mission) : base(mission)
    {
        Inside = false;
        Duration = 0.0f;
        Label.Id = 0;
    }

    public Vector Position;

    public IdString Label = new();

    public float DistanceSquared;

    public bool Inside;

    public bool AnyShip;

    public float TimeLeft;

    public float Duration;

    public override void Read(IniFileReader ini)
    {
        TriggerCondition.ReadSide(ini, ref Inside);
        AnyShip = string.Equals(ini.GetValueString(1), "any", StringComparison.OrdinalIgnoreCase);
        Label.Id = NicknameId.Create(ini.GetValueString(2));
        Position.X = ini.GetValueFloat(3);
        Position.Y = ini.GetValueFloat(4);
        Position.Z = ini.GetValueFloat(5);

        DistanceSquared = ini.GetValueFloat(6);
        if (!(DistanceSquared <= 0.0f))
        {
            DistanceSquared = DistanceSquared * DistanceSquared;
        }

        if (!ini.IsValueEmpty(7) && ini.GetValueFloat(7) >= 0.0f)
        {
            Duration = ini.GetValueFloat(7);
        }
    }

    public override void Activate()
    {
        TimeLeft = Duration;
    }

    public bool TestAny(float time)
    {
        for (LinkedListNode<ObjectId>? node = Mission.LabelObjects.First(Label.Id); node != null; node = node.Next)
        {
            Vector location = default;
            Matrix3 orientation = default;

            if (SpaceObjects.GetLocation(node.Value, ref location, ref orientation))
            {
                float distance = TriggerCondition.SquaredDistance(location, Position);

                if ((Inside && distance < DistanceSquared) || (!Inside && distance > DistanceSquared))
                {
                    TimeLeft -= time;
                    if (TimeLeft <= 0.0f)
                    {
                        return true;
                    }
                }
                else
                {
                    TimeLeft = Duration;
                }
            }
        }
        return false;
    }

    public bool TestAll(float time)
    {
        int count = 0;
        for (LinkedListNode<ObjectId>? node = Mission.LabelObjects.First(Label.Id); node != null; node = node.Next)
        {
            Vector location = default;
            Matrix3 orientation = default;

            if (SpaceObjects.GetLocation(node.Value, ref location, ref orientation))
            {
                float distance = TriggerCondition.SquaredDistance(location, Position);

                if ((Inside && distance < DistanceSquared) || (!Inside && distance > DistanceSquared))
                {
                    count++;
                }
            }
        }

        if (count == Mission.LabelObjects.Count(Label.Id))
        {
            TimeLeft -= time;
            return TimeLeft <= 0.0f;
        }

        TimeLeft = Duration;
        return false;
    }

    public override bool Test(ControllerMessage? message)
    {
        if (message is not HeartbeatMessage heartbeat || !TriggerCondition.IsInSpace(Mission))
        {
            return false;
        }

        float time = heartbeat.Seconds;
        return AnyShip ? TestAny(time) : TestAll(time);
    }

    public override void Save(TextWriter file)
    {
        file.WriteLine(Invariant($"Cnd_DistVecLbl = {TimeLeft:F6}"));
    }

    public override void Load(IniFileReader ini)
    {
        while (ini.ReadValue())
        {
            if (ini.IsValue("Cnd_DistVecLbl"))
            {
                TimeLeft = ini.GetValueFloat(0);
            }
        }
    }
}
