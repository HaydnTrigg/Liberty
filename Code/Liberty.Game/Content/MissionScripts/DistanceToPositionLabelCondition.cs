using System;
using System.Collections.Generic;
using System.IO;
using Liberty.Game.Server.Space;
using static System.FormattableString;
using Liberty.Files.Ini;

namespace Liberty.Game.Content.MissionScripts;

public class DistanceToPositionLabelCondition : TriggerCondition
{
    public DistanceToPositionLabelCondition(MissionBase mission) : base(mission)
    {
        Label.Id = 0;
    }

    public Vector Position;

    public IdString Label = new();

    public float DistanceSquared;

    public bool Inside;

    public bool AnyShip;

    public float TimeLeft;

    public float Duration;

    public override void Read(IniReader ini)
    {
        TriggerCondition.ReadSide(ini, ref Inside);
        AnyShip = string.Equals(ini.GetString(1), "any", StringComparison.OrdinalIgnoreCase);
        Label.Id = NicknameId.Create(ini.GetString(2));
        Position.X = ini.GetFloat(3);
        Position.Y = ini.GetFloat(4);
        Position.Z = ini.GetFloat(5);

        DistanceSquared = ini.GetFloat(6);
        if (!(DistanceSquared <= 0.0f))
        {
            DistanceSquared = DistanceSquared * DistanceSquared;
        }

        if (!ini.IsEmpty(7) && ini.GetFloat(7) >= 0.0f)
        {
            Duration = ini.GetFloat(7);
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

    public override void Load(IniReader ini)
    {
        while (ini.ReadValue())
        {
            if (ini.IsValue("Cnd_DistVecLbl"))
            {
                TimeLeft = ini.GetFloat(0);
            }
        }
    }
}
