using Liberty.Game.Common.Ai;

namespace Liberty.Game.Server;

public struct SetManeuverRequest
{
    public ObjectId Target;
    public ObjectId Ship;
    public BehaviorType Maneuver;
}
