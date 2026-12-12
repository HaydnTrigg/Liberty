using System.IO;
using Liberty.Game.Server.Space;
using static System.FormattableString;

namespace Liberty.Game.Content.MissionScripts;

public class DistanceToShipCondition : TriggerCondition
{
    public DistanceToShipCondition(MissionBase? mission) : base(mission)
    {
        Object = "";
        OtherObject = "";
        Inside = false;
        Duration = 0.0f;
        Tick = 0;
        ObjectId = 0;
        OtherObjectId = 0;
    }

    public string Object { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public string OtherObject { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public float DistanceSquared;

    public bool Inside;

    public float TimeLeft;

    public float Duration;

    public int Tick;

    public float LastDistanceSquared;

    public uint ObjectId;

    public uint OtherObjectId;

    public override void Read(IniFileReader ini)
    {
        TriggerCondition.ReadSide(ini, ref Inside);
        Object = ini.GetValueString(1);
        OtherObject = ini.GetValueString(2);

        DistanceSquared = ini.GetValueFloat(3);
        if (DistanceSquared > 0.0f)
        {
            DistanceSquared = DistanceSquared * DistanceSquared;
        }

        if (!ini.IsValueEmpty(4) && ini.GetValueFloat(4) > 0.0f)
        {
            Duration = ini.GetValueFloat(4);
        }

        TriggerCondition.ReadTick(ini, 5, ref Tick);
    }

    public override void Activate()
    {
        if (Object.Length != 0)
        {
            ObjectId = Mission.FindObjectId(Object);
        }
        if (OtherObject.Length != 0)
        {
            OtherObjectId = Mission.FindObjectId(OtherObject);
        }
        TimeLeft = Duration;
        LastDistanceSquared = 0.0f;
    }

    public override bool Test(int @event, object? data)
    {
        if (data == null || !TriggerCondition.IsInSpace(Mission))
        {
            return false;
        }

        ObjectId = Mission.FindObjectId(Object);

        Vector location = default;
        Matrix3 orientation = default;

        if (NicknameId.IsNull(ObjectId) || !SpaceObjects.GetLocation(ObjectId, ref location, ref orientation))
        {
            return false;
        }

        OtherObjectId = Mission.FindObjectId(OtherObject);

        Vector otherLocation = default;

        if (NicknameId.IsNull(OtherObjectId) || !SpaceObjects.GetLocation(OtherObjectId, ref otherLocation, ref orientation))
        {
            return false;
        }

        uint system = 0;
        uint otherSystem = 0;

        SpaceObjects.GetSystem(ObjectId, ref system);
        SpaceObjects.GetSystem(OtherObjectId, ref otherSystem);
        if (system != otherSystem)
        {
            return false;
        }

        return TriggerCondition.CountDistance((location - otherLocation).MagnitudeSquared(), Inside, DistanceSquared, Tick,
            (float)data!, ref LastDistanceSquared, ref TimeLeft, Duration);
    }

    public override void Save(TextWriter? file)
    {
        file!.WriteLine(Invariant($"Cnd_DistShip = {TimeLeft:F6}, {LastDistanceSquared:F6}"));
    }

    public override void Load(IniFileReader ini)
    {
        while (ini.ReadValue())
        {
            if (ini.IsValue("Cnd_DistShip"))
            {
                TimeLeft = ini.GetValueFloat(0);
                LastDistanceSquared = ini.GetValueFloat(1);
            }
        }
    }
}
