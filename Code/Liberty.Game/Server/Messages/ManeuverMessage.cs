using Liberty.Game.Common.Ai;

namespace Liberty.Game.Server.Messages;

public sealed class ManeuverMessage : ControllerMessage
{
    public ClientId Client;
    public ObjectId Ship;
    public BehaviorType Maneuver;
}
