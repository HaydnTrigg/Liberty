using Liberty.Game.Server.Space;

namespace Liberty.Game.Content.MissionScripts;

public class DistanceCircleCondition : TriggerCondition
{
    public DistanceCircleCondition(MissionBase? mission) : base(mission)
    {
        CircleId = 0;
        LastPosition = new Vector(0.0f, 0.0f, 0.0f);
    }

    public string Object { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public string Circle { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public uint CircleId;

    public Vector LastPosition;

    public Vector Center;

    public Vector Normal;

    public float Radius;

    public float PlaneOffset;

    public override void Read(IniFileReader ini)
    {
        Object = ini.GetValueString(0);
        Circle = ini.GetValueString(1);
    }

    public override void Activate()
    {
        Matrix3 orientation = default;

        CircleId = GameApi.GetNicknameId(Circle);
        SpaceObjects.GetLocation(CircleId, ref Center, ref orientation);
        Normal = orientation * new Vector(0.0f, 0.0f, -1.0f);
        Normal.Normalize();
        PlaneOffset = -Vector.Dot(Normal, Center);
        SpaceObjects.GetRadius(CircleId, ref Radius, ref Center);

        uint ship = Mission.FindShipId(Object);
        if (!NicknameId.IsNull(ship))
        {
            SpaceObjects.GetLocation(ship, ref LastPosition, ref orientation);
        }
    }

    public override bool Test(int @event, object? data)
    {
        bool result = false;
        uint ship = Mission.FindShipId(Object);

        if (TriggerCondition.IsInSpace(Mission) && !NicknameId.IsNull(ship))
        {
            Vector location = default;
            Matrix3 orientation = default;

            if (SpaceObjects.GetLocation(ship, ref location, ref orientation))
            {
                float denominator = (location.X - LastPosition.X) * Normal.X + (location.Y - LastPosition.Y) * Normal.Y +
                    (location.Z - LastPosition.Z) * Normal.Z;

                if (denominator != 0.0f)
                {
                    float planeDistance = (location.X * Normal.X + location.Y * Normal.Y + location.Z * Normal.Z + PlaneOffset) /
                        denominator;
                    Vector direction = location - LastPosition;

                    direction.Normalize();
                    if (0.0f < planeDistance && planeDistance < 1.0f && Vector.Dot(Normal, direction) > 0.0f &&
                        (Center - location).Magnitude() < Radius)
                    {
                        result = true;
                    }
                }
                LastPosition = location;
            }
        }
        return result;
    }
}
