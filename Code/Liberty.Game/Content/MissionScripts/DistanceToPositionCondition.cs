using System.IO;
using Liberty.Game.Server.Space;
using static System.FormattableString;
using Liberty.Files.Ini;

namespace Liberty.Game.Content.MissionScripts;

public class DistanceToPositionCondition : TriggerCondition
{
    public DistanceToPositionCondition(MissionBase mission) : base(mission)
    {
        Object = "";
        Inside = false;
        Duration = 0.0f;
        Tick = DistanceTick.TickAlways;
        ObjectId = ObjectId.None;
    }

    public Vector Position;

    public string Object { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public float DistanceSquared;

    public bool Inside;

    public float TimeLeft;

    public float Duration;

    public DistanceTick Tick;

    public float LastDistanceSquared;

    public ObjectId ObjectId;

    public override void Read(IniReader ini)
    {
        TriggerCondition.ReadSide(ini, ref Inside);
        Object = ini.GetString(1);
        Position.X = ini.GetFloat(2);
        Position.Y = ini.GetFloat(3);
        Position.Z = ini.GetFloat(4);

        DistanceSquared = ini.GetFloat(5);
        if (!(DistanceSquared <= 0.0f))
        {
            DistanceSquared = DistanceSquared * DistanceSquared;
        }

        if (!ini.IsEmpty(6) && ini.GetFloat(6) >= 0.0f)
        {
            Duration = ini.GetFloat(6);
        }

        TriggerCondition.ReadTick(ini, 7, ref Tick);
    }

    public override void Activate()
    {
        if (Object.Length != 0)
        {
            ObjectId = Mission.FindShipId(Object);
        }
        TimeLeft = Duration;
        LastDistanceSquared = 0.0f;
    }

    public override bool Test(ControllerMessage? message)
    {
        if (message is not HeartbeatMessage heartbeat || !TriggerCondition.IsInSpace(Mission))
        {
            return false;
        }

        ObjectId = Mission.FindObjectId(Object);

        Vector location = default;
        Matrix3 orientation = default;

        if (!ObjectId.IsValid || !SpaceObjects.GetLocation(ObjectId, ref location, ref orientation))
        {
            return false;
        }

        return TriggerCondition.CountDistance(TriggerCondition.SquaredDistance(location, Position), Inside, DistanceSquared, Tick, heartbeat.Seconds,
            ref LastDistanceSquared, ref TimeLeft, Duration);
    }

    public override void Save(TextWriter file)
    {
        file.WriteLine(Invariant($"Cnd_DistVec = {TimeLeft:F6}, {LastDistanceSquared:F6}"));
    }

    public override void Load(IniReader ini)
    {
        while (ini.ReadValue())
        {
            if (ini.IsValue("Cnd_DistVec"))
            {
                TimeLeft = ini.GetFloat(0);
                LastDistanceSquared = ini.GetFloat(1);
            }
        }
    }
}
