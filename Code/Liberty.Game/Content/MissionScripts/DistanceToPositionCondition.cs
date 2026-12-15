using System.IO;
using Liberty.Game.Server.Space;
using static System.FormattableString;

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

    public override void Read(IniFileReader ini)
    {
        TriggerCondition.ReadSide(ini, ref Inside);
        Object = ini.GetValueString(1);
        Position.X = ini.GetValueFloat(2);
        Position.Y = ini.GetValueFloat(3);
        Position.Z = ini.GetValueFloat(4);

        DistanceSquared = ini.GetValueFloat(5);
        if (!(DistanceSquared <= 0.0f))
        {
            DistanceSquared = DistanceSquared * DistanceSquared;
        }

        if (!ini.IsValueEmpty(6) && ini.GetValueFloat(6) >= 0.0f)
        {
            Duration = ini.GetValueFloat(6);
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

    public override void Load(IniFileReader ini)
    {
        while (ini.ReadValue())
        {
            if (ini.IsValue("Cnd_DistVec"))
            {
                TimeLeft = ini.GetValueFloat(0);
                LastDistanceSquared = ini.GetValueFloat(1);
            }
        }
    }
}
